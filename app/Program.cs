namespace MaDictee;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if(args is not ([] or ["--recette"] or ["--essai"]))return;
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var profile=args is ["--essai"]?Path.Join(Path.GetTempPath(),"MaDictee-"+Guid.NewGuid()):
            Path.Join(local,"MaDictee",args.Length==0?"Windows-035":"MD-003f");
        using var main=new Studio(profile,args.Length==0?Edition.Installed?"installed":"development":"trial",
            args.Length==0?Path.Join(local,"McSkys","Logs","Ma-Dictee"):null,
            speech:SpeechSource.Local,chromePort:48943);
        AppDomain.CurrentDomain.UnhandledException+=(_,e)=>{
            if(e.ExceptionObject is Exception error)main.Fatal(error);
        };
        Application.Run(main);
    }
}
