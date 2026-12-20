using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Nexora Windows Setup")]
[assembly: AssemblyProduct("Nexora Windows")]
[assembly: AssemblyVersion(NexoraSetup.Installer.AppVersion + ".0")]
[assembly: AssemblyFileVersion(NexoraSetup.Installer.AppVersion + ".0")]
[assembly: AssemblyInformationalVersion(NexoraSetup.Installer.AppVersion)]

namespace NexoraSetup
{
    internal sealed class Options
    {
        public bool Silent;
        public bool NoLaunch;
        public bool Uninstall;
        public bool Help;
        public string Dir;
        public int WaitPid;

        public static string DefaultDir()
        {
            string existing = ExistingInstallDir();
            if (existing != null) return existing;
            string lad = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (lad == null || lad.Length == 0)
                lad = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "Local");
            return Path.Combine(lad, "Programs", "Nexora");
        }

        // Upgrading must land on top of the previous install, otherwise the user ends up with two copies.
        private static string ExistingInstallDir()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\Nexora"))
                {
                    if (key == null) return null;
                    string location = key.GetValue("InstallLocation") as string;
                    if (string.IsNullOrEmpty(location)) return null;
                    if (Directory.Exists(Path.Combine(location, "app"))) return location;
                }
            }
            catch
            {
            }
            return null;
        }

        public static Options Parse(string[] args)
        {
            Options o = new Options();
            o.Dir = DefaultDir();
            if (args == null) return o;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.IsNullOrEmpty(a)) continue;
                string al = a.ToLowerInvariant();
                if (al == "/s" || al == "/silent") o.Silent = true;
                else if (al == "/nolaunch") o.NoLaunch = true;
                else if (al == "/launch") o.NoLaunch = false;
                else if (al == "/uninstall") o.Uninstall = true;
                else if (al == "/?" || al == "/help") o.Help = true;
                else if (al.StartsWith("/dir:"))
                {
                    StringBuilder value = new StringBuilder(a.Substring(5));
                    while (i + 1 < args.Length && !string.IsNullOrEmpty(args[i + 1]) && args[i + 1][0] != '/')
                    {
                        value.Append(' ').Append(args[i + 1]);
                        i++;
                    }
                    o.Dir = value.ToString().Trim().Trim('"');
                }
                else if (al.StartsWith("/waitpid:"))
                {
                    int pid;
                    if (int.TryParse(a.Substring(9), out pid)) o.WaitPid = pid;
                }
            }
            return o;
        }
    }

    internal static class Log
    {
        private static readonly object Gate = new object();
        private static string _path;

        public static string PathUsed { get { return _path; } }

        public static void Init()
        {
            try
            {
                _path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Nexora-Setup.log");
                File.WriteAllText(_path, "");
            }
            catch
            {
                _path = null;
            }
        }

        public static void Write(string message)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + "  " + message;
            if (_path != null)
            {
                try
                {
                    lock (Gate) { File.AppendAllText(_path, line + Environment.NewLine); }
                }
                catch
                {
                }
            }
        }
    }

    internal static class Installer
    {
        public const string AppName = "Nexora";
        public const string ExeName = "nexora.exe";
        public const string PayloadResource = "payload.zip";
        public const string AppVersion = "0.9.30";
        public const string Publisher = "Nexora";

        public static string AppDir(Options o) { return Path.Combine(o.Dir, "app"); }
        public static string AppExe(Options o) { return Path.Combine(AppDir(o), ExeName); }
        public static string UninstallExe(Options o) { return Path.Combine(o.Dir, "Uninstall.exe"); }

        public static int Install(Options o, Action<int, string> report)
        {
            // An update helper can inherit app as its current directory. Windows
            // will then refuse to rename app even after the client has exited.
            Directory.CreateDirectory(o.Dir);
            Directory.SetCurrentDirectory(Path.GetFullPath(o.Dir));
            Log.Write("install target: " + o.Dir);
            try
            {
                Directory.CreateDirectory(o.Dir);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new UnauthorizedAccessException("Setup cannot write to \"" + o.Dir + "\". Choose another folder (the default one, under your user profile, always works).", ex);
            }
            EnsureWritable(o.Dir);

            // Extraction/disk failures must not destroy the installed working version.
            string staged = Path.Combine(o.Dir, "app-staging-" + Guid.NewGuid().ToString("N"));
            string backup = Path.Combine(o.Dir, "app-previous-" + Guid.NewGuid().ToString("N"));
            try
            {
                Report(report, 4, "Preparing application files");
                Directory.CreateDirectory(staged);
                int files = ExtractInto(staged, report);
                ValidatePayload(staged);
                Log.Write("extracted entries: " + files);
                bool restartRequired = Nexora.Dependencies.OpenVpnPrerequisite.EnsureInstalled(staged, message => Report(report, 92, message));
                if (restartRequired) throw new IOException("Windows requires a restart to finish preparing the OpenVPN driver. Restart Windows, then run Nexora setup again.");
                Report(report, 93, "Closing running instances and applying update");
                KillRunning(o);
                ReplaceApp(AppDir(o), staged, backup);
            }
            finally { DeleteTree(staged); }
            DeleteTree(backup);

            Report(report, 94, "Creating shortcuts");
            Shortcuts.Create(o);

            Report(report, 97, "Installing uninstaller");
            CopySelf(o);

            Report(report, 99, "Registering with Windows");
            RegistryHooks.Register(o);

            Report(report, 100, "Installation complete");
            Log.Write("install complete: " + AppExe(o) + " exists=" + File.Exists(AppExe(o)).ToString());
            return 0;
        }

        private static void Report(Action<int, string> report, int percent, string message)
        {
            Log.Write("[" + percent + "%] " + message);
            if (report != null) report(percent, message);
        }

        private static void EnsureWritable(string dir)
        {
            string probe = Path.Combine(dir, ".nexora-write-test");
            try
            {
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
            }
            catch (Exception ex)
            {
                throw new UnauthorizedAccessException("Setup cannot write to \"" + dir + "\". Choose another folder (the default one, under your user profile, always works).", ex);
            }
        }

        public static int Extract(Options o, Action<int, string> report)
        {
            return ExtractInto(AppDir(o), report);
        }

        public static void ReplaceApp(string current, string staged, string backup)
        {
            bool moved = false;
            if (Directory.Exists(current)) { Directory.Move(current, backup); moved = true; }
            try { Directory.Move(staged, current); }
            catch
            {
                if (moved) Directory.Move(backup, current);
                throw;
            }
        }

        public static void ValidatePayload(string target)
        {
            foreach (string name in new[] { "nexora.exe", "nexora.dll", "Nexora.Core.dll", "Nexora.Infrastructure.dll", "hostfxr.dll", "coreclr.dll", "config/branding.json", "singbox/sing-box.exe", "xray/xray.exe", "dnstt/dnstt-client.exe" })
                if (!File.Exists(Path.Combine(target, name.Replace('/', Path.DirectorySeparatorChar))))
                    throw new InvalidDataException("Incomplete application payload: " + name);
            Nexora.Dependencies.OpenVpnPrerequisite.VerifyPackage(Path.Combine(target,"prerequisites","OpenVPN-2.7.10-I001-amd64.msi"),"77b20c83628280422ca04d8979ff61e5871592283231b258eec63afd1e8f3bc3");
            Nexora.Dependencies.OpenVpnPrerequisite.VerifyPackage(Path.Combine(target,"prerequisites","OpenVPN-2.7.10-I001-x86.msi"),"9cd953ebae5358b5c5f2b19bf5aaedfd369a96da0861e5b472310e0ca43e9b2f");
            foreach (string name in new[] { "nexora.dll", "Nexora.Core.dll", "Nexora.Infrastructure.dll" })
                if (FileVersionInfo.GetVersionInfo(Path.Combine(target, name)).ProductVersion != AppVersion)
                    throw new InvalidDataException("Application payload version mismatch: " + name);
        }

        public static int ExtractInto(string target, Action<int, string> report)
        {
            Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResource);
            if (res == null) throw new InvalidOperationException("installer payload is missing");
            int done = 0;
            int total = 1;
            using (res)
            using (ZipArchive zip = new ZipArchive(res, ZipArchiveMode.Read))
            {
                total = zip.Entries.Count;
                if (total < 1) total = 1;
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    string name = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                    string full = Path.GetFullPath(Path.Combine(target, name));
                    string targetRoot = Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    if (!full.StartsWith(targetRoot, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid payload path.");
                    if (name.EndsWith(Path.DirectorySeparatorChar.ToString()))
                    {
                        Directory.CreateDirectory(full);
                    }
                    else
                    {
                        string dir = Path.GetDirectoryName(full);
                        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                        try
                        {
                            entry.ExtractToFile(full, true);
                        }
                        catch (UnauthorizedAccessException ex)
                        {
                            throw new UnauthorizedAccessException("Setup could not replace \"" + full + "\". Close Nexora (and its VPN core) and run setup again.", ex);
                        }
                    }
                    done++;
                    if (report != null && (done % 4 == 0 || done == total))
                        report(4 + (done * 89 / total), "Extracting files " + done + "/" + total);
                }
            }
            return done;
        }

        public static void CopySelf(Options o)
        {
            string self = Application.ExecutablePath;
            string dest = UninstallExe(o);
            if (string.Equals(self, dest, StringComparison.OrdinalIgnoreCase)) return;
            File.Copy(self, dest, true);
            Log.Write("uninstaller copied: " + dest);
        }

        public static void KillRunning(Options o)
        {
            KillByName("nexora");
            if (o != null) KillInside(AppDir(o));
        }

        private static void KillByName(string name)
        {
            Process[] procs = Process.GetProcessesByName(name);
            for (int i = 0; i < procs.Length; i++)
            {
                try
                {
                    procs[i].CloseMainWindow();
                    if (!procs[i].WaitForExit(5000)) procs[i].Kill();
                    procs[i].WaitForExit(4000);
                    Log.Write("stopped running " + name + " pid=" + procs[i].Id);
                }
                catch
                {
                }
            }
        }

        // Cores started from the installed folder keep their exe locked, which makes the next
        // install fail with "access to the path is denied".
        private static void KillInside(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return;
            Process[] procs = Process.GetProcesses();
            for (int i = 0; i < procs.Length; i++)
            {
                try
                {
                    string file = procs[i].MainModule.FileName;
                    if (!string.IsNullOrEmpty(file) && file.StartsWith(Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    {
                        procs[i].Kill();
                        procs[i].WaitForExit(4000);
                        Log.Write("stopped process inside install folder: " + file);
                    }
                }
                catch
                {
                }
            }
        }

        public static void Launch(Options o)
        {
            ProcessStartInfo psi = new ProcessStartInfo(AppExe(o));
            psi.WorkingDirectory = AppDir(o);
            psi.UseShellExecute = true;
            Process.Start(psi);
            Log.Write("launched app");
        }

        public static void DeleteTree(string dir)
        {
            if (!Directory.Exists(dir)) return;
            try
            {
                Directory.Delete(dir, true);
            }
            catch (Exception ex)
            {
                Log.Write("delete warning " + dir + ": " + ex.Message);
            }
        }

        public static int EstimateSizeKb(string dir)
        {
            try
            {
                long total = 0;
                string[] files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    try { total += new FileInfo(files[i]).Length; }
                    catch { }
                }
                return (int)(total / 1024);
            }
            catch
            {
                return 0;
            }
        }
    }

    internal static class Shortcuts
    {
        public static string DesktopLink()
        {
            string d = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            return Path.Combine(d, Installer.AppName + ".lnk");
        }

        public static string StartMenuLink()
        {
            string p = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            return Path.Combine(p, Installer.AppName + ".lnk");
        }

        public static void Create(Options o)
        {
            string target = Installer.AppExe(o);
            string work = Installer.AppDir(o);
            string icon = target + ",0";
            Write(DesktopLink(), target, work, icon);
            Write(StartMenuLink(), target, work, icon);
        }

        public static void RemoveAll()
        {
            string[] paths = new string[] { DesktopLink(), StartMenuLink() };
            for (int i = 0; i < paths.Length; i++)
            {
                try
                {
                    if (File.Exists(paths[i])) File.Delete(paths[i]);
                }
                catch (Exception ex)
                {
                    Log.Write("shortcut remove warning: " + ex.Message);
                }
            }
            Log.Write("shortcuts removed");
        }

        private static void Write(string linkPath, string target, string workDir, string icon)
        {
            object shell = null;
            object link = null;
            try
            {
                string parent = Path.GetDirectoryName(linkPath);
                if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent)) Directory.CreateDirectory(parent);
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) throw new InvalidOperationException("WScript.Shell is unavailable");
                shell = Activator.CreateInstance(shellType);
                link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { linkPath });
                Type linkType = link.GetType();
                linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { target });
                linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { workDir });
                linkType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, link, new object[] { icon });
                linkType.InvokeMember("Description", BindingFlags.SetProperty, null, link, new object[] { Installer.AppName });
                linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
                Log.Write("shortcut created: " + linkPath);
            }
            catch (Exception ex)
            {
                Log.Write("shortcut warning " + linkPath + ": " + ex.Message);
            }
            finally
            {
                if (link != null && Marshal.IsComObject(link)) Marshal.ReleaseComObject(link);
                if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
            }
        }
    }

    internal static class RegistryHooks
    {
        public const string KeyPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\Nexora";

        /// <summary>Registers the Add/Remove Programs entry. Missing permissions are a warning, not a failure.</summary>
        public static bool Register(Options o)
        {
            string exe = Installer.AppExe(o);
            string uninstaller = Installer.UninstallExe(o);
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    if (key == null) throw new InvalidOperationException("cannot open uninstall registry key");
                    key.SetValue("DisplayName", Installer.AppName);
                    key.SetValue("DisplayVersion", Installer.AppVersion);
                    key.SetValue("Publisher", Installer.Publisher);
                    key.SetValue("DisplayIcon", exe);
                    key.SetValue("InstallLocation", o.Dir);
                    key.SetValue("UninstallString", "\"" + uninstaller + "\"");
                    key.SetValue("QuietUninstallString", "\"" + uninstaller + "\" /silent");
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    key.SetValue("EstimatedSize", Installer.EstimateSizeKb(o.Dir), RegistryValueKind.DWord);
                }
                Log.Write("registry registered under HKCU\\" + KeyPath);
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("registry warning: could not write HKCU\\" + KeyPath + ": " + ex.Message);
                return false;
            }
        }

        public static void Unregister()
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(KeyPath, false);
                Log.Write("registry entry removed");
            }
            catch (Exception ex)
            {
                Log.Write("registry remove warning: " + ex.Message);
            }
        }
    }

    internal sealed class SetupBrandPanel : Panel
    {
        public int Step;
        public SetupBrandPanel() { DoubleBuffered=true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); var g=e.Graphics; g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using(var gradient=new System.Drawing.Drawing2D.LinearGradientBrush(ClientRectangle,Color.FromArgb(37,28,15),Color.FromArgb(13,18,27),90F)) g.FillRectangle(gradient,ClientRectangle);
            using(var pen=new Pen(Color.FromArgb(255,184,54),3F))
            {
                g.DrawPolygon(pen,new Point[]{new Point(116,54),new Point(153,71),new Point(153,110),new Point(116,150),new Point(79,110),new Point(79,71)});
                g.DrawLines(pen,new Point[]{new Point(99,114),new Point(99,82),new Point(133,116),new Point(133,81)});
            }
            using(var white=new SolidBrush(Color.White)) using(var font=new Font("Segoe UI",23F,FontStyle.Bold)) g.DrawString("Nexora",font,white,58,171);
            using(var muted=new SolidBrush(Color.FromArgb(159,148,128))) using(var font=new Font("Segoe UI",10F)) g.DrawString("PRIVATE. CONNECTED.",font,muted,42,220);
            string[] steps={"خوش آمدید","مسیر نصب","نصب برنامه","پایان"};
            for(int i=0;i<4;i++)
            {
                int y=310+i*46;
                using(var brush=new SolidBrush(i<=Step ? Color.FromArgb(255,184,54) : Color.FromArgb(65,64,60))) g.FillEllipse(brush,184,y,10,10);
                using(var brush=new SolidBrush(i==Step ? Color.White : Color.FromArgb(155,151,142))) using(var font=new Font("Segoe UI",10F))
                using(var format=new StringFormat(StringFormatFlags.DirectionRightToLeft)) { format.Alignment=StringAlignment.Near; g.DrawString(steps[i],font,brush,new RectangleF(20,y-6,148,30),format); }
            }
        }
    }

    internal sealed class SetupWizard : Form
    {
        private readonly Options _o = null;
        private readonly Panel _pageWelcome;
        private readonly SetupBrandPanel _brand;
        private readonly Panel _pageDir;
        private readonly Panel _pageProgress;
        private readonly Panel _pageDone;
        private readonly Label _title;
        private readonly Label _subtitle;
        private readonly Label _status;
        private readonly TextBox _dirBox;
        private readonly ProgressBar _bar;
        private readonly Button _back;
        private readonly Button _next;
        private readonly Button _cancel;
        private readonly CheckBox _runBox;
        private readonly System.Windows.Forms.Timer _poll;
        private int _step;
        private volatile int _percent;
        private volatile string _message = "در حال آماده‌سازی…";
        private volatile bool _done;
        private volatile string _error;
        private volatile bool _accessDenied;
        private int _result = 1;

        public int Result { get { return _result; } }

        public SetupWizard(Options o)
        {
            _o = o;
            Text = "نصب نکسورا"; ClientSize = new Size(860, 560);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(15, 18, 25); ForeColor = Color.FromArgb(233, 237, 245);
            Font = new Font("Segoe UI", 10F);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            _brand = new SetupBrandPanel(); _brand.Bounds = new Rectangle(0,0,232,560); Controls.Add(_brand);
            _title = new Label(); _title.Font = new Font("Segoe UI",22F,FontStyle.Bold);
            _title.Bounds = new Rectangle(264,36,558,48); _title.TextAlign = ContentAlignment.MiddleRight; Controls.Add(_title);
            _subtitle = new Label(); _subtitle.Bounds = new Rectangle(264,91,558,34);
            _subtitle.ForeColor = Color.FromArgb(143,158,181); _subtitle.TextAlign = ContentAlignment.TopRight; Controls.Add(_subtitle);
            _pageWelcome = NewPage(); _pageDir = NewPage(); _pageProgress = NewPage(); _pageDone = NewPage();
            AddCopy(_pageWelcome,"آزادی اتصال، با نکسورا",new Rectangle(0,12,550,52),18F,Color.White);
            AddCopy(_pageWelcome,"یک VPN برای ارتباطی ساده و مطمئن."+Environment.NewLine+"کانفیگ‌ها و اشتراک‌هایتان را اضافه کنید و متصل شوید.",new Rectangle(0,77,550,70),11F,Color.FromArgb(181,194,213));
            Panel card = new Panel(); card.Bounds = new Rectangle(0,179,550,110); card.BackColor = Color.FromArgb(24,31,43); _pageWelcome.Controls.Add(card);
            AddCopy(card,"NEXORA  /  WINDOWS",new Rectangle(20,17,510,25),10F,Color.FromArgb(255,189,65));
            AddCopy(card,"برای شروع، ادامه را بزنید.",new Rectangle(20,54,510,32),12F,Color.FromArgb(228,234,244));
            AddCopy(_pageDir,"پوشه نصب",new Rectangle(0,18,550,34),13F,Color.White);
            _dirBox = new TextBox(); _dirBox.Bounds = new Rectangle(0,70,421,32); _dirBox.Text = o.Dir;
            _dirBox.BackColor = Color.FromArgb(25,33,46); _dirBox.ForeColor = Color.White; _dirBox.BorderStyle = BorderStyle.FixedSingle; _dirBox.RightToLeft = RightToLeft.No; _pageDir.Controls.Add(_dirBox);
            Button browse = new Button(); browse.Text="انتخاب پوشه"; browse.Bounds=new Rectangle(434,68,116,34); browse.Click += OnBrowse; _pageDir.Controls.Add(browse);
            AddCopy(_pageDir,"فضای لازم: حدود ۳۵۰ مگابایت",new Rectangle(0,124,550,28),10F,Color.FromArgb(143,158,181));
            AddCopy(_pageDir,"در به‌روزرسانی، اشتراک‌ها و تنظیمات شما حفظ می‌شوند.",new Rectangle(0,194,550,70),11F,Color.FromArgb(181,194,213));
            AddCopy(_pageProgress,"در حال آماده‌کردن نکسورا برای شما…",new Rectangle(0,30,550,48),15F,Color.White);
            _bar = new ProgressBar(); _bar.Bounds=new Rectangle(0,116,550,12); _bar.Minimum=0; _bar.Maximum=100; _pageProgress.Controls.Add(_bar);
            _status = new Label(); _status.Bounds=new Rectangle(0,151,550,70); _status.RightToLeft=RightToLeft.Yes; _status.ForeColor=Color.FromArgb(181,194,213); _pageProgress.Controls.Add(_status);
            AddCopy(_pageDone,"همه‌چیز آماده است",new Rectangle(0,20,550,54),21F,Color.FromArgb(111,227,177));
            AddCopy(_pageDone,"نکسورا با موفقیت نصب شد."+Environment.NewLine+"با انتخاب «پایان»، نصب بسته می‌شود.",new Rectangle(0,91,550,72),11F,Color.FromArgb(181,194,213));
            _runBox=new CheckBox(); _runBox.Text="اجرای نکسورا بعد از نصب"; _runBox.Checked=!o.NoLaunch;
            _runBox.Bounds=new Rectangle(0,204,550,38); _runBox.RightToLeft=RightToLeft.Yes; _runBox.ForeColor=Color.White; _runBox.Cursor=Cursors.Hand; _pageDone.Controls.Add(_runBox);
            Panel divider=new Panel(); divider.BackColor=Color.FromArgb(37,47,63); divider.Bounds=new Rectangle(264,477,558,1); Controls.Add(divider);
            _back=new Button(); _back.Text="بازگشت"; _back.Bounds=new Rectangle(430,500,116,38); _back.Click+=OnBack; Controls.Add(_back);
            _next=new Button(); _next.Text="ادامه"; _next.Bounds=new Rectangle(558,500,138,38); _next.Click+=OnNext; Controls.Add(_next);
            _cancel=new Button(); _cancel.Text="انصراف"; _cancel.Bounds=new Rectangle(708,500,114,38); _cancel.Click+=OnCancel; Controls.Add(_cancel);
            foreach(Button button in new Button[]{_back,_next,_cancel,browse})
            { button.FlatStyle=FlatStyle.Flat; button.FlatAppearance.BorderColor=Color.FromArgb(47,62,82); button.BackColor=Color.FromArgb(25,34,48); button.ForeColor=Color.White; button.Cursor=Cursors.Hand; }
            _next.BackColor=Color.FromArgb(255,184,54); _next.ForeColor=Color.FromArgb(30,22,7); _next.Font=new Font("Segoe UI",10F,FontStyle.Bold);
            AcceptButton=_next; CancelButton=_cancel;
            _poll=new System.Windows.Forms.Timer(); _poll.Interval=120; _poll.Tick+=OnTick;
            SetStep(0);
        }

        private Panel NewPage()
        {
            Panel page=new Panel(); page.Bounds=new Rectangle(264,143,558,310); page.BackColor=BackColor; Controls.Add(page); return page;
        }
        private static void AddCopy(Control parent,string text,Rectangle bounds,float size,Color colour)
        {
            Label label=new Label(); label.Text=text; label.Bounds=bounds; label.Font=new Font("Segoe UI",size);
            label.ForeColor=colour; label.RightToLeft=RightToLeft.Yes; label.TextAlign=ContentAlignment.TopRight; parent.Controls.Add(label);
        }

        private void SetStep(int step)
        {
            _step = step;
            _brand.Step = step; _brand.Invalidate();
            _pageWelcome.Visible = (step == 0);
            _pageDir.Visible = (step == 1);
            _pageProgress.Visible = (step == 2);
            _pageDone.Visible = (step == 3);
            _back.Visible = (step == 1);
            _cancel.Visible = (step < 2);
            _next.Visible = (step != 2);
            if (step == 0)
            {
                _title.Text = "به نکسورا خوش آمدید";
                _subtitle.Text = "نصب نکسورا برای ویندوز";
                _next.Text = "ادامه";
            }
            else if (step == 1)
            {
                _title.Text = "مسیر نصب را انتخاب کنید";
                _subtitle.Text = "نصب برای حساب کاربری فعلی ویندوز";
                _next.Text = "نصب";
            }
            else if (step == 2)
            {
                _title.Text = "در حال نصب نکسورا";
                _subtitle.Text = "لطفاً تا پایان کپی فایل‌ها منتظر بمانید.";
            }
            else
            {
                _title.Text = "نصب کامل شد";
                _subtitle.Text = "به نکسورا خوش آمدید";
                _next.Text = "پایان";
            }
        }

        private void OnBrowse(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "انتخاب پوشه نصب نکسورا";
                dialog.ShowNewFolderButton = true;
                if (Directory.Exists(_dirBox.Text)) dialog.SelectedPath = _dirBox.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _dirBox.Text = Path.Combine(dialog.SelectedPath, "Nexora");
                }
            }
        }

        private void OnBack(object sender, EventArgs e)
        {
            if (_step == 1) SetStep(0);
        }

        private void OnCancel(object sender, EventArgs e)
        {
            Close();
        }

        private void OnNext(object sender, EventArgs e)
        {
            if (_step == 0)
            {
                SetStep(1);
                return;
            }
            if (_step == 1)
            {
                string dir = _dirBox.Text.Trim();
                if (dir.Length == 0)
                {
                    MessageBox.Show(this, "Choose a folder for Nexora.", "نصب نکسورا", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try
                {
                    Path.GetFullPath(dir);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "That folder path is not valid:" + Environment.NewLine + ex.Message, "نصب نکسورا", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _o.Dir = dir;
                SetStep(2);
                Thread worker = new Thread(Worker);
                worker.IsBackground = true;
                worker.Start();
                _poll.Start();
                return;
            }
            if (_step == 3)
            {
                if (_runBox.Checked && _error == null)
                {
                    try { Installer.Launch(_o); }
                    catch (Exception ex) { Log.Write("launch error: " + ex.Message); }
                }
                Close();
            }
        }

        private void Worker()
        {
            try
            {
                _result = Installer.Install(_o, Report);
            }
            catch (Exception ex)
            {
                _accessDenied = ex is UnauthorizedAccessException;
                _error = ex.Message;
                Log.Write("install error: " + ex);
                _result = 1;
            }
            _done = true;
        }

        private void Report(int percent, string message)
        {
            _percent = percent;
            _message = message;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (IsDisposed) return;
            if (_percent < 0) _percent = 0;
            if (_percent > 100) _percent = 100;
            _bar.Value = _percent;
            if (_message != null) _status.Text = _message;
            if (!_done) return;
            _poll.Stop();
            if (_error != null)
            {
                string failed = _error;
                _error = null;
                _result = 1;
                bool denied = _accessDenied || failed.IndexOf("denied", StringComparison.OrdinalIgnoreCase) >= 0;
                _accessDenied = false;
                string text = "Installation failed:" + Environment.NewLine + Environment.NewLine + failed;
                DialogResult answer = DialogResult.No;
                if (denied)
                {
                    answer = MessageBox.Show(this,
                        text + Environment.NewLine + Environment.NewLine + "Do you want setup to try the default folder instead?" + Environment.NewLine +
                        Options.DefaultDir(), "نصب نکسورا", MessageBoxButtons.YesNo, MessageBoxIcon.Error);
                    if (answer == DialogResult.Yes)
                    {
                        _o.Dir = Options.DefaultDir();
                        _dirBox.Text = _o.Dir;
                        _percent = 0;
                        _message = "در حال آماده‌سازی…";
                        _bar.Value = 0;
                        _done = false;
                        SetStep(2);
                        Thread retry = new Thread(Worker);
                        retry.IsBackground = true;
                        retry.Start();
                        _poll.Start();
                        return;
                    }
                }
                else
                {
                    MessageBox.Show(this, text, "نصب نکسورا", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                SetStep(1);
                return;
            }
            SetStep(3);
        }
    }

    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
#if !BUILD_X86
            if (!Environment.Is64BitOperatingSystem)
            {
                MessageBox.Show("این بسته برای ویندوز ۶۴ بیتی است. لطفاً نسخهٔ ۳۲ بیتی را اجرا کنید.", "Nexora", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 1;
            }
#endif
            Options o = Options.Parse(args);
            Log.Init();
            Log.Write("setup start; args=" + string.Join(" ", args) + "; target=" + o.Dir);

            if (o.Help)
            {
                MessageBox.Show(
                    "نصب نکسورا" + Environment.NewLine + Environment.NewLine +
                    "Nexora-Setup.exe             install for the current user" + Environment.NewLine +
                    "Nexora-Setup.exe /silent     install without any window" + Environment.NewLine +
                    "Nexora-Setup.exe /dir:PATH   install into PATH" + Environment.NewLine +
                    "Nexora-Setup.exe /nolaunch   do not start Nexora after install" + Environment.NewLine +
                    "Nexora-Setup.exe /uninstall  remove Nexora from this computer",
                    "نصب نکسورا", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }

            if (o.Uninstall) return Uninstaller.Run(o);

            if (o.Silent)
            {
                try
                {
                    int rc = Installer.Install(o, null);
                    if (rc == 0 && !o.NoLaunch)
                    {
                        try { Installer.Launch(o); }
                        catch (Exception ex) { Log.Write("launch error: " + ex.Message); }
                    }
                    return rc;
                }
                catch (Exception ex)
                {
                    Log.Write("install error: " + ex);
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (SetupWizard form = new SetupWizard(o))
            {
                Application.Run(form);
                return form.Result;
            }
        }
    }
}
