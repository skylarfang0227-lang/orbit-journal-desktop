using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

partial class OrbitHost {
    const string Origin="https://orbit.invalid";
    static CoreWebView2Environment env;
    static CoreWebView2Controller controller;
    static CoreWebView2 web;
    static async void Route(object sender, CoreWebView2WebResourceRequestedEventArgs e) {
        var def=e.GetDeferral();
        string status="403 Forbidden",mime="application/json",version="";
        byte[] body=new byte[0];
        try {
            var req=e.Request;
            var uri=new Uri(req.Uri);
            if(uri.GetLeftPart(UriPartial.Authority)!=Origin)return;
            if(req.Method=="GET"&&uri.AbsolutePath=="/"){
                mime="text/html";body=Page;status="200 OK";return;
            }
            if(req.Method!="POST")return;
            var headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(var pair in req.Headers)headers[pair.Key]=pair.Value;
            if(Header(headers,"Origin")!=Origin||Header(headers,"X-Orbit-Vault")!=Vault)return;
            var buffer=new MemoryStream();
            var source=req.Content;
            if(source!=null){
                byte[] block=new byte[8192];int n;
                while((n=source.Read(block,0,block.Length))>0){
                    if(buffer.Length+n>MaxData)return;
                    buffer.Write(block,0,n);
                }
            }
            buffer.Position=0;
            string path=uri.AbsolutePath;
            if(path=="/read"||path=="/save"||path=="/prefs"||path=="/update"){
                status=Transfer(buffer,headers,path=="/save"||path=="/update",out body,out version,path=="/prefs"||path=="/update");
            }else if(path=="/compose"&&desktop){
                string key=Header(headers,"X-Orbit-Key"),action=Header(headers,"X-Orbit-Action"),field=Header(headers,"X-Orbit-Field");
                int seen;
                if(!System.Text.RegularExpressions.Regex.IsMatch(key,"^[a-f0-9]{32}$")||
                   !new[]{"open","poll","ack","close","show"}.Contains(action)||
                   !new[]{"note","task","edit"}.Contains(field)||!int.TryParse(Header(headers,"X-Orbit-Seen"),out seen))return;
                string result="";
                int code=await Task.Run(()=>Composer.Request(action,key,field,Header(headers,"X-Orbit-Theme")=="day",
                    Header(headers,"X-Orbit-Rect"),Encoding.UTF8.GetString(buffer.ToArray()),seen,out result));
                status=code==200?"200 OK":code==204?"204 No Content":code==202?"202 Accepted":"409 Conflict";
                body=Encoding.UTF8.GetBytes(result);
            }
        }catch(Exception){status="500 Error";body=new byte[0];}
        finally {
            try {
                string extra="Content-Type: "+mime+"; charset=utf-8\r\nCache-Control: no-store\r\nX-Orbit-Version: "+version+
                    "\r\nContent-Security-Policy: default-src 'none'; connect-src 'self'; img-src data:; style-src 'unsafe-inline'; script-src 'unsafe-inline'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'\r\n";
                e.Response=env.CreateWebResourceResponse(new MemoryStream(body),int.Parse(status.Substring(0,3)),status.Substring(4),extra);
            }catch(Exception){}finally{try{def.Complete();}catch(Exception){}}
        }
    }
    static async Task StartView(IntPtr parent) {
        env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Path.GetDirectoryName(Config),"Browser"),
            new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"));
        controller=await env.CreateCoreWebView2ControllerAsync(parent);
        web=controller.CoreWebView2;
        web.Settings.AreDevToolsEnabled=false;
        web.Settings.AreDefaultContextMenusEnabled=false;
        web.Settings.AreBrowserAcceleratorKeysEnabled=false;
        web.Settings.IsZoomControlEnabled=false;
        web.Settings.AreHostObjectsAllowed=false;
        web.Settings.IsStatusBarEnabled=false;
        web.NewWindowRequested+=(s,e)=>e.Handled=true;
        web.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
        web.NavigationStarting+=(s,e)=>{if(e.Uri!=Origin+"/"&&e.Uri!=Origin+"/?window")e.Cancel=true;};
        web.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
        web.WebResourceRequested+=Route;
        ResizeView();
        controller.IsVisible=true;
        web.Navigate(Origin+(desktop?"/":"/?window"));
    }
}
