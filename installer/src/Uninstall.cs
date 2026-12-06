using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace NexoraSetup
{
    internal static class Uninstaller
    {
        public static int Run(Options o)
        {
            Log.Write("uninstall start; target=" + o.Dir);
            if (o.Silent) return Remove(o, null);

            DialogResult answer = MessageBox.Show(
                "Remove Nexora from this computer?" + Environment.NewLine + Environment.NewLine +
                "Installed in: " + o.Dir + Environment.NewLine +
                "The application folder, shortcuts and registry entry will be removed.",
                "Nexora Setup", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes)
            {
                Log.Write("uninstall cancelled by user");
                return 0;
            }

            return Remove(o, null);
        }

        /// <summary>
        /// When this uninstaller runs from inside the folder it has to delete, Windows keeps the
        /// folder locked. Copy it to %TEMP% and let that copy do the removal instead.
        /// </summary>
        private static bool RelocateIfNeeded(Options o)
        {
            string self = Path.GetFullPath(Application.ExecutablePath);
            string root = Path.GetFullPath(o.Dir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!self.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return false;

            string temp = Path.Combine(Path.GetTempPath(), "Nexora-Uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
            File.Copy(self, temp, true);

            ProcessStartInfo psi = new ProcessStartInfo(temp);
            psi.Arguments = "/uninstall /silent /dir:\"" + o.Dir + "\" /waitpid:" + Process.GetCurrentProcess().Id;
            psi.UseShellExecute = false;
            psi.WorkingDirectory = Path.GetTempPath();
            Process.Start(psi);
            Log.Write("uninstaller relocated to " + temp);
            return true;
        }

        /// <summary>The relocated copy waits for the original process so the file lock is gone.</summary>
        private static void WaitForParent(Options o)
        {
            if (o.WaitPid <= 0) return;
            try
            {
                Process parent = Process.GetProcessById(o.WaitPid);
                if (!parent.WaitForExit(20000)) Log.Write("parent " + o.WaitPid + " did not exit in 20s");
                else Log.Write("parent " + o.WaitPid + " exited");
            }
            catch (ArgumentException)
            {
                Log.Write("parent " + o.WaitPid + " already gone");
            }
            catch (Exception ex)
            {
                Log.Write("wait for parent warning: " + ex.Message);
            }
            Thread.Sleep(400);
        }

        public static int Remove(Options o, Action<int, string> report)
        {
            try
            {
                if (RelocateIfNeeded(o)) return 0;

                WaitForParent(o);

                if (report != null) report(10, "Closing Nexora");
                Installer.KillRunning(o);

                if (report != null) report(30, "Removing shortcuts");
                Shortcuts.RemoveAll();

                if (report != null) report(60, "Removing application files");
                Installer.DeleteTree(o.Dir);

                if (report != null) report(90, "Cleaning registry");
                RegistryHooks.Unregister();

                if (report != null) report(100, "Nexora has been removed");
                Log.Write("uninstall complete; dir exists=" + Directory.Exists(o.Dir).ToString());

                if (!o.Silent)
                {
                    MessageBox.Show("Nexora has been removed from this computer.", "Nexora Setup",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return 0;
            }
            catch (Exception ex)
            {
                Log.Write("uninstall error: " + ex);
                if (!o.Silent)
                {
                    MessageBox.Show("Could not complete the removal:" + Environment.NewLine + Environment.NewLine + ex.Message,
                        "Nexora Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                return 1;
            }
        }
    }
}
