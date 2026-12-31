@echo off
cd /d "%~dp0"
set "fx=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist out mkdir out
copy /y sdk\*.dll out\ >nul
"%fx%\csc.exe" /nologo /target:winexe /win32icon:Orbit.ico /platform:x64 /win32manifest:OrbitHost.manifest /optimize+ /codepage:65001 /out:out\OrbitJournal.exe /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:sdk\Microsoft.Web.WebView2.Core.dll /r:"%fx%\WPF\UIAutomationClient.dll" /r:"%fx%\WPF\UIAutomationTypes.dll" /r:"%fx%\WPF\WindowsBase.dll" /resource:web\index.html,index.html /resource:web\app.js,app.js /resource:web\controls.js,controls.js /resource:web\sky.js,sky.js /resource:web\style.css,style.css /resource:web\luna.webp,luna.webp Program.cs Bridge.cs Journal.cs Storage.cs Composer.cs Markdown.cs Desktop.cs Engine.cs RenderTest.cs
if errorlevel 1 exit /b 1


"%fx%\csc.exe" /nologo /target:winexe /win32icon:Orbit.ico /platform:x64 /win32manifest:OrbitHost.manifest /optimize+ /codepage:65001 /out:out\OrbitJournal-Setup.exe /r:Microsoft.CSharp.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /resource:out\OrbitJournal.exe,OrbitJournal.exe /resource:out\WebView2Loader.dll,WebView2Loader.dll /resource:out\Microsoft.Web.WebView2.Core.dll,Microsoft.Web.WebView2.Core.dll /resource:WebView2-NOTICE.txt,WebView2-NOTICE.txt Setup.cs
if errorlevel 1 exit /b 1
