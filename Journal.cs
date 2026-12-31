using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading;


using System.Drawing;
using System.Windows.Forms;
using System.Reflection;

partial class OrbitHost {
    const string Title="Orbit Journal";
    static string Config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbitJournalDesktop","location.txt");
    static string Store;
    static volatile string Vault;
    static byte[] Page;
    static byte[] Resource(string name){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var buffer=new MemoryStream()){stream.CopyTo(buffer);return buffer.ToArray();}
    }
    static string Text(string name){return Encoding.UTF8.GetString(Resource(name));}
    static bool IsJournal(byte[] raw){
        try{
            var decoded=Markdown.Decode(raw);
            if(!Valid(decoded))return false;
            var normalized=Encoding.UTF8.GetString(raw).TrimStart('\uFEFF').Replace("\r\n","\n");
            return normalized==Encoding.UTF8.GetString(Markdown.Encode(decoded));
        }catch(FormatException){return false;}catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}
    }
    static void UseFile(string path,bool create){
        path=Path.GetFullPath(path);
        if(Path.GetFileName(path).Equals("OrbitData.md",StringComparison.OrdinalIgnoreCase) && File.Exists(path))throw new IOException("请使用单独的手账副本，避免与旧版共用 OrbitData.md。");
        if(!String.Equals(Path.GetExtension(path),".md",StringComparison.OrdinalIgnoreCase)||path.StartsWith(@"\\")||path.Substring(2).Contains(":")||
           new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Network)
            throw new IOException("请在本机选择 .md 文件。");
        lock(DataLock){
            if(create){
                using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    var bytes=Encoding.UTF8.GetBytes("# ORBIT\n");file.Write(bytes,0,bytes.Length);file.Flush(true);
                }
            }
            var info=new FileInfo(path);
            if(!info.Exists||info.Length>MaxData||info.Attributes.HasFlag(FileAttributes.ReparsePoint)||info.IsReadOnly||!IsJournal(File.ReadAllBytes(path)))
                throw new IOException("请新建文件，或打开由 Orbit journal 创建且可写的 Markdown 文件。其他文档不会被覆盖。");
            string id=Revision(Encoding.UTF8.GetBytes(path.ToUpperInvariant()));
            var js=Text("sky.js")+"\n;\n"+Text("app.js")+"\n;\n"+Text("controls.js");
            var page=Encoding.UTF8.GetBytes(Text("index.html").Replace("{{CSS}}",Text("style.css")).Replace("{{MOON}}",Convert.ToBase64String(Resource("luna.webp"))).Replace("{{JS}}",js).Replace("{{VAULT}}",id));
            Directory.CreateDirectory(Path.GetDirectoryName(Config));
            File.WriteAllText(Config,path,Encoding.UTF8);
            Store=path;Page=page;Vault=id;
        }
    }
    static void Error(string s){MessageBox.Show(s,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    static bool Choose(){
        using(var d=new SaveFileDialog{Title="新建手账或选择已有的 Orbit 手账（旧文件会保留）",Filter="Markdown (*.md)|*.md",InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),FileName="Orbit Journal.md",DefaultExt="md",AddExtension=true,OverwritePrompt=false,RestoreDirectory=true}){
            if(Store!=null){d.InitialDirectory=Path.GetDirectoryName(Store);d.FileName=Path.GetFileName(Store);}
            while(d.ShowDialog()==DialogResult.OK){
                try{
                    bool exists=File.Exists(d.FileName);
                    if(exists&&MessageBox.Show("打开已有的 Orbit 手账并在后续编辑时自动保存？\n"+d.FileName,Title,MessageBoxButtons.OKCancel)!=DialogResult.OK)continue;
                    UseFile(d.FileName,!exists);
                    return true;
                }catch(Exception ex){Error(ex.Message);}
            }
        }
        return false;
    }
}

