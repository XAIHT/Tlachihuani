using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Diagnostics;
using System.Text.RegularExpressions;

// Verbose setup log, in the same line format as the services' trace logs. The wizard (run by
// a person) appends to that person's Tlachihuani.log; the Windows Installer actions (run as
// LocalSystem) append to %ProgramData%\XAIHT\Tlachihuani\logs\setup.log, which XT copies in.
internal static class SetupLog {
    static readonly object gate=new object();
    static readonly int pid=Process.GetCurrentProcess().Id;
    internal static void Write(string message,[System.Runtime.CompilerServices.CallerMemberName] string member="",[System.Runtime.CompilerServices.CallerFilePath] string file="",[System.Runtime.CompilerServices.CallerLineNumber] int line=0){Emit("INFO ",message,member,file,line);}
    internal static void Warn(string message,[System.Runtime.CompilerServices.CallerMemberName] string member="",[System.Runtime.CompilerServices.CallerFilePath] string file="",[System.Runtime.CompilerServices.CallerLineNumber] int line=0){Emit("WARN ",message,member,file,line);}
    internal static void Error(string message,[System.Runtime.CompilerServices.CallerMemberName] string member="",[System.Runtime.CompilerServices.CallerFilePath] string file="",[System.Runtime.CompilerServices.CallerLineNumber] int line=0){Emit("ERROR",message,member,file,line);}
    static string Target(){
        var me=WindowsIdentity.GetCurrent().User;
        if(me!=null && me.IsWellKnown(WellKnownSidType.LocalSystemSid)){
            string folder=Path.Combine(Ownership.Common,Product.Name,"logs");
            return Directory.Exists(folder)?Path.Combine(folder,"setup.log"):null;
        }
        string custom=Environment.GetEnvironmentVariable("TLACHIHUANI_USER_DIR");
        string user=String.IsNullOrWhiteSpace(custom)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"XAIHT","Tlachihuani"):Path.GetFullPath(custom);
        Directory.CreateDirectory(user);
        return Path.Combine(user,"Tlachihuani.log");
    }
    static void Emit(string level,string message,string member,string file,int line){
        try{
            string path=Target();
            if(path==null)return;
            path=Path.GetFullPath(path);
            string text=DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.ffffff zzz",System.Globalization.CultureInfo.InvariantCulture)+"  "+level+"  setup  ["+pid+":"+System.Threading.Thread.CurrentThread.ManagedThreadId+"]  "
                +Path.GetFileName(file)+":"+line+" "+member+"  "+(message??"").Replace("\r"," ").Replace("\n"," ")+"\r\n";
            var bytes=new System.Text.UTF8Encoding(false).GetBytes(text);
            lock(gate){
                // Same named lock as TraceLog, so lines from XT and setup never interleave.
                using(var mutex=new System.Threading.Mutex(false,MutexName(path))){
                    bool locked=false;
                    try{
                        try{locked=mutex.WaitOne(2000);}catch(System.Threading.AbandonedMutexException){locked=true;}
                        using(var stream=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.ReadWrite|FileShare.Delete))stream.Write(bytes,0,bytes.Length);
                    }finally{if(locked)mutex.ReleaseMutex();}
                }
            }
        }catch(Exception){}
    }
    static string MutexName(string path){
        using(var sha=System.Security.Cryptography.SHA256.Create()){
            var hash=sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(path.ToUpperInvariant()));
            var hex=new System.Text.StringBuilder();
            for(int i=0;i<16;i++)hex.Append(hash[i].ToString("X2"));
            return @"Local\XAIHT.TraceLog."+hex;
        }
    }
}

internal static class Ownership {
    internal static readonly string Program = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "XAIHT", Product.Name);
    internal static readonly string Common = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "XAIHT");
    internal static string Image(bool jobs) { return Path.Combine(Program, jobs ? "Jobs" : "Service", jobs ? "Tlachihuani.Jobs.exe" : "Tlachihuani.Service.exe"); }
    internal static string Name(bool jobs) { return Product.Name + (jobs ? ".Jobs" : ""); }
    static string PlaneName(int plane) { return plane==2 ? Product.Name+".RemoteController" : Name(plane==1); }
    static string PlaneImage(int plane) { return plane==2 ? Path.Combine(Program,"RCServer","Tlachihuani.RC.Server.exe") : Image(plane==1); }
    static void Plain(string path) {
        for (var d = new DirectoryInfo(path); d != null; d = d.Parent) {
            try { if ((File.GetAttributes(d.FullName) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("A redirected path cannot be used: " + d.FullName); }
            catch (DirectoryNotFoundException) {} catch (FileNotFoundException) {}
        }
    }
    internal static void Inspect(bool remove, bool managed, string operatorSid) {
        Plain(Program); Plain(Common);
        string tray=Path.Combine(Program,"Tray","Tlachihuani.Tray.exe");
        if(!remove) foreach(var candidate in Process.GetProcessesByName("Tlachihuani.Tray")) using(candidate){
            try{
                if(!remove && String.Equals(candidate.MainModule.FileName,tray,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Choose Exit tray in XT before continuing.");
            }catch(System.ComponentModel.Win32Exception){throw new InvalidOperationException("Could not verify the running XT tray. Close XT in other signed-in sessions and retry.");}
        }
        // HandGI runs in a signed-in user's session from this folder; XT's Stop Services ends it.
        string handgi=Path.Combine(Program,"HandGI","Tlachihuani.HandGI.exe");
        if(!remove) foreach(var candidate in Process.GetProcessesByName("Tlachihuani.HandGI")) using(candidate){
            try{
                if(String.Equals(candidate.MainModule.FileName,handgi,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Choose XT \u2192 Stop Services, then Exit tray before continuing.");
            }catch(System.ComponentModel.Win32Exception){throw new InvalidOperationException("Could not verify the running HandGI. Stop it in other signed-in sessions and retry.");}
        }
        if (!remove && !managed && Directory.Exists(Program)) throw new InvalidOperationException("This program folder already exists. Use the existing installation's maintenance tools. Setup will not overwrite it.");
        foreach (int plane in new[]{0,1,2}) {
            string name=PlaneName(plane);
            using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\"+name)) {
                if(k!=null) {
                    if(!managed || !String.Equals((string)k.GetValue("ImagePath"),"\""+PlaneImage(plane)+"\"",StringComparison.OrdinalIgnoreCase) ||
                       !String.Equals((string)k.GetValue("ObjectName"),@"NT SERVICE\"+name,StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("The existing "+name+" registration belongs to a different installation. Use its original maintenance tools.");
                    using(var svc=new ServiceController(name)) if(!remove && svc.Status!=ServiceControllerStatus.Stopped)
                        throw new InvalidOperationException("Choose XT \u2192 Stop Services, then Exit tray before continuing.");
                }
            }
            string data=Path.Combine(Common,name);
            Plain(data);
            if(!remove && Directory.Exists(data)) CheckExisting(data,plane!=0,operatorSid);
            if(remove && managed && Directory.Exists(data)) CheckExisting(data,plane!=0,null);
        }
        // Self-contained published payloads are verified by the package builder.
        // MSI ServiceControl stops the services during removal. The elevated
        // helper and InspectRemove action close verified installed residents first;
        // Restart Manager remains a fallback for other file locks. Review is read-only.
        // Do not reject a normal Control Panel /x because services are still running
        // before StopServices executes.
    }
    // MSI removes its public registration during the transaction, before the
    // deferred resident shutdown action. Its separate discovery component remains
    // until RemoveRegistryValues. Trust only the administrator-owned exact product.
    internal static void AssertRemovalState(){
        Plain(Program);TrustedInstallRoot();
        using(var key=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\XAIHT\"+Product.Name,
            RegistryKeyPermissionCheck.ReadSubTree,RegistryRights.ReadKey|RegistryRights.ReadPermissions)){
            if(key==null)throw new InvalidOperationException("The protected installed-product discovery record is missing. No application was stopped.");
            var acl=key.GetAccessControl(AccessControlSections.Owner|AccessControlSections.Access);
            string owner=acl.GetOwner(typeof(SecurityIdentifier)).Value;
            if(owner!="S-1-5-18"&&owner!="S-1-5-32-544")throw new InvalidOperationException("The installed-product discovery record has an untrusted owner.");
            foreach(RegistryAccessRule rule in acl.GetAccessRules(true,true,typeof(SecurityIdentifier))){
                if(rule.AccessControlType!=AccessControlType.Allow||(rule.PropagationFlags&PropagationFlags.InheritOnly)!=0)continue;
                string sid=rule.IdentityReference.Value;
                var writes=RegistryRights.SetValue|RegistryRights.CreateSubKey|RegistryRights.Delete|RegistryRights.ChangePermissions|RegistryRights.TakeOwnership;
                if(sid!="S-1-5-18"&&sid!="S-1-5-32-544"&&(rule.RegistryRights&writes)!=0)
                    throw new InvalidOperationException("Another account can replace the installed-product discovery record.");
            }
            string op=key.GetValue("OperatorSID") as string;
            ValidateRemovalDiscovery(key.GetValue("InstallLocation") as string,key.GetValue("ProductCode") as string,key.GetValue("Version") as string,op);
            // Retain the established service image/account and protected identity
            // family checks. Removal never invents or repairs ownership evidence.
            Inspect(true,true,op);
        }
    }
    static bool InstallRootAdministrator(string sid){
        // Windows owns parts of Program Files through the servicing account.
        // This exception belongs only to installed program bytes, not retained
        // ProgramData identities or their existing ownership requirements.
        return sid=="S-1-5-18"||sid=="S-1-5-32-544"||
            sid=="S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";
    }
    static void TrustedInstallRoot(){
        var acl=Directory.GetAccessControl(Program,AccessControlSections.Owner|AccessControlSections.Access);
        if(!InstallRootAdministrator(acl.GetOwner(typeof(SecurityIdentifier)).Value))
            throw new InvalidOperationException("The installed program directory has an untrusted owner.");
        foreach(FileSystemAccessRule rule in acl.GetAccessRules(true,true,typeof(SecurityIdentifier))){
            if(rule.AccessControlType!=AccessControlType.Allow||(rule.PropagationFlags&PropagationFlags.InheritOnly)!=0)continue;
            var writes=FileSystemRights.Write|FileSystemRights.Delete|FileSystemRights.DeleteSubdirectoriesAndFiles|FileSystemRights.ChangePermissions|FileSystemRights.TakeOwnership;
            if(!InstallRootAdministrator(rule.IdentityReference.Value)&&(rule.FileSystemRights&writes)!=0)
                throw new InvalidOperationException("Another account can replace installed program files.");
        }
    }
    internal static void ValidateRemovalDiscovery(string location,string code,string version,string operatorSid){
        if(String.IsNullOrEmpty(location)||!String.Equals(Path.GetFullPath(location).TrimEnd('\\'),Program,StringComparison.OrdinalIgnoreCase)||
            !String.Equals(code,Product.Code,StringComparison.OrdinalIgnoreCase)||
            version!=typeof(Ownership).Assembly.GetName().Version.ToString(3))
            throw new InvalidOperationException("The protected discovery record does not match this exact installed product. No application was stopped.");
        if(String.IsNullOrEmpty(operatorSid)||!new SecurityIdentifier(operatorSid).IsAccountSid())
            throw new InvalidOperationException("The installed Windows operator could not be verified. No application was stopped.");
    }
    static DirectorySecurity Permissions(string service,string op,bool state) {
        var acl=new DirectorySecurity();
        string rights=state ? "(A;OICI;0x1301bf;;;"+service+")" : "(A;OICI;GRGX;;;"+service+")(A;OICI;GRGX;;;"+op+")";
        acl.SetSecurityDescriptorSddlForm("O:BAG:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)"+rights);
        return acl;
    }
    static DirectorySecurity RcSettingsPermissions(string service,string op) {
        var acl=Permissions(service,op,true);
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(op),FileSystemRights.ReadAndExecute,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
        return acl;
    }
    static void Trusted(string path,bool sharedParent=false) {
        Plain(path);
        var acl=Directory.GetAccessControl(path);
        var owner=acl.GetOwner(typeof(SecurityIdentifier)).Value;
        if(owner!="S-1-5-18" && owner!="S-1-5-32-544") throw new InvalidOperationException("Unexpected owner of "+path);
        foreach(FileSystemAccessRule r in acl.GetAccessRules(true,true,typeof(SecurityIdentifier))) {
            if(r.AccessControlType!=AccessControlType.Allow || (r.PropagationFlags & PropagationFlags.InheritOnly)!=0)continue;
            string id=r.IdentityReference.Value;
            // ProgramData's shared vendor directory may grant create-child rights.
            // It must not grant replacement of an existing protected child.
            var unsafeRights=FileSystemRights.Delete|FileSystemRights.DeleteSubdirectoriesAndFiles|FileSystemRights.ChangePermissions|FileSystemRights.TakeOwnership;
            if(!sharedParent)unsafeRights|=FileSystemRights.Write;
            if(id!="S-1-5-18" && id!="S-1-5-32-544" && (r.FileSystemRights & unsafeRights)!=0)
                throw new InvalidOperationException("Untrusted write access on "+path);
        }
    }
    static void CheckExisting(string data,bool jobs,string op) {
        Trusted(data);
        var marker=Path.Combine(data,"setup-owner.txt"); var manifest=Path.Combine(data,"installation.json");
        Plain(marker);Plain(manifest);
        if(!File.Exists(marker)||File.ReadAllText(marker)!=Product.Family || !File.Exists(manifest))
            throw new InvalidOperationException("Unmanaged or incomplete installation state at "+data+". Preserve it for recovery.");
        var doc=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(manifest));
        Guid id;
        if(!Guid.TryParse(doc["installation_id"],out id)||id==Guid.Empty||(op!=null && doc["operator_sid"]!=op) ||
           (!jobs&&!String.Equals(doc["service_path"],Image(false),StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Retained state belongs to a different operator or installation.");
    }
    internal static void Provision(string op,string stamp) {
        var sid=new SecurityIdentifier(op);
        if(!sid.IsAccountSid())throw new InvalidOperationException("A Windows operator account is required.");
        Plain(Common);
        string journal=JournalFor(stamp);
        bool newCommon=!Directory.Exists(Common);
        if(newCommon) Directory.CreateDirectory(Common,Permissions("S-1-5-32-545",op,false));
        Trusted(Common,true);
        if(newCommon) Record(journal,"common",Common);
        foreach(int plane in new[]{0,1,2}) {
            string name=PlaneName(plane), data=Path.Combine(Common,name);
            ServiceIdentity.Configure(name,op);
            string svc=((SecurityIdentifier)new NTAccount(@"NT SERVICE\"+name).Translate(typeof(SecurityIdentifier))).Value;
            SetupLog.Write("service "+name+" (account "+svc+") configured for operator "+op+"; data folder "+data+(Directory.Exists(data)?" (existing)":" (new)"));
            Plain(data);
            bool existed=Directory.Exists(data);
            if(existed) CheckExisting(data,plane!=0,op);
            else {
                string stage=Path.Combine(Common,".setup-"+Guid.NewGuid().ToString("N"));
                Record(journal,"stage",stage);
                Directory.CreateDirectory(stage,Permissions(svc,op,false));
                var doc=new Dictionary<string,string>{{"installation_id",Guid.NewGuid().ToString()},{"operator_sid",op}};
                if(plane==0)doc["service_path"]=Image(false);
                File.WriteAllText(Path.Combine(stage,"installation.json"),new JavaScriptSerializer().Serialize(doc));
                File.WriteAllText(Path.Combine(stage,"setup-owner.txt"),Product.Family);
                if(plane!=0)Directory.CreateDirectory(Path.Combine(stage,"state"),Permissions(svc,op,true));
                if(plane==2)Directory.CreateDirectory(Path.Combine(stage,"settings"),RcSettingsPermissions(svc,op));
                Record(journal,"data",data);
                Directory.Move(stage,data);
            }
            // Verbose trace logs (service.log, jobs.log, web.log, torrent.log, rc.log): the service
            // writes, the operator reads (XT copies every line into the user's Tlachihuani.log).
            // Created for new and existing installations alike; its permissions are always reset.
            string logs=Path.Combine(data,"logs");
            Plain(logs);
            if(!Directory.Exists(logs)) { if(existed) Record(journal,"logs",logs); Directory.CreateDirectory(logs,LogsPermissions(svc,op)); }
            else Directory.SetAccessControl(logs,LogsPermissions(svc,op));
            SetupLog.Write("log folder ready: "+logs+" (service "+svc+" writes, operator "+op+" reads)");
        }
    }
    static DirectorySecurity LogsPermissions(string service,string op) {
        var acl=new DirectorySecurity();
        acl.SetSecurityDescriptorSddlForm("O:BAG:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)(A;OICI;0x1301bf;;;"+service+")(A;OICI;GRGX;;;"+op+")");
        return acl;
    }

    internal static string[] DataNames() { return new[]{PlaneName(0),PlaneName(1),PlaneName(2)}; }

    // Creating the identities is the one change Windows Installer cannot undo by itself.
    // A write-ahead journal bound to this transaction (TLSTAMP) lists every folder that
    // Provision creates, before it creates it. The rollback action (UndoProvision) removes
    // exactly those, and only while they still hold nothing but what setup put there;
    // the commit action (ForgetProvision) closes the journal once the installation is
    // final. Without a stamp (a bare msiexec command) nothing is journaled, as before.
    static string JournalFor(string stamp) {
        if(stamp==null || !Regex.IsMatch(stamp,"^[0-9a-f]{32}$")) return null;
        return Path.Combine(Common,".setup-"+Product.Name+"-"+stamp+".journal");
    }
    static void Record(string journal,string kind,string path) {
        if(journal==null) return;
        var bytes=new System.Text.UTF8Encoding(false).GetBytes(kind+"\t"+path+"\r\n");
        using(var stream=new FileStream(journal,FileMode.Append,FileAccess.Write,FileShare.Read,4096,FileOptions.WriteThrough)) {
            stream.Write(bytes,0,bytes.Length);
            stream.Flush(true);
        }
    }
    internal static void UndoProvision(string stamp) {
        string journal=JournalFor(stamp);
        if(journal==null || !File.Exists(journal)) { SetupLog.Write("identity undo: this transaction created no identity folders"); return; }
        Plain(journal);
        var entries=File.ReadAllLines(journal);
        Array.Reverse(entries);
        foreach(string entry in entries) {
            int tab=entry.IndexOf('\t');
            if(tab<=0) continue;
            string kind=entry.Substring(0,tab), path=entry.Substring(tab+1);
            try { Undo(kind,path); }
            catch(Exception ex) { SetupLog.Warn("identity undo kept "+path+": "+ex.Message); }
        }
        File.Delete(journal);
        SetupLog.Write("identity undo finished: the folders this transaction created are gone");
    }
    internal static void ForgetProvision(string stamp) {
        string journal=JournalFor(stamp);
        if(journal!=null && File.Exists(journal)) { File.Delete(journal); SetupLog.Write("identity journal closed: the installation is final"); }
    }
    static bool Same(string a,string b) {
        return String.Equals(Path.GetFullPath(a).TrimEnd('\\'),Path.GetFullPath(b).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);
    }
    static void Undo(string kind,string path) {
        string full=Path.GetFullPath(path).TrimEnd('\\');
        string parent=Path.GetDirectoryName(full) ?? "";
        string leaf=Path.GetFileName(full);
        if(kind=="common") {
            if(!Same(full,Common)) return;
            Plain(full);
            if(Directory.Exists(full) && !Directory.EnumerateFileSystemEntries(full).Any()) { Directory.Delete(full); SetupLog.Write("identity undo removed "+full); }
            return;
        }
        if(kind=="stage") {
            if(!Same(parent,Common) || !Regex.IsMatch(leaf,"^\\.setup-[0-9a-f]{32}$")) return;
            Plain(full);
            if(Directory.Exists(full) && OnlySetupContent(full,true)) { Directory.Delete(full,true); SetupLog.Write("identity undo removed "+full); }
            return;
        }
        if(kind=="data") {
            if(!Same(parent,Common) || !DataNames().Any(n => String.Equals(n,leaf,StringComparison.OrdinalIgnoreCase))) return;
            Plain(full);
            if(!Directory.Exists(full)) return;
            if(OnlySetupContent(full,false)) { Directory.Delete(full,true); SetupLog.Write("identity undo removed "+full); }
            else SetupLog.Warn("identity undo kept "+full+": it holds more than what setup created");
            return;
        }
        if(kind=="logs") {
            if(!String.Equals(leaf,"logs",StringComparison.OrdinalIgnoreCase) || !Same(Path.GetDirectoryName(parent) ?? "",Common)) return;
            Plain(full);
            if(Directory.Exists(full) && OnlySetupLog(full)) { Directory.Delete(full,true); SetupLog.Write("identity undo removed "+full); }
        }
    }
    static bool Reparse(string path) { return (File.GetAttributes(path) & FileAttributes.ReparsePoint)!=0; }
    static bool OnlySetupLog(string logs) {
        foreach(string entry in Directory.EnumerateFileSystemEntries(logs))
            if(Reparse(entry) || !File.Exists(entry) || !String.Equals(Path.GetFileName(entry),"setup.log",StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }
    static bool OnlySetupContent(string folder,bool stage) {
        foreach(string entry in Directory.EnumerateFileSystemEntries(folder)) {
            if(Reparse(entry)) return false;
            string name=Path.GetFileName(entry);
            if(File.Exists(entry)) {
                if(!String.Equals(name,"installation.json",StringComparison.OrdinalIgnoreCase) && !String.Equals(name,"setup-owner.txt",StringComparison.OrdinalIgnoreCase)) return false;
                continue;
            }
            if(String.Equals(name,"logs",StringComparison.OrdinalIgnoreCase)) { if(!OnlySetupLog(entry)) return false; continue; }
            if(String.Equals(name,"state",StringComparison.OrdinalIgnoreCase) || String.Equals(name,"settings",StringComparison.OrdinalIgnoreCase)) {
                if(Directory.EnumerateFileSystemEntries(entry).Any()) return false;
                continue;
            }
            return false;
        }
        string owner=Path.Combine(folder,"setup-owner.txt");
        return stage || (File.Exists(owner) && File.ReadAllText(owner)==Product.Family);
    }
}
