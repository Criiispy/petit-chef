using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;

namespace PetitKitchen {
    // Only created while the user is in the floating bar with recognition on.
    // The child exits on EOF as well as on teardown of the parent. Only status
    // words and known recipe IDs ever cross back to the UI process.
    sealed class LensSession:IDisposable {
        readonly object gate=new object();
        readonly string root;
        readonly Action<LensSession,string> notify;
        bool closed;
        StreamWriter control;

        internal LensSession(string profile,Action<LensSession,string> callback){
            root=Path.GetDirectoryName(profile);
            notify=callback;
        }
        internal void Start(){
            ThreadPool.QueueUserWorkItem(_=>Run());
        }
        static string Hash(Stream stream){
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
        }
        internal static FileStream OpenVerified(string root){
            using(var bytes=Assembly.GetExecutingAssembly().GetManifestResourceStream("KitchenLens.exe")){
                string hash=Hash(bytes);
                string folder=Path.Combine(root,"Lens",hash.Substring(0,16));
                Directory.CreateDirectory(folder);
                string file=Path.Combine(folder,"KitchenLens.exe");
                if(!File.Exists(file)){
                    string temporary=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
                    try{
                        bytes.Position=0;
                        using(var dest=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))bytes.CopyTo(dest);
                        try{File.Move(temporary,file);}catch(IOException){if(!File.Exists(file))throw;}
                    }finally{if(File.Exists(temporary))File.Delete(temporary);}
                }
                // Keep the verified image read-only through launch, including concurrent starts.
                var existing=File.OpenRead(file);
                try{
                    if(Hash(existing)!=hash)throw new InvalidDataException("KitchenLens");
                    return existing;
                }catch{existing.Dispose();throw;}
            }
        }
        void Run(){
            try{
                lock(gate)if(closed)return;
                using(var child=new Process()){
                    using(var image=OpenVerified(root)){
                        string pid;
                        using(var self=Process.GetCurrentProcess())pid=self.Id.ToString();
                        child.StartInfo=new ProcessStartInfo(image.Name,pid){
                            WorkingDirectory=Path.GetDirectoryName(image.Name),UseShellExecute=false,CreateNoWindow=true,
                            RedirectStandardInput=true,RedirectStandardOutput=true
                        };
                        lock(gate)if(closed)return;
                        child.Start();
                    }
                    using(var pipe=child.StandardInput){
                        lock(gate){
                            if(closed)return;
                            control=pipe;
                        }
                        string line;
                        while((line=child.StandardOutput.ReadLine())!=null){
                            lock(gate)if(closed)return;
                            notify(this,line);
                            if(line=="unsupported" || line=="blocked")return;
                        }
                    }
                }
            }catch(Exception){ /* A failed optional component must not interrupt the cookbook. */ }
            lock(gate)if(closed)return;
            notify(this,"blocked");
        }
        public void Dispose(){
            lock(gate){
                if(closed)return;
                closed=true;
                if(control!=null){
                    try{control.Close();}catch(IOException){}
                    control=null;
                }
            }
        }
    }
}
