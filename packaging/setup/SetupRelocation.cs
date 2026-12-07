using System;
using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

// Application-owned scratch, private to this operator. Never use profile TEMP.
// Cleanup deletes only our single known copy and then an empty directory.
internal static class SetupRelocation {
    internal static string Root {
        get {
            string sid=WindowsIdentity.GetCurrent().User.Value;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "XAIHT."+Product.Name+".Setup-"+sid);
        }
    }
    internal static bool Within(string path,string root){
        string full=Path.GetFullPath(path),home=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        return full.StartsWith(home,StringComparison.OrdinalIgnoreCase);
    }
    static void Plain(string path){
        for(var d=new DirectoryInfo(Path.GetFullPath(path));d!=null;d=d.Parent){
            try{if((File.GetAttributes(d.FullName)&FileAttributes.ReparsePoint)!=0)throw new IOException("A redirected setup path cannot be used: "+d.FullName);}
            catch(DirectoryNotFoundException){}
            catch(FileNotFoundException){}
        }
    }
    static void OutsideProfiles(string path){
        string own=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if(String.Equals(Path.GetFullPath(path),Path.GetFullPath(own),StringComparison.OrdinalIgnoreCase)||Within(path,own))
            throw new IOException("Setup scratch must be outside user profiles.");
        using(var list=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList")){
            if(list==null)return;
            string parent=Environment.ExpandEnvironmentVariables((string)list.GetValue("ProfilesDirectory",""));
            if(parent.Length>0&&(String.Equals(Path.GetFullPath(path),Path.GetFullPath(parent),StringComparison.OrdinalIgnoreCase)||Within(path,parent)))
                throw new IOException("Setup scratch must be outside user profiles.");
            foreach(string name in list.GetSubKeyNames())using(var key=list.OpenSubKey(name)){
                if(key==null)continue;
                string profile=Environment.ExpandEnvironmentVariables((string)key.GetValue("ProfileImagePath",""));
                if(profile.Length>0&&(String.Equals(Path.GetFullPath(path),Path.GetFullPath(profile),StringComparison.OrdinalIgnoreCase)||Within(path,profile)))
                    throw new IOException("Setup scratch must be outside user profiles.");
            }
        }
    }
    static DirectorySecurity PrivateAcl(){
        var acl=new DirectorySecurity();
        acl.SetAccessRuleProtection(true,false);
        var user=WindowsIdentity.GetCurrent().User;
        acl.SetOwner(user);
        foreach(var sid in new[]{user,new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null)})
            acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
        return acl;
    }
    static void VerifyPrivate(string path){
        Plain(path);
        var acl=Directory.GetAccessControl(path);
        var user=WindowsIdentity.GetCurrent().User;
        if(!user.Equals(acl.GetOwner(typeof(SecurityIdentifier))))throw new IOException("The setup scratch folder has a different owner.");
        foreach(FileSystemAccessRule rule in acl.GetAccessRules(true,true,typeof(SecurityIdentifier))){
            if(rule.AccessControlType!=AccessControlType.Allow)continue;
            var sid=(SecurityIdentifier)rule.IdentityReference;
            bool trusted=sid.Equals(user)||sid.IsWellKnown(WellKnownSidType.LocalSystemSid)||sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid);
            var writing=FileSystemRights.Write|FileSystemRights.Delete|FileSystemRights.DeleteSubdirectoriesAndFiles|FileSystemRights.ChangePermissions|FileSystemRights.TakeOwnership;
            if(!trusted&&(rule.FileSystemRights&writing)!=0)throw new IOException("The setup scratch folder is writable by another account.");
        }
    }
    internal static string CreatePrivateFolder(){
        string root=Root;
        OutsideProfiles(root);Plain(root);
        Directory.CreateDirectory(root,PrivateAcl());
        VerifyPrivate(root);
        string folder=Path.Combine(root,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder,PrivateAcl());
        VerifyPrivate(folder);
        return folder;
    }
    internal static bool IsCopyFolder(string folder){
        if(String.IsNullOrWhiteSpace(folder))return false;
        string full=Path.GetFullPath(folder);
        Guid id;
        if(!String.Equals(Path.GetDirectoryName(full),Path.GetFullPath(Root),StringComparison.OrdinalIgnoreCase)||
            !Guid.TryParseExact(Path.GetFileName(full),"N",out id))return false;
        OutsideProfiles(full);VerifyPrivate(Root);VerifyPrivate(full);
        return true;
    }
    internal static bool SameFile(string a,string b){
        using(var sha=SHA256.Create()){
            byte[] x,y;
            using(var stream=File.OpenRead(a))x=sha.ComputeHash(stream);
            using(var stream=File.OpenRead(b))y=sha.ComputeHash(stream);
            if(x.Length!=y.Length)return false;
            for(int i=0;i<x.Length;i++)if(x[i]!=y[i])return false;
            return true;
        }
    }
    internal static void DeleteCopy(string folder){
        try{
            if(!IsCopyFolder(folder))return;
            string file=Path.Combine(folder,"Uninstaller.exe");
            if(File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)==0)File.Delete(file);
            Directory.Delete(folder,false);
        }catch(Exception ex){SetupLog.Warn("The private setup copy was retained: "+ex.Message);}
    }
    internal static string QuoteArgument(string value){
        var text=new StringBuilder("\"");int slashes=0;
        foreach(char c in value){
            if(c=='\\'){slashes++;continue;}
            if(c=='"'){text.Append('\\',slashes*2+1).Append(c);slashes=0;continue;}
            text.Append('\\',slashes).Append(c);slashes=0;
        }
        return text.Append('\\',slashes*2).Append('"').ToString();
    }
    static string Literal(string value){return "'"+value.Replace("'","''")+"'";}
    internal static string CleanupScript(string folder,int processId,long startedUtcTicks){
        if(!IsCopyFolder(folder)||processId<=0||startedUtcTicks<=0)throw new InvalidOperationException("The setup copy could not be verified for cleanup.");
        string full=Path.GetFullPath(folder),parent=Path.GetFullPath(Root),file=Path.Combine(full,"Uninstaller.exe");
        return "$ErrorActionPreference='Stop'\r\n"+
            "$folder="+Literal(full)+"; $root="+Literal(parent)+"; $image="+Literal(file)+"\r\n"+
            "try { $p=[Diagnostics.Process]::GetProcessById("+processId+"); $null=$p.Handle; if($p.StartTime.ToUniversalTime().Ticks -ne "+startedUtcTicks+") { exit }; if(!$p.WaitForExit(60000)) { exit }; $p.Dispose() } catch [ArgumentException] {}\r\n"+
            "for($attempt=0;$attempt -lt 60;$attempt++) { try {\r\n"+
            " if([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($folder)) -ne $root) { exit }\r\n"+
            " for($d=[IO.DirectoryInfo]::new($folder);$null -ne $d;$d=$d.Parent) { if($d.Exists -and ($d.Attributes -band [IO.FileAttributes]::ReparsePoint)) { exit } }\r\n"+
            " if([IO.File]::Exists($image)) { if(([IO.File]::GetAttributes($image) -band [IO.FileAttributes]::ReparsePoint)) { exit }; Remove-Item -LiteralPath $image -Force }\r\n"+
            " if([IO.Directory]::Exists($folder)) { [IO.Directory]::Delete($folder,$false) }; exit\r\n"+
            " } catch { Start-Sleep -Milliseconds 500 } }\r\n";
    }
}
