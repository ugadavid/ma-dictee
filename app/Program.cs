namespace MaDictee;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MaDictee", "Alpes-Dev");
        if (args is ["--essai"])
            profile = Path.Combine(Path.GetTempPath(), "MaDictee-" + Guid.NewGuid());
        using var main = new Studio(profile);
        Application.Run(main);
    }
}
