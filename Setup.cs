using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using System.Reflection;
using Microsoft.Win32;
using System.Threading;
[assembly: AssemblyTitle("Orbit Journal Setup")]
[assembly: AssemblyVersion("1.0.0.0")]
class Setup {
    const string Title="Orbit Journal";
    const string Key=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\OrbitJournalDesktop";
    const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","OrbitJournalDesktop");
    static string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Orbit Journal.lnk");
    static string[] files={"OrbitJournal.exe","Microsoft.Web.WebView2.Core.dll","WebView2Loader.dll","WebView2-NOTICE.txt"};
    static string Local(string name){return Path.Combine(folder,name);}
    static void Extract(string dir){
        Directory.CreateDirectory(dir);
        foreach(string file in files){
            using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(file))
            using(var dest=new FileStream(Path.Combine(dir,file),FileMode.CreateNew,FileAccess.Write))src.CopyTo(dest);
        }
    }
    static void Install(bool startup){
        Directory.CreateDirectory(folder);
        if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new IOException("安装路径不能是链接。");
        string stage=Local(Guid.NewGuid().ToString("N"));
        string[] all={files[0],files[1],files[2],files[3],"Uninstall.exe"};
        try{
            Extract(stage);
            File.Copy(Application.ExecutablePath,Path.Combine(stage,"Uninstall.exe"));
            foreach(string name in all){
                var to=Local(name);var from=Path.Combine(stage,name);
                if(File.Exists(to))File.Replace(from,to,null);
                else File.Move(from,to);
            }
        }finally{
            foreach(string n in all)File.Delete(Path.Combine(stage,n));
            if(Directory.Exists(stage))Directory.Delete(stage);
        }
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic shortcut=shell.CreateShortcut(link);
        shortcut.TargetPath=Local(files[0]);shortcut.WorkingDirectory=folder;shortcut.Save();
        using(var k=Registry.CurrentUser.CreateSubKey(Key)){
            k.SetValue("DisplayName",Title);k.SetValue("DisplayVersion","1.0.0");
            k.SetValue("DisplayIcon",Local(files[0]));k.SetValue("InstallLocation",folder);
            k.SetValue("UninstallString","\""+Local("Uninstall.exe")+"\" --uninstall");
            k.SetValue("NoModify",1);k.SetValue("NoRepair",1);
        }
        using(var k=Registry.CurrentUser.CreateSubKey(Run)){
            if(startup)k.SetValue("OrbitJournalDesktop","\""+Local(files[0])+"\"");
            else k.DeleteValue("OrbitJournalDesktop",false);
        }
    }
    static void Uninstall(){
        if(!String.Equals(Application.ExecutablePath,Local("Uninstall.exe"),StringComparison.OrdinalIgnoreCase))return;
        if(MessageBox.Show("卸载 Orbit Journal？手账和个人设置会保留。",Title,MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
        if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new IOException("安装路径已更改。");
        using(var k=Registry.CurrentUser.CreateSubKey(Run))k.DeleteValue("OrbitJournalDesktop",false);
        foreach(string file in files)File.Delete(Local(file));
        File.Delete(link);
        File.Move(Application.ExecutablePath,Path.Combine(Path.GetTempPath(),"OrbitRemoved-"+Guid.NewGuid().ToString("N")+".tmp"));
        Registry.CurrentUser.DeleteSubKeyTree(Key,false);
        if(Directory.GetFileSystemEntries(folder).Length==0)Directory.Delete(folder);
        MessageBox.Show("已卸载，手账和个人设置已保留。",Title);
    }
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();
        if(args.Length==1&&args[0]=="--test-package"){
            string dir=Path.Combine(Path.GetTempPath(),"OrbitPackage-"+Guid.NewGuid().ToString("N"));
            try{
                Extract(dir);
                foreach(string test in new[]{"--self-test","--web-test"}){
                    using(var p=Process.Start(new ProcessStartInfo(Path.Combine(dir,files[0]),test){UseShellExecute=false,WorkingDirectory=dir})){
                        if(!p.WaitForExit(30000)||p.ExitCode!=0)return 1;
                    }
                }
                return 0;
            }catch{return 2;}finally{foreach(string f in files)File.Delete(Path.Combine(dir,f));if(Directory.Exists(dir))Directory.Delete(dir);}
        }
        try{
            bool free;
            using(var gate=new Mutex(false,@"Local\OrbitJournalDesktop-v1",out free)){
                if(!free){MessageBox.Show("请先从系统托盘退出 Orbit Journal。",Title);return 1;}
                if(args.Length==1&&args[0]=="--uninstall"){Uninstall();return 0;}
                using(var f=new Form{Text=Title,Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),ClientSize=new Size(494,258),StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,BackColor=Color.FromArgb(20,22,28),ForeColor=Color.White,Font=new Font("Microsoft YaHei UI",10),AutoScaleMode=AutoScaleMode.Dpi}){
                    f.Controls.Add(new Label{Text=Title,Font=new Font("Segoe UI",24),Bounds=new Rectangle(26,18,420,58)});
                    f.Controls.Add(new Label{Text="月球动态壁纸  /  每日计划  /  手账  /  番茄钟\n首次打开时，请选择手账的保存位置。",Bounds=new Rectangle(30,86,445,60)});
                    var check=new CheckBox{Text="登录时启动",Bounds=new Rectangle(30,153,280,30)};
                    using(var k=Registry.CurrentUser.OpenSubKey(Run))check.Checked=k!=null&&k.GetValue("OrbitJournalDesktop")!=null;
                    f.Controls.Add(check);
                    var ok=new Button{Text="安装并打开",Bounds=new Rectangle(320,195,142,40),DialogResult=DialogResult.OK,BackColor=Color.White,ForeColor=Color.Black,FlatStyle=FlatStyle.Flat};
                    f.Controls.Add(ok);f.AcceptButton=ok;
                    if(f.ShowDialog()!=DialogResult.OK)return 0;
                    Install(check.Checked);
                }
            }
            Process.Start(Local(files[0]));return 0;
        }catch(Exception ex){MessageBox.Show(ex.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
    }
}
