using MaDictee;
using Microsoft.Win32;

internal static partial class Program
{
    static int Registration(){
        string id=Guid.NewGuid().ToString("N");
        string path=@"Software\MaDictee-Tests-"+id;
        string folder=Path.Join(Output,id,"Échantillons et essais");
        Directory.CreateDirectory(folder);
        string file=Path.Join(folder,ChatHost.Name+".json");
        try{
            using var h=new ChatHost(path,folder);
            Require(h.Enter(),"Propriétaire");
            Require(Task.Run(()=>{
                using var second=new ChatHost(path,folder);return !second.Enter()&&!second.Withdraw();
            }).Result,"Deuxième ouverture bloquée");
            Require(h.Publish()=="verified","Première déclaration");
            var stamp=File.GetLastWriteTimeUtc(file);
            var expected=File.ReadAllText(file);
            Require(h.Publish()=="verified"&&stamp==File.GetLastWriteTimeUtc(file),"Aucune réécriture");
            File.WriteAllText(file,"{}");
            Require(h.Publish()=="verified"&&File.ReadAllText(file)==expected,"Manifeste obsolète réparé");
            h.BeforeCheck=()=>Registry.SetValue(@"HKEY_CURRENT_USER\"+path,"","autre version");
            Require(h.Publish()=="mismatch"&&!h.Withdraw(),"Relecture contradictoire");
            h.BeforeCheck=null;
            Require(h.Publish()=="conflict"&&Registry.GetValue(@"HKEY_CURRENT_USER\"+path,"",null) as string=="autre version",
                "Conflit préservé");
            Registry.SetValue(@"HKEY_CURRENT_USER\"+path,"",file);
            Require(h.Withdraw()&&Registry.CurrentUser.OpenSubKey(path)==null,"Retrait");
            using var invalid=new ChatHost(path,file);
            Require(invalid.Enter()&&invalid.Publish()=="failed","Écriture impossible");
            Require(Registry.CurrentUser.OpenSubKey(path)==null,"Aucune inscription partielle");
            return 0;
        }finally{Registry.CurrentUser.DeleteSubKey(path,false);}
    }
}
