using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal static partial class Program
{
    static int Probe(string id)
    {
        const string page="https://sonde.example/Track.html";
        using var form=new Form{ClientSize=new Size(850,240)};
        using var view=new WebView2{Dock=DockStyle.Fill};
        form.Controls.Add(view);
        form.Shown+=async (_,_)=>{
            try
            {
                string audio=Path.GetFullPath("../samples/grenoble.wav");
                if(!File.Exists(audio))throw new FileNotFoundException();
                string root=Path.Join(Output,id);
                Directory.CreateDirectory(root);
                File.Copy(Path.GetFullPath("../../../tests/Track.html"),Path.Join(root,"Track.html"));
                var options=new CoreWebView2EnvironmentOptions(
                    $"--use-fake-device-for-media-stream --use-file-for-fake-audio-capture=\"{audio}%noloop\"");
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Join(Output,id+"-web"),options);
                await view.EnsureCoreWebView2Async(env);
                var core=view.CoreWebView2;
                core.SetVirtualHostNameToFolderMapping("sonde.example",root,CoreWebView2HostResourceAccessKind.Deny);
                core.NavigationStarting+=(_,e)=>e.Cancel=e.Uri!=page;
                bool allow=false;
                core.PermissionRequested+=(_,e)=>{
                    var exact=core.Source==page&&new Uri(e.Uri).GetLeftPart(UriPartial.Authority)=="https://sonde.example";
                    var ok=allow&&exact&&e.PermissionKind==CoreWebView2PermissionKind.Microphone&&e.IsUserInitiated;
                    e.SavesInProfile=false;
                    e.State=ok?CoreWebView2PermissionState.Allow:CoreWebView2PermissionState.Deny;
                    Console.WriteLine($"{env.BrowserVersionString} {e.PermissionKind} exact={exact} geste={e.IsUserInitiated} {e.State}");
                };
                for(int i=0;i<2;i++){
                    var loaded=new TaskCompletionSource();
                    core.NavigationCompleted+=(_,_)=>loaded.TrySetResult();
                    core.Navigate(page);
                    await loaded.Task.WaitAsync(TimeSpan.FromSeconds(8));
                    await Task.Delay(350);
                    allow=i==1;
                    foreach(string type in new[]{"mousePressed","mouseReleased"})
                        await core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",
                            $$"""{"type":"{{type}}","x":24,"y":18,"button":"left","clickCount":1}""");
                    await Task.Delay(i==0?700:11200);
                    allow=false;
                    Console.WriteLine(await view.ExecuteScriptAsync("window.steps"));
                }
                result=0;
            }
            catch(Exception e){Console.WriteLine(e.GetType().Name);}
            finally{form.Close();}
        };
        Application.Run(form);
        return result;
    }
}
