using System;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

partial class OrbitHost {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string type,string name);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string type,string name);
    [DllImport("user32.dll")]static extern IntPtr SendMessageTimeout(IntPtr handle,uint msg,IntPtr w,IntPtr l,uint flags,uint ms,out IntPtr result);
    [DllImport("user32.dll")]static extern bool ScreenToClient(IntPtr window,ref Point point);
    [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr handle,StringBuilder buffer,int n);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowEx(int ex,string cls,string name,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr module,IntPtr param);
    [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
    [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr h);
    static IntPtr surface,icons;
    static bool desktop,down,armed;
    static Rectangle bounds;
    static Point start;
    static bool OtherWallpaper(){
        foreach(string name in new[]{"wallpaper32","wallpaper64","wallpaper_engine","webwallpaper32","webwallpaper64","Lively","Lively.Wallpaper"})
            if(Process.GetProcessesByName(name).Length>0)return true;
        return false;
    }
    static bool Attach(){
        if(OtherWallpaper())return false;
        var zero=IntPtr.Zero;
        IntPtr prog=FindWindow("Progman",null),result;
        if(prog==zero)return false;
        // Ask Explorer for the wallpaper layer. Never hide or reparent any shell windows.
        SendMessageTimeout(prog,0x052c,new IntPtr(13),zero,2,800,out result);
        SendMessageTimeout(prog,0x052c,new IntPtr(13),new IntPtr(1),2,800,out result);
        IntPtr host=zero,after=zero;
        icons=FindWindowEx(prog,zero,"SHELLDLL_DefView",null);
        if(icons!=zero&&(GetWindowLong(prog,-20)&0x200000)!=0){
            if(FindWindowEx(prog,zero,"WorkerW",null)==zero)return false;
            host=prog;after=icons;
        }else{
            for(IntPtr w=FindWindowEx(zero,zero,null,null);w!=zero;w=FindWindowEx(zero,w,null,null)){
                var view=FindWindowEx(w,zero,"SHELLDLL_DefView",null);
                if(view==zero)continue;
                icons=view;host=FindWindowEx(zero,w,"WorkerW",null);break;
            }
        }
        if(host==zero||icons==zero)return false;
        bounds=Screen.PrimaryScreen.Bounds;
        Point origin=bounds.Location;
        if(!ScreenToClient(host,ref origin))return false;
        surface=CreateWindowEx(0x08000080,"Static","Orbit Journal",0x46000000,origin.X,origin.Y,bounds.Width,bounds.Height,host,zero,zero,zero);
        if(surface==zero)return false;
        if(!SetWindowPos(surface,after,origin.X,origin.Y,bounds.Width,bounds.Height,0x50)){
            DestroyWindow(surface);surface=zero;return false;
        }
        return true;
    }
    static bool Blank(Point p){
        var handle=WindowFromPoint(p);
        if(handle==IntPtr.Zero)return false;
        var name=new StringBuilder(80);GetClassName(handle,name,80);
        if(name.ToString()!="SysListView32"||handle!=FindWindowEx(icons,IntPtr.Zero,"SysListView32",null))return false;
        try{
            var element=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
            return element!=null&&element.Current.ControlType==ControlType.List;
        }catch(Exception){return false;}
    }
    static async void MouseTick(object sender,EventArgs args){
        if(!desktop||web==null)return;
        bool pressed=GetAsyncKeyState(1)<0;
        if(pressed==down)return;
        down=pressed;
        Point p=Cursor.Position;
        if(down){start=p;armed=bounds.Contains(p)&&Blank(p);return;}
        if(!armed)return;
        armed=false;
        if(Math.Abs(p.X-start.X)>5||Math.Abs(p.Y-start.Y)>5||!Blank(p))return;
        int x=p.X-bounds.Left,y=p.Y-bounds.Top;
        try{await web.ExecuteScriptAsync("(function(){const el=document.elementFromPoint("+x+"/devicePixelRatio,"+y+"/devicePixelRatio);if(el){const hit=el.closest('button,[data-act],#note,#inlinePlan')||el;if(hit instanceof HTMLElement)hit.click()}})()");}catch(Exception){}
    }
    static void ResizeView(){
        if(controller!=null)controller.Bounds=new Rectangle(Point.Empty,desktop?bounds.Size:window.ClientSize);
    }
}
