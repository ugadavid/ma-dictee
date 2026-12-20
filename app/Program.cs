namespace MaDictee;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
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
        bool simulate=args is ["--simulation"] or ["--banc"];
        if(args is ["--simulation"] or ["--recette"])
        {
            profile=Path.Combine(local,"MaDictee",simulate?"MD-002b-simulation":"MD-002b");
            environment="trial";
            logs=null;
        }
        using var main = new Studio(profile, environment, logs, speech:simulate?null:SpeechSource.Local,
            chromePort:args is ["--recette"]?48929:ChromeLink.Port);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception error) main.Fatal(error);
        };
        Application.Run(main);
    }
}
