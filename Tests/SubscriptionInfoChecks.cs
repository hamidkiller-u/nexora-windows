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
