using System.Diagnostics;
using MaDictee;
using NAudio.Wave;

internal static partial class Program
{
    static float[] Clip(string name)
    {
        if(name is "silence" or "bruit")
        {
            var pcm=new float[3*LocalWhisper.Rate];
            var random=new Random(42);
            if(name=="bruit")for(int i=0;i<pcm.Length;i++)pcm[i]=(random.NextSingle()-.5f)*.08f;
            return pcm;
        }
        using var input=new WaveFileReader(Path.Combine("..","samples",name+".wav"));
        if(input.WaveFormat.SampleRate!=16000||input.WaveFormat.Channels!=1||input.WaveFormat.BitsPerSample!=16)
            throw new InvalidDataException();
        var samples=new float[input.Length/2];
        int n=input.ToSampleProvider().Read(samples,0,samples.Length);
        return samples[..n];
    }

    static async Task<int> Measure(string model)
    {
        var p=Process.GetCurrentProcess();
        var clock=Stopwatch.StartNew();
        using var engine=new LocalWhisper(Path.Combine("..","models"),model);
        Console.WriteLine($"{model} chargement {clock.ElapsedMilliseconds} ms");
        foreach(string name in new[]{"train","train","marche","grenoble","alias","ordre","court","pause","annuler","reprise","mot","dernier","ligne","phrase","reflexion","stop","ponctuation","silence","bruit","long"})
        {
            var samples=Clip(name);
            clock.Restart();
            var cpu=p.TotalProcessorTime;
            string words=await engine.Decode(samples,CancellationToken.None);
            p.Refresh();
            Console.WriteLine($"{name} {samples.Length/16000d:F2}s {clock.ElapsedMilliseconds} ms cpu={(p.TotalProcessorTime-cpu).TotalMilliseconds:F0} ms pic={p.PeakWorkingSet64/1048576} Mio | {words}");
        }
        return 0;
    }
}
