using System;
using System.IO;
using System.Windows.Forms;
using System.Threading.Tasks;
partial class OrbitHost {
    static async Task Expect(string expr){
        for(int i=0;i<45;i++){
            await Task.Delay(110);
            if(await web.ExecuteScriptAsync(expr)=="true")return;
        }
        throw new Exception("Failed: "+expr+" "+await web.ExecuteScriptAsync("JSON.stringify([location.origin,prefsVersion,conflict,typeof ready,document.getElementById('storage')?.textContent,typeof state==='object'?state:null])"));
    }
    static int RenderTest(){
        int result=11;
        window=new Form{ShowInTaskbar=false,Opacity=0,Width=1200,Height=760};
        var stop=new Timer{Interval=26000};
        stop.Tick+=delegate{Application.ExitThread();};
        window.Shown+=async delegate{
            try{
                await StartView(window.Handle);
                await Expect("typeof ready!=='undefined' && safeToSwitch() && state.notes['2026-12-31']==='测试中文'");
                await web.ExecuteScriptAsync("editTask('')");
                await Expect("!!$('name')&&!safeToSwitch()");
                await web.ExecuteScriptAsync("$('name').value='计划 Test 456';document.querySelector('[data-inline=save]').click();state.notes[selected]='英文 Test 123';applyTheme('day');state.log[selected]=123000;state.timer.left=840000;save();flush()");
                await Expect("safeToSwitch() && state.tasks[selected][0].name==='计划 Test 456'");
                if(!File.ReadAllText(Store).Contains("Test 123"))throw new Exception("Markdown");
                controller.Close();web=null;controller=null;
                // Exercise the real loopback transport on an ephemeral port. Never call Wallpaper Engine.
                StartEngine(0);
                controller=await env.CreateCoreWebView2ControllerAsync(window.Handle);
                web=controller.CoreWebView2;ResizeView();controller.IsVisible=true;
                web.Navigate(address+route);
                await Expect("typeof ready!=='undefined' && safeToSwitch() && engineMode && activeDesktop && state.theme==='day' && state.log[selected]===123000 && state.timer.left===840000 && state.notes[selected]==='英文 Test 123' && state.tasks[selected][0].name==='计划 Test 456'");
                await web.ExecuteScriptAsync("draft={type:'test'}");
                if(await FreezeEngine(true))throw new Exception("Switched during editing");
                await web.ExecuteScriptAsync("draft=null;state.notes[selected]='双向同步';state.tasks[selected][0].done=true;state.durations=[30,6,16];applyTheme('night');state.log[selected]=789000;state.sound=true;save();flush()");
                await Expect("safeToSwitch() && state.notes[selected]==='双向同步'");
                if(!await FreezeEngine(true))throw new Exception("No switch acknowledgement");
                controller.Close();controller=null;web=null;StopEngine();
                await StartView(window.Handle);
                await Expect("typeof ready!=='undefined' && safeToSwitch() && !engineMode && state.notes[selected]==='双向同步' && state.tasks[selected][0].done && state.log[selected]===789000 && state.theme==='night' && state.sound && state.durations[0]===30");
                result=0;
            }catch(Exception e){Console.Error.WriteLine(e);result=13;}
            finally{Application.ExitThread();}
        };
        stop.Start();Application.Run(window);stop.Dispose();
        if(engine)StopEngine();
        if(controller!=null)controller.Close();
        window.Dispose();return result;
    }
}
