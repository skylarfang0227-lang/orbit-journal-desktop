using System;
using System.IO;
using System.Windows.Forms;
using System.Threading.Tasks;
partial class OrbitHost {
    static int RenderTest(){
        int result=11;
        window=new Form{ShowInTaskbar=false,Opacity=0,Width=1200,Height=760};
        var stop=new Timer{Interval=17000};
        stop.Tick+=delegate{Application.ExitThread();};
        window.Shown+=async delegate{
            try{
                await StartView(window.Handle);
                for(int i=0;i<40;i++){
                    await Task.Delay(230);
                    if(await web.ExecuteScriptAsync("typeof ready!=='undefined' && ready && state.notes['2026-12-31']==='测试中文'")!="true")continue;
                    await web.ExecuteScriptAsync("editTask('');");
                    await Task.Delay(250);
                    await web.ExecuteScriptAsync("document.getElementById('name').value='计划 Test 456';document.querySelector('[data-inline=save]').click();state.notes[selected]='英文 Test 123';save();flush()");
                    await Task.Delay(650);
                    result=File.ReadAllText(Store).Contains("Test 123")&&File.ReadAllText(Store).Contains("Test 456")?0:12;
                    break;
                }
            }catch(Exception e){Console.Error.WriteLine(e);result=13;}
            finally{Application.ExitThread();}
        };
        stop.Start();Application.Run(window);stop.Dispose();
        if(controller!=null)controller.Close();
        window.Dispose();return result;
    }
}
