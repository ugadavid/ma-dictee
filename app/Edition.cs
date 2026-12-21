using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

namespace MaDictee;

internal static class Edition
{
    static readonly Assembly Assembly = typeof(Studio).Assembly;
    static readonly Dictionary<string,string?> Tags = Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .ToDictionary(a=>a.Key,a=>a.Value);
    internal static string Label => Tags["PublicVersion"]!;
    internal static bool Installed => !string.IsNullOrEmpty(Tags["Inno"]);

    internal static object Describe(string runtime,string environment,string speech)
    {
        var os=Environment.OSVersion.Version;
        var revision=Tags["Revision"];
        return new {
            label=Label, numeric=Assembly.GetName().Version!.ToString(),
            date=Tags["BuiltUtc"]+" UTC",
            revision=revision is {Length:>=12}?revision[..12]:"hors livraison",
            system=$"Windows {(os.Build>=22000?11:os.Major)} · {os.Build} · {RuntimeInformation.ProcessArchitecture}",
            mode=(environment switch {
                "installed"=>"Installation personnelle", "development"=>"Développement",
                "trial"=>"Essai", "bench"=>"Banc local", _=>"Test"
            })+" · "+(speech switch {"local"=>"dictée réelle","audio"=>"audio de test",_=>"simulation"}),
            dotnet=Environment.Version.ToString(),
            forms=FileVersionInfo.GetVersionInfo(typeof(Form).Assembly.Location).FileVersion,
            sdk=typeof(CoreWebView2).Assembly.GetName().Version!.ToString(),runtime,
            naudio=Tags["NAudio"],whisper=Tags["Whisper"],inno=Tags["Inno"]
        };
    }
}
