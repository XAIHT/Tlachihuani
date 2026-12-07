using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// Removal owns only the installed product's resident executables. A name/PID is
// used to discover candidates, never as authority to close or terminate them.
// Keep the verified process handle open throughout: PID reuse cannot redirect it.
internal static class InstalledResidents {
    const uint Synchronize=0x100000, QueryLimited=0x1000, Terminate=1, WaitTimeout=258;
    const uint QueryEndSession=0x11, EndSession=0x16;
    const int EndSessionCloseApp=1;
    static readonly string[] Names={"Tlachihuani.Tray","Tlachihuani.HandGI"};

    sealed class Resident : IDisposable {
        internal readonly int Pid;
        internal readonly string Image;
        internal readonly SafeProcessHandle Handle;
        internal Resident(int pid,string image,SafeProcessHandle handle){Pid=pid;Image=image;Handle=handle;}
        internal bool Exited {
            get {
                uint result=WaitForSingleObject(Handle,0);
                if(result==0)return true;
                if(result==WaitTimeout)return false;
                throw new Win32Exception(Marshal.GetLastWin32Error(),"Could not verify whether "+Image+" exited.");
            }
        }
        public void Dispose(){Handle.Dispose();}
    }

    // Called by the elevated helper only after removal preflight, before MSI changes
    // any files. Both registration and the exact fixed install root are required.
    internal static void Stop(string installRoot,Func<bool> cancelled=null,Action exitRequested=null){
        ValidateRoot(installRoot);
        RequireAdministrator();
        // Explicit machine context also works in the deferred LocalSystem action;
        // querying the current user's product state can miss a machine installation.
        string location=ProductInfo("InstallLocation");
        if(ProductInfo("State")!="5" || String.IsNullOrEmpty(location) ||
            !String.Equals(Path.GetFullPath(location).TrimEnd('\\'),Path.GetFullPath(installRoot).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The matching installed product could not be verified. No application was stopped.");
        StopVerified(installRoot,cancelled,exitRequested);
    }

    // MSI has already begun unpublishing its own product state when this deferred
    // action executes. The protected application discovery component still exists:
    // InspectRemove runs before StopServices and RemoveRegistryValues.
    internal static void StopDuringRemoval(string installRoot){
        ValidateRoot(installRoot);
        RequireAdministrator();
        Ownership.AssertRemovalState();
        StopVerified(installRoot,null,null);
    }

    static void RequireAdministrator(){
        using(var identity=WindowsIdentity.GetCurrent())
            if(!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
                throw new InvalidOperationException("Administrator permission is needed to close installed applications before removal.");
    }

    static void StopVerified(string installRoot,Func<bool> cancelled,Action exitRequested){
        // A second discovery catches a tray/helper that started during shutdown.
        for(int pass=0;pass<2;pass++){
            CheckCancelled(cancelled);
            var residents=Capture(installRoot,true);
            try{
                if(residents.Count==0)return;
                foreach(var resident in residents){
                    CheckCancelled(cancelled);
                    SetupLog.Write("removal asks the verified installed application to exit: "+resident.Image+" (PID "+resident.Pid+")");
                    RequestClose(resident,exitRequested);
                }
                Wait(residents,3000,cancelled);
                foreach(var resident in residents){
                    CheckCancelled(cancelled);
                    if(resident.Exited)continue;
                    // This is the same handle whose image was checked, not a new
                    // lookup of the PID. Only removal can use this bounded fallback.
                    if(exitRequested!=null)exitRequested();
                    if(!TerminateProcess(resident.Handle,0)){
                        int error=Marshal.GetLastWin32Error();
                        if(!resident.Exited)throw new Win32Exception(error,"The installed application did not exit: "+resident.Image);
                    }else SetupLog.Warn("removal ended the verified installed application after its exit deadline: "+resident.Image+" (PID "+resident.Pid+")");
                }
                Wait(residents,3000,cancelled);
                foreach(var resident in residents)
                    if(!resident.Exited)throw new InvalidOperationException("The installed application is still running: "+resident.Image+". Removal has not changed any installed files.");
            }finally{Dispose(residents);}
        }
        AssertStopped(installRoot);
    }

    internal static void AssertStopped(string installRoot){
        var running=Running(installRoot);
        if(running.Count!=0)throw new InvalidOperationException("An installed application is still running or restarted: "+String.Join("; ",running.ToArray())+". Removal stopped before changing installed files.");
    }

    internal static List<string> Running(string installRoot){
        var residents=Capture(installRoot,false);
        try{
            var names=new List<string>();
            foreach(var resident in residents)if(!resident.Exited)names.Add(resident.Image+" (PID "+resident.Pid+")");
            return names;
        }finally{Dispose(residents);}
    }

    static List<Resident> Capture(string installRoot,bool terminate){
        ValidateRoot(installRoot);
        var result=new List<Resident>();
        try{
            foreach(string name in Names){
                string expected=Path.Combine(installRoot,name==Names[0]?"Tray":"HandGI",name+".exe");
                foreach(var candidate in Process.GetProcessesByName(name))using(candidate){
                    int pid=candidate.Id;
                    var handle=OpenProcess(QueryLimited|Synchronize|(terminate?Terminate:0),false,pid);
                    if(handle.IsInvalid){
                        int error=Marshal.GetLastWin32Error();handle.Dispose();
                        if(error==87)continue; // the discovered process has already gone
                        throw new Win32Exception(error,"Could not verify a running "+name+" process (PID "+pid+"). No unverified process was stopped.");
                    }
                    bool retained=false;
                    try{
                        var image=new StringBuilder(32768);int size=image.Capacity;
                        if(!QueryFullProcessImageName(handle,0,image,ref size)){
                            int error=Marshal.GetLastWin32Error();
                            if(WaitForSingleObject(handle,0)==0)continue;
                            throw new Win32Exception(error,"Could not verify the executable of process "+pid+". No unverified process was stopped.");
                        }
                        if(!String.Equals(Path.GetFullPath(image.ToString()),Path.GetFullPath(expected),StringComparison.OrdinalIgnoreCase))continue;
                        var resident=new Resident(pid,expected,handle);
                        if(resident.Exited)continue;
                        result.Add(resident);retained=true;
                    }finally{if(!retained)handle.Dispose();}
                }
            }
            return result;
        }catch{Dispose(result);throw;}
    }

    static void ValidateRoot(string root){
        if(!String.Equals(Path.GetFullPath(root).TrimEnd('\\'),Path.GetFullPath(Ownership.Program).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Unexpected installed application directory.");
        foreach(string path in new[]{Path.Combine(root,"Tray"),Path.Combine(root,"HandGI")})
            for(var directory=new DirectoryInfo(path);directory!=null;directory=directory.Parent){
                try{if((File.GetAttributes(directory.FullName)&FileAttributes.ReparsePoint)!=0)
                    throw new InvalidOperationException("A redirected installed application directory cannot be used: "+directory.FullName);}
                catch(DirectoryNotFoundException){}catch(FileNotFoundException){}
            }
    }

    static void RequestClose(Resident resident,Action exitRequested){
        var windows=new List<IntPtr>();
        EnumWindows((window,unused)=>{
            uint pid;GetWindowThreadProcessId(window,out pid);
            if(pid==(uint)resident.Pid)windows.Add(window);
            return true;
        },IntPtr.Zero);
        var deadline=Stopwatch.StartNew();
        foreach(var window in windows){
            if(deadline.ElapsedMilliseconds>=2000 || resident.Exited)return;
            uint pid;GetWindowThreadProcessId(window,out pid);
            if(pid!=(uint)resident.Pid)continue;
            UIntPtr answer;
            IntPtr sent=SendMessageTimeout(window,QueryEndSession,UIntPtr.Zero,new IntPtr(EndSessionCloseApp),3,250,out answer);
            if(sent==IntPtr.Zero || answer==UIntPtr.Zero || resident.Exited)continue;
            GetWindowThreadProcessId(window,out pid);
            if(pid!=(uint)resident.Pid)continue;
            if(exitRequested!=null)exitRequested();
            SendMessageTimeout(window,EndSession,new UIntPtr(1),new IntPtr(EndSessionCloseApp),3,250,out answer);
        }
    }

    static void Wait(List<Resident> residents,int milliseconds,Func<bool> cancelled){
        var elapsed=Stopwatch.StartNew();
        while(elapsed.ElapsedMilliseconds<milliseconds){
            CheckCancelled(cancelled);
            bool alive=false;foreach(var resident in residents)if(!resident.Exited){alive=true;break;}
            if(!alive)return;
            Thread.Sleep(25);
        }
    }
    static void CheckCancelled(Func<bool> cancelled){if(cancelled!=null && cancelled())throw new OperationCanceledException("Removal was cancelled before changing installed files.");}
    static void Dispose(List<Resident> residents){foreach(var resident in residents)resident.Dispose();}
    static string ProductInfo(string property){
        var value=new StringBuilder(32768);uint size=(uint)value.Capacity;
        uint result=MsiGetProductInfoEx(Product.Code,null,4,property,value,ref size);
        return result==0?value.ToString():null;
    }

    delegate bool EnumWindowsProc(IntPtr window,IntPtr parameter);
    [DllImport("kernel32.dll",SetLastError=true)] static extern SafeProcessHandle OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool QueryFullProcessImageName(SafeProcessHandle process,uint flags,StringBuilder image,ref int size);
    [DllImport("kernel32.dll",SetLastError=true)] static extern uint WaitForSingleObject(SafeProcessHandle process,uint milliseconds);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool TerminateProcess(SafeProcessHandle process,uint code);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc callback,IntPtr parameter);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint processId);
    [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SendMessageTimeout(IntPtr window,uint message,UIntPtr wParam,IntPtr lParam,uint flags,uint timeout,out UIntPtr result);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)] static extern uint MsiGetProductInfoEx(string product,string userSid,uint context,string property,StringBuilder value,ref uint length);
}
