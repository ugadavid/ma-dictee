namespace MaDictee;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
#if VOICE_KEYBOARD
        if(args is not ([] or ["--recette"] or ["--essai"]))return;
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var profile=args is ["--essai"]?Path.Join(Path.GetTempPath(),"MaDictee-"+Guid.NewGuid()):
            Path.Join(local,"MaDictee",args.Length==0?"Clavier-Dev":"MD-003c");
        using var main=new Studio(profile,args.Length==0?"development":"trial",
            args.Length==0?Path.Join(local,"McSkys","Logs","Ma-Dictee"):null,
            speech:SpeechSource.Local,chromePort:48940);
        AppDomain.CurrentDomain.UnhandledException+=(_,e)=>{
            if(e.ExceptionObject is Exception error)main.Fatal(error);
        };
        Application.Run(main);
#else
        if(args.Length>0&&args[0].StartsWith("chrome-extension://",StringComparison.Ordinal)){
            Environment.ExitCode=ChatLink.Relay(args);return;
        }
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        bool simulate=args is ["--simulation"] or ["--banc"];
        using var host=simulate?null:new ChatHost();
        if(host!=null&&!host.Enter())return;
#if NATIVE_BENCH
        if(args is ["--fixture",var sample]&&host!=null)NativeBench.Run(host,sample);
#else
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var profile = Path.Combine(local, "MaDictee", "Alpes-Dev");
        string environment = "development";
        string? logs = Path.Combine(local, "McSkys", "Logs", "Ma-Dictee");
        if (args is ["--essai"])
        {
            profile = Path.Combine(Path.GetTempPath(), "MaDictee-" + Guid.NewGuid());
            environment = "trial";
            logs = null;
        }
        if (args is ["--banc"])
        {
            profile = Path.Combine(local, "MaDictee", "MD-001b");
            environment = "bench";
            logs = null;
        }
        if(args is ["--simulation"] or ["--recette"])
        {
            profile=Path.Combine(local,"MaDictee",simulate?"MD-003b-simulation":"MD-003b");
            environment="trial";
            logs=null;
        }
        using var main = new Studio(profile, environment, logs, speech:simulate?null:SpeechSource.Local,
            chromePort:args is ["--recette"]?48938:ChromeLink.Port);
        main.CursorTarget.Host=host;
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception error) main.Fatal(error);
        };
        Application.Run(main);
#endif
#endif
    }
}
