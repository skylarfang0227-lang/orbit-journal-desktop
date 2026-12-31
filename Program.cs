using System;
using System.IO;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Threading.Tasks;
using Timer=System.Windows.Forms.Timer;

partial class OrbitHost {
    static Form window;
    static NotifyIcon tray;
    static bool closing;
    static string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    static async Task<bool> Safe(){
        if(web==null)return true;
        try{return await web.ExecuteScriptAsync("typeof ready!=='undefined' && ready && !editor && !draft && !$('inlinePlan') && !writing && !state.diskPending")== "true";}
        catch{return false;}
    }
    static async void Quit(bool restart){
        if(closing)return;
        bool safe=await Safe();
        if(!safe&&MessageBox.Show("可能还有未保存的内容。仍要退出吗？",Title,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        closing=true;
        if(restart)Application.Restart();else Application.Exit();
    }
    static void Tray(){
        tray=new NotifyIcon{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),Text=Title,Visible=true};
        var menu=new ContextMenuStrip();
        menu.Items.Add("打开保存位置",null,delegate{System.Diagnostics.Process.Start("explorer.exe","/select,\""+Store+"\"");});
        menu.Items.Add("选择手账文件…",null,async delegate{
            if(!await Safe()){Error("请先结束编辑，等待保存完成。");return;}
            if(Choose())web.Reload();
        });
        var startup=new ToolStripMenuItem("登录时启动");
        using(var key=Registry.CurrentUser.OpenSubKey(RunKey))startup.Checked=key!=null&&key.GetValue("OrbitJournalDesktop")!=null;
        startup.Click+=delegate{
            try{using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){
                if(startup.Checked)key.DeleteValue("OrbitJournalDesktop",false);
                else key.SetValue("OrbitJournalDesktop","\""+Application.ExecutablePath+"\"");
                startup.Checked=!startup.Checked;
            }}catch(Exception ex){Error(ex.Message);}
        };menu.Items.Add(startup);
        if(desktop)menu.Items.Add("切换到窗口模式",null,async delegate{
            if(!await Safe()){Error("请先结束编辑，等待保存完成。");return;}
            desktop=false;window.Show();controller.ParentWindow=window.Handle;ResizeView();
            if(IsWindow(surface))DestroyWindow(surface);surface=IntPtr.Zero;web.Navigate(Origin+"/?window");
        });
        menu.Items.Add("重新启动",null,delegate{Quit(true);});
        menu.Items.Add("退出",null,delegate{Quit(false);});
        tray.ContextMenuStrip=menu;
        tray.DoubleClick+=delegate{if(!desktop){window.Show();window.WindowState=FormWindowState.Normal;window.Activate();}else menu.Show(Cursor.Position);};
    }
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==1&&args[0]=="--self-test")return Test(false);
        if(args.Length==1&&args[0]=="--web-test")return Test(true);
        bool fresh;
        using(var single=new Mutex(true,@"Local\OrbitJournalDesktop-v1",out fresh)){
            if(!fresh){Error("Orbit Journal 已在运行，请查看系统托盘。");return 0;}
            try{
                if(File.Exists(Config))try{UseFile(File.ReadAllText(Config),false);}catch(Exception ex){Error(ex.Message);}
                if(Store==null&&!Choose())return 0;
                desktop=!Array.Exists(args,a=>a=="--window")&&Attach();
                window=new Form{Text=Title+" · 窗口模式",BackColor=Color.Black,StartPosition=FormStartPosition.CenterScreen,Size=new Size(1120,740),MinimumSize=new Size(700,500)};
                window.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                window.Resize+=delegate{ResizeView();};
                window.FormClosing+=(s,e)=>{if(!closing&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Quit(false);}};
                Tray();
                var mouse=new Timer{Interval=24};
                mouse.Tick+=MouseTick;
                var health=new Timer{Interval=3000};
                health.Tick+=delegate{
                    if(desktop&&(!IsWindow(surface)||Screen.PrimaryScreen.Bounds!=bounds||OtherWallpaper())){
                        health.Stop();mouse.Stop();
                        Error("桌面环境已变化，Orbit Journal 将退出。可从开始菜单重新打开。");
                        Quit(false);
                    }
                };
                var launch=new Timer{Interval=10};
                launch.Tick+=async delegate{
                    launch.Stop();
                    try{
                        if(!desktop)window.Show();
                        await StartView(desktop?surface:window.Handle);
                        if(desktop){mouse.Start();health.Start();}
                        else {tray.BalloonTipTitle=Title;tray.BalloonTipText="当前使用窗口模式。请退出其他动态壁纸后再重新启动。";tray.ShowBalloonTip(5000);}
                    }catch(Exception ex){Error("无法加载 WebView2，请检查 Microsoft Edge WebView2 Runtime。\n"+ex.Message);closing=true;Application.Exit();}
                };
                launch.Start();Application.Run();
            }catch(Exception ex){Error(ex.Message);return 1;}
            finally{
                if(tray!=null){tray.Visible=false;tray.Dispose();}
                if(controller!=null)controller.Close();
                if(surface!=IntPtr.Zero&&IsWindow(surface))DestroyWindow(surface);
            }
        }
        return 0;
    }
    static int Test(bool render){
        var dir=Path.Combine(Path.GetTempPath(),"OrbitTest-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        Config=Path.Combine(dir,"location.txt");
        try{
            UseFile(Path.Combine(dir,"test.md"),true);
            string version;byte[] result;
            var h=new System.Collections.Generic.Dictionary<string,string>{{"Origin",Origin},{"X-Orbit-Vault",Vault},{"X-Orbit-Data","1"}};
            if(!Transfer(new MemoryStream(),h,false,out result,out version).StartsWith("200"))return 2;
            h["X-Orbit-Version"]=version;
            byte[] value=System.Text.Encoding.UTF8.GetBytes("{\"notes\":{\"2026-12-31\":\"测试中文\"},\"tasks\":{}}");
            if(!Transfer(new MemoryStream(value),h,true,out result,out version).StartsWith("200"))return 3;
            if(!Transfer(new MemoryStream(),h,false,out result,out version).StartsWith("200")||!System.Text.Encoding.UTF8.GetString(result).Contains("测试中文"))return 4;
            if(!Transfer(new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"notes\":{},\"tasks\":{}}")),h,true,out result,out version).StartsWith("409"))return 5;
            if(render)return RenderTest();
            string page=System.Text.Encoding.UTF8.GetString(Page);
            return page.Contains("{{VAULT}}")||!page.Contains(Origin)||page.Length<400000?6:0;
        }catch{return 7;}
        finally{File.Delete(Config);File.Delete(Path.Combine(dir,"test.md"));if(!render)Directory.Delete(dir);}
    }
}


