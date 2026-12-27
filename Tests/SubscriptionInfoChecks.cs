using System.Net;
using System.Net.Http;
using System.Text;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Models;
using Nexora.Core.Parsing;
using Nexora.Infrastructure.Network;

internal static class SubscriptionInfoChecks
{
    public static async Task Run(Action<bool,string> check)
    {
        var now=DateTimeOffset.UtcNow;
        const string sample="🧍🏻: 5319956038_6737 | ⏳: 83 𝐃𝐀𝐘 | 🔋: 41.11 GB";
        var info=SubscriptionInfoParser.Parse(new[]{sample},observed:now);
        check(info.AccountName=="5319956038_6737" && info.ExpiresUtc==now.AddDays(83) && info.RemainingBytes==(long)(41.11*1024*1024*1024),"Styled subscription summary yields account, 83 days and remaining volume");
        check(SubscriptionInfoParser.Parse(Array.Empty<string>(), profileTitle:"hamid2").AccountName=="hamid2" &&
            SubscriptionInfoParser.Parse(Array.Empty<string>(), profileTitle:"aGFtaWQy").AccountName=="hamid2" &&
            SubscriptionInfoParser.Parse(new[]{"# profile-title: hamid2"}).AccountName=="hamid2" &&
            SubscriptionInfoParser.Parse(Array.Empty<string>(), "upload=1; username=hamid2").AccountName=="hamid2",
            "Provider account names are read from profile-title and common subscription metadata formats");
        check(SubscriptionInfoParser.Parse(Array.Empty<string>(), profileTitle:"hamid2\r\nmalicious").AccountName==null &&
            SubscriptionInfoParser.Parse(Array.Empty<string>(), profileTitle:new string('x',129)).AccountName==null,
            "Provider subscription titles reject controls and oversized names");
        check(SubscriptionInfoParser.Parse(Array.Empty<string>(),profileTitle:"base64:U3Vic2NyaXB0aW9u",fileName:"\"hamidand\"").AccountName=="hamidand",
            "Generic Subscription profile titles defer to the real account in Content-Disposition");
        check(SubscriptionInfoParser.Parse(new[]{"👤️ (v2.0.6) | hamid2"},profileTitle:"Subscription").AccountName=="hamid2" &&
            SubscriptionInfoParser.Parse(new[]{sample},profileTitle:"Subscription").AccountName=="5319956038_6737",
            "Generic profile titles cannot hide real account names in either provider summary format");
        string header=$"upload=1073741824; download=2147483648; total=53687091200; expire={now.AddDays(22).ToUnixTimeSeconds()}";
        info=SubscriptionInfoParser.Parse(new[]{sample},header,now);
        check(info.TotalBytes==53687091200 && info.UsedBytes==3221225472 && info.RemainingBytes==50465865728 && info.ExpiresUtc!.Value.ToUnixTimeSeconds()==now.AddDays(22).ToUnixTimeSeconds(),"Standard subscription headers take precedence for actual usage and expiry");
        check(!SubscriptionInfoParser.IsSummaryLabel("Germany1 نیم بها") && SubscriptionInfoParser.IsSummaryLabel("19.22 GB 11d"),"Subscription counters are separated from real country server labels");
        check(!SubscriptionInfoParser.Parse(new[]{"DE Germany1"},"total=oops; expire=999999999999999999999999;upload=-1").HasDetails,"Invalid subscription counters do not fabricate account details");
        var zero = SubscriptionInfoParser.Parse(new[]{"⏳: 0 DAY"}, $"expire={now.AddHours(5).AddMinutes(12).ToUnixTimeSeconds()}", now);
        check(!zero.ExpiryIsApproximate && zero.ExpiresUtc > now, "An exact expiry header preserves the hours hidden by a zero-day counter");
        var relative = SubscriptionInfoParser.Parse(new[]{"۰ روز و ۵ ساعت و ۱۲ دقیقه"}, observed:now);
        check(relative.ExpiresUtc == now.AddHours(5).AddMinutes(12) && !relative.ExpiryIsApproximate,
            "Persian hour and minute counters survive zero remaining days");
        var unknown = SubscriptionInfoParser.Parse(new[]{"⏳: 0 DAY"}, observed:now);
        Nexora.App.Localization.Strings.Use(AppLanguage.English);
        check(Nexora.App.ViewModels.SubscriptionCardViewModel.FormatExpiry(zero, now).StartsWith("5 h 12 min"),
            "The subscription card displays actual hours and minutes below one day");
        check(Nexora.App.ViewModels.SubscriptionCardViewModel.FormatExpiry(unknown, now).Contains("Less than a day"),
            "A rounded zero-day counter does not invent an exact expiry or claim the service expired");
        check(Nexora.App.ViewModels.SubscriptionCardViewModel.FormatExpiry(zero with { ExpiresUtc=now.AddSeconds(30) },now)=="1 min left"
            && Nexora.App.ViewModels.SubscriptionCardViewModel.FormatExpiry(zero with { ExpiresUtc=now },now)=="Expired",
            "Sub-hour and expired subscriptions have distinct accurate states");
        check(Nexora.App.ViewModels.SubscriptionCardViewModel.FormatExpiry(zero with { ExpiresUtc=now.AddDays(2).AddHours(3).AddMinutes(4) },now)=="2 days 3 h 4 min left",
            "Exact multi-day expiry includes days, hours and minutes");
        var distant = Nexora.App.ViewModels.SubscriptionCardViewModel.FormatExpiry(zero with { ExpiresUtc=DateTimeOffset.MaxValue },now);
        check(distant.Contains("days") && !distant.Contains('-'), "A far-future provider expiry cannot overflow into negative minutes");
        var source=new SubscriptionSource{Id="meta-source",Name="demo",Kind=SubscriptionKind.Url,Value="https://example.invalid/sub"};
        using var http=new HttpClient(new Handler(sample,header,"aGFtaWQy"));
        var provider=new SubscriptionServerProvider(http,new Logger()){Sources=new[]{source}};
        var servers=await provider.GetServersAsync(default);
        check(servers.Count==2 && provider.LastInfo[source.Id].UsedBytes==3221225472 && provider.LastInfo[source.Id].AccountName=="hamid2" &&
            provider.SourceByServerId.Values.All(v=>v==source.Id),"Subscription fetch retains configurations, account name and usage per source");
        var card = new Nexora.App.ViewModels.SubscriptionCardViewModel(source with { Name="اشتراک 5" }, provider.LastInfo[source.Id], 2);
        check(card.Tag==Nexora.App.Localization.Strings.Get("Subs.DefaultName") && card.UsedAmount=="3.0 GB",
            "The usage card displays a subscription tag with the reported volume");
        using var namedHttp=new HttpClient(new Handler(sample,header,"base64:U3Vic2NyaXB0aW9u","attachment; filename*=UTF-8''hamidand"));
        var namedProvider=new SubscriptionServerProvider(namedHttp,new Logger()){Sources=new[]{source}};
        await namedProvider.GetServersAsync(default);
        check(namedProvider.LastInfo[source.Id].AccountName=="hamidand", "HTTP filename* supplies the account name when the panel sends a generic profile title");
        using var errorsHttp = new HttpClient(new FailureHandler());
        var unavailable = new SubscriptionServerProvider(errorsHttp, new Logger()) { Sources = new[]
        {
            source with { Value = "https://example.invalid/removed" },
            source with { Id = "exhausted", Value = "https://example.invalid/exhausted" },
            source with { Id = "expired", Value = "https://example.invalid/expired" },
            source with { Id = "upstream", Value = "https://example.invalid/upstream" }
        }};
        var retained = await unavailable.GetServersAsync(default);
        check(retained.Count == 2 && unavailable.LastFailures[source.Id].Account == SubscriptionAccountStatus.UserMissing,
            "An account removal is reported even when there are saved configurations");
        check(unavailable.LastFailures["exhausted"].Account == SubscriptionAccountStatus.QuotaExhausted &&
            unavailable.LastFailures["expired"].Account == SubscriptionAccountStatus.Expired,
            "Expired days and exhausted quota are distinguished in empty provider responses");
        check(unavailable.LastFailures["upstream"].HttpStatus == 503 &&
            unavailable.LastFailures["upstream"].Account == SubscriptionAccountStatus.ActiveOrUnknown,
            "A temporary provider failure stays separate from inactive account status");
        provider.Sources=new[]{source with {Id="manual",Kind=SubscriptionKind.Manual,Value="vless://12345678-1234-1234-1234-123456789012@local.invalid:443#Germany1"}};
        await provider.GetServersAsync(default);
        check(provider.LastInfo.Count==0,"Manual configuration imports never receive subscription metadata");
    }
    private sealed class FailureHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var response = request.RequestUri!.AbsolutePath switch
            {
                "/removed" => new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{\"detail\":\"User not found\"}") },
                "/upstream" => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
                _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("") }
            };
            if (request.RequestUri.AbsolutePath == "/exhausted")
                response.Headers.TryAddWithoutValidation("Subscription-Userinfo", "upload=20;download=80;total=100");
            if (request.RequestUri.AbsolutePath == "/expired")
                response.Headers.TryAddWithoutValidation("Subscription-Userinfo", "expire=1700000000");
            return Task.FromResult(response);
        }
    }

    private sealed class Handler(string label,string header,string? profileTitle=null,string? disposition=null):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            var response=new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("vless://12345678-1234-1234-1234-123456789012@local.invalid:443#"+Uri.EscapeDataString(label)+"\nvless://12345678-1234-1234-1234-123456789012@other.invalid:443#Germany1")};
            response.Headers.TryAddWithoutValidation("subscription-userinfo",header);
            if (profileTitle != null) response.Headers.TryAddWithoutValidation("profile-title", profileTitle);
            if (disposition != null) response.Content.Headers.TryAddWithoutValidation("Content-Disposition",disposition);
            return Task.FromResult(response);
        }
    }
    private sealed class Logger:IAppLogger{public void Log(LogLevel level,string message,Exception? exception=null){}}
}
