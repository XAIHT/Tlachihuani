using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.AccessControl;
using System.Text;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;

// Command line of the two wizards (the administrator helper uses --apply instead):
//   --unattended        go through every page by itself, then exit with the result code
//   --no-tray-startup   Installer: do not show XT at Windows sign-in
//   --hold <seconds>    with --unattended: how long the result stays on screen (default 5)
//   --pause-at <step>   tests only: the helper waits at that Windows Installer step for Abort
//   --relocated <path>  internal: the uninstaller's temporary copy (see Relocate)
internal sealed class Options {
    internal bool Unattended, NoTrayStartup;
    internal string PauseAt, Relocated;
    internal int Hold=5;
    internal static Options Parse(string[] args){
        var o=new Options();
        for(int i=0;i<args.Length;i++){
            string a=args[i];
            if(a=="--unattended")o.Unattended=true;
            else if(a=="--no-tray-startup")o.NoTrayStartup=true;
            else if(a=="--pause-at" && i+1<args.Length && IsStep(args[i+1]))o.PauseAt=args[++i];
            else if(a=="--hold" && i+1<args.Length){
                int seconds;
                if(!int.TryParse(args[++i],out seconds) || seconds<0 || seconds>600)return null;
                o.Hold=seconds;
            }
            else if(a=="--relocated" && i+1<args.Length && args[i+1].Length>0)o.Relocated=args[++i];
            else return null;
        }
        return o;
    }
    static bool IsStep(string s){
        if(String.IsNullOrEmpty(s) || s.Length>64)return false;
        foreach(char c in s)if(!((c>='A' && c<='Z') || (c>='a' && c<='z') || (c>='0' && c<='9') || c=='_'))return false;
        return true;
    }
}

internal sealed class Wizard : Form {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
    [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(uint flags);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);
    static readonly Color Bg=ColorTranslator.FromHtml("#0e111a"),Card=ColorTranslator.FromHtml("#1c2535"),Ink=ColorTranslator.FromHtml("#edf2fa"),Muted=ColorTranslator.FromHtml("#a6b4c9"),Teal=ColorTranslator.FromHtml("#79dfce"),Amber=ColorTranslator.FromHtml("#ffc08c");
    static readonly string Version=typeof(Wizard).Assembly.GetName().Version.ToString(3);
#if REMOVE
    static readonly bool Removing=true;
#else
    static readonly bool Removing=false;
#endif
    static string Verb { get {return Removing?"Uninstall":"Install";} }
    static Options options=new Options();
    enum Role { Cancel, Abort, TryAgain, OpenXT, Hidden }
    readonly Label stage=new Label(),heading=new Label(),detail=new Label(),notice=new Label();
    readonly Button next=new Button(),back=new Button();
    readonly ProgressBar progress=new ProgressBar();
    readonly CheckBox startup=new CheckBox();
    readonly Timer ticker=new Timer();
    readonly string op=WindowsIdentity.GetCurrent().User.Value;
    Role role=Role.Cancel;
    int page, lastSeq=-1, exitCode=Explain.ExitRefused;
    bool busy, abortAsked, installedSuccessfully;
    SetupChannel channel;
    HashSet<string> identitiesBefore;

    static void LabelStyle(Label label,float size,Color color,bool bold){
        label.Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular);
        label.ForeColor=color;label.AutoSize=true;label.Dock=DockStyle.Fill;label.Anchor=AnchorStyles.Left;
    }
    public Wizard(){
        Text=Product.Name+" "+Verb+" \u00b7 "+Version; Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor=Bg;ForeColor=Ink;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(760,570);MinimumSize=new Size(740,605);
        var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(30,22,30,18)};
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<8;i++)grid.RowStyles.Add(new RowStyle(i==3?SizeType.Percent:SizeType.AutoSize,i==3?100:0));
        Controls.Add(grid);
        var brand=new Label{Text="XAIHT    /    TLACHIHUANI     \u2022     VERSION "+Version};LabelStyle(brand,10,Teal,true);grid.Controls.Add(brand,0,0);
        LabelStyle(stage,9,Muted,true);stage.Margin=new Padding(3,20,3,4);grid.Controls.Add(stage,0,1);
        LabelStyle(heading,21,Ink,true);grid.Controls.Add(heading,0,2);
        LabelStyle(detail,11,Ink,false);detail.BackColor=Card;detail.Padding=new Padding(16);detail.Anchor=AnchorStyles.None;detail.Dock=DockStyle.Fill;detail.Margin=new Padding(0,15,0,10);grid.Controls.Add(detail,0,3);
        startup.Text="Show XT at Windows sign-in (all users of this PC)";
        startup.AccessibleName=startup.Text;startup.Checked=!options.NoTrayStartup;startup.AutoSize=true;startup.Dock=DockStyle.Fill;
        startup.Margin=new Padding(3,4,3,14);startup.Visible=!Removing;grid.Controls.Add(startup,0,4);
        LabelStyle(notice,10,Muted,false);grid.Controls.Add(notice,0,5);
        progress.Dock=DockStyle.Top;progress.Height=5;progress.Margin=new Padding(0,12,0,10);progress.Style=ProgressBarStyle.Continuous;progress.Maximum=100;grid.Controls.Add(progress,0,6);
        var buttons=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};grid.Controls.Add(buttons,0,7);
        foreach(var b in new[]{next,back}){b.AutoSize=true;b.Padding=new Padding(15,5,15,5);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;buttons.Controls.Add(b);}
        next.BackColor=Removing?Amber:Teal;next.ForeColor=Bg;back.BackColor=Card;back.ForeColor=Ink;
        AcceptButton=next;
        next.Click+=async delegate {await Advance();};
        back.Click+=delegate{OnBack();};
        FormClosing+=OnClosing;
        startup.CheckedChanged+=delegate{SetupLog.Write("\""+startup.Text+"\" "+(startup.Checked?"checked":"unchecked"));};
        foreach(Label watched in new[]{stage,heading,detail,notice}){var label=watched;label.TextChanged+=delegate{SetupLog.Write("shown: "+label.Text);};}
        ticker.Interval=150;ticker.Tick+=delegate{Pump();};
        Shown+=delegate{
            int on=1;DwmSetWindowAttribute(Handle,20,ref on,4);
            Activate();
            if(options.Unattended)BeginInvoke(new Action(RunUnattended));
        };
        ShowOverview();
    }

    void ShowOverview(){
        page=0;
        stage.Text="01   /   OVERVIEW";heading.Text=Removing?"Remove the Windows services":"Set up your Windows services";
        detail.Text=Removing?"Remove the primary service, Jobs host, XT shortcuts and packaged program files.\n\nDownloaded files, installation identities and the Jobs journal stay on this PC.":"Install the primary service, Torrenter Jobs and the XT tray companion.\n\nServices stay stopped after installation and every reboot. Choose Start Services in XT when you need them.\n\nStart menu and Desktop shortcuts are always included.";
        notice.Text=Removing?"Windows x64    \u2022    Per-machine installation":"Only the tray icon starts at sign-in. Services and downloads do not.";
        next.Text="Review";next.Enabled=true;SetRole(Role.Cancel,true);
    }

    // The second button changes its job with the page: Cancel, Abort, Try again or Open XT.
    void SetRole(Role value,bool enabled){
        role=value;
        back.Visible=value!=Role.Hidden;
        back.Text=value==Role.Abort?"Abort":value==Role.TryAgain?"Try again":value==Role.OpenXT?"Open XT":"Cancel";
        back.Enabled=enabled && back.Visible;
        CancelButton=value==Role.Cancel?back:null;
    }

    static void OpenTray(){
        // Launch only from the original unelevated wizard, never its UAC helper.
        // No lifecycle command is sent: TrayContext starts with status polling.
        Process.Start(new ProcessStartInfo(Path.Combine(Ownership.Program,"Tray","Tlachihuani.Tray.exe")){UseShellExecute=true});
    }

    async Task Advance(){
        SetupLog.Write("button clicked: \""+next.Text+"\" (page "+page+", busy "+busy+")");
        if(busy)return;
        if(page==2){Close();return;}
        if(page==0){ShowReview();return;}
        await ApplyAsync();
    }

    void OnBack(){
        SetupLog.Write("button clicked: \""+back.Text+"\" (page "+page+", busy "+busy+")");
        switch(role){
        case Role.Abort: RequestAbort(); return;
        case Role.TryAgain: ShowReview(); return;
        case Role.OpenXT:
            try{ OpenTray(); }
            catch(Exception ex){ MessageBox.Show(this,ex.Message,"Open XT",MessageBoxButtons.OK,MessageBoxIcon.Error); return; }
            Close(); return;
        default:
            if(!busy)Close();
            return;
        }
    }

    void OnClosing(object sender,FormClosingEventArgs e){
        if(busy){ e.Cancel=true; notice.Text="Setup is still working. To stop it and undo every change, choose Abort."; }
        SetupLog.Write("window closing ("+e.CloseReason+(e.Cancel?", refused while busy":"")+")");
    }

    void ShowReview(){
        page=1;startup.Visible=false;progress.Value=0;
        stage.Text="02   /   REVIEW";heading.Text=Removing?"Review removal":"Review installation";
        string text="Location\n"+Ownership.Program+"\n\nWindows operator\n"+WindowsIdentity.GetCurrent().Name;
        if(!Removing)text+="\n\nXT at sign-in: "+(startup.Checked?"Yes, for all users":"No")+"\nStart menu and Desktop shortcuts: Yes\nServices after setup / reboot: Stopped (Manual)";
        text+="\n\nOne Windows Installer transaction: if anything fails, or you choose Abort, every change is undone.";
        detail.Text=text;
        try{
            Checks.Preflight(Removing,op);
            Checks.EnsureSpace(Removing);
            notice.Text="Windows will request administrator access when you continue.";
            next.Text=Verb;next.Enabled=true;AcceptButton=next;SetRole(Role.Cancel,true);
        }catch(Exception ex){
            SetupLog.Warn("review found a problem: "+ex.Message);
            ShowOutcome(Explain.Refused(ex is InvalidOperationException?ex.Message:Explain.CheckFailed(ex.Message),Removing),"02   /   ACTION REQUIRED");
        }
    }

    async Task ApplyAsync(){
        busy=true;abortAsked=false;lastSeq=-1;
        next.Enabled=false;next.Text=Removing?"Removing\u2026":"Installing\u2026";SetRole(Role.Abort,false);
        progress.Value=0;
        stage.Text="03   /   APPLY";heading.Text=Removing?"Removing components\u2026":"Installing components\u2026";
        detail.Text=Removing
            ? "Setup closes installed applications first. Windows Installer then removes the installation in one transaction. Abort restores installation changes, but does not restart applications that exited."
            : "Windows Installer applies every change in one transaction. If anything fails, or you choose Abort, it undoes all of them and this PC stays exactly as it was.";
        notice.Text="Asking Windows for administrator access\u2026";
        string stamp=Guid.NewGuid().ToString("N");
        var result=new RunResult{Removing=Removing,Log=Transaction.LogPath(stamp),TrayAtSignIn=startup.Checked,WasInstalled=Checks.SafeManaged()};
        identitiesBefore=Checks.ExistingIdentities();
        try{
            try{
                channel=SetupChannel.Create(stamp);
                channel.WizardPid=Process.GetCurrentProcess().Id;
                if(options.PauseAt!=null)channel.PauseAt=options.PauseAt;
            }catch(Exception ex){
                channel=null;
                SetupLog.Warn("progress channel unavailable ("+ex.Message+"): Abort and live progress are off for this run");
            }
            ticker.Start();
            var start=new ProcessStartInfo(Application.ExecutablePath,"--apply "+op+" "+stamp+" "+(startup.Checked?"1":"0")){UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory};
            SetupLog.Write("asking Windows for administrator access: "+start.FileName+" "+start.Arguments+"; Windows Installer log "+result.Log);
            Process child=null;
            try{ child=Process.Start(start); }
            catch(System.ComponentModel.Win32Exception ex){
                if(ex.NativeErrorCode!=1223)throw;
                result.Declined=true;
                SetupLog.Write("administrator permission was not given");
            }
            if(child!=null){
                if(Removing && channel==null)result.ApplicationsExitRequested=null;
                using(child){ result.Code=await Task.Run(() => { child.WaitForExit(); return child.ExitCode; }); }
                SetupLog.Write("administrator helper finished with "+result.Code+"; product installed now: "+Checks.SafeManaged());
            }else if(!result.Declined){
                result.HelperLost=true;result.Cause="Windows did not start the administrator helper.";
            }
        }catch(Exception ex){
            SetupLog.Error("the administrator helper could not run: "+ex);
            result.HelperLost=true;result.Cause=ex.Message;
        }
        ticker.Stop();
        if(channel!=null && !result.Declined){
            result.ApplicationsExitRequested=channel.ApplicationsExitRequested;
            result.Note=channel.Note;
        }
        if(channel!=null && !result.Declined && !result.HelperLost){
            Pump();
            int phase=channel.Phase;
            if(Phase.Final(phase)){ result.Phase=phase;result.Cause=channel.Cause;result.Note=channel.Note;result.Code=channel.Result; }
            else result.HelperLost=true;
        }
        result.AbortRequested=abortAsked;
        notice.Text="Checking this PC\u2026";
        Outcome outcome=await Task.Run(() => Conclude(result));
        if(channel!=null){ channel.Dispose();channel=null; }
        ShowOutcome(outcome,"04   /   RESULT");
    }

    // Look at the PC itself before reporting: the expected end state is checked, not assumed.
    Outcome Conclude(RunResult r){
        try{
            if(!r.Declined){
                if(r.HelperLost)Checks.WaitForWindowsInstaller(600,Status);
                r.InstalledAfter=Checks.SafeManaged();
                int phase=r.Phase>=Phase.DoneSuccess?r.Phase:Explain.PhaseFromCode(r.Code);
                bool finished=!r.HelperLost && (phase==Phase.DoneSuccess || phase==Phase.DoneRestart);
                bool expectInstalled=r.HelperLost?r.InstalledAfter==true:(finished?!Removing:r.WasInstalled);
                bool restart=r.Code==3010 || phase==Phase.DoneRestart;
                r.Leftovers=Checks.Leftovers(expectInstalled,Removing,identitiesBefore,restart);
            }
        }catch(Exception ex){
            SetupLog.Warn("could not check the result on this PC: "+ex.Message);
            r.Leftovers.Add("Setup could not check the result on this PC: "+ex.Message);
        }
        SetupLog.Write("this PC after the run: "+(r.Leftovers.Count==0?"as expected":String.Join(" | ",r.Leftovers.ToArray())));
        return Explain.Describe(r);
    }
    void Status(string text){
        try{ BeginInvoke(new Action(() => { notice.Text=text; })); }catch(Exception){}
    }

    void ShowOutcome(Outcome o,string stageText){
        busy=false;page=2;ticker.Stop();
        stage.Text=stageText;progress.Value=o.Success?100:0;
        heading.Text=o.Heading;detail.Text=o.Detail;notice.Text=o.Notice;
        exitCode=o.ExitCode;
        bool elevated=Checks.IsAdministrator();
        installedSuccessfully=o.Success && !Removing && !o.Restart;
        if(installedSuccessfully && !options.Unattended){
            if(!elevated){
                try{OpenTray();}
                catch(Exception ex){detail.Text+="\n\nXT could not open: "+ex.Message+" Use the Desktop shortcut to retry.";}
            }else detail.Text+="\n\nThis wizard is elevated. Open XT from your normal Desktop session.";
        }
        if(installedSuccessfully && !elevated && !options.Unattended)SetRole(Role.OpenXT,true);
        else if(o.Retry)SetRole(Role.TryAgain,true);
        else SetRole(Role.Hidden,false);
        next.Text="Finish";next.Enabled=true;AcceptButton=next;
        SetupLog.Write("result: "+o.Heading+" (exit code "+o.ExitCode+")");
    }

    // Live progress from the administrator helper, several times a second.
    void Pump(){
        if(channel==null)return;
        try{
            channel.Beat();
            int seq=channel.Sequence;
            if(seq==lastSeq || !busy)return;
            lastSeq=seq;
            int phase=channel.Phase;
            progress.Value=Math.Max(0,Math.Min(100,channel.Permille/10));
            if(phase==Phase.Undoing){
                heading.Text=Removing?"Putting everything back\u2026":"Undoing changes\u2026";
                detail.Text=Removing
                    ? "Windows Installer is undoing its installation changes. Applications that exited remain stopped."
                    : "Windows Installer is undoing every change it made, so this PC ends up exactly as it was before.";
            }else if(phase==Phase.Checking)heading.Text="Checking this PC\u2026";
            else if(phase==Phase.Preparing || phase==Phase.Applying)heading.Text=abortAsked?"Stopping\u2026":(Removing?"Removing components\u2026":"Installing components\u2026");
            string action=channel.Action;
            if(action.Length>0)notice.Text=action+(channel.Paused?"   \u2022   paused here for a test: choose Abort":"");
            if(role==Role.Abort)back.Enabled=!abortAsked && channel.CancelAllowed && phase!=Phase.Undoing && !Phase.Final(phase);
        }catch(Exception ex){ SetupLog.Warn("progress channel: "+ex.Message); }
    }

    void RequestAbort(){
        if(!busy || abortAsked || channel==null)return;
        if(!options.Unattended){
            var answer=MessageBox.Show(this,Removing
                ? "Stop now and undo installation changes?\n\nApplications that exited remain stopped; rollback does not restart them."
                : "Stop now and undo every change?\n\nWindows Installer puts everything back, so this PC stays exactly as it was before you started.",
                "Abort "+Product.Name+" setup",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2);
            SetupLog.Write("Abort confirmation answered: "+answer);
            if(answer!=DialogResult.Yes || !busy)return;
        }
        abortAsked=true;
        channel.AbortRequested=true;
        back.Enabled=false;
        heading.Text="Stopping\u2026";
        detail.Text="Abort was chosen. Windows Installer stops at its next step and undoes every change it made.";
        SetupLog.Write("Abort chosen: the administrator helper stops and undoes everything");
    }

    async void RunUnattended(){
        try{
            SetupLog.Write("unattended: review");
            await Advance();
            if(page==1 && next.Enabled && next.Text==Verb){ SetupLog.Write("unattended: "+Verb.ToLowerInvariant()); await Advance(); }
        }catch(Exception ex){ SetupLog.Error("unattended run failed: "+ex); exitCode=Explain.ExitUnexpected; }
        SetupLog.Write("unattended: closing in "+options.Hold+" seconds with exit code "+exitCode);
        var close=new Timer{Interval=Math.Max(1,options.Hold*1000)};
        close.Tick+=delegate{ close.Stop(); close.Dispose(); Close(); };
        close.Start();
    }

    // Load Windows DLLs from System32 only, never from this program's own folder (a
    // download folder can hold anything, and this program asks for administrator
    // rights). Keep no folder busy: the uninstaller's own folder must be removable.
    static void Harden(){
        try{ SetDefaultDllDirectories(0x800); }catch(Exception){}
        try{ Directory.SetCurrentDirectory(Environment.SystemDirectory); }catch(Exception){}
    }

    // The installed image cannot remove itself. Interactive removal runs a verified
    // private copy outside the installation and user profiles. Unattended callers
    // retain their existing final-exit-code contract; they should use the external
    // uninstaller or the registered MSI command for removal without a loaded image.
    static bool Relocate(string[] arguments){
        string me=Path.GetFullPath(Application.ExecutablePath);
        if(!SetupRelocation.Within(me,Ownership.Program))return false;
        string folder=null;
        try{
            folder=SetupRelocation.CreatePrivateFolder();
            string copy=Path.Combine(folder,"Uninstaller.exe");
            File.Copy(me,copy);
            if(!SetupRelocation.SameFile(me,copy))throw new IOException("The setup copy differs from the installed uninstaller.");
            var words=new List<string>();
            foreach(string argument in arguments)words.Add(SetupRelocation.QuoteArgument(argument));
            words.Add("--relocated");words.Add(SetupRelocation.QuoteArgument(me));
            AllowSetForegroundWindow(-1);
            using(Process.Start(new ProcessStartInfo(copy,String.Join(" ",words.ToArray())){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory})){}
            SetupLog.Write("Started the verified uninstaller copy outside the installation: "+copy);
            return true;
        }catch(Exception ex){
            if(folder!=null)SetupRelocation.DeleteCopy(folder);
            throw new InvalidOperationException("Setup could not prepare its private working copy. Nothing has been removed. "+ex.Message,ex);
        }
    }

    internal static void ScheduleCleanup(){
        try{
            string image=Path.GetFullPath(Application.ExecutablePath);
            string folder=Path.GetDirectoryName(image);
            if(!SetupRelocation.IsCopyFolder(folder)||!String.Equals(Path.GetFileName(image),"Uninstaller.exe",StringComparison.OrdinalIgnoreCase))return;
            using(var self=Process.GetCurrentProcess()){
                string script=SetupRelocation.CleanupScript(folder,self.Id,self.StartTime.ToUniversalTime().Ticks);
                string encoded=Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
                string powershell=Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe");
                var start=new ProcessStartInfo(powershell,"-NoLogo -NoProfile -NonInteractive -EncodedCommand "+encoded){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Environment.SystemDirectory};
                using(Process.Start(start)){}
            }
            SetupLog.Write("Scheduled removal of the verified setup copy: "+folder);
        }catch(Exception ex){SetupLog.Warn("Could not arrange setup-copy cleanup: "+ex.Message);}
    }

    [STAThread] static int Main(string[] args){
        Harden();
        SetupLog.Write((Removing?"Uninstaller":"Installer")+" "+Version+" started: "+String.Join(" ",args)+" (Windows user "+WindowsIdentity.GetCurrent().Name+(Checks.IsAdministrator()?", administrator":"")+")");
        if(args.Length==4 && args[0]=="--apply"){
            try{ return Transaction.Apply(Removing,args[1],args[2],args[3]); }
            catch(Exception e){ SetupLog.Error("administrator helper failed: "+e); return 1603; }
        }
        try{
            var parsed=Options.Parse(args);
            if(parsed==null){ SetupLog.Warn("unknown command line: "+String.Join(" ",args)); return 87; }
            options=parsed;
#if REMOVE
            if(options.Relocated==null && !options.Unattended && Relocate(args))return 0;
#endif
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            var wizard=new Wizard();
            Application.Run(wizard);
            return wizard.exitCode;
        }catch(Exception e){
            SetupLog.Error("setup failed: "+e);
            if(!options.Unattended)MessageBox.Show("Setup stopped because of an internal error: "+e.Message+"\n\nIf Windows Installer was working, it completes or undoes its transaction on its own. Details are in Tlachihuani.log.",Product.Name+" setup",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return Explain.ExitUnexpected;
        }finally{
            if(options.Relocated!=null)ScheduleCleanup();
        }
    }
}
