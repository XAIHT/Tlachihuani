using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;

// What setup tells a person. Every result says what happened, why, the state of
// this PC afterwards (checked on the PC, never assumed) and what to do next.
// A number only ever follows a sentence as a reference; it never replaces one.
internal sealed class Outcome {
    internal string Heading="", Detail="", Notice="";
    internal int ExitCode;
    internal bool Success, Restart, Retry;
}

// Everything the window learned about one run, collected for Explain.Describe.
internal sealed class RunResult {
    internal bool Removing, Declined, HelperLost, AbortRequested, WasInstalled, TrayAtSignIn;
    // null means the helper ran without a readable progress channel.
    internal bool? ApplicationsExitRequested=false;
    internal int Phase=-1;          // final phase reported by the administrator helper; -1 if none
    internal int Code;              // Windows Installer result, or the helper's exit code
    internal string Cause="", Note="", Log="";
    internal bool? InstalledAfter;
    internal List<string> Leftovers=new List<string>();
}

internal static class Explain {
    // Exit codes of the wizards (documented in README.md). 3010 keeps Windows'
    // own meaning: finished, and a restart completes it.
    internal const int ExitDone=0, ExitRefused=1, ExitUndone=2, ExitAborted=3, ExitUnexpected=4, ExitRestart=3010;
    internal const string BusyReason="Another program is installing or updating software right now (often Windows Update), and Windows runs only one installation at a time.";

    static string What(bool removing){ return removing?"removal":"installation"; }
    static string Unchanged(bool removing){
        return removing ? Product.Name+" is still installed, exactly as it was before."
                        : "This PC is exactly as it was before: "+Product.Name+" is not installed.";
    }
    static bool ApplicationShutdownMayHaveChanged(RunResult r){return r.Removing && r.ApplicationsExitRequested!=false;}
    static string Unchanged(RunResult r){
        return ApplicationShutdownMayHaveChanged(r)
            ? Product.Name+" is still installed. Its installed files and configuration were preserved."
            : Unchanged(r.Removing);
    }
    internal static string ApplicationShutdownNote(RunResult r){
        if(!ApplicationShutdownMayHaveChanged(r))return "";
        return r.ApplicationsExitRequested==true
            ? "Setup asked running applications to exit before removal. Applications that exited remain stopped; undoing installation changes does not restart them."
            : "Setup could not confirm whether running applications were asked to exit. Applications that exited remain stopped; undoing installation changes does not restart them.";
    }
    static string LogLine(string log){ return String.IsNullOrEmpty(log)?"":"Windows Installer log: "+log; }
    static string Join(string first,string second){
        if(String.IsNullOrEmpty(first))return second??"";
        if(String.IsNullOrEmpty(second))return first;
        return first+"  "+second;
    }

    internal static Outcome Refused(string why,bool removing){
        return new Outcome{Heading="Setup cannot continue yet",
            Detail=why+"\n\nNothing was changed on this PC.",
            Notice="Fix the problem described above, then choose Try again.",
            ExitCode=ExitRefused,Retry=true};
    }
    internal static string CheckFailed(string message){
        return "Setup could not finish checking this PC: "+message;
    }

    internal static string Size(long bytes){
        if(bytes>=1073741824L)return (bytes/1073741824.0).ToString("0.0",CultureInfo.InvariantCulture)+" GB";
        return Math.Max(1L,(long)Math.Ceiling(bytes/1048576.0)).ToString(CultureInfo.InvariantCulture)+" MB";
    }
    internal static string Space(string root,long need,long free){
        string drive=root.TrimEnd('\\');
        return "There is not enough free space on drive "+drive+". Setup needs about "+Size(need)+" there, and "+Size(Math.Max(0,free))
              +" is free. Free up at least "+Size(Math.Max(1,need-free))+" (for example, empty the Recycle Bin or remove files you no longer need), then choose Try again.";
    }

    // Windows' own description of a code, for the rare code this file does not explain itself.
    internal static string SystemText(int code){
        try{
            string text=new Win32Exception(code).Message;
            if(!String.IsNullOrWhiteSpace(text) && text.IndexOf("nknown error",StringComparison.OrdinalIgnoreCase)<0)return text.Trim().TrimEnd('.')+".";
        }catch(Exception){}
        return "Windows did not include a description for it.";
    }

    // Why it happened, in words.
    internal static string Reason(int code,bool removing){
        switch(code){
        case 0: case 3010: return "Windows Installer finished the "+What(removing)+".";
        case 2: return "Setup's safety checks refused to continue before anything was changed.";
        case 5: return "Windows refused administrator access to setup.";
        case 87: case 1639: return "Setup passed instructions that Windows Installer did not accept. This is a defect in setup itself.";
        case 112: return "The disk filled up while Windows Installer was working.";
        case 1223: return "Administrator permission was not given.";
        case 1601: case 1631: return "The Windows Installer service could not be started.";
        case 1602: return "The "+What(removing)+" was cancelled.";
        case 1603: return "Windows Installer hit a problem it could not get past.";
        case 1604: return "An earlier installation was interrupted, and Windows is still waiting to finish or undo it.";
        case 1605: return Product.Name+" is not installed on this PC, so there is nothing to remove.";
        case 1610: return "The Windows Installer settings on this PC are damaged.";
        case 1613: return "This package needs a newer version of Windows Installer than this PC has.";
        case 1618: return BusyReason;
        case 1619: case 1620: return "The installation package inside this program could not be opened, or it is damaged.";
        case 1622: return "Windows could not write the installation log.";
        case 1625: case 1643: case 1644: return "A Windows policy on this PC does not allow this installation.";
        case 1632: return "Windows Installer's temporary folder is full or cannot be written.";
        case 1633: return "This package is for 64-bit Windows, and this PC cannot run it.";
        case 1638: return "A different version of "+Product.Name+" is already installed.";
        case 1640: case 1645: case 1650: return "This PC does not allow installations from a remote session.";
        default: return "Windows Installer stopped with an error: "+SystemText(code)+" (code "+code.ToString(CultureInfo.InvariantCulture)+")";
        }
    }

    // What the person can do about it.
    internal static string Advice(int code){
        switch(code){
        case 112: case 1622: case 1632: return "Free some disk space, then choose Try again.";
        case 1601: case 1631: return "Restart Windows, then choose Try again.";
        case 1604: return "Restart Windows so it can finish the earlier installation, then choose Try again.";
        case 1618: return "Wait until the other installation finishes (usually a few minutes), then choose Try again.";
        case 1619: case 1620: return "Download the release again, check its SHA-256, and run the new copy.";
        case 1625: case 1643: case 1644: return "Ask the person who manages this PC to allow the installation.";
        case 1633: return "Use a 64-bit Windows 11 PC.";
        case 1638: return "Remove the installed version first (Settings, Apps, Installed apps), then run this setup again.";
        case 1640: case 1645: case 1650: return "Run setup while signed in at the PC itself.";
        default: return "Read the installation log to see the step that failed, then choose Try again.";
        }
    }

    // The cause of a failure: our words first, then what Windows Installer itself reported.
    internal static string Cause(int code,string reported,bool removing){
        string why=Reason(code,removing);
        if(!String.IsNullOrWhiteSpace(reported))why+="\n\nWindows Installer reported: "+reported.Trim();
        return why;
    }

    // Result of a run without a progress channel: only the helper's exit code is known.
    internal static int PhaseFromCode(int code){
        switch(code){
        case 0: return Phase.DoneSuccess;
        case 3010: return Phase.DoneRestart;
        case 1602: return Phase.DoneAborted;
        case 1618: return Phase.DoneBusy;
        case 2: return Phase.DoneRefused;
        default: return Phase.DoneFailed;
        }
    }

    internal static Outcome Describe(RunResult r){
        bool removing=r.Removing;
        string leftovers=r.Leftovers.Count==0?"":"\n\nA check of this PC afterwards found:\n\u2022 "+String.Join("\n\u2022 ",r.Leftovers.ToArray());
        string note=Join(r.Note,ApplicationShutdownNote(r));
        string notes=String.IsNullOrEmpty(note)?"":"\n\n"+note;
        bool activityChanged=ApplicationShutdownMayHaveChanged(r);
        if(r.Declined){
            return new Outcome{Heading="Administrator permission was not given",
                Detail="Windows asked for administrator permission, and the answer was No (or the request was closed), so setup did not start.\n\nNothing was changed on this PC.",
                Notice="To continue, choose Try again and answer Yes when Windows asks.",
                ExitCode=ExitRefused,Retry=true};
        }
        if(r.HelperLost)return Lost(r,leftovers);
        int phase=r.Phase>=Phase.DoneSuccess?r.Phase:PhaseFromCode(r.Code);
        switch(phase){
        case Phase.DoneRefused:
            string refusal=String.IsNullOrEmpty(r.Cause)
                ? (activityChanged?"Setup stopped before changing installed files.":Reason(2,removing))+" The reason is in the setup log, Tlachihuani.log."
                : r.Cause;
            var refused=Refused(refusal,removing);
            if(activityChanged)refused.Detail=refusal+"\n\nNo installed files were changed.";
            refused.Detail+=notes;
            return refused;
        case Phase.DoneBusy:
            return new Outcome{Heading="Windows is busy with another installation",
                Detail=BusyReason+" Windows Installer did not start.\n\n"+(activityChanged?"No installed files were changed.":"Nothing was changed on this PC.")+notes,
                Notice=Advice(1618),ExitCode=ExitRefused,Retry=true};
        case Phase.DoneSuccess: case Phase.DoneRestart:
            if(leftovers.Length>0){
                return new Outcome{Heading="Setup finished, but the result could not be confirmed",
                    Detail="Windows Installer reported that the "+What(removing)+" finished."+leftovers+notes,
                    Notice=Join("Keep this text and the log for support.",LogLine(r.Log)),ExitCode=ExitUnexpected};
            }
            return Success(r,notes);
        case Phase.DoneAborted:
            if(leftovers.Length>0){
                return new Outcome{Heading=(removing?"Removal":"Setup")+" was stopped, but not everything was put back",
                    Detail="You chose Abort, and Windows Installer undid its changes."+leftovers+notes,
                    Notice=Join("Keep this text and the log for support.",LogLine(r.Log)),ExitCode=ExitUnexpected};
            }
            return new Outcome{Heading=activityChanged?"Removal was stopped; installation changes were undone":removing?"Removal was stopped, and everything was put back":"Setup was stopped, and everything was undone",
                Detail="You chose Abort. Windows Installer undid every change it had made.\n\n"+Unchanged(r)+notes,
                Notice=Join("Choose Try again to start over, or Finish to close.",LogLine(r.Log)),ExitCode=ExitAborted,Retry=true};
        default:
            string cause=String.IsNullOrEmpty(r.Cause)?Cause(r.Code,null,removing):r.Cause;
            if(leftovers.Length>0){
                return new Outcome{Heading=(removing?"Removal":"Setup")+" could not finish, and some changes remain",
                    Detail=cause+leftovers+notes,
                    Notice=Join("Keep this text and the log for support.",LogLine(r.Log)),ExitCode=ExitUnexpected};
            }
            return new Outcome{Heading=activityChanged?"Removal could not finish; installation changes were undone":removing?"Removal could not finish, so it put everything back":"Setup could not finish, so it undid everything",
                Detail=cause+"\n\nWindows Installer undid every change it had made. "+Unchanged(r)+notes,
                Notice=Join("What to do: "+Advice(r.Code),LogLine(r.Log)),ExitCode=ExitUndone,Retry=true};
        }
    }

    static Outcome Success(RunResult r,string notes){
        bool restart=r.Code==3010 || r.Phase==Phase.DoneRestart;
        var o=new Outcome{Success=true,Restart=restart,ExitCode=restart?ExitRestart:ExitDone};
        if(r.Removing){
            o.Heading="Removal complete";
            o.Detail="The services and packaged files have been removed. Your downloads and job history were preserved."+notes;
            o.Notice=restart?"Restart Windows to finish: a file that was still in use is removed during the restart.":LogLine(r.Log);
        }else{
            o.Heading="Installation complete";
            o.Detail="Both services are stopped. Right-click the gray XT icon and choose Start Services when you need them.\n\nReopen XT any time from Start or your Desktop.\n\n"
                +(r.TrayAtSignIn?"XT will appear at Windows sign-in; services remain stopped after reboot.":"Automatic XT startup is off. Open XT yourself after signing in.")+notes;
            o.Notice=restart?"Restart Windows to finish.":"Installation log: "+r.Log;
        }
        return o;
    }

    // The administrator helper ended without a final report (killed, crashed or never
    // started). Windows Installer completes or undoes a transaction on its own; the
    // window waited for it and then checked which of the two happened.
    static Outcome Lost(RunResult r,string leftovers){
        bool removing=r.Removing;
        string note=Join(r.Note,ApplicationShutdownNote(r));
        string notes=String.IsNullOrEmpty(note)?"":"\n\n"+note;
        string first="The administrator part of setup stopped before it could report back (for example, it was ended in Task Manager)."
            +(String.IsNullOrEmpty(r.Cause)?"":" Detail: "+r.Cause.Trim())
            +" Windows Installer protects this PC on its own: it either completes its transaction or undoes it completely. Setup waited for it and then checked this PC.";
        if(leftovers.Length>0){
            return new Outcome{Heading="Setup stopped unexpectedly and needs attention",Detail=first+leftovers+notes,
                Notice=Join("Keep this text and the log for support.",LogLine(r.Log)),ExitCode=ExitUnexpected};
        }
        bool installed=r.InstalledAfter==true;
        if(installed==r.WasInstalled){
            return new Outcome{Heading="Setup stopped unexpectedly, and nothing was left half-done",
                Detail=first+"\n\nResult: Windows undid the unfinished "+What(removing)+". "+Unchanged(r)+notes,
                Notice=Join("Choose Try again to start over.",LogLine(r.Log)),ExitCode=ExitUndone,Retry=true};
        }
        return new Outcome{Heading=removing?"Setup stopped unexpectedly, but the removal was completed":"Setup stopped unexpectedly, but the installation was completed",
            Detail=first+"\n\nResult: Windows had already finished the "+What(removing)+": "+Product.Name+(removing?" is removed.":" is installed.")+notes,
            Notice=LogLine(r.Log),ExitCode=ExitDone,Success=true};
    }
}
