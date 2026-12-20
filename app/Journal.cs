using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace MaDictee;

internal sealed record Limits(int Days = 7, int FileBytes = 512 * 1024, int TotalBytes = 8 * 1024 * 1024)
{
    internal static Limits Configured()
    {
        static int Value(string key, int fallback, int max) =>
            int.TryParse(Environment.GetEnvironmentVariable("MD_LOG_" + key), out int n)
                ? Math.Clamp(n, 1, max) : fallback;
        int total = Value("MB", 8, 128) << 20;
        return new(Value("DAYS", 7, 90), Math.Min(total, Value("KB", 512, 4096) << 10), total);
    }
}

// Un seul consommateur par instance. Aucune attente disque dans les contrôles.
internal sealed class Journal : IDisposable
{
    internal readonly string Folder;
    private readonly Limits limits;
    private readonly Channel<Fact> channel = Channel.CreateBounded<Fact>(512);
    private readonly Task writer;
    private readonly Guid session;
    private readonly TimeProvider clock;
    internal volatile bool Degraded, Gap;
    internal volatile string Previous = "";
    internal volatile bool Interrupted;
    private FileStream? lease;

    internal Journal(string folder, Guid session, TimeProvider clock, Limits? limits = null)
    {
        Folder = folder;
        this.session = session;
        this.clock = clock;
        this.limits = limits ?? Limits.Configured();
        writer = Task.Run(Write);
    }

    internal void Post(Fact item)
    {
        if (!channel.Writer.TryWrite(item)) Gap = true;
    }

    private async Task Write()
    {
        var batch = new List<Fact>();
        try
        {
            while (await channel.Reader.WaitToReadAsync())
            {
                batch.Clear();
                while (batch.Count < 64 && channel.Reader.TryRead(out var item)) batch.Add(item);
                try
                {
                    Directory.CreateDirectory(Folder);
                    using var gate = Acquire();
                    if (lease == null)
                    {
                        lease = new(Path.Join(Folder, session + ".live"), FileMode.Create, FileAccess.Write,
                            FileShare.None, 1, FileOptions.DeleteOnClose);
                        Inspect();
                    }
                    Append(batch);
                    Degraded = false;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
                {
                    Degraded = Gap = true;
                }
            }
        }
        finally { lease?.Dispose(); }
    }

    private FileStream Acquire()
    {
        for (int i = 0; ; ++i)
        {
            try { return new(Path.Join(Folder, "write.lock"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None); }
            catch (IOException) when (i < 50) { Thread.Sleep(10); }
        }
    }

    private List<FileInfo> Files() => new DirectoryInfo(Folder).GetFiles("md-*.jsonl")
        .Where(f => !f.Attributes.HasFlag(FileAttributes.ReparsePoint) &&
            System.Text.RegularExpressions.Regex.IsMatch(f.Name,@"^md-[0-9]{8}-[0-9]{6,9}\.jsonl$"))
        .OrderBy(f => f.Name).ToList();

    private void Inspect()
    {
        // Ne pas importer de texte du disque dans le rapport ou le navigateur.
        var last = new Dictionary<Guid, (DateTimeOffset time, string action, string step, HashSet<Guid> open)>();
        foreach (var file in Files())
        {
            using (var stream = file.Open(FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
            {
                long n = stream.Length;
                while (n > 0)
                {
                    stream.Position = n - 1;
                    if (stream.ReadByte() == '\n') break;
                    n--;
                }
                if (stream.Length != n) { stream.SetLength(n); Gap = true; }
            }
            foreach (string line in File.ReadLines(file.FullName))
            {
                try
                {
                    var f = JsonSerializer.Deserialize<Fact>(line, Wire.Json);
                    if (f?.Session == null || f.Session == session || f.Step == null ||
                        !Diagnostics.Actions.ContainsKey(f.Action ?? "") || !Diagnostics.Steps.Contains(f.Step)) continue;
                    if (f.Observed == "shutdown") { last[f.Session]=(f.Utc,"lifecycle","shutdown",[]); continue; }
                    var open = last.GetValueOrDefault(f.Session).open ?? [];
                    if (f.Step == "request") open.Add(f.Operation);
                    if (f.Step == "finish") open.Remove(f.Operation);
                    last[f.Session] = (f.Utc, f.Action!, f.Step, open);
                }
                catch (JsonException) { Gap = true; }
            }
        }
        foreach (var (id, state) in last.OrderByDescending(row => row.Value.time))
        {
            if (File.Exists(Path.Join(Folder, id + ".live"))) continue;
            if (state.step=="shutdown") break;
            Previous = $"Fin non attestée · cause inconnue · {state.time:u} · {state.action} / {state.step} · " +
                $"{state.open.Count} opération(s) à examiner · {id}";
            Interrupted = true;
            break;
        }
    }

    private void Append(List<Fact> batch)
    {
        var files = Files();
        foreach (var old in files.Where(f => f.LastWriteTimeUtc < clock.GetUtcNow().UtcDateTime.AddDays(-limits.Days)).ToArray())
        {
            old.Delete();
            files.Remove(old);
        }
        long total = files.Sum(f => f.Length);
        foreach (var fact in batch)
        {
            byte[] line = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(fact, Wire.Json) + "\n");
            if (line.Length > limits.FileBytes) { Gap = true; continue; }
            string prefix = $"md-{fact.Utc:yyyyMMdd}-";
            var file = files.LastOrDefault(f => f.Name.StartsWith(prefix, StringComparison.Ordinal));
            if (file == null || file.Length + line.Length > limits.FileBytes)
            {
                int index = file!=null && int.TryParse(Path.GetFileNameWithoutExtension(file.Name).Split('-').Last(),out int last)
                    ? last+1 : 0;
                string path;
                do { path = Path.Join(Folder, $"{prefix}{index++:D6}.jsonl"); } while (File.Exists(path));
                file = new FileInfo(path);
                files.Add(file);
            }
            while (total + line.Length > limits.TotalBytes && files.Count > 1)
            {
                var old = files.First(f => f != file);
                total -= old.Length;
                old.Delete();
                files.Remove(old);
            }
            using (var stream = file.Open(FileMode.Append, FileAccess.Write, FileShare.Read)) stream.Write(line);
            total += line.Length;
            file.Refresh();
        }
    }

    public void Dispose()
    {
        channel.Writer.TryComplete();
        writer.Wait(1500);
    }
}
