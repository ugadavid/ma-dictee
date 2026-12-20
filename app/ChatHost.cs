using Microsoft.Win32;
using System.Security.Principal;
using System.Text.Json;

namespace MaDictee;

// Le verrou couvre aussi le profil et reste pris jusqu'au retrait, après
// confirmation de la fermeture. Le relais ne publie jamais de déclaration.
internal sealed class ChatHost : IDisposable
{
    internal const string Name="fr.mcskys.madictee.chat032";
    internal const string PathKey=@"Software\Google\Chrome\NativeMessagingHosts\"+Name;
    readonly string key, file, manifest;
    readonly Mutex owner;
    bool held;
    internal string Status { get; private set; }="inactive";
    internal static string Extension=>Path.Join(AppContext.BaseDirectory,"chat");

    internal ChatHost(string path=PathKey,string? folder=null){
        key=path;
        string exe=Environment.ProcessPath!;
        file=Path.Join(folder??AppContext.BaseDirectory,Name+".json");
        manifest=JsonSerializer.Serialize(new{name=Name,description="Ma Dictee 0.3.2",path=exe,
            type="stdio",allowed_origins=new[]{ChatLink.Origin}},Wire.Json);
        using var id=WindowsIdentity.GetCurrent();
        owner=new Mutex(false,@"Global\MaDictee.Chat032."+id.User+"."+Path.GetFileName(path));
    }
    internal bool Enter(){
        if(held)return true;
        try{return held=owner.WaitOne(0);}
        catch(AbandonedMutexException){return held=true;}
    }
    bool Ours(RegistryKey k,bool complete){
        if(k.SubKeyCount!=0||k.ValueCount is <1 or >2||
           k.GetValue("Owner") as string!=file||k.GetValueKind("Owner")!=RegistryValueKind.String)return false;
        if(k.ValueCount==1)return !complete;
        return k.GetValue("") as string==file&&k.GetValueKind("")==RegistryValueKind.String;
    }
    bool Verified(){
        using var k=Registry.CurrentUser.OpenSubKey(key);
        return k!=null&&Ours(k,true)&&File.ReadAllText(file)==manifest;
    }
    internal Action? BeforeCheck {get;set;}
    internal string Publish(){
        if(!held)throw new InvalidOperationException();
        try{
            if(!File.Exists(Environment.ProcessPath))return Status="missing";
            using var old=Registry.CurrentUser.OpenSubKey(key);
            if(old!=null&&!Ours(old,false))return Status="conflict";
            // Un contenu différent n'est remplaçable que si cette déclaration
            // identifie précisément notre dossier et notre version.
            bool exists=File.Exists(file);
            if(!exists||File.ReadAllText(file)!=manifest){
                if(exists&&old==null)return Status="conflict";
                string tmp=file+"."+Guid.NewGuid().ToString("N");
                try{
                    File.WriteAllText(tmp,manifest);
                    if(File.ReadAllText(tmp)!=manifest)return Status="mismatch";
                    File.Move(tmp,file,exists);
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
            }
            using(var k=Registry.CurrentUser.CreateSubKey(key)){
                if(old==null){
                    if(k.ValueCount!=0||k.SubKeyCount!=0)return Status="conflict";
                    k.SetValue("Owner",file);
                }
                if(!Ours(k,false))return Status="conflict";
                if(k.ValueCount==1)k.SetValue("",file);
            }
            BeforeCheck?.Invoke();
            return Status=Verified()?"verified":"mismatch";
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){
            return Status="failed";
        }
    }
    internal bool Withdraw(){
        if(!held)return false;
        try{
            using(var current=Registry.CurrentUser.OpenSubKey(key)){
                if(current==null)return true;
                if(!Ours(current,false))return false;
            }
            Registry.CurrentUser.DeleteSubKey(key,false);
            using var check=Registry.CurrentUser.OpenSubKey(key);
            return check==null;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException){
            return false;
        }
    }
    internal static void AfterRelay(){
        // Après la mort brutale de Studio, la fin du tube libère aussi HKCU.
        // Si un Studio existe déjà, lui seul reste propriétaire.
        using var h=new ChatHost();
        if(h.Enter())h.Withdraw();
    }
    public void Dispose(){
        if(held){held=false;owner.ReleaseMutex();}
        owner.Dispose();
    }
}
