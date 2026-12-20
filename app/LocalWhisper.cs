using Whisper.net;
using System.Security.Cryptography;

namespace MaDictee;

internal interface IDecoder : IDisposable
{
    Task<string> Decode(float[] samples,CancellationToken cancel);
}

internal sealed class LocalWhisper : IDecoder
{
    internal const int Rate=16000;
    readonly WhisperFactory factory;
    readonly WhisperVadFactory detection;

    internal LocalWhisper(string folder,string model="base")
    {
        string Check(string name,string hash)
        {
            string path=Path.Join(folder,"ggml-"+name+".bin");
            using var stream=File.OpenRead(path);
            if(Convert.ToHexStringLower(SHA256.HashData(stream))!=hash)throw new InvalidDataException();
            return path;
        }
        string vad=Check("silero-v5.1.2","29940d98d42b91fbd05ce489f3ecf7c72f0a42f027e4875919a28fb4c04ea2cf");
        string weights=Check(model,model=="base"?
            "60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe":
            "ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb");
        factory=WhisperFactory.FromPath(weights,new WhisperFactoryOptions{UseGpu=false,DelayInitialization=false});
        try { detection=WhisperVadFactory.FromPath(vad); }
        catch { factory.Dispose(); throw; }
    }

    public async Task<string> Decode(float[] samples,CancellationToken cancel)
    {
        using var vad=detection.CreateBuilder().WithUseGpu(false).WithThreads(1)
            .WithMinSpeechDuration(TimeSpan.FromMilliseconds(120)).Build();
        if(samples.Length==0 || !vad.DetectSpeech(samples).Any())return "";
        cancel.ThrowIfCancellationRequested();
        using var processor=factory.CreateBuilder().WithLanguage("fr").WithNoContext()
            .WithPrompt("Dictée en français. Ponctuation, mot, ligne, phrase, reprise, efface, annule, stop.")
            .WithThreads(Math.Clamp(Environment.ProcessorCount/2,1,4))
            .WithTemperature(0).WithTemperatureInc(0).WithProbabilities().Build();
        var final=new SortedDictionary<TimeSpan,string>();
        await foreach(var segment in processor.ProcessAsync(samples,cancel))
        {
            cancel.ThrowIfCancellationRequested();
            string text=segment.Text.Trim();
            if(text.Length>0)final[segment.Start]=text;
        }
        return string.Join(" ",final.Values);
    }

    public void Dispose(){detection.Dispose(); factory.Dispose();}
}
