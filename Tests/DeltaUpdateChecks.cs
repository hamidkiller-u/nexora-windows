using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Nexora.Core.Models;
using Nexora.Infrastructure.Update;

internal static class DeltaUpdateChecks
{
    internal static void ApplyRelease(string archive, string installed, string fromVersion)
    {
        var patch = UpdatePatch.Validate(archive, installed, Version.Parse(fromVersion), UpdateService.RunningVersion.ToString(3));
        var untouched = Directory.EnumerateFiles(installed,"*",SearchOption.AllDirectories)
            .Where(p => !patch.Files.Any(f => UpdatePatch.SafePath(installed,f.Path)==p))
            .ToDictionary(p=>p, p=>Hash(File.ReadAllBytes(p)));
        string log=Path.Combine(Path.GetDirectoryName(installed)!,Path.GetFileName(installed)+"-apply.json");
        // The harness runs the new assembly, so validate explicitly against the saved
        // base above, then exercise the unmodified production helper with that plan.
        string stage=Path.Combine(Path.GetDirectoryName(installed)!,"apply-release-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(stage,"payload"));
        using(var zip=ZipFile.OpenRead(archive))
            foreach(var file in patch.Files)
            {
                if (file.Delete) continue;
                string destination = UpdatePatch.SafePath(Path.Combine(stage,"payload"),file.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                zip.GetEntry(file.Path)!.ExtractToFile(destination);
            }
        string script=Path.Combine(stage,"apply.ps1"), plan=Path.Combine(stage,"plan.json");
        using(var resource=typeof(UpdatePatch).Assembly.GetManifestResourceStream("Nexora.Update.ApplyPatch.ps1")!)
        using(var output=File.Create(script))resource.CopyTo(output);
        File.WriteAllText(plan,JsonSerializer.Serialize(new{installedFolder=installed,stage,archive,log,processId=0,relaunch="",version=patch.Version,files=patch.Files},UpdatePatch.JsonOptions));
        if(Execute("& '"+script.Replace("'","''")+"' -Plan '"+plan.Replace("'","''")+"'")!=0)
            throw new Exception("Release update helper failed.");
        foreach(var file in patch.Files)
            if(file.Delete ? File.Exists(UpdatePatch.SafePath(installed,file.Path)) :
                !File.Exists(UpdatePatch.SafePath(installed,file.Path)) || Hash(File.ReadAllBytes(UpdatePatch.SafePath(installed,file.Path)))!=file.Sha256.ToUpperInvariant())
                throw new Exception("Applied release hash mismatch.");
        if(untouched.Any(p=>!File.Exists(p.Key) || Hash(File.ReadAllBytes(p.Key))!=p.Value))
            throw new Exception("Release patch modified an unrelated file.");
        Console.WriteLine($"PASS release patch {fromVersion} -> {patch.Version}, {patch.Files.Length} files, {untouched.Count} unrelated files unchanged, {(Environment.Is64BitProcess?"x64":"x86")}");
    }

    internal static void Run(Action<bool,string> check)
    {
        var version = UpdateService.RunningVersion;
        string from = version.ToString(3), to = new Version(version.Major,version.Minor,version.Build+1).ToString(3);
        var delta = new UpdateDelta { FromVersion=from,Architecture="any",Url="https://example.invalid/changes.zip",Sha256=new string('A',64),Size=1024 };
        var feed = new UpdateManifest {Version=to,Deltas=new[]{delta}};
        check(feed.SelectDelta(version,true)==delta && feed.SelectDelta(version,false)==delta && feed.SelectDelta(new Version(0,1,0),true)==null,
            "Small update selection requires the exact installed base version and compatible architecture");
        var archFeed=feed with {Deltas=new[]{delta with {Architecture="x86"}}};
        check(archFeed.SelectDelta(version,false)!=null && archFeed.SelectDelta(version,true)==null,"An x86 patch cannot be offered to an x64 process");
        string root=Path.Combine(Path.GetTempPath(),"nexora-delta-check-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            VerifyFullInstallerCommand(root, check);
            string installed=Path.Combine(root,"نسخه نصب‌شده ' test");Directory.CreateDirectory(installed);
            foreach(string n in new[]{"first.dll","locked.dll","retired.dll"})File.WriteAllText(Path.Combine(installed,n),"old-"+n);
            File.WriteAllText(Path.Combine(installed,"settings.json"),"must-remain");
            var payloads=new Dictionary<string,string>{{"first.dll","new-first"},{"locked.dll","new-second"},{"nested/added.dll","new-file"}};
            var files=payloads.Select(k=>new PatchFile{Path=k.Key,Sha256=Hash(Encoding.UTF8.GetBytes(k.Value)),Size=Encoding.UTF8.GetByteCount(k.Value),
                PreviousHashes=File.Exists(Path.Combine(installed,k.Key))?new[]{Hash(File.ReadAllBytes(Path.Combine(installed,k.Key)))}:Array.Empty<string>()}).ToList();
            files.Add(new PatchFile{Path="retired.dll",Delete=true,PreviousHashes=new[]{Hash(File.ReadAllBytes(Path.Combine(installed,"retired.dll")))}});
            string archive=Path.Combine(root,"changes.zip");
            var metadata=new PatchMetadata{FromVersion=from,Version=to,Architecture="any",Files=files.ToArray()};
            Make(archive,metadata,payloads);
            check(UpdatePatch.Validate(archive,installed,version,to).Files.Length==4,"Delta payload hashes and installed base hashes are checked before any replacement");
            foreach(string path in new[]{"../escape.dll","C:/escape.dll","nested/../../escape.dll","nested/settings.json","a.dll:stream","/absolute.dll"})
            {
                bool rejected=false;try{UpdatePatch.SafePath(installed,path);}catch(InvalidDataException){rejected=true;}
                check(rejected,"Update path rejects traversal, alternate streams and user state");
            }
            Make(Path.Combine(root,"bad.zip"),metadata,payloads,new KeyValuePair<string,string>("unexpected.dll","bad"));
            bool bad=false;try{UpdatePatch.Validate(Path.Combine(root,"bad.zip"),installed,version,to);}catch(InvalidDataException){bad=true;}
            check(bad,"Unlisted ZIP payload is rejected");
            File.WriteAllText(Path.Combine(installed,"first.dll"),"custom-base");
            bad=false;try{UpdatePatch.Validate(archive,installed,version,to);}catch(InvalidDataException){bad=true;}
            check(bad,"A modified installed base is rejected before patching");
            File.WriteAllText(Path.Combine(installed,"first.dll"),"old-first.dll");
            string log=Path.Combine(root,"apply.json");
            string command=UpdateService.ReplaceFilesAfterExitCommand(archive,installed,log,0,"");
            using(var locked=File.Open(Path.Combine(installed,"locked.dll"),FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                check(Execute(command)!=0,"A file locked against replacement aborts the update");
            }
            Console.WriteLine("ROLLBACK DIAGNOSTIC " + File.ReadAllText(log));
            check(File.ReadAllText(Path.Combine(installed,"first.dll"))=="old-first.dll" && File.Exists(Path.Combine(installed,"retired.dll")) &&
                !File.Exists(Path.Combine(installed,"nested/added.dll")) && JsonDocument.Parse(File.ReadAllText(log)).RootElement.GetProperty("status").GetString()=="rolled-back",
                "A mid-transaction failure restores already changed files and retains the old version");
            command=UpdateService.ReplaceFilesAfterExitCommand(archive,installed,log,0,"");
            check(Execute(command)==0 && File.ReadAllText(Path.Combine(installed,"first.dll"))=="new-first" &&
                File.ReadAllText(Path.Combine(installed,"nested/added.dll"))=="new-file" && !File.Exists(Path.Combine(installed,"retired.dll")),
                "Verified changes, additions and removals apply after exit, including Unicode and quoted paths");
            check(File.ReadAllText(Path.Combine(installed,"settings.json"))=="must-remain" && !File.Exists(archive),
                "Applying an update retains personal state and removes its downloaded package");
        }
        finally {try{Directory.Delete(root,true);}catch(IOException){} }
    }
    static void VerifyFullInstallerCommand(string root, Action<bool,string> check)
    {
        string source = Path.Combine(root, "stub.cs"), installer = Path.Combine(root, "stub-setup.exe");
        File.WriteAllText(source, "using System; using System.IO; using System.Reflection; static class Stub { static int Main(string[] args) { string file=Assembly.GetExecutingAssembly().Location; File.WriteAllLines(file+\".args\",args); File.WriteAllText(file+\".cwd\",Environment.CurrentDirectory); File.WriteAllText(file+\".done\",string.Empty); return Path.GetFileName(file).Contains(\"failure\")?7:0; } }");
        string compiler = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Microsoft.NET", "Framework", "v4.0.30319", "csc.exe");
        var start = new ProcessStartInfo(compiler) { UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, RedirectStandardError=true };
        foreach (string arg in new[] { "/nologo", "/target:winexe", "/out:"+installer, source }) start.ArgumentList.Add(arg);
        using (var process = Process.Start(start)!) { process.WaitForExit(30000); if (process.ExitCode != 0) throw new Exception(process.StandardOutput.ReadToEnd()+process.StandardError.ReadToEnd()); }
        string install = Path.Combine(root, "نصب سفارشی ' quoted"), app = Path.Combine(install,"app"); Directory.CreateDirectory(app);
        string relaunch=Path.Combine(app,"stub-client.exe"); File.Copy(installer,relaunch);
        int code;
        string previousDirectory = Environment.CurrentDirectory;
        try
        {
            Environment.CurrentDirectory = app;
            code=Execute(UpdateService.InstallAfterExitCommand(installer,Path.Combine(root,"install.log"),0,relaunch));
        }
        finally { Environment.CurrentDirectory = previousDirectory; }
        check(File.ReadAllText(installer+".cwd")==install,
            "Full setup runs outside the app folder even when the update helper inherits it as its current directory");
        for(int i=0;i<200 && !File.Exists(relaunch+".done");i++) Thread.Sleep(10);
        check(code==0 && File.ReadAllLines(installer+".args").SequenceEqual(new[]{"/silent","/nolaunch","/dir:"+install}) && File.Exists(relaunch+".args") && File.ReadAllText(relaunch+".cwd")==app,
            "Full update uses the setup's supported switches, preserves its quoted installation path and relaunches after success");
        string patchClient=Path.Combine(app,"nexora.exe"); File.Copy(installer,patchClient);
        string changed=Path.Combine(app,"launch-test.dll"); File.WriteAllText(changed,"old");
        string patchZip=Path.Combine(root,"launch-test.zip"), patchLog=Path.Combine(root,"launch-test.json");
        string from=UpdateService.RunningVersion.ToString(3), to=new Version(UpdateService.RunningVersion.Major,UpdateService.RunningVersion.Minor,UpdateService.RunningVersion.Build+1).ToString(3);
        var payload=new Dictionary<string,string>{{"launch-test.dll","updated"}};
        Make(patchZip,new PatchMetadata{FromVersion=from,Version=to,Architecture="any",Files=new[]{new PatchFile{Path="launch-test.dll",PreviousHashes=new[]{Hash(File.ReadAllBytes(changed))},Sha256=Hash(Encoding.UTF8.GetBytes("updated")),Size=7}}},payload);
        code=Execute(UpdateService.ReplaceFilesAfterExitCommand(patchZip,app,patchLog,0,patchClient));
        for(int i=0;i<200 && !File.Exists(patchClient+".done");i++) Thread.Sleep(10);
        check(code==0 && File.ReadAllText(changed)=="updated" && File.Exists(patchClient+".args") && File.ReadAllText(patchClient+".cwd")==app,
            "A successful small update automatically launches the app from its installation folder");
        File.Delete(relaunch+".args");
        string failed=Path.Combine(root,"failure-setup.exe");File.Copy(installer,failed);
        code=Execute(UpdateService.InstallAfterExitCommand(failed,Path.Combine(root,"install.log"),0,relaunch));
        Thread.Sleep(100);
        check(code!=0 && !File.Exists(relaunch+".args"),"A failed full setup does not relaunch the old client as if installation succeeded");
    }
    static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
    static void Make(string path,PatchMetadata metadata,Dictionary<string,string> payloads,KeyValuePair<string,string>? extra=null)
    {
        using var zip=ZipFile.Open(path,ZipArchiveMode.Create);
        using(var writer=new StreamWriter(zip.CreateEntry(UpdatePatch.MetadataName).Open(),new UTF8Encoding(false)))writer.Write(JsonSerializer.Serialize(metadata,UpdatePatch.JsonOptions));
        foreach(var kv in payloads){using var writer=new StreamWriter(zip.CreateEntry(kv.Key).Open(),new UTF8Encoding(false));writer.Write(kv.Value);}
        if(extra.HasValue){using var writer=new StreamWriter(zip.CreateEntry(extra.Value.Key).Open(),new UTF8Encoding(false));writer.Write(extra.Value.Value);}
    }
    static int Execute(string command)
    {
        using var process=Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(command)))
            {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true})!;
        string output=process.StandardOutput.ReadToEnd();string error=process.StandardError.ReadToEnd();
        if(!process.WaitForExit(30000)){process.Kill();throw new Exception("Update helper did not complete.");}
        if(process.ExitCode!=0)Console.WriteLine("Update rejection/rollback helper exit: "+process.ExitCode+" "+output+" "+error);
        return process.ExitCode;
    }
}
