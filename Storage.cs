using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;


using System.Text;
using System.Threading;

using System.Windows.Forms;
using System.Reflection;

partial class OrbitHost {
    static string Header(Dictionary<string,string> lines,string key){string value;return lines.TryGetValue(key,out value)?value:"";}
    static readonly object DataLock=new object();
    const int MaxData=16*1024*1024;
    static string Revision(byte[] bytes){
        if(bytes.Length==0)return "empty";
        using(var hash=System.Security.Cryptography.SHA256.Create()){
            return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","");
        }
    }
    static bool ValidPrefs(byte[] bytes){
        if(bytes.Length>1024*1024)return false;
        try{
            var map=new System.Web.Script.Serialization.JavaScriptSerializer{RecursionLimit=6}.DeserializeObject(Encoding.UTF8.GetString(bytes)) as Dictionary<string,object>;
            return map!=null&&map.Keys.All(k=>new[]{"theme","covered","sound","motion","log","timer","durations"}.Contains(k));
        }catch(Exception){return false;}
    }
    static bool Valid(byte[] bytes){
        try{
            var json=new System.Web.Script.Serialization.JavaScriptSerializer {MaxJsonLength=MaxData,RecursionLimit=12};
            var obj=json.DeserializeObject(new UTF8Encoding(false,true).GetString(bytes)) as Dictionary<string,object>;
            if(obj==null || obj.Count!=2 || !obj.ContainsKey("tasks") || !obj.ContainsKey("notes"))return false;
            var notes=obj["notes"] as Dictionary<string,object>;
            var tasks=obj["tasks"] as Dictionary<string,object>;
            if(notes==null || tasks==null)return false;
            foreach(var k in notes.Keys.Concat(tasks.Keys)){
                DateTime parsed;
                if(!DateTime.TryParseExact(k,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out parsed))return false;
            }
            foreach(var value in notes.Values)if(!(value is string))return false;
            foreach(var list in tasks.Values){
                if(!(list is object[]))return false;
                foreach(var item in (object[])list){
                    var t=item as Dictionary<string,object>;
                    if(t==null || !t.ContainsKey("name") || !(t["name"] is string) ||
                       !t.ContainsKey("done") || !(t["done"] is bool) ||
                       !t.ContainsKey("time") || !(t["time"] is string))return false;
                    if(!System.Text.RegularExpressions.Regex.IsMatch((string)t["time"],@"^(?:\d\d:\d\d)?$"))return false;
                }
            }
            return true;
        }catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}
    }
    static string Transfer(Stream stream,Dictionary<string,string> lines,bool write,out byte[] body,out string revision,bool prefs=false){
        body=new byte[0];revision="";
        if(Header(lines,"Origin")!=Origin || Header(lines,"X-Orbit-Data")!="1" ||
           lines.ContainsKey("Transfer-Encoding"))return "403 Forbidden";
        int length=(int)stream.Length;
        if(length<0||length>MaxData||write!=(length>0))return "400 Bad Request";
        var data=new byte[length];
        for(int pos=0;pos<length;){
            int n=stream.Read(data,pos,length-pos);
            if(n<=0)return "400 Bad Request";
            pos+=n;
        }
        if(write&&!(prefs?ValidPrefs(data):Valid(data)))return "400 Bad Request";
        lock(DataLock){
            if(Header(lines,"X-Orbit-Vault")!=Vault)return "412 Precondition Failed";
            string target=prefs?Path.Combine(RootDir,Vault+".json"):Store;
            var info=new FileInfo(target);
            if(!prefs&&!info.Exists)return "409 Conflict";
            if(info.Exists&&(info.Length==0||info.Length>MaxData||info.Attributes.HasFlag(FileAttributes.ReparsePoint)))return "409 Conflict";
            var old=info.Exists?File.ReadAllBytes(target):new byte[0];
            revision=Revision(old);
            if(!write){
                if(prefs){body=info.Exists?old:Encoding.UTF8.GetBytes("{}");return ValidPrefs(body)?"200 OK":"409 Conflict";}
                if(!IsJournal(old))return "409 Conflict";
                try{body=Markdown.Decode(old);}catch(FormatException){return "409 Conflict";}catch(ArgumentException){return "409 Conflict";}
                if(!Valid(body)){body=new byte[0];return "409 Conflict";}
                return "200 OK";
            }
            if(!prefs)data=Markdown.Encode(data);
            if(data.Length>MaxData)return "413 Payload Too Large";
            if(old.SequenceEqual(data))return "200 OK";
            if(revision!=Header(lines,"X-Orbit-Version"))return "409 Conflict";
            string tmp=Path.Combine(Path.GetDirectoryName(target),Path.GetRandomFileName());
            try{
                using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    file.Write(data,0,data.Length);file.Flush(true);
                }
                if(info.Exists)File.Replace(tmp,target,null);
                else File.Move(tmp,target);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
            revision=Revision(data);
            return "200 OK";
        }
    }
}
