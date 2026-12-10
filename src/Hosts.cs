using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace QuietFence {
internal static class Hosts {
    internal static readonly string PathName=Path.Combine(Environment.SystemDirectory,@"drivers\etc\hosts");
    [DllImport("dnsapi.dll")] internal static extern bool DnsFlushResolverCache();
    internal static string Read(string path) {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("hosts является ссылкой. Изменение отменено.");
        if(new FileInfo(path).Length>32*1024*1024)throw new IOException("Размер hosts превышает 32 МБ.");
        return Rules.Bytes.GetString(File.ReadAllBytes(path));
    }
    internal static string Write(string path,string expected,string updated) {
        using(var mutex=new Mutex(false,@"Local\SalmanTSP.QuietFence.Hosts")){
            bool locked=false;
            try{
                try{locked=mutex.WaitOne(5000);}catch(AbandonedMutexException){locked=true;}
                if(!locked)throw new IOException("Другая копия программы занята.");
                if(Read(path)!=expected)throw new IOException("hosts изменился. Открой предпросмотр заново.");
                if(expected==updated)return "";
                string id=Guid.NewGuid().ToString("N");
                string tmp=path+".quietfence-"+id+".tmp", backup=path+".quietfence-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+id.Substring(0,8)+".bak";
                try{
                    byte[] bytes=Rules.Bytes.GetBytes(updated);
                    using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes,0,bytes.Length);f.Flush(true);}
                    // Deny competing writers until the replacement finishes; allow Windows to rename the old handle.
                    using(var guard=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                        using(var memory=new MemoryStream()){
                            guard.CopyTo(memory);
                            if(Rules.Bytes.GetString(memory.ToArray())!=expected)throw new IOException("hosts изменился во время подготовки.");
                        }
                        File.Replace(tmp,path,backup,false);
                    }
                    return backup;
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
            }finally{if(locked)mutex.ReleaseMutex();}
        }
    }
}
}
