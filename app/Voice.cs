using NAudio.Wave;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MaDictee;

internal delegate void AudioFrame(ReadOnlySpan<short> samples);

internal interface IAudio : IDisposable
{
    void Start(AudioFrame receive, Action<bool> stopped, CancellationToken token);
    void Stop();
}

internal sealed class Microphone : IAudio
{
    readonly WaveInEvent input=new() {
        DeviceNumber=-1, WaveFormat=new WaveFormat(LocalWhisper.Rate,16,1),
        BufferMilliseconds=50, NumberOfBuffers=3
    };

    public void Start(AudioFrame receive,Action<bool> stopped,CancellationToken token)
    {
        if(WaveInEvent.DeviceCount==0) throw new NoInputException();
        input.DataAvailable+=(_,e)=>{
            try { receive(MemoryMarshal.Cast<byte,short>(e.Buffer.AsSpan(0,e.BytesRecorded))); }
            finally { Array.Clear(e.Buffer); }
        };
        input.RecordingStopped+=(_,e)=>stopped(e.Exception==null);
        token.ThrowIfCancellationRequested();
        input.StartRecording();
    }

    public void Stop()=>input.StopRecording();
    public void Dispose()=>input.Dispose();
}

internal sealed class NoInputException : Exception;

internal record SpeechSource(Func<IAudio> Open,Func<IDecoder> Load,bool Test=false)
{
    internal static SpeechSource Local=>new(()=>new Microphone(),
        ()=>new LocalWhisper(Path.Join(AppContext.BaseDirectory,"models")));
}

// Un seul tampon par prise. Aucun appel de l'interface depuis le pilote.
internal sealed class PcmBuffer : IDisposable
{
    readonly float[] pcm=new float[90*LocalWhisper.Rate];
    readonly Lock gate=new();
    int count;
    bool closed;
    internal volatile int Level;
    internal volatile bool Signal, Full;
    internal long Last=Environment.TickCount64;

    internal void Append(ReadOnlySpan<short> data)
    {
        lock(gate)
        {
            if(closed || data.IsEmpty)return;
            double power=0;
            foreach(short sample in data)
            {
                if(count>=pcm.Length){Full=true;break;}
                float value=sample/32768f;
                pcm[count++]=value;
                power+=value*value;
            }
            Level=Math.Clamp((int)(700*Math.Sqrt(power/data.Length)),0,100);
            if(Level>=3)Signal=true;
            Interlocked.Exchange(ref Last,Environment.TickCount64);
        }
    }

    internal float[] Read()
    {
        lock(gate)
        {
            // Le contexte Whisper requiert au moins une seconde, même pour un ordre bref.
            return count==0?[]:pcm[..Math.Max(LocalWhisper.Rate,count)];
        }
    }

    public void Dispose(){lock(gate){closed=true;Array.Clear(pcm);}}
}

// Pilotage sur le fil UI. Les appels au pilote et au décodeur restent sur des workers.
// Les deux verrous restent acquis jusqu'au vrai retour du worker, même après abandon.
internal sealed class Voice(SpeechSource source, Diagnostics trace, Action<object> send) : IDisposable
{
    sealed class Take(Guid id)
    {
        internal readonly Guid Id=id;
        internal readonly CancellationTokenSource Cancel=new();
        internal readonly TaskCompletionSource Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource<bool> Ended=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly PcmBuffer Buffer=new();
        internal bool Listening;
    }

    Task<IDecoder> model=Task.Run(source.Load);
    readonly SemaphoreSlim device=new(1), inference=new(1);
    Take? current;
    bool disposed;
    internal bool Idle=>current==null && device.CurrentCount==1;

    internal void Command(Guid id,string action)
    {
        if(disposed)return;
        if(action=="start")
        {
            if(current!=null){Reject(id,"busy");return;}
            current=new(id);
            _=Run(current);
        }
        else if(current?.Id==id)
        {
            if(action=="cancel" || !current.Listening)Abort();
            else current.Release.TrySetResult();
        }
    }

    internal void Abort()
    {
        if(current is not {} take)return;
        current=null;
        take.Cancel.Cancel();
        trace.Record(take.Id,"finish","cancelled");
        send(new {kind="voice",id=take.Id,state="cancelled"});
    }

    void Reject(Guid id,string cause)
    {
        trace.Record(id,"finish","failed",cause:cause);
        send(new {kind="voice",id,state="error",cause});
    }

    async Task Capture(Take t, CancellationToken token)
    {
        if(!await device.WaitAsync(0,token))throw new BusyException();
        var opened=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var done=Task.Run(async ()=>{
            try
            {
                token.ThrowIfCancellationRequested();
                using var audio=source.Open();
                token.ThrowIfCancellationRequested();
                audio.Start(t.Buffer.Append,ok=>t.Ended.TrySetResult(ok && t.Release.Task.IsCompleted),token);
                opened.TrySetResult();
                try { await t.Release.Task.WaitAsync(token); }
                finally
                {
                    audio.Stop();
                    await t.Ended.Task.WaitAsync(TimeSpan.FromSeconds(2));
                }
            }
            catch(Exception e){opened.TrySetException(e);throw;}
            finally { device.Release(); }
        });
        await opened.Task.WaitAsync(TimeSpan.FromSeconds(8),token);
        token.ThrowIfCancellationRequested();
        t.Listening=true;
        var clock=Stopwatch.StartNew();
        trace.Record(t.Id,"capture","ready");
        send(new {kind="voice",id=t.Id,state="listening"});
        bool signal=false;
        while(true)
        {
            token.ThrowIfCancellationRequested();
            if(t.Ended.Task.IsCompleted && !t.Release.Task.IsCompleted)throw new LostException();
            if(!signal && t.Buffer.Signal){signal=true;trace.Record(t.Id,"signal","ready");}
            if(t.Release.Task.IsCompleted)break;
            if(clock.ElapsedMilliseconds>2500 && Environment.TickCount64-Interlocked.Read(ref t.Buffer.Last)>2500)
                throw new LostException();
            if(t.Buffer.Full || clock.Elapsed.TotalSeconds>=90)throw new TimeoutException();
            send(new {kind="voice",id=t.Id,state="meter",ms=clock.ElapsedMilliseconds,level=t.Buffer.Level});
            await Task.WhenAny(t.Release.Task,t.Ended.Task,Task.Delay(100,token));
        }
        trace.Record(t.Id,"stop","pending");
        send(new {kind="voice",id=t.Id,state="closing",ms=clock.ElapsedMilliseconds});
        await done.WaitAsync(TimeSpan.FromMilliseconds(2250),token);
        if(!await t.Ended.Task || t.Buffer.Full)throw new LostException();
        trace.Record(t.Id,"stop","verified");
    }

    sealed class LostException : Exception;
    sealed class BusyException : Exception;

    async Task Run(Take t)
    {
        Guid id=t.Id;
        var token=t.Cancel.Token;
        string phase="model";
        try
        {
            trace.Record(id,"model","pending");
            var decoder=await model.WaitAsync(TimeSpan.FromSeconds(20),token);
            token.ThrowIfCancellationRequested();
            phase="open";
            trace.Record(id,"permission","windows");
            trace.Record(id,"open","pending");
            await Capture(t,token);
            token.ThrowIfCancellationRequested();
            phase="decode";
            send(new {kind="voice",id,state="processing"});
            trace.Record(id,"decode","pending");
            float[] data=t.Buffer.Read();
            t.Buffer.Dispose();
            var job=Task.Run(async ()=>{
                try
                {
                    await inference.WaitAsync(token);
                    try { return await decoder.Decode(data,token); }
                    finally { inference.Release(); }
                }
                finally { Array.Clear(data); }
            });
            string words=await job.WaitAsync(TimeSpan.FromSeconds(45),token);
            if(current!=t)return;
            trace.Record(id,"final",words==""?"silence":"ready");
            send(new {kind="voice",id,state="final",words});
        }
        catch(Exception ex)
        {
            if(current!=t)return;
            string reason=ex switch {
                TimeoutException=>phase=="open" && t.Listening?
                    t.Release.Task.IsCompleted?"stop_timeout":"limit":phase+"_timeout",
                NoInputException=>"absent", LostException=>"lost", BusyException=>"busy",
                UnauthorizedAccessException when phase=="open"=>"denied",
                NAudio.MmException mm when (int)mm.Result==12=>"denied",
                _=>phase=="open" && t.Listening?"lost":phase
            };
            Reject(id,reason);
            if(model.IsFaulted)model=Task.Run(source.Load);
        }
        finally
        {
            t.Cancel.Cancel();
            t.Buffer.Dispose();
            if(current==t)current=null;
        }
    }

    public void Dispose()
    {
        disposed=true;
        Abort();
        _=model.ContinueWith(async task=>{
            if(!task.IsCompletedSuccessfully)return;
            await inference.WaitAsync();
            task.Result.Dispose();
        },TaskScheduler.Default);
    }
}
