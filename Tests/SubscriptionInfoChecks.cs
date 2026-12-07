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
        var source=new SubscriptionSource{Id="meta-source",Name="demo",Kind=SubscriptionKind.Url,Value="https://example.invalid/sub"};
        using var http=new HttpClient(new Handler(sample,header));
        var provider=new SubscriptionServerProvider(http,new Logger()){Sources=new[]{source}};
        var servers=await provider.GetServersAsync(default);
        check(servers.Count==2 && provider.LastInfo[source.Id].UsedBytes==3221225472 && provider.SourceByServerId.Values.All(v=>v==source.Id),"Subscription fetch retains configurations and reads account metadata per source");
        provider.Sources=new[]{source with {Id="manual",Kind=SubscriptionKind.Manual,Value="vless://12345678-1234-1234-1234-123456789012@local.invalid:443#Germany1"}};
        await provider.GetServersAsync(default);
        check(provider.LastInfo.Count==0,"Manual configuration imports never receive subscription metadata");
    }
    private sealed class Handler(string label,string header):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            var response=new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("vless://12345678-1234-1234-1234-123456789012@local.invalid:443#"+Uri.EscapeDataString(label)+"\nvless://12345678-1234-1234-1234-123456789012@other.invalid:443#Germany1")};
            response.Headers.TryAddWithoutValidation("subscription-userinfo",header);return Task.FromResult(response);
        }
    }
    private sealed class Logger:IAppLogger{public void Log(LogLevel level,string message,Exception? exception=null){}}
}
