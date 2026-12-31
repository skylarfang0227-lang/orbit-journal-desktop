Windows x64 · .NET Framework 4.8

从 [Microsoft.Web.WebView2 1.0.3179.45](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3179.45) 提取 lib/net462/Microsoft.Web.WebView2.Core.dll 和 runtimes/win-x64/native/WebView2Loader.dll 到 sdk 目录。

运行 build.cmd，安装包输出在 out 目录。运行 `OrbitJournal-Setup.exe --test-package` 可在临时目录验证解包和读写，不挂载桌面。
