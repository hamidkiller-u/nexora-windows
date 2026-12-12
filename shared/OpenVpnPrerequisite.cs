using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Security.Principal;
using Microsoft.Win32;

namespace Nexora.Dependencies
{
    // Shared by initial setup and the client upgrading from a changed-file patch.
    public static class OpenVpnPrerequisite
    {
        public const string Version = "2.7.10-I001";
        public static string PackageName { get { return "OpenVPN-" + Version + (Environment.Is64BitOperatingSystem ? "-amd64.msi" : "-x86.msi"); } }
        public static string ExpectedHash { get { return Environment.Is64BitOperatingSystem
            ? "77b20c83628280422ca04d8979ff61e5871592283231b258eec63afd1e8f3bc3"
            : "9cd953ebae5358b5c5f2b19bf5aaedfd369a96da0861e5b472310e0ca43e9b2f"; } }
        public static string Executable
        {
            get
            {
                string[] roots = { Environment.GetEnvironmentVariable("ProgramW6432"),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) };
                foreach (string root in roots)
                {
                    if (string.IsNullOrEmpty(root)) continue;
                    string exe = Path.Combine(root,"OpenVPN","bin","openvpn.exe");
                    if (File.Exists(exe)) return exe;
                }
                return Path.Combine(roots[1],"OpenVPN","bin","openvpn.exe");
            }
        }
        public static bool IsReady
        {
            get
            {
                if (!File.Exists(Executable)) return false;
                using (RegistryKey driver = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\tap0901"))
                    return driver != null;
            }
        }
        public static void VerifyPackage(string package, string expectedHash)
        {
            if (!File.Exists(package)) throw new FileNotFoundException("The bundled OpenVPN installer is missing. Repair Nexora with the current full setup.",package);
            using (var input = File.OpenRead(package)) using (var sha = SHA256.Create())
                if (!string.Equals(BitConverter.ToString(sha.ComputeHash(input)).Replace("-",""), expectedHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The bundled OpenVPN installer checksum is invalid. Repair Nexora with the current full setup.");
        }
        public static bool EnsureInstalled(string appFolder, Action<string> report)
        {
            if (IsReady) return false;
            string package = Path.Combine(appFolder,"prerequisites",PackageName);
            VerifyPackage(package, ExpectedHash);
            if (report != null) report("Installing OpenVPN Community and its tunnel driver");
            string log = Path.Combine(Path.GetTempPath(),"Nexora-OpenVPN-" + Guid.NewGuid().ToString("N") + ".log");
            bool elevated;
            using (var identity = WindowsIdentity.GetCurrent()) elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            // No GUI auto-start or service that automatically connects saved profiles.
            string arguments = "/i \"" + package + "\" /qn /norestart REBOOT=ReallySuppress ADDLOCAL=OpenVPN,Drivers,Drivers.TAPWindows6 /l*v \"" + log + "\"";
            var start = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"msiexec.exe"),arguments);
            start.UseShellExecute = !elevated;
            if (!elevated) start.Verb = "runas";
            else { start.CreateNoWindow = true; start.WindowStyle = ProcessWindowStyle.Hidden; }
            using (var process = Process.Start(start))
            {
                if (process == null) throw new IOException("The OpenVPN installer did not start.");
                process.WaitForExit();
                if (process.ExitCode != 0 && process.ExitCode != 3010)
                    throw new IOException("OpenVPN installation failed (" + process.ExitCode + "). Log: " + log);
                if (!IsReady) throw new IOException("OpenVPN installation did not produce a usable client and TAP driver. Log: " + log);
                return process.ExitCode == 3010;
            }
        }
    }
}
