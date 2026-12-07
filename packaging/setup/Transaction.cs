using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

// The Windows Installer functions setup uses (msi.dll, loaded from System32).
internal static class MsiNative {
    internal const int Installed=5;          // INSTALLSTATE_DEFAULT
    [UnmanagedFunctionPointer(CallingConvention.Winapi,CharSet=CharSet.Unicode)]
    internal delegate int Handler(IntPtr context,uint messageType,[MarshalAs(UnmanagedType.LPWStr)] string message);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)] internal static extern int MsiQueryProductState(string product);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)] internal static extern int MsiSetInternalUI(int level,ref IntPtr window);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr MsiSetExternalUI(Handler handler,uint filter,IntPtr context);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)] internal static extern uint MsiEnableLog(uint mode,string file,uint attributes);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)] internal static extern uint MsiInstallProduct(string package,string commandLine);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)] internal static extern uint MsiConfigureProductEx(string product,int level,int state,string commandLine);
}

// Where one run is. The window shows it; values of 10 and above are final.
internal static class Phase {
    internal const int Starting=0, Checking=1, Preparing=2, Applying=3, Undoing=4,
        DoneSuccess=10, DoneRestart=11, DoneAborted=12, DoneFailed=13, DoneRefused=14, DoneBusy=15;
    internal static bool Final(int phase){ return phase>=DoneSuccess; }
    internal static string Name(int phase){
        switch(phase){
        case Starting: return "starting"; case Checking: return "checking"; case Preparing: return "preparing";
        case Applying: return "applying"; case Undoing: return "undoing"; case DoneSuccess: return "finished";
        case DoneRestart: return "finished, restart needed"; case DoneAborted: return "aborted and undone";
        case DoneFailed: return "failed and undone"; case DoneRefused: return "refused before any change";
        case DoneBusy: return "another installation is running";
        default: return "phase "+phase;
        }
    }
}

// Shared memory between the window (the signed-in user) and its administrator helper.
// The window creates it with a fresh random name, readable and writable only by that
// user, administrators and SYSTEM. The helper reports phase, progress, the current
// step and the result; the window sends Abort, a heartbeat and (tests only) a pause.
internal sealed class SetupChannel : IDisposable {
    const int Size=16384, Magic=0x31484354;
    const int OffMagic=0, OffAbort=4, OffCancelOk=8, OffPermille=12, OffPhase=16, OffResult=20, OffSeq=24,
              OffHelperPid=28, OffWizardPid=32, OffBeat=36, OffPaused=40, OffApplicationsExitRequested=44;
    const int OffAction=256, MaxAction=300, OffCause=1024, MaxCause=3000, OffNote=8192, MaxNote=1500, OffPauseAt=12288, MaxPauseAt=64;
    readonly MemoryMappedFile map;
    readonly MemoryMappedViewAccessor view;
    readonly object gate=new object();
    SetupChannel(MemoryMappedFile map){ this.map=map; view=map.CreateViewAccessor(0,Size,MemoryMappedFileAccess.ReadWrite); }
    internal static string NameFor(string stamp){ return @"Local\XAIHT."+Product.Name+".Setup."+stamp; }
    internal static SetupChannel Create(string stamp){
        string me=WindowsIdentity.GetCurrent().User.Value;
        var security=new MemoryMappedFileSecurity();
        security.SetSecurityDescriptorSddlForm("D:P(A;;GA;;;"+me+")(A;;GA;;;BA)(A;;GA;;;SY)",AccessControlSections.Access);
        var created=MemoryMappedFile.CreateNew(NameFor(stamp),Size,MemoryMappedFileAccess.ReadWrite,MemoryMappedFileOptions.None,security,HandleInheritability.None);
        var channel=new SetupChannel(created);
        channel.Put(OffCancelOk,1);
        channel.Put(OffMagic,Magic);
        return channel;
    }
    internal static SetupChannel Open(string stamp){
        MemoryMappedFile opened;
        try{ opened=MemoryMappedFile.OpenExisting(NameFor(stamp),MemoryMappedFileRights.ReadWrite); }
        catch(FileNotFoundException){ return null; }
        var channel=new SetupChannel(opened);
        if(channel.Get(OffMagic)!=Magic){ channel.Dispose(); return null; }
        return channel;
    }
    int Get(int offset){ return view.ReadInt32(offset); }
    void Put(int offset,int value){ view.Write(offset,value); }
    void Bump(){ Put(OffSeq,Get(OffSeq)+1); }
    string GetText(int offset,int max){
        int length=Get(offset);
        if(length<=0 || length>max)return "";
        var chars=new char[length];
        view.ReadArray(offset+4,chars,0,length);
        return new string(chars);
    }
    void PutText(int offset,int max,string text){
        text=text??"";
        if(text.Length>max)text=text.Substring(0,max-1)+"\u2026";
        var chars=text.ToCharArray();
        Put(offset,0);
        view.WriteArray(offset+4,chars,0,chars.Length);
        Put(offset,chars.Length);
    }
    internal int Sequence { get { return Get(OffSeq); } }
    internal bool AbortRequested { get { return Get(OffAbort)!=0; } set { lock(gate){ Put(OffAbort,value?1:0); Bump(); } } }
    internal bool CancelAllowed { get { return Get(OffCancelOk)!=0; } }
    internal bool Paused { get { return Get(OffPaused)!=0; } set { lock(gate){ Put(OffPaused,value?1:0); Bump(); } } }
    internal bool ApplicationsExitRequested { get { return Get(OffApplicationsExitRequested)!=0; } set { lock(gate){ Put(OffApplicationsExitRequested,value?1:0); Bump(); } } }
    internal int Permille { get { return Get(OffPermille); } }
    internal int Phase { get { return Get(OffPhase); } set { lock(gate){ Put(OffPhase,value); Bump(); } } }
    internal int Result { get { return Get(OffResult); } set { Put(OffResult,value); } }
    internal int HelperPid { get { return Get(OffHelperPid); } set { Put(OffHelperPid,value); } }
    internal int WizardPid { get { return Get(OffWizardPid); } set { Put(OffWizardPid,value); } }
    internal int Heartbeat { get { return Get(OffBeat); } }
    internal void Beat(){ Put(OffBeat,Get(OffBeat)+1); }
    internal string Action { get { return GetText(OffAction,MaxAction); } }
    internal string Cause { get { return GetText(OffCause,MaxCause); } set { PutText(OffCause,MaxCause,value); } }
    internal string Note { get { return GetText(OffNote,MaxNote); } set { PutText(OffNote,MaxNote,value); } }
    internal string PauseAt { get { return GetText(OffPauseAt,MaxPauseAt); } set { PutText(OffPauseAt,MaxPauseAt,value); } }
    internal void Update(int phase,int permille,string action,bool cancelAllowed){
        lock(gate){
            Put(OffPermille,Math.Max(0,Math.Min(1000,permille)));
            Put(OffCancelOk,cancelAllowed?1:0);
            if(action!=null)PutText(OffAction,MaxAction,action);
            if(!SetupPhaseIsFinal(Get(OffPhase)))Put(OffPhase,phase);
            Bump();
        }
    }
    static bool SetupPhaseIsFinal(int phase){ return phase>=10; }
    public void Dispose(){ view.Dispose(); map.Dispose(); }
}

// Reads Windows Installer's progress, step and cancel messages. The math follows
// Microsoft's "Parsing Windows Installer Messages" (reset, action info, report, add).
internal sealed class MsiProgress {
    static readonly Regex Field=new Regex(@"(\d+):\s*(-?\d+)",RegexOptions.CultureInvariant);
    static readonly Regex Start=new Regex(@"^Action\s+\d{1,2}:\d{2}:\d{2}:\s*([^.\s]+)\.?\s*(.*)$",RegexOptions.CultureInvariant|RegexOptions.Singleline);
    static readonly Regex ErrorNumberPattern=new Regex(@"^\s*Error\s+(\d+)",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
    internal long Total, Done, Step;
    // Executing: Windows Installer is running its script (the real changes). It starts at the
    // first progress reset after InstallFinalize (or InstallExecute) begins; earlier resets
    // belong to costing and script generation, where the same step names also appear.
    internal bool Forward=true, Script, StepOnData, Started, Executing, ExecutionNext, Undoing, CancelAllowed=true;
    internal string ActionName="", ActionText="";
    // How the current step reports its items: not known yet, by item messages, by 0-tick reports.
    internal const int ByData=1, ByReport=2;
    internal int ItemSignal;

    internal static long[] Fields(string message){
        var values=new long[5];
        foreach(Match m in Field.Matches(message??"")){
            int index; long value;
            if(int.TryParse(m.Groups[1].Value,out index) && index>=1 && index<=4 && long.TryParse(m.Groups[2].Value,out value))values[index]=value;
        }
        return values;
    }
    // True when the message carries field 1 (what kind of progress message it is).
    internal static bool HasType(string message){
        foreach(Match m in Field.Matches(message??""))if(m.Groups[1].Value=="1")return true;
        return false;
    }
    internal void OnProgress(string message){
        // Windows Installer also sends progress messages with no fields at all, several times
        // a second while it waits or a step runs, so a cancel can still get through. They
        // carry no progress: read as a reset, they would send the bar back to the start.
        if(!HasType(message))return;
        var f=Fields(message);
        switch(f[1]){
        case 0:
            Total=Math.Max(0,f[2]); Forward=f[3]==0; Done=Forward?0:Total; Script=f[4]==1; StepOnData=false; ItemSignal=0; Started=true;
            if(!Script && ExecutionNext)Executing=true;
            if(!Forward)Undoing=true;
            break;
        case 1: StepOnData=f[3]!=0; Step=Math.Max(0,f[2]); ItemSignal=0; break;
        case 2:
            if(Total<=0)break;
            // While it applies the changes, Windows Installer reports each item of a step that
            // moves the bar per item (field 3 of the step's action info) as a report of 0
            // ticks, and sends no item messages: each such report is worth the item's ticks.
            if(StepOnData && f[2]==0){ if(ItemSignal!=ByData){ ItemSignal=ByReport; Move(Step); } }
            else Move(f[2]);
            break;
        case 3: Total+=Math.Max(0,f[2]); break;
        }
        Clamp();
    }
    // An item announced by an item message instead. Whichever kind arrives first is used for
    // the rest of the step, so no item is counted twice.
    internal void OnActionData(string message){
        if(StepOnData && Total>0 && ItemSignal!=ByReport){ ItemSignal=ByData; Move(Step); Clamp(); }
    }
    void Move(long ticks){ Done+=Forward?ticks:-ticks; }
    internal void OnActionStart(string message){
        StepOnData=false; ItemSignal=0;   // each step announces the size of its own items
        var m=Start.Match((message??"").Trim());
        if(m.Success){ ActionName=m.Groups[1].Value; ActionText=m.Groups[2].Value.Trim(); }
        else { ActionName=(message??"").Trim(); ActionText=""; }
        if(!Executing && (String.Equals(ActionName,"InstallFinalize",StringComparison.OrdinalIgnoreCase)
            || String.Equals(ActionName,"InstallExecute",StringComparison.OrdinalIgnoreCase)
            || String.Equals(ActionName,"InstallExecuteAgain",StringComparison.OrdinalIgnoreCase)))ExecutionNext=true;
        if(String.Equals(ActionName,"Rollback",StringComparison.OrdinalIgnoreCase))Undoing=true;
    }
    internal void OnCommonData(string message){
        var f=Fields(message);
        if(f[1]==2)CancelAllowed=f[2]!=0;
    }
    void Clamp(){ if(Done<0)Done=0; if(Done>Total)Done=Total; }
    internal int Fraction(){ return Total<=0?0:(int)Math.Max(0,Math.Min(1000,Done*1000/Total)); }

    // What the window's bar shows, per mille: up to 15% while Windows Installer prepares, then
    // 15-100% while it applies the changes. Forward work never moves the bar back (Windows
    // Installer restarts its own count for short closing steps); undoing runs the bar back
    // down from where it stood.
    int shown, undoFrom=-1;
    internal int Display(int phase){
        int fraction=Fraction(), permille;
        if(phase==Phase.Undoing){
            if(undoFrom<0)undoFrom=shown;
            permille=Forward?shown:Math.Min(shown,(int)((long)undoFrom*fraction/1000));
        }else{
            permille=Math.Max(shown,phase==Phase.Preparing?50+fraction/10:150+fraction*85/100);
        }
        shown=Math.Max(0,Math.Min(1000,permille));
        return shown;
    }

    // Error number at the start of a Windows Installer message ("Error 1722. ..."), or 0.
    internal static int ErrorNumber(string message){
        var m=ErrorNumberPattern.Match(message??"");
        int number;
        return m.Success && int.TryParse(m.Groups[1].Value,out number)?number:0;
    }
    // The answer to an error message box that stops safely: Cancel, Abort or No,
    // so Windows Installer undoes the transaction instead of leaving it half-done.
    internal static int SafeChoice(int buttons){
        switch(buttons){
        case 0: return 1;   // OK
        case 1: return 2;   // OK/Cancel: Cancel
        case 2: return 3;   // Abort/Retry/Ignore: Abort
        case 3: return 2;   // Yes/No/Cancel: Cancel
        case 4: return 7;   // Yes/No: No
        case 5: return 2;   // Retry/Cancel: Cancel
        default: return 0;
        }
    }

    static readonly Dictionary<string,string> Friendly=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {"InspectInstall","Checking that this PC is ready"},{"InspectRepair","Checking that this PC is ready"},{"InspectRemove","Checking that this PC is ready"},
        {"CostInitialize","Calculating disk space"},{"FileCost","Calculating disk space"},{"CostFinalize","Calculating disk space"},
        {"InstallValidate","Checking disk space and files in use"},{"InstallInitialize","Starting the Windows transaction"},
        {"ProcessComponents","Updating component registration"},{"UnpublishFeatures","Unregistering features"},
        {"StopServices","Stopping the services"},{"DeleteServices","Removing the service registrations"},
        {"RemoveRegistryValues","Removing registry values"},{"RemoveShortcuts","Removing shortcuts"},
        {"RemoveFiles","Removing program files"},{"RemoveFolders","Removing folders"},{"CreateFolders","Creating folders"},
        {"InstallFiles","Copying program files"},{"CreateShortcuts","Creating Start menu and Desktop shortcuts"},
        {"WriteRegistryValues","Writing registry values"},{"InstallServices","Registering the Windows services"},
        {"UndoIdentity","Preparing to undo the service identities if needed"},{"CreateIdentity","Creating the protected service identities"},
        {"ForgetIdentity","Confirming the service identities"},{"StartServices","Checking service start settings"},
        {"RegisterUser","Registering the user"},{"RegisterProduct","Registering the product with Windows"},
        {"PublishFeatures","Publishing features"},{"PublishProduct","Publishing the product"},
        {"InstallFinalize","Finishing"},{"Rollback","Undoing changes"},{"RollbackCleanup","Removing temporary backup files"},
        {"FindRelatedProducts","Checking for other versions"},{"LaunchConditions","Checking requirements"},{"AppSearch","Checking this PC"},
        {"ValidateProductID","Checking the product"},{"RemoveExistingProducts","Removing older versions"},
        {"MsiUnpublishAssemblies","Unregistering assemblies"},{"MsiPublishAssemblies","Registering assemblies"},
        {"SetARPINSTALLLOCATION","Recording the install location"},{"SetARPREADME","Recording the setup guide"},{"SetTLOPERATOR","Recording the Windows operator"},
    };
    internal static string Describe(string name,string text){
        if(String.IsNullOrEmpty(name))return "Working\u2026";
        string friendly;
        if(Friendly.TryGetValue(name,out friendly))return friendly;
        if(!String.IsNullOrEmpty(text))return text;
        return "Working on the step \u201c"+name+"\u201d";
    }
}

// Checks on this PC, used by the window (as the signed-in user) and by the helper.
internal static class Checks {
    internal static bool Managed { get { return MsiNative.MsiQueryProductState(Product.Code)==MsiNative.Installed; } }
    internal static bool SafeManaged(){ try{ return Managed; }catch(Exception){ return false; } }

    internal static void Preflight(bool remove,string sid){
        bool managed=Managed;
        if(remove && !managed)throw new InvalidOperationException("This version was not installed by this setup package. For a script installation, follow the Windows packaging guide.");
        if(!remove && managed)throw new InvalidOperationException("This version is already installed. Use Windows Installed apps for maintenance.");
        Ownership.Inspect(remove,managed,sid);
    }

    // Enough free space for every step: the unpacked package, Windows Installer's own
    // copy of it, the installed files and a working margin for logs and the undo data.
    internal static void EnsureSpace(bool remove){
        const long Margin=256L*1024*1024;
        string windows=Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        string program=Path.GetPathRoot(Ownership.Program);
        var need=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        Add(need,windows,Margin);
#if !REMOVE
        if(!remove){ Add(need,windows,2*Payload.PackageBytes); Add(need,program,Payload.InstalledBytes); }
#endif
        foreach(var item in need){
            long free;
            try{ free=new DriveInfo(item.Key).AvailableFreeSpace; }catch(Exception){ continue; }
            if(free<item.Value)throw new InvalidOperationException(Explain.Space(item.Key,item.Value,free));
        }
    }
    static void Add(Dictionary<string,long> need,string root,long bytes){
        long have;
        need[root]=need.TryGetValue(root,out have)?have+bytes:bytes;
    }

    internal static HashSet<string> ExistingIdentities(){
        var found=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string name in Ownership.DataNames()){
            try{ if(Directory.Exists(Path.Combine(Ownership.Common,name)))found.Add(name); }catch(Exception){}
        }
        return found;
    }
    static bool ServiceRegistered(string name){
        try{
            using(var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\"+name)){
                if(key==null)return false;
                object pending=key.GetValue("DeleteFlag");
                return !(pending is int && (int)pending!=0);
            }
        }catch(Exception){ return false; }
    }
    static bool DiscoveryValues(){
        try{ using(var key=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\XAIHT\"+Product.Name))return key!=null && key.GetValue("InstallLocation")!=null; }
        catch(Exception){ return false; }
    }

    // What on this PC differs from the expected end state, in words. Empty when it matches.
    internal static List<string> Leftovers(bool expectInstalled,bool removing,HashSet<string> identitiesBefore,bool restartPending){
        var found=new List<string>();
        bool registered=SafeManaged();
        string service=Ownership.Image(false);
        if(expectInstalled){
            if(!registered)found.Add("Windows does not list "+Product.Name+" as installed.");
            if(!File.Exists(service))found.Add("The program file "+service+" is missing.");
            foreach(string name in Ownership.DataNames())if(!ServiceRegistered(name))found.Add("The Windows service "+name+" is not registered.");
        }else{
            if(registered)found.Add("Windows still lists "+Product.Name+" as installed.");
            if(Directory.Exists(Ownership.Program) && !restartPending)found.Add("The folder "+Ownership.Program+" is still there.");
            foreach(string resident in InstalledResidents.Running(Ownership.Program))found.Add("The installed application is still running: "+resident+".");
            foreach(string name in Ownership.DataNames())if(ServiceRegistered(name))found.Add("The Windows service "+name+" is still registered.");
            if(DiscoveryValues())found.Add(@"The registry values in HKLM\Software\XAIHT\"+Product.Name+" are still there.");
            if(!removing && identitiesBefore!=null){
                foreach(string name in ExistingIdentities())
                    if(!identitiesBefore.Contains(name))found.Add("A new service identity folder was left at "+Path.Combine(Ownership.Common,name)+".");
            }
        }
        return found;
    }

    // Windows Installer is in the middle of a transaction (its own bookkeeping key,
    // or its execution lock held by someone).
    internal static bool InstallerBusy(){
        try{ using(var key=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Installer\InProgress"))if(key!=null)return true; }
        catch(Exception){}
        Mutex lockHandle;
        try{ if(!Mutex.TryOpenExisting(@"Global\_MSIExecute",MutexRights.Synchronize,out lockHandle))return false; }
        catch(Exception){ return false; }
        using(lockHandle){
            try{ if(lockHandle.WaitOne(0)){ lockHandle.ReleaseMutex(); return false; } return true; }
            catch(AbandonedMutexException){ try{ lockHandle.ReleaseMutex(); }catch(Exception){} return false; }
            catch(Exception){ return false; }
        }
    }
    // After the helper vanished: Windows Installer finishes or undoes on its own. Wait
    // until it is quiet (up to maxSeconds) before looking at the PC.
    internal static void WaitForWindowsInstaller(int maxSeconds,Action<string> status){
        var watch=Stopwatch.StartNew();
        int quiet=0; bool told=false;
        while(watch.Elapsed.TotalSeconds<maxSeconds){
            if(InstallerBusy()){
                quiet=0;
                if(!told && status!=null){ status("Waiting for Windows Installer to finish or undo its work\u2026"); told=true; }
            }else if(++quiet>=4)return;
            Thread.Sleep(500);
        }
        SetupLog.Warn("Windows Installer was still busy after "+maxSeconds+" seconds; checking the PC anyway");
    }

    // The safety check's own sentence when one of setup's actions refused.
    internal static string GuardMessage(DateTime sinceUtc){
        try{
            string logs=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Logs");
            FileInfo newest=null;
            foreach(var file in new DirectoryInfo(logs).GetFiles(Product.Name+"-identity-*.log"))
                if(file.LastWriteTimeUtc>=sinceUtc && (newest==null || file.LastWriteTimeUtc>newest.LastWriteTimeUtc))newest=file;
            if(newest==null)return null;
            string text=File.ReadAllText(newest.FullName).Trim();
            string prefix=Product.Name+" setup: ";
            if(text.StartsWith(prefix,StringComparison.Ordinal))text=text.Substring(prefix.Length);
            return text.Length==0?null:text;
        }catch(Exception){ return null; }
    }
    internal static bool IsAdministrator(){
        return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    }
}

// The administrator helper: runs the whole change as ONE Windows Installer transaction
// in this process, so it can show real progress, stop on Abort and let Windows
// Installer undo everything (rollback). It never shows a window of its own.
internal sealed class Transaction {
    // Messages wanted from Windows Installer: fatal, error, warning, user, files in use,
    // out of disk space, action start, action data, progress, common data, initialize,
    // terminate and Restart Manager's files in use.
    const uint Filter=0x2003FAF;
    static MsiNative.Handler keepAlive;   // the callback must outlive the native call
    readonly bool removing;
    readonly string sid, stamp, tray, pauseAt;
    readonly SetupChannel channel;
    readonly MsiProgress progress=new MsiProgress();
    readonly DateTime startedUtc=DateTime.UtcNow;
    readonly List<string> notes=new List<string>();
    volatile bool abortRequested, finished;
    volatile string abortReason="";
    bool cancelSent, paused, sawRollback, busyCancelled;
    string firstError, diskError, lastAction="";
    DateTime waitForOtherUntil=DateTime.MinValue;

    Transaction(bool removing,string sid,string stamp,string tray,SetupChannel channel){
        this.removing=removing; this.sid=sid; this.stamp=stamp; this.tray=tray; this.channel=channel;
        if(channel!=null){
            string wanted=channel.PauseAt;
            pauseAt=String.IsNullOrEmpty(wanted)?null:wanted;
            channel.HelperPid=Process.GetCurrentProcess().Id;
        }
    }

    internal static string LogPath(string stamp){
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Logs",Product.Name+"-"+stamp+".log");
    }

    internal static int Apply(bool removing,string sid,string stamp,string tray){
        try{ new SecurityIdentifier(sid); Guid.ParseExact(stamp,"N"); }
        catch(Exception){ SetupLog.Warn("administrator helper refused: invalid arguments"); return 87; }
        if(tray!="0" && tray!="1")return 87;
        if(!Checks.IsAdministrator())return 5;
        SetupChannel channel=null;
        try{ channel=SetupChannel.Open(stamp); }
        catch(Exception ex){ SetupLog.Warn("progress channel could not be opened ("+ex.Message+"); continuing without Abort and live progress"); }
        try{ return new Transaction(removing,sid,stamp,tray,channel).Run(); }
        finally{ if(channel!=null)channel.Dispose(); }
    }

    int Run(){
        string log=LogPath(stamp);
        SetupLog.Write("administrator helper started for the "+(removing?"removal":"installation")+"; Windows Installer log "+log
            +(channel==null?"; no progress channel":"")+(pauseAt==null?"":"; test pause at "+pauseAt));
        StartWatcher();
        try{
            Publish(Phase.Checking,"Checking that this PC is ready",10);
            try{ Checks.Preflight(removing,sid); Checks.EnsureSpace(removing); }
            catch(InvalidOperationException ex){ return Report(Phase.DoneRefused,2,ex.Message); }
            if(Hold("BeforeWindowsInstaller") || abortRequested)return Report(Phase.DoneAborted,1602,"");
            if(removing){
                Publish(Phase.Checking,"Closing installed applications before removal",20);
                try{InstalledResidents.Stop(Ownership.Program,()=>abortRequested,()=> {
                    // Persist before the first shutdown request: Abort or helper loss can happen
                    // after one resident exits but before Windows Installer changes any files.
                    if(channel!=null)channel.ApplicationsExitRequested=true;
                });}
                catch(OperationCanceledException){return Report(Phase.DoneAborted,1602,"");}
                catch(Exception ex){
                    SetupLog.Warn("removal stopped before Windows Installer: "+ex.Message);
                    return Report(Phase.DoneRefused,2,"The installed applications could not be closed. No installed files were changed. "+ex.Message);
                }
            }
            string scratch=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Installer",Product.Name+"-"+stamp);
            string pkg=Path.Combine(scratch,"payload.msi");
            try{
                var permissions=new DirectorySecurity();
                permissions.SetSecurityDescriptorSddlForm("O:BAG:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)");
                Directory.CreateDirectory(scratch,permissions);
                Environment.SetEnvironmentVariable("TEMP",scratch);
                Environment.SetEnvironmentVariable("TMP",scratch);
                if(!removing){
                    Publish(Phase.Preparing,"Unpacking the installation package",30);
                    using(var payload=typeof(Transaction).Assembly.GetManifestResourceStream("package.msi"))
                    using(var file=new FileStream(pkg,FileMode.CreateNew,FileAccess.Write,FileShare.None))payload.CopyTo(file);
                }
                if(abortRequested)return Report(Phase.DoneAborted,1602,"");
                return Conclude(RunWindowsInstaller(pkg,log));
            }finally{
                // Preserve the real result if Windows still holds a staging file.
                try{ if(File.Exists(pkg))File.Delete(pkg); if(Directory.Exists(scratch))Directory.Delete(scratch,false); }
                catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }catch(Exception ex){
            SetupLog.Error("administrator helper failed: "+ex);
            return Report(Phase.DoneFailed,1603,"Setup's administrator helper failed: "+ex.Message);
        }finally{
            finished=true;
        }
    }

    int RunWindowsInstaller(string pkg,string log){
        IntPtr window=IntPtr.Zero;
        MsiNative.MsiSetInternalUI(2,ref window);             // no Windows Installer windows: every message comes here
        uint logged=MsiNative.MsiEnableLog(0x1F9F,log,2);       // the same detail as /L*v, written line by line
        if(logged!=0)SetupLog.Warn("Windows Installer could not open its log "+log+" (code "+logged+")");
        keepAlive=OnMessage;
        MsiNative.MsiSetExternalUI(keepAlive,Filter,IntPtr.Zero);
        Publish(Phase.Preparing,"Starting Windows Installer",40);
        string common="REBOOT=ReallySuppress TLSTAMP="+stamp;
        uint rc;
        if(removing){
            SetupLog.Write("Windows Installer: removing "+Product.Code+" ("+common+")");
            rc=MsiNative.MsiConfigureProductEx(Product.Code,0,2,common);   // default level, INSTALLSTATE_ABSENT
        }else{
            string properties="TLOPERATOR="+sid+" TLTRAYSTARTUP="+tray+" "+common;
            SetupLog.Write("Windows Installer: installing "+pkg+" ("+properties+")");
            rc=MsiNative.MsiInstallProduct(pkg,properties);
        }
        MsiNative.MsiSetExternalUI(null,0,IntPtr.Zero);
        SetupLog.Write("Windows Installer finished with "+rc+(sawRollback?" after undoing its changes":""));
        return (int)rc;
    }

    int Conclude(int rc){
        if(rc==0 || rc==3010){
            if(abortRequested)notes.Add("Abort came after Windows Installer had already finished, so the "+(removing?"removal":"installation")+" was kept.");
            return Report(rc==3010?Phase.DoneRestart:Phase.DoneSuccess,rc,"");
        }
        if(rc==1618 || (rc==1602 && busyCancelled))return Report(Phase.DoneBusy,1618,firstError??"");
        if(rc==1602)return Report(Phase.DoneAborted,rc,"");
        string reported=firstError;
        string guard=Checks.GuardMessage(startedUtc.AddSeconds(-2));
        if(guard!=null)reported="Setup's safety check stopped the "+(removing?"removal":"installation")+": "+guard;
        if(reported==null)reported=diskError;
        return Report(Phase.DoneFailed,rc,Explain.Cause(rc,reported,removing));
    }

    int Report(int phase,int code,string cause){
        SetupLog.Write("result: "+Phase.Name(phase)+", code "+code+(String.IsNullOrEmpty(cause)?"":", cause: "+cause));
        if(channel!=null){
            channel.Cause=cause??"";
            channel.Note=String.Join("\n",notes.ToArray());
            channel.Result=code;
            channel.Phase=phase;   // last: the window treats a final phase as the complete report
        }
        return phase==Phase.DoneRefused?2:code;
    }

    void Publish(int phase,string action,int permille){
        if(channel!=null)channel.Update(phase,permille,action,!abortRequested);
    }
    void PublishProgress(){
        if(channel==null)return;
        int phase=progress.Undoing?Phase.Undoing:(progress.Executing?Phase.Applying:Phase.Preparing);
        channel.Update(phase,progress.Display(phase),MsiProgress.Describe(progress.ActionName,progress.ActionText),progress.CancelAllowed && !progress.Undoing);
    }

    // Abort: Windows Installer stops at its next message and undoes everything. It does
    // not accept a cancel while it is already undoing, or where it hides its cancel.
    int Decide(){
        if(abortRequested && !progress.Undoing && progress.CancelAllowed){
            if(!cancelSent){ cancelSent=true; SetupLog.Write("asking Windows Installer to cancel and undo every change ("+abortReason+")"); }
            return 2;   // IDCANCEL
        }
        return 1;       // IDOK
    }

    int OnMessage(IntPtr context,uint type,string message){
        try{
            switch(type&0xFF000000u){
            case 0x0A000000u:   // progress
                progress.OnProgress(message);
                if(MsiProgress.HasType(message) && MsiProgress.Fields(message)[1]==0)
                    SetupLog.Write("Windows Installer progress reset ("+Clean(message)+"): now "+(progress.Undoing?"undoing":progress.Executing?"applying":"planning"));
                PublishProgress(); return Decide();
            case 0x08000000u:   // a step starts
                progress.OnActionStart(message);
                if(progress.Undoing && !sawRollback){ sawRollback=true; SetupLog.Write("Windows Installer is undoing its changes"); }
                if(progress.ActionName!=lastAction){
                    lastAction=progress.ActionName;
                    SetupLog.Write("Windows Installer "+(progress.Undoing?"undoes":progress.Executing?"applies":"plans")+": "+progress.ActionName+(progress.ActionText.Length>0?" ("+progress.ActionText+")":""));
                }
                PublishProgress();
                if(progress.Executing && !progress.Undoing)Hold(progress.ActionName);
                return Decide();
            case 0x09000000u:   // step detail
                progress.OnActionData(message); PublishProgress(); return Decide();
            case 0x0B000000u:   // common data: cancel allowed or not
                progress.OnCommonData(message); PublishProgress(); return 0;
            case 0x00000000u:   // fatal exit
                Remember(message); SetupLog.Error("Windows Installer stopped: "+Clean(message)); return 1;
            case 0x01000000u:   // error
                return OnError(type,message);
            case 0x02000000u:   // warning
                SetupLog.Warn("Windows Installer warning: "+Clean(message)); return 0;
            case 0x07000000u:   // out of disk space
                if(diskError==null)diskError="There is not enough disk space. "+Clean(message);
                SetupLog.Warn("Windows Installer: out of disk space: "+Clean(message)); return 0;
            case 0x19000000u:   // Restart Manager: programs use files that must change
                notes.Add("Programs that were using "+Product.Name+"'s files were closed so they could be changed: "+Clean(message));
                SetupLog.Write("Windows Installer: files in use by "+Clean(message)+"; Restart Manager closes them"); return 1;
            case 0x05000000u:   // files in use (without Restart Manager)
                notes.Add("Some files were in use; Windows replaces them during the next restart.");
                SetupLog.Write("Windows Installer: files in use by "+Clean(message)+"; replaced after a restart"); return 5;   // IDIGNORE
            default:
                return 0;
            }
        }catch(Exception ex){
            SetupLog.Warn("Windows Installer message could not be handled: "+ex.Message);
            return 0;
        }
    }

    int OnError(uint type,string message){
        string text=Clean(message);
        int buttons=(int)(type&0xF);
        if(MsiProgress.ErrorNumber(text)==1500 && (buttons==5 || buttons==2)){
            // Another installation holds Windows Installer: wait up to two minutes for it.
            if(waitForOtherUntil==DateTime.MinValue){
                waitForOtherUntil=DateTime.UtcNow.AddMinutes(2);
                SetupLog.Write("another installation is running; waiting up to two minutes for it");
                if(channel!=null)channel.Update(Phase.Preparing,40,"Waiting for another installation to finish",!abortRequested);
            }
            if(!abortRequested && DateTime.UtcNow<waitForOtherUntil){ Thread.Sleep(3000); return 4; }   // IDRETRY
            busyCancelled=true;
            Remember(text);
            return buttons==2?3:2;
        }
        Remember(text);
        SetupLog.Error("Windows Installer error: "+text);
        return MsiProgress.SafeChoice(buttons);
    }

    void Remember(string message){ if(firstError==null && !String.IsNullOrWhiteSpace(message))firstError=Clean(message); }
    static string Clean(string message){ return Regex.Replace(message??"",@"\s+"," ").Trim(); }

    // Tests only (--pause-at): stop at the named step until Abort arrives (five minutes at most).
    bool Hold(string name){
        if(pauseAt==null || paused || channel==null || !String.Equals(pauseAt,name,StringComparison.OrdinalIgnoreCase))return false;
        paused=true;
        SetupLog.Write("test pause at "+name+": waiting for Abort (up to five minutes); the window's bar shows "+(channel.Permille/10)+"%");
        channel.Paused=true;
        var watch=Stopwatch.StartNew();
        while(!abortRequested && watch.Elapsed.TotalSeconds<300)Thread.Sleep(100);
        channel.Paused=false;
        SetupLog.Write("test pause at "+name+" ended"+(abortRequested?" by Abort":" after five minutes"));
        return abortRequested;
    }

    // Abort from the window, or the window itself disappearing (then everything is undone
    // too: no change is left without a person seeing its result).
    void StartWatcher(){
        if(channel==null)return;
        Process wizard=null;
        try{ wizard=Process.GetProcessById(channel.WizardPid); if(wizard.HasExited)wizard=null; }catch(Exception){ wizard=null; }
        var watcher=new Thread(() => Watch(wizard)){IsBackground=true,Name="setup window watch"};
        watcher.Start();
    }
    void Watch(Process wizard){
        int beat=channel.Heartbeat;
        var still=Stopwatch.StartNew();
        while(!finished){
            Thread.Sleep(150);
            try{
                if(!abortRequested && channel.AbortRequested){
                    abortReason="Abort chosen in the setup window"; abortRequested=true;
                    SetupLog.Write("Abort chosen in the setup window");
                }
                bool gone=false;
                if(wizard!=null){ try{ gone=wizard.HasExited; }catch(Exception){ wizard=null; } }
                if(wizard==null){
                    int now=channel.Heartbeat;
                    if(now!=beat){ beat=now; still.Restart(); }
                    else if(still.Elapsed.TotalSeconds>30)gone=true;
                }
                if(gone && !abortRequested){
                    abortReason="the setup window closed"; abortRequested=true;
                    SetupLog.Warn("the setup window closed during the transaction; asking Windows Installer to undo everything");
                }
            }catch(Exception ex){ SetupLog.Warn("setup window watch: "+ex.Message); }
        }
    }
}
