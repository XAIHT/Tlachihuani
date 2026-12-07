using System;
using System.IO;
using System.Reflection;
using System.ServiceProcess;
using System.Drawing;
using System.Windows.Forms;
// Only compiled into the isolated packaging test. There is no product worker,
// network listener, shared pipe, or reference to real machine job state.
internal sealed class Fixture : ServiceBase {
    [STAThread] static void Main(string[] args){
        if(Product.Name!="Tlachihuani.SetupAcceptance")throw new InvalidOperationException("This fixture is only for the isolated QA package.");
        string file=Path.GetFileNameWithoutExtension(Assembly.GetExecutingAssembly().Location);
        if(file=="Tlachihuani.Tray" || file=="Tlachihuani.HandGI"){
            // Deliberately hold the installed working directory too: stopping the
            // exact resident must release both its loaded image and this directory.
            Directory.SetCurrentDirectory(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location));
            bool stubborn=Array.IndexOf(args,"--ignore-shutdown")>=0;
            Application.EnableVisualStyles();
            Application.Run(new Resident(file,stubborn));
            return;
        }
        if(file!="Tlachihuani.Jobs" && file!="Tlachihuani.Service" && file!="Tlachihuani.RC.Server")return;
        Run(new Fixture{ServiceName=Product.Name+(file.EndsWith(".RC.Server")?".RemoteController":file.EndsWith(".Jobs")?".Jobs":""),AutoLog=false});
    }
    sealed class Resident : Form {
        readonly bool stubborn;
        internal Resident(string name,bool stubborn){
            this.stubborn=stubborn;
            Text=Product.Name+" · "+name+" · camera OFF";
            ClientSize=new Size(500,170);
            StartPosition=FormStartPosition.CenterScreen;
            Controls.Add(new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,
                Text="Isolated resident-app fixture\nCamera OFF · No product IPC or network\n"+
                    (stubborn?"Ignores graceful shutdown to exercise exact-handle fallback.":"Accepts normal application shutdown.")});
            FormClosing+=delegate(object sender,FormClosingEventArgs e){if(stubborn)e.Cancel=true;};
        }
        protected override void WndProc(ref Message message){
            if(message.Msg==0x0011){message.Result=new IntPtr(stubborn?0:1);return;} // WM_QUERYENDSESSION
            if(message.Msg==0x0016){ // WM_ENDSESSION
                if(message.WParam!=IntPtr.Zero&&!stubborn)BeginInvoke(new Action(Close));
                return;
            }
            base.WndProc(ref message);
        }
    }
}
