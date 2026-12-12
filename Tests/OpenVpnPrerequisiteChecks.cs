using System.IO;
using Nexora.Dependencies;

internal static class OpenVpnPrerequisiteChecks
{
    internal static void Run(Action<bool,string> check)
    {
        foreach (var item in new[] {
            ("amd64","77b20c83628280422ca04d8979ff61e5871592283231b258eec63afd1e8f3bc3"),
            ("x86","9cd953ebae5358b5c5f2b19bf5aaedfd369a96da0861e5b472310e0ca43e9b2f") })
        {
            string file=Path.Combine(AppContext.BaseDirectory,"prerequisites","OpenVPN-2.7.10-I001-"+item.Item1+".msi");
            OpenVpnPrerequisite.VerifyPackage(file,item.Item2);
            check(true,"Bundled official OpenVPN "+item.Item1+" installer matches its pinned SHA-256");
        }
        string invalid=Path.Combine(Path.GetTempPath(),"nexora-openvpn-invalid-"+Guid.NewGuid().ToString("N")+".msi");
        try {
            File.WriteAllText(invalid,"not an installer");
            bool rejected=false;
            try { OpenVpnPrerequisite.VerifyPackage(invalid,OpenVpnPrerequisite.ExpectedHash); }
            catch(InvalidDataException) { rejected=true; }
            check(rejected,"A damaged OpenVPN installer is rejected before any installation is attempted");
        } finally { File.Delete(invalid); }
        check(OpenVpnPrerequisite.PackageName.EndsWith(Environment.Is64BitOperatingSystem ? "-amd64.msi" : "-x86.msi"),
            "OpenVPN package selection follows Windows architecture, including a 32-bit Nexora on 64-bit Windows");
    }
}
