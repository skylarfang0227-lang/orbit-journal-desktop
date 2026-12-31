using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

partial class OrbitHost {
    static string RootDir {get{return Path.GetDirectoryName(Config);}}
    static string ModePath {get{return Path.Combine(RootDir,"mode.txt");}}
    static bool EngineMode {get{return File.Exists(ModePath)&&File.ReadAllText(ModePath).Trim()=="engine";}}
    static TcpListener listener;
    static volatile bool engine,freeze;
    static string address,route;
    static int generation;
    static long lastSeen;
    static volatile bool remoteSafe;
    static readonly Semaphore slots=new Semaphore(10,10);
    static string RunningEngine(){
        foreach(string n in new[]{"wallpaper64","wallpaper32"})
            foreach(var proc in Process.GetProcessesByName(n))using(proc)try{
                var file=proc.MainModule.FileName;
                if(FileVersionInfo.GetVersionInfo(file).ProductName=="Wallpaper Engine")return file;
            }catch(Exception){}
        return null;
    }
    static void StartEngine(int port){
        string secretPath=Path.Combine(RootDir,"engine.id");
        Guid id;
        if(!File.Exists(secretPath)||!Guid.TryParse(File.ReadAllText(secretPath),out id)){
            id=Guid.NewGuid();File.WriteAllText(secretPath,id.ToString("N"));
        }
        route="/"+id.ToString("N")+"/";
        var server=new TcpListener(IPAddress.Loopback,port);
        server.ExclusiveAddressUse=true;
        server.Start(8);
        address="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port;
        listener=server;engine=true;freeze=false;remoteSafe=false;lastSeen=0;
        int gen=Interlocked.Increment(ref generation);
        new Thread(new ThreadStart(delegate{
            while(gen==generation){
                TcpClient client;
                try{client=server.AcceptTcpClient();}catch(Exception){return;}
                if(!slots.WaitOne(0)){client.Close();continue;}
                ThreadPool.QueueUserWorkItem(delegate{
                    try{using(client)Serve(client,gen);}catch(Exception){}finally{slots.Release();}
                });
            }
        })){IsBackground=true}.Start();
    }
    static void StopEngine(){
        lock(DataLock){engine=false;Interlocked.Increment(ref generation);}
        if(listener!=null)listener.Stop();
        listener=null;freeze=false;
    }
    static void Serve(TcpClient client,int gen){
        client.ReceiveTimeout=3500;client.SendTimeout=4000;
        var io=client.GetStream();
        var pre=new StringBuilder();
        DateTime until=DateTime.UtcNow.AddSeconds(4);
        while(true){
            if(pre.Length>16384||DateTime.UtcNow>until)return;
            int c=io.ReadByte();if(c<0)return;pre.Append((char)c);
            if(c==10&&pre.ToString().EndsWith("\r\n\r\n",StringComparison.Ordinal))break;
        }
        var lines=pre.ToString().Split(new[]{"\r\n"},StringSplitOptions.None);
        var h=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string l in lines.Skip(1)){
            int i=l.IndexOf(':');if(i<=0)continue;
            string key=l.Substring(0,i).Trim();
            if(h.ContainsKey(key))return;
            h.Add(key,l.Substring(i+1).Trim());
        }
        if(!engine||gen!=generation||"http://"+Header(h,"Host")!=address||h.ContainsKey("Transfer-Encoding"))return;
        var parts=lines[0].Split(' ');
        if(parts.Length!=3||!parts[1].StartsWith(route,StringComparison.Ordinal))return;
        string path=parts[1].Substring(route.Length),version="",status="403 Forbidden",mime="application/json";
        byte[] body=new byte[0];
        if(parts[0]=="GET"&&path=="ready.gif"){
            mime="image/gif";body=Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///ywAAAAAAQABAAACAUwAOw==");status="200 OK";
        }else if(parts[0]=="GET"&&path==""){
            mime="text/html";body=Page;status="200 OK";
        }else if(parts[0]=="POST"&&Header(h,"Origin")==address){
            int len=0;
            if(h.ContainsKey("Content-Length")&&!int.TryParse(Header(h,"Content-Length"),out len))return;
            if(len<0||len>MaxData)return;
            byte[] data=new byte[len];
            for(int p=0;p<len;){int got=io.Read(data,p,len-p);if(got<=0)return;p+=got;}
            lock(DataLock){
                if(!engine||gen!=generation)return;
                if(Header(h,"X-Orbit-Vault")!=Vault)status="412 Precondition Failed";
                else if(path=="pulse"){
                    Interlocked.Exchange(ref lastSeen,DateTime.UtcNow.Ticks);
                    remoteSafe=freeze&&Header(h,"X-Orbit-Safe")=="yes";
                    status="200 OK";body=Encoding.ASCII.GetBytes(freeze?"hold":"run");mime="text/plain";
                }else if(path=="read"||path=="save"||path=="prefs"||path=="update"){
                    h["Origin"]=Origin;
                    status=Transfer(new MemoryStream(data),h,path=="save"||path=="update",out body,out version,path=="prefs"||path=="update");
                }
            }
            if(path=="compose"&&status!="412 Precondition Failed"){
                string key=Header(h,"X-Orbit-Key"),action=Header(h,"X-Orbit-Action"),field=Header(h,"X-Orbit-Field"),text;
                int seen;
                if(!System.Text.RegularExpressions.Regex.IsMatch(key,"^[a-f0-9]{32}$")||
                   !new[]{"open","poll","ack","close","show"}.Contains(action)||
                   !new[]{"note","task","edit"}.Contains(field)||!int.TryParse(Header(h,"X-Orbit-Seen"),out seen))return;
                int code=Composer.Request(action,key,field,Header(h,"X-Orbit-Theme")=="day",Header(h,"X-Orbit-Rect"),Encoding.UTF8.GetString(data),seen,out text);
                status=code==200?"200 OK":code==204?"204 No Content":code==202?"202 Accepted":"409 Conflict";
                body=Encoding.UTF8.GetBytes(text);
            }
        }
        string headers="HTTP/1.1 "+status+"\r\nConnection: close\r\nContent-Type: "+mime+"; charset=utf-8\r\nX-Orbit-Version: "+version+
            "\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nContent-Security-Policy: default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'\r\nContent-Length: "+body.Length+"\r\n\r\n";
        var bytes=Encoding.ASCII.GetBytes(headers);io.Write(bytes,0,bytes.Length);io.Write(body,0,body.Length);
    }
    static void ApplyEngine(){
        string exe=RunningEngine();
        if(exe!=null&&MessageBox.Show("将第一台显示器的壁纸切换到 Orbit Journal？\n选择“否”可手动使用本机地址。",Title,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes){
            try{
                string dir=Path.Combine(RootDir,"Engine");Directory.CreateDirectory(dir);
                string project=Path.Combine(dir,"project.json");
                File.WriteAllText(project,"{\"title\":\"Orbit Journal Desktop\",\"type\":\"web\",\"file\":\"index.html\"}");
                File.WriteAllText(Path.Combine(dir,"index.html"),"<!doctype html><meta charset=utf-8><body style='background:#101114;color:white'>请启动 Orbit Journal 后重新加载壁纸。<script>const url='"+address+route+"';function start(){const i=new Image();i.onload=()=>location.replace(url);i.onerror=()=>setTimeout(start,1800);i.src=url+'ready.gif'}start()</script>");
                Process.Start(new ProcessStartInfo(exe,"-control openWallpaper -file \""+project+"\" -monitor 0"){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)});
                return;
            }catch(Exception ex){Error(ex.Message);}
        }
        CopyEngine();
    }
    static void CopyEngine(){
        try{Clipboard.SetText(address+route);MessageBox.Show("地址已复制。请在 Wallpaper Engine 中选择「从 URL 打开」并粘贴。\n请保持 Orbit Journal 在托盘运行，不要分享此地址。",Title);}
        catch(Exception){MessageBox.Show(address+route,Title);}
    }
    static async Task<bool> FreezeEngine(bool test=false){
        if(!test&&Interlocked.Read(ref lastSeen)==0)return true;
        if(!test&&DateTime.UtcNow.Ticks-Interlocked.Read(ref lastSeen)>TimeSpan.FromSeconds(10).Ticks&&RunningEngine()==null)return true;
        remoteSafe=false;freeze=true;
        for(int i=0;i<25;i++){await Task.Delay(100);if(remoteSafe)return true;}
        freeze=false;return false;
    }
}

partial class OrbitHost {
    static ToolStripMenuItem standalone,wallEngine,apply,copy,windowMode;
    static bool switching,awaitDesktop;
    static void MenuState(){
        standalone.Checked=!engine;wallEngine.Checked=engine;
        apply.Visible=copy.Visible=engine;windowMode.Visible=desktop;
        tray.Text=Title+" · "+(engine?"Wallpaper Engine":desktop?"WebView2":"WebView2 窗口");
    }
    static void DropView(){
        if(controller!=null){controller.Close();controller=null;web=null;}
        desktop=false;
        if(surface!=IntPtr.Zero&&IsWindow(surface))DestroyWindow(surface);
        surface=IntPtr.Zero;window.Hide();
    }
    static async Task LaunchView(bool forceWindow){
        awaitDesktop=!forceWindow&&OtherWallpaper();
        desktop=!forceWindow&&!awaitDesktop&&Attach();
        if(!desktop)window.Show();
        await StartView(desktop?surface:window.Handle);
        if(!desktop){
            tray.BalloonTipTitle=Title;
            tray.BalloonTipText=awaitDesktop?"已用窗口模式打开。退出其他动态壁纸后会自动尝试挂载。":"当前为窗口模式。";
            tray.ShowBalloonTip(4500);
        }
    }
    static async Task ChangeMode(bool useEngine,bool initial,bool forceWindow){
        if(switching||(!initial&&engine==useEngine))return;
        switching=true;
        bool previous=engine;
        try{
            if(!initial&&!await Safe()){Error("请结束编辑并等待保存。如壁纸已暂停，请先恢复播放。");return;}
            if(useEngine){
                StartEngine(48160);
                if(!initial)DropView();
                awaitDesktop=false;
            }else{
                if(engine)StopEngine();
                await LaunchView(forceWindow);
            }
            File.WriteAllText(ModePath,useEngine?"engine":"webview");
            MenuState();
            if(useEngine&&(!initial||Environment.GetCommandLineArgs().Contains("--installed")))ApplyEngine();
        }catch(Exception ex){
            if(!useEngine){
                DropView();
                if(previous)try{StartEngine(48160);}catch(Exception){}
            }
            Error("模式启动失败，请检查 WebView2 或本机端口 48160。\n"+ex.Message);
            if(!engine&&web==null){closing=true;Application.Exit();}
        }finally{switching=false;freeze=false;MenuState();}
    }
    static async void Watch(object sender,EventArgs args){
        if(engine||switching||closing||web==null)return;
        if(desktop&&(!IsWindow(surface)||Screen.PrimaryScreen.Bounds!=bounds||OtherWallpaper())){
            switching=true;
            try{
                if(IsWindow(surface)){
                    controller.ParentWindow=window.Handle;
                    if(IsWindow(surface))DestroyWindow(surface);
                    surface=IntPtr.Zero;desktop=false;
                    window.Show();ResizeView();
                    if(await Safe())web.Navigate(Origin+"/?window");
                }else{
                    DropView();await LaunchView(true);
                }
                awaitDesktop=OtherWallpaper();
            }catch(Exception ex){Error(ex.Message);}finally{switching=false;MenuState();}
        }else if(!desktop&&awaitDesktop&&!OtherWallpaper()&&await Safe()){
            awaitDesktop=false;
            if(Attach()){
                desktop=true;controller.ParentWindow=surface;window.Hide();ResizeView();
                web.Navigate(Origin+"/");MenuState();
            }
        }
    }
}
