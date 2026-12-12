using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Nexora.App.Localization;
using Nexora.App.Services;
using Nexora.App.ViewModels;
using Nexora.Core.Abstractions;
using Nexora.Core.Configuration;
using Nexora.Core.Connection;
using Nexora.Core.Models;
using Nexora.Infrastructure;
using Nexora.Infrastructure.Startup;
using Nexora.Infrastructure.Storage;
using Nexora.Infrastructure.Update;

internal static class AuditChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var english=(Dictionary<string,string>)typeof(Strings).GetField("English",BindingFlags.NonPublic|BindingFlags.Static)!.GetValue(null)!;
        var persian=(Dictionary<string,string>)typeof(Strings).GetField("Persian",BindingFlags.NonPublic|BindingFlags.Static)!.GetValue(null)!;
        check(english.Keys.ToHashSet().SetEquals(persian.Keys),"Both languages contain the same UI keys: "+string.Join(",",english.Keys.Except(persian.Keys).Concat(persian.Keys.Except(english.Keys))));
        foreach(string key in english.Keys)
        {
            System.Text.CompositeFormat.Parse(english[key]);System.Text.CompositeFormat.Parse(persian[key]);
            check(Regex.Matches(english[key],@"(?<!\{)\{(\d+)").Select(m=>m.Groups[1].Value).Order().SequenceEqual(Regex.Matches(persian[key],@"(?<!\{)\{(\d+)").Select(m=>m.Groups[1].Value).Order()),"Translation placeholders: "+key);
        }
        Strings.Use(AppLanguage.Persian);
        check(Countries.FlagUri("DE")==Countries.FlagUri("de"),"Uppercase country codes resolve the same flag resource");
        check(Countries.FromFlagEmoji("\ud83cX\ud83cY")==null && ServerLabel.Normalise("\ud83cX\ud83cY").Contains("X"),"Malformed Unicode labels cannot crash country recognition or display");
        foreach(var pair in new[]{("Germany1","de"),("New York 02","us"),("المان ۳","de"),("تركيه 2","tr"),("هنگ‌کنگ 1","hk"),("NO ads",(string?)null),("notgermany.example.invalid",null),("providerfrancebackup",null)})
            check(Countries.Resolve(null,pair.Item1)==pair.Item2,"Unambiguous country resolution: "+pair.Item1);
        string translated=Countries.LocaliseQualifier("Hamrah-e-Aval 1.3 | low_latency | ad-free | VIP | Wi-Fi | @premium | https://fast.example.invalid/node");
        check(translated.Contains("همراه اول") && translated.Contains("تأخیر کم") && translated.Contains("بدون تبلیغات") && translated.Contains("ویژه") && translated.Contains("وای فای") && translated.Contains("1.3"),"Expanded operator and multiword translations preserve versions");
        check(translated.Contains("@premium") && translated.Contains("https://fast.example.invalid/node"),"Translation preserves provider handles and URLs exactly");
        Strings.Use(AppLanguage.English);
        check(Countries.LocaliseQualifier("ایرانسل / همراه اول / نیم‌بها / بدون تبلیغات")=="Irancell / MCI / Half price / No ads","Reverse translation uses consistent operator names and spacing");
        var timer=Stopwatch.StartNew();
        for(int i=0;i<1000;i++) Countries.Resolve(null,"Provider unknown label "+i);
        Console.WriteLine("AUDIT resolving 1000 unlabelled locations: "+timer.ElapsedMilliseconds+" ms");

        var logger=new Logger();var backing=new Store();
        using var coordinator=new SettingsCoordinator(backing);coordinator.LoadAsync(default).GetAwaiter().GetResult();
        var before=coordinator.Current;int changes=0;coordinator.Changed+=(_,_)=>changes++;
        int savesBeforeNoOp = backing.Saves;
        check(ReferenceEquals(coordinator.UpdateAsync(c => c, default).GetAwaiter().GetResult(), before) && backing.Saves == savesBeforeNoOp && changes == 0,
            "An unchanged settings update skips disk I/O and change notifications during startup");
        backing.Fail=true;
        bool rejected=false;try{coordinator.UpdateAsync(c=>c with{HttpPort=18081}).GetAwaiter().GetResult();}catch(SettingsPersistenceException){rejected=true;}
        check(rejected && ReferenceEquals(coordinator.Current,before) && changes==0,"A failed write preserves committed settings and sends no success event");
        backing.Fail=false;
        var manager=new ConnectionManager(new Engine(),new Proxy(),new Verifier(),logger);
        using var http=new HttpClient();
        var settings=new SettingsViewModel(coordinator,manager,logger,new WindowsStartupRegistration(logger),new UpdateService(http,logger));
        settings.LoadAsync().GetAwaiter().GetResult();
        settings.Roundness=1.8;settings.Airiness=1.2;settings.EdgeWeight=1.5;settings.ServerLayout=ServerListLayout.ThreeColumns;
        settings.Appearance.ButtonShape=ConnectButtonShape.Square;settings.Appearance.ButtonSize=190;
        settings.PresetName="Audit full look";settings.SavePresetCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        var preset=coordinator.Current.AppearancePresets.Single(p=>p.Name=="Audit full look");
        check(preset.CornerRoundness==1.8 && preset.Density==1.2 && preset.BorderWeight==1.5 && preset.ServerListLayout==ServerListLayout.ThreeColumns && preset.ConnectButtonSize==190,"Saved looks retain spacing, borders, layout and button customisations");
        settings.ChooseThemeCommand.Execute("android");
        settings.TunnelDns="9.9.9.9";
        check(coordinator.Current.CornerRoundness==1.8 && coordinator.Current.ServerListLayout==ServerListLayout.ThreeColumns,"A network change during theme preview does not commit preview appearance");
        settings.ApplyPresetCommand.Execute(preset);
        check(!settings.IsPreviewingTheme && coordinator.Current.CornerRoundness==1.8 && coordinator.Current.ServerListLayout==ServerListLayout.ThreeColumns,"Applying a saved look ends a pending preview and persists the saved appearance");
        settings.SocksPort="۱۲۳۴۵";settings.HttpPort="١٢٣٤٦";
        check(coordinator.Current.SocksPort==12345 && coordinator.Current.HttpPort==12346,"Persian and Arabic port digits are accepted and stored numerically");
        var valid=coordinator.Current;settings.SocksPort="99999";
        check(coordinator.Current.SocksPort==valid.SocksPort && settings.StatusMessage==Strings.Get("Error.Ports"),"Out-of-range ports leave saved settings unchanged with a visible validation message");
        settings.SocksPort="12345";settings.HttpPort="12345";
        check(coordinator.Current.HttpPort==12346 && settings.StatusMessage==Strings.Get("Error.SamePort"),"Duplicate SOCKS and HTTP ports cannot be committed");
        settings.HttpPort="12346";backing.Fail=true;
        bool previousTranslation=coordinator.Current.TranslateServerNames;
        settings.TranslateServerNames=!previousTranslation;
        check(coordinator.Current.TranslateServerNames==previousTranslation && settings.TranslateServerNames==previousTranslation && settings.StatusMessage==Strings.Get("Error.SettingsSave"),"Failed presentation writes restore the committed selection and show an actionable error");
        backing.Fail=false;
        manager.DisposeAsync().AsTask().GetAwaiter().GetResult();

        using var disk=new JsonSettingsStore(logger);
        disk.SaveAsync(AppSettings.Default,default).GetAwaiter().GetResult();
        byte[] original=File.ReadAllBytes(AppPaths.SettingsFile);
        using(var blocked=File.Open(AppPaths.SettingsFile+".tmp",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            bool failed=false;try{disk.SaveAsync(AppSettings.Default with{HttpPort=19081},default).GetAwaiter().GetResult();}catch(SettingsPersistenceException){failed=true;}
            check(failed && original.SequenceEqual(File.ReadAllBytes(AppPaths.SettingsFile)),"The real settings store reports a blocked write while preserving the previous JSON file");
        }
    }

    internal static string Samples()
    {
        const string id="11111111-1111-4111-8111-111111111111";
        string vmess=Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{v="2",ps="🇺🇸 New York Premium 2",add="vmess.example.invalid",port="443",id,aid="0",net="ws",type="none",host="cdn.example.invalid",path="/ws",tls="tls"})));
        string ss=Convert.ToBase64String(Encoding.UTF8.GetBytes("aes-128-gcm:synthetic-secret"));
        string key=Uri.EscapeDataString(Convert.ToBase64String(Enumerable.Range(1,32).Select(i=>(byte)i).ToArray()));
        return string.Join("\n",new[]{
            $"vless://{id}@vless.example.invalid:443?security=tls&type=ws&path=%2Fws#"+Uri.EscapeDataString("🇩🇪 Germany1 MCI نیم‌بها"),
            "vmess://"+vmess,
            "trojan://synthetic-secret@trojan.example.invalid:443?security=tls#"+Uri.EscapeDataString("🇳🇱 Netherlands Gaming 3"),
            "ss://"+ss+"@ss.example.invalid:8388#"+Uri.EscapeDataString("🇫🇷 France Rightel"),
            "hysteria2://synthetic-secret@hy.example.invalid:443?sni=example.invalid#"+Uri.EscapeDataString("🇯🇵 Tokyo High Speed"),
            $"tuic://{id}:synthetic-secret@tuic.example.invalid:443?sni=example.invalid#"+Uri.EscapeDataString("🇫🇮 Finland low latency"),
            $"wireguard://{key}@wg.example.invalid:51820?publickey={key}&address=10.0.0.2%2F32#Turkey",
            "dnstt://t.example.invalid?pubkey=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa&resolver=https%3A%2F%2Fcloudflare-dns.com%2Fdns-query&service=ssh&ssh_user=tester&ssh_password=synthetic#DNSTT"
        });
    }

    sealed class Store:ISettingsStore
    {
        public bool Fail; public int Saves; private AppSettings _value=AppSettings.Default;
        public Task<AppSettings> LoadAsync(CancellationToken t)=>Task.FromResult(_value);
        public Task SaveAsync(AppSettings value,CancellationToken t){if(Fail)throw new SettingsPersistenceException("Synthetic write failure",new IOException());Saves++;_value=value;return Task.CompletedTask;}
    }
    sealed class Logger:IAppLogger{public void Log(LogLevel l,string m,Exception? e=null){}}
    sealed class Engine:IVpnEngine{public bool IsRunning=>false;public event EventHandler<string>?Crashed{add{}remove{}}public Task StartAsync(VpnServer s,VpnOptions o,CancellationToken c)=>Task.CompletedTask;public Task StopAsync(CancellationToken c)=>Task.CompletedTask;public ValueTask DisposeAsync()=>ValueTask.CompletedTask;}
    sealed class Proxy:ISystemProxyManager{public bool HasOrphanedBackup=>false;public Task ApplyAsync(int p,IReadOnlyList<string>b,CancellationToken c)=>Task.CompletedTask;public Task RestoreAsync(CancellationToken c)=>Task.CompletedTask;}
    sealed class Verifier:IConnectivityVerifier{public Task<TimeSpan?>VerifyAsync(int p,CancellationToken c)=>Task.FromResult<TimeSpan?>(null);}
}
