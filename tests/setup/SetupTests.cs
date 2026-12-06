using System;
using System.Collections.Generic;
using System.Globalization;

// Unit checks for the setup wizards: the words for every result, and how they read
// Windows Installer's messages. Compiled together with the real setup sources by
// Run-SetupUnitTests.ps1 (once as Installer.exe, once as Uninstaller.exe).
internal static class SetupTests {
    static int passed, failed;
    static void Check(bool ok,string name){
        if(ok){ passed++; Console.WriteLine("PASS  "+name); }
        else{ failed++; Console.WriteLine("FAIL  "+name); }
    }
    // A sentence a person can read: words first, never a bare number, never "unknown".
    static bool Sentence(string s){
        if(String.IsNullOrWhiteSpace(s))return false;
        string t=s.Trim();
        if(!Char.IsLetter(t[0]) || t.IndexOf(' ')<0)return false;
        if(t.IndexOf("unknown",StringComparison.OrdinalIgnoreCase)>=0)return false;
        long number;
        return !long.TryParse(t,NumberStyles.Any,CultureInfo.InvariantCulture,out number);
    }
    static int Main(){
        Reasons(); Outcomes(); Progress(); Items(); Bar(); Recorded(); Messages(); Space(); OptionsParsing();
        Console.WriteLine();
        Console.WriteLine(passed+" passed, "+failed+" failed");
        return failed==0?0:1;
    }

    static readonly int[] Codes={0,2,5,13,87,112,1223,1601,1602,1603,1604,1605,1610,1613,1618,1619,1620,1622,1625,1627,1631,1632,1633,1638,1639,1640,1643,1644,1645,1650,1709,3010,4242};
    static void Reasons(){
        foreach(int code in Codes){
            foreach(bool removing in new[]{false,true}){
                string reason=Explain.Reason(code,removing);
                Check(Sentence(reason),"reason for "+code+(removing?" (removal)":" (installation)")+" is a sentence: "+reason);
            }
            Check(Sentence(Explain.Advice(code)),"advice for "+code+" is a sentence: "+Explain.Advice(code));
        }
        Check(Explain.Reason(4242,false).Contains("code 4242"),"an unlisted code keeps its number, after the words");
        Check(Explain.Cause(1603,"Error 1920. Service failed to start.",false).Contains("Windows Installer reported: Error 1920"),"the cause carries what Windows Installer reported");
    }

    static void Outcomes(){
        var phases=new[]{Phase.DoneSuccess,Phase.DoneRestart,Phase.DoneAborted,Phase.DoneFailed,Phase.DoneRefused,Phase.DoneBusy,-1};
        foreach(bool removing in new[]{false,true}){
            foreach(int phase in phases){
                foreach(int code in new[]{0,2,1602,1603,1618,1619,3010}){
                    foreach(bool leftovers in new[]{false,true}){
                        var r=new RunResult{Removing=removing,Phase=phase,Code=code,Log=@"C:\Windows\Logs\x.log",WasInstalled=removing,InstalledAfter=removing};
                        if(leftovers)r.Leftovers.Add("The folder X is still there.");
                        var o=Explain.Describe(r);
                        string label=(removing?"removal":"installation")+", phase "+phase+", code "+code+(leftovers?", leftovers":"");
                        Check(Sentence(o.Heading) && Sentence(o.Detail),label+": heading and detail are sentences ("+o.Heading+")");
                        bool states=o.Success || o.Detail.Contains("Nothing was changed") || o.Detail.Contains("exactly as it was")
                            || o.Detail.Contains("still installed") || o.Detail.Contains("A check of this PC afterwards found");
                        Check(states,label+": says what state this PC is in");
                        if(leftovers && o.ExitCode!=Explain.ExitRefused)
                            Check(o.ExitCode==Explain.ExitUnexpected && o.Detail.Contains("still there"),label+": what was left is reported, never hidden");
                    }
                }
            }
        }
        var declined=Explain.Describe(new RunResult{Declined=true});
        Check(declined.ExitCode==Explain.ExitRefused && declined.Detail.Contains("Nothing was changed") && declined.Retry,"administrator permission refused: nothing changed, Try again offered");
        var lostUndone=Explain.Describe(new RunResult{HelperLost=true,WasInstalled=false,InstalledAfter=false});
        Check(lostUndone.ExitCode==Explain.ExitUndone && lostUndone.Heading.Contains("nothing was left half-done"),"helper ended in Task Manager, Windows undid it: reported as undone");
        var lostDone=Explain.Describe(new RunResult{HelperLost=true,WasInstalled=false,InstalledAfter=true});
        Check(lostDone.ExitCode==Explain.ExitDone && lostDone.Success,"helper ended after Windows finished: reported as finished");
        var lostLeft=new RunResult{HelperLost=true};
        lostLeft.Leftovers.Add("The Windows service X is still registered.");
        Check(Explain.Describe(lostLeft).ExitCode==Explain.ExitUnexpected,"helper ended with changes left: needs attention");
        var aborted=Explain.Describe(new RunResult{Phase=Phase.DoneAborted,Code=1602});
        Check(aborted.ExitCode==Explain.ExitAborted && aborted.Heading=="Setup was stopped, and everything was undone" && aborted.Retry,"Abort: exit code 3, the undone heading, Try again");
        var abortedRemoval=Explain.Describe(new RunResult{Removing=true,Phase=Phase.DoneAborted,Code=1602,WasInstalled=true});
        Check(abortedRemoval.Detail.Contains("still installed"),"aborted removal: still installed");
        var busy=Explain.Describe(new RunResult{Phase=Phase.DoneBusy,Code=1618});
        Check(busy.ExitCode==Explain.ExitRefused && busy.Detail.Contains("Nothing was changed"),"another installation running: nothing changed");
        var restart=Explain.Describe(new RunResult{Removing=true,Phase=Phase.DoneRestart,Code=3010});
        Check(restart.ExitCode==Explain.ExitRestart && restart.Notice.Contains("Restart Windows"),"a needed restart is said and coded 3010");
        var installed=Explain.Describe(new RunResult{Phase=Phase.DoneSuccess,Code=0,TrayAtSignIn=true});
        Check(installed.Heading=="Installation complete" && installed.ExitCode==0,"installation complete keeps its heading");
        var removed=Explain.Describe(new RunResult{Removing=true,Phase=Phase.DoneSuccess,Code=0});
        Check(removed.Heading=="Removal complete","removal complete keeps its heading");
        var refused=Explain.Refused("This program folder already exists.",false);
        Check(refused.ExitCode==Explain.ExitRefused && refused.Retry && refused.Detail.EndsWith("Nothing was changed on this PC."),"refusal: the reason, then nothing changed");
    }

    static void Progress(){
        var p=new MsiProgress();
        p.OnProgress("1: 0 2: 1000 3: 0 4: 1 ");
        Check(p.Script && !p.Executing && p.Fraction()==0,"script generation reset");
        p.OnProgress("1: 2 2: 250 ");
        Check(p.Fraction()==250,"progress report moves forward");
        p.OnProgress("1: 0 2: 300 3: 0 4: 0 ");
        Check(!p.Executing,"a reset before InstallFinalize is not the execution (costing and planning repeat the step names)");
        p.OnActionStart("Action 14:32:10: InstallFinalize. ");
        Check(!p.Executing,"InstallFinalize alone does not start the execution");
        p.OnProgress("1: 0 2: 400 3: 0 4: 0 ");
        Check(p.Executing && !p.Script && p.Fraction()==0,"the reset after InstallFinalize starts the execution");
        p.OnProgress("1: 1 2: 10 3: 1 ");
        p.OnActionData("Copying file: a.exe");
        p.OnActionData("Copying file: b.exe");
        Check(p.Fraction()==50,"each step detail adds its ticks");
        p.OnProgress("1: 3 2: 100 ");
        Check(p.Total==500 && p.Fraction()==40,"ticks added to the total");
        p.OnProgress("");
        p.OnProgress("   ");
        Check(p.Executing && !p.Script && p.Total==500 && p.Fraction()==40,"empty progress messages (sent while Windows Installer waits) leave the bar where it is");
        Check(!MsiProgress.HasType("") && !MsiProgress.HasType("2: 5 3: 1") && MsiProgress.HasType("1: 0 2: 5"),"a progress message's kind is its field 1");
        p.OnProgress("1: 2 2: 999999 ");
        Check(p.Fraction()==1000,"progress never passes 100 percent");
        p.OnProgress("1: 0 2: 500 3: 1 4: 0 ");
        Check(p.Undoing && p.Fraction()==1000,"a backward reset means undoing");
        p.OnProgress("1: 2 2: 250 ");
        Check(p.Fraction()==500,"undoing moves the bar back");
        p.OnProgress("");
        Check(p.Undoing && p.Fraction()==500,"an empty progress message while undoing leaves the bar where it is");
        var a=new MsiProgress();
        a.OnActionStart("Action 14:32:11: InstallFiles. Copying new files");
        Check(a.ActionName=="InstallFiles" && a.ActionText=="Copying new files","step start read");
        a.OnActionStart("Action 9:05:01: CreateIdentity. ");
        Check(a.ActionName=="CreateIdentity" && a.ActionText=="","step start without a description");
        Check(!a.Undoing,"an ordinary step is not undoing");
        a.OnActionStart("Action 14:32:12: Rollback. Rolling back action:");
        Check(a.Undoing,"the Rollback step means undoing");
        var c=new MsiProgress();
        c.OnCommonData("1: 2 2: 0 ");
        Check(!c.CancelAllowed,"Windows Installer hides cancel");
        c.OnCommonData("1: 2 2: 1 ");
        Check(c.CancelAllowed,"Windows Installer shows cancel");
        c.OnCommonData("1: 0 2: 1033 3: 1252 ");
        Check(c.CancelAllowed,"language data does not change cancel");
        Check(MsiProgress.Describe("InstallFiles","whatever")=="Copying program files","known step in plain words");
        Check(MsiProgress.Describe("MyCustomStep","Doing my step")=="Doing my step","other step: Windows Installer's own text");
        Check(Sentence(MsiProgress.Describe("MyCustomStep","")),"other step without text is still a sentence");
    }

    // Steps that move the bar per item (field 3 of their action info).
    static void Items(){
        var z=new MsiProgress();
        z.OnActionStart("Action 15:48:02: InstallFinalize. ");
        z.OnProgress("1: 0 2: 1000 3: 0 4: 0 ");
        z.OnActionStart("Action 15:48:02: WriteRegistryValues. Writing system registry values Key: [1], Name: [2], Value: [3]");
        z.OnProgress("1: 1 2: 100 3: 1 4: 0 ");
        z.OnProgress("1: 2 2: 0 ");
        z.OnProgress("1: 2 2: 0 ");
        Check(z.Fraction()==200,"each item reported with 0 ticks moves the bar by the item's ticks (Windows Installer sends no item messages while it applies changes)");
        z.OnActionData("Key: x");
        Check(z.Fraction()==200,"once a step's items come as 0-tick reports, an item message is not counted again");
        z.OnActionStart("Action 15:48:02: RemoveFiles. Removing files File: [1], Directory: [9]");
        z.OnProgress("1: 1 2: 100 3: 1 4: 0 ");
        z.OnActionData("File: a");
        z.OnProgress("1: 2 2: 0 ");
        Check(z.Fraction()==300,"once a step's items come as item messages, a 0-tick report is not counted again");
        z.OnActionStart("Action 15:48:02: RegisterProduct. Registering product [1]");
        z.OnProgress("1: 2 2: 0 ");
        Check(z.Fraction()==300,"a new step does not inherit the previous step's item size");
        z.OnProgress("1: 2 2: 400 3: 1 4: 0 ");
        Check(z.Fraction()==700,"a report with ticks moves the bar by those ticks");
    }

    // What the window's bar shows.
    static void Bar(){
        var d=new MsiProgress();
        d.OnProgress("1: 0 2: 100 3: 0 4: 1 ");
        d.OnProgress("1: 2 2: 100 ");
        Check(d.Display(Phase.Preparing)==150,"preparing fills the bar up to 15%");
        d.OnProgress("1: 0 2: 100 3: 0 4: 1 ");
        Check(d.Display(Phase.Preparing)==150,"a new count while preparing does not move the bar back");
        d.OnActionStart("Action 1:00:00: InstallFinalize. ");
        d.OnProgress("1: 0 2: 1000 3: 0 4: 0 ");
        Check(d.Display(Phase.Applying)==150,"applying starts at 15%");
        d.OnProgress("1: 2 2: 500 ");
        Check(d.Display(Phase.Applying)==575,"applying: 15% plus the share of the work done");
        d.OnProgress("1: 0 2: 0 3: 0 4: 0 ");
        Check(d.Display(Phase.Applying)==575,"the closing count Windows Installer starts at the end does not move the bar back");
        d.OnActionStart("Action 1:00:01: Rollback. Rolling back action:");
        Check(d.Display(Phase.Undoing)==575,"undoing starts where the bar stood");
        d.OnProgress("1: 0 2: 100 3: 1 4: 0 ");
        Check(d.Display(Phase.Undoing)==575,"the backward count starts at the same place");
        d.OnProgress("1: 2 2: 50 ");
        Check(d.Display(Phase.Undoing)==287,"undoing runs the bar back down");
        d.OnProgress("1: 2 2: 50 ");
        Check(d.Display(Phase.Undoing)==0,"everything undone: the bar is empty");
    }

    // Windows Installer's own messages while applying the changes, recorded as it installed and
    // removed a small per-user probe package on Windows 11 (internal UI none, the setup's
    // message filter). S = a step starts, P = progress.
    static readonly string[] RecordedInstall={
        "S|Action 15:48:02: InstallFinalize. ",
        "P|1: 0 2: 1113376 3: 0 4: 0 ",
        "S|Action 15:48:02: ProcessComponents. Updating component registration",
        "P|1: 1 2: 24000 3: 1 4: 0 ", "P|1: 2 2: 0 ",
        "S|Action 15:48:02: InstallFiles. Copying new files File: [1],  Directory: [9],  Size: [6]",
        "P|1: 1 2: 1 3: 0 4: 0 ", "P|1: 2 2: 300000 3: 0 4: 0 ", "P|1: 2 2: 200000 3: 0 4: 0 ",
        "S|Action 15:48:02: WriteRegistryValues. Writing system registry values Key: [1], Name: [2], Value: [3]",
        "P|1: 1 2: 13200 3: 1 4: 0 ", "P|1: 2 2: 0 ", "P|1: 2 2: 0 ", "P|1: 2 2: 0 ", "P|1: 2 2: 0 ",
        "S|Action 15:48:02: RegisterProduct. Registering product [1]",
        "P|1: 2 2: 536576 3: 1 4: 0 ",
        "S|Action 15:48:02: PublishFeatures. Publishing Product Features Feature: [1]",
        "S|Action 15:48:02: PublishProduct. Publishing product information",
        "S|Action 15:48:02: RollbackCleanup. Removing backup files File: [1]",
        "P|1: 0 2: 0 3: 0 4: 0 "};
    static readonly string[] RecordedRemoval={
        "S|Action 15:48:03: InstallFinalize. ",
        "P|1: 0 2: 601800 3: 0 4: 0 ",
        "S|Action 15:48:03: InstallInitialize. ",
        "S|Action 15:48:03: ProcessComponents. Updating component registration",
        "P|1: 1 2: 24000 3: 1 4: 0 ", "P|1: 2 2: 0 ",
        "S|Action 15:48:03: UnpublishFeatures. Unpublishing Product Features Feature: [1]",
        "S|Action 15:48:03: RemoveRegistryValues. Removing system registry values Key: [1], Name: [2]",
        "P|1: 1 2: 13200 3: 1 4: 0 ", "P|1: 2 2: 0 ", "P|1: 2 2: 0 ", "P|1: 2 2: 0 ", "P|1: 2 2: 0 ",
        "S|Action 15:48:03: RemoveFiles. Removing files File: [1], Directory: [9]",
        "P|1: 1 2: 175000 3: 1 4: 0 ", "P|1: 2 2: 0 ", "P|1: 2 2: 0 ",
        "P|1: 1 2: 175000 3: 1 4: 0 ", "P|1: 2 2: 0 ",
        "S|Action 15:48:03: PublishProduct. Publishing product information",
        "S|Action 15:48:03: RollbackCleanup. Removing backup files File: [1]",
        "P|1: 0 2: 2 3: 0 4: 0 "};
    static int Shown(MsiProgress p){ return p.Display(p.Undoing?Phase.Undoing:(p.Executing?Phase.Applying:Phase.Preparing)); }
    // Plays recorded messages: the bar after each one, and where it stood when the named step began.
    static List<int> Play(string[] messages,string mark,out int atMark){
        var p=new MsiProgress(); var bars=new List<int>(); atMark=-1;
        foreach(string m in messages){
            string text=m.Substring(2);
            if(m[0]=='S')p.OnActionStart(text); else p.OnProgress(text);
            int bar=Shown(p);
            if(m[0]=='S' && p.ActionName==mark)atMark=bar;
            bars.Add(bar);
        }
        return bars;
    }
    static bool Rising(List<int> bars){ for(int i=1;i<bars.Count;i++)if(bars[i]<bars[i-1])return false; return true; }
    static void Recorded(){
        int atRegister, atPublish;
        var install=Play(RecordedInstall,"RegisterProduct",out atRegister);
        Check(Rising(install),"recorded installation: the bar never moves back");
        Check(atRegister==590,"recorded installation: when the package is registered the bar shows the components, files and registry values (59%, got "+atRegister/10+"%)");
        Check(install[install.Count-1]==1000,"recorded installation: the bar is full at the end (got "+install[install.Count-1]/10+"%)");
        var removal=Play(RecordedRemoval,"PublishProduct",out atPublish);
        Check(Rising(removal),"recorded removal: the bar never moves back");
        Check(atPublish==1000,"recorded removal: components, registry values and files removed, the bar is full (got "+atPublish/10+"%)");
    }

    static void Messages(){
        Check(MsiProgress.ErrorNumber("Error 1722. There is a problem")==1722,"error number read");
        Check(MsiProgress.ErrorNumber("Another installation is in progress")==0,"no error number");
        Check(MsiProgress.SafeChoice(0)==1,"OK box: OK");
        Check(MsiProgress.SafeChoice(1)==2,"OK/Cancel box: Cancel");
        Check(MsiProgress.SafeChoice(2)==3,"Abort/Retry/Ignore box: Abort");
        Check(MsiProgress.SafeChoice(3)==2,"Yes/No/Cancel box: Cancel");
        Check(MsiProgress.SafeChoice(4)==7,"Yes/No box: No");
        Check(MsiProgress.SafeChoice(5)==2,"Retry/Cancel box: Cancel");
        long[] f=MsiProgress.Fields("1: 0 2: -5 3: 1 4: 1");
        Check(f[1]==0 && f[2]==-5 && f[3]==1 && f[4]==1,"message fields read");
    }

    static void Space(){
        string text=Explain.Space(@"C:\",(long)(1.5*1073741824),600L*1048576);
        Check(text.Contains("drive C:") && text.Contains("1.5 GB") && text.Contains("600 MB") && text.Contains("Try again"),"free-space message names the drive, what is needed, what is free and what to do: "+text);
        Check(Explain.Size(1)=="1 MB" && Explain.Size(1073741824L)=="1.0 GB","sizes in plain units");
    }

    static void OptionsParsing(){
        var o=Options.Parse(new string[0]);
        Check(o!=null && !o.Unattended && o.Hold==5,"no options");
        o=Options.Parse(new[]{"--unattended","--no-tray-startup","--hold","9","--pause-at","PublishProduct"});
        Check(o!=null && o.Unattended && o.NoTrayStartup && o.Hold==9 && o.PauseAt=="PublishProduct","every option");
        Check(Options.Parse(new[]{"--pause-at","bad step"})==null,"a pause step is one word");
        Check(Options.Parse(new[]{"--hold","9999"})==null,"the hold time is limited");
        Check(Options.Parse(new[]{"--frobnicate"})==null,"an unknown option is refused");
        o=Options.Parse(new[]{"--relocated",@"C:\Program Files\XAIHT\Tlachihuani\Uninstaller.exe"});
        Check(o!=null && o.Relocated.EndsWith("Uninstaller.exe"),"the temporary copy's argument");
    }
}
