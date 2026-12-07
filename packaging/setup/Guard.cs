using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Diagnostics;
internal static class Guard {
    [DllImport("msi.dll",CharSet=CharSet.Unicode)] static extern int MsiQueryProductState(string product);
    static int Main(string[] args){
        try{
            SetupLog.Write("installer action started: "+String.Join(" ",args)+" (as "+System.Security.Principal.WindowsIdentity.GetCurrent().Name+")");
            string mode=args.Length>0?args[0]:"";
            if(mode=="state" && (args.Length==2 || args.Length==3)) Ownership.Provision(args[1],args.Length==3?args[2]:null);
            // Rollback and commit actions of the identity journal (Return="ignore" in the package).
            else if((mode=="undo-state" || mode=="forget-state") && args.Length<=2){
                string stamp=args.Length==2?args[1]:null;
                if(mode=="undo-state") Ownership.UndoProvision(stamp); else Ownership.ForgetProvision(stamp);
            }
            else if(args.Length==3 && (mode=="install"||mode=="repair"||mode=="remove")){
                if(!String.Equals(Ownership.Program,Path.GetFullPath(args[2]).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Unexpected install root.");
                // Windows Installer selects the action from its own Installed/REMOVE
                // state. A deferred LocalSystem process cannot infer that transaction
                // state by querying its own interactive user's product registration.
                // Recheck inside MSI as well: a resident may have started after the
                // wizard's shutdown, or removal may come from Windows Installed apps.
                // Product registration is being unpublished here; verify the
                // protected discovery component and existing ownership instead.
                if(mode=="remove")InstalledResidents.StopDuringRemoval(Ownership.Program);
                else Ownership.Inspect(false,mode!="install",args[1]);
            }else{SetupLog.Warn("installer action refused: unknown arguments");return 87;}
            SetupLog.Write("installer action finished: "+args[0]);
            return 0;
        }catch(Exception ex){
            SetupLog.Error("installer action failed: "+ex);
            string message=Product.Name+" setup: "+ex.Message;
            try{File.WriteAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Logs",
                Product.Name+"-identity-"+Guid.NewGuid().ToString("N")+".log"),message);}
            catch(IOException){}catch(UnauthorizedAccessException){}
            Console.Error.WriteLine(message);return 1;
        }
    }
}
