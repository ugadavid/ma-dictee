using System.Diagnostics;
using System.Text.Json;

internal static partial class Program
{
    static async Task Burst()
    {
        await Task.Delay(500);
        await Check("Échauffement","setFormat('studio');editor.value='Neige';editor.oninput();return flushDraft()");
        await Task.Delay(300);
        var times=new List<double>();
        for(int i=0;i<5;i++)
        {
            var timer=Stopwatch.StartNew();
            var value=await main.View.ExecuteScriptAsync("""
              (()=>{
                const t=performance.now();
                for(let n=0;n<100;n++){
                  editor.value='Grenoble sous la neige. '.repeat(20)+n;
                  editor.oninput();
                  if(!flushDraft())throw Error();
                }
                return performance.now()-t
              })()
              """);
            times.Add(JsonSerializer.Deserialize<double>(value));
            Console.WriteLine($"100 secours · JS {times.Last():F2} ms · réponse WebView {timer.Elapsed.TotalMilliseconds:F2} ms");
            await Task.Delay(900);
        }
        Console.WriteLine($"Médiane JS {times.Order().ElementAt(2):F2} ms");
    }
}
