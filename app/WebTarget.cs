using System.Diagnostics;
using System.Text.Json;

namespace MaDictee;

// La commande volontaire ouvre son propre Chrome de travail. Aucun port de
// débogage, aucune connexion à une instance ou un profil existant.
internal sealed class WebTarget : IDisposable
{
    Process? client;
    internal bool TestPage{get;set;}
    bool pending;
    int pid;
    internal int Pid=>client is {HasExited:false}?pid:0;
    internal bool CanErase{get;private set;}
    internal async Task<bool> Open()
    {
        if(Pid!=0||pending)return false;
        string folder=Path.Join(AppContext.BaseDirectory,"cursor");
        string? node=new[]{Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs","node.exe"),
            Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","nodejs","node.exe")}.FirstOrDefault(File.Exists);
        if(node==null||!File.Exists(Path.Join(folder,"node_modules","playwright-core","package.json")))return false;
        try{
            var start=new ProcessStartInfo(node){
                WorkingDirectory=folder,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardInput=true,RedirectStandardOutput=true,
                StandardInputEncoding=new System.Text.UTF8Encoding(false),StandardOutputEncoding=System.Text.Encoding.UTF8
            };
            start.ArgumentList.Add(Path.Join(folder,TestPage?"Target.cjs":"browser.cjs"));
            client=Process.Start(start)!;
            var answer=await Exchange(new{op="open"},12000);
            pid=answer.GetProperty("pid").GetInt32();
            return pid>0;
        }catch{Dispose();return false;}
    }
    internal async Task<JsonElement> Exchange(object message,int timeout=1300)
    {
        if(pending||client==null)throw new InvalidOperationException();
        pending=true;
        try{
            await client.StandardInput.WriteLineAsync(JsonSerializer.Serialize(message,Wire.Json));
            string line=await client.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromMilliseconds(timeout))??"";
            if(line.Length>4096)throw new InvalidOperationException();
            return JsonSerializer.Deserialize<JsonElement>(line);
        }catch{Dispose();throw;}
        finally{pending=false;}
    }
    internal async void Forget(){
        if(pending||Pid==0)return;
        try{await Exchange(new{op="forget"});}
        catch(Exception e) when(e is not OutOfMemoryException){ /* Échange rompu, le client est fermé. */ }
    }
    internal async Task<NativeField.Slice?> Aim(Guid id)
    {
        var a=await Exchange(new{op="aim",id});
        if(!a.TryGetProperty("start",out var start))return null;
        CanErase=a.GetProperty("previous").GetBoolean();
        return new(start.GetInt32(),a.GetProperty("end").GetInt32(),0,
            a.GetProperty("left").GetString()!,"",a.GetProperty("right").GetString()!);
    }
    internal async Task<string> Apply(Guid id,string fragment,int erase){
        var a=await Exchange(new{op="apply",id,fragment,erase});
        return a.GetProperty("result").GetString() switch{
            "verified"=>"verified","lost"=>"lost","refused"=>"refused","mismatch"=>"mismatch",_=>"unknown"
        };
    }
    public void Dispose(){
        pid=0;
        try{client?.StandardInput.Close();}catch(IOException){}
        client?.Dispose();
        client=null;
    }
}
