using System.ComponentModel;
using System.Runtime.InteropServices;

// Un bureau Win32 non affiché par processus enfant. Aucun changement de bureau
// interactif, aucune frappe globale et aucun repli sur le bureau de l'utilisateur.
internal static class TestDesktop
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateDesktop(string name, nint device, nint mode,
        uint flags, uint access, nint security);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfo
    {
        public int size;
        public nint reserved;
        public string desktop;
        public nint title;
        public uint x,y,width,height,columns,lines,attributes,flags;
        public ushort show, count;
        public nint data,input,output,error;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Child { public nint process, thread; public int id, threadId; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcess(string app, string line, nint pa, nint ta, bool inherit,
        uint flags, nint env, string? cwd, ref StartupInfo startup, out Child child);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll")]
    static extern uint WaitForSingleObject(nint handle, uint timeout);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetExitCodeProcess(nint process, out int exit);
    [DllImport("kernel32.dll")]
    static extern bool TerminateProcess(nint process, uint exit);
    [DllImport("user32.dll")]
    static extern bool CloseDesktop(nint handle);

    public static int Run(string phase, string name, string output)
    {
        string desk = "Recette-" + Guid.NewGuid();
        var desktop = CreateDesktop(desk, 0, 0, 0, 0x01ff, 0);
        if (desktop == 0) throw new Win32Exception();
        try
        {
            var startup = new StartupInfo { size = Marshal.SizeOf<StartupInfo>(), desktop = desk };
            string exe = Environment.ProcessPath!;
            if (!CreateProcess(exe, $"\"{exe}\" {phase} {name}", 0, 0, false, 0x08000000 /* CREATE_NO_WINDOW */,
                0, null, ref startup, out var child)) throw new Win32Exception();
            CloseHandle(child.thread);
            try
            {
                if (WaitForSingleObject(child.process, 60000) != 0)
                {
                    TerminateProcess(child.process, 2);
                    throw new TimeoutException(phase);
                }
                if (!GetExitCodeProcess(child.process, out var code)) throw new Win32Exception();
                return code;
            }
            finally
            {
                CloseHandle(child.process);
                var log = Path.Combine(output, name + "-" + phase + ".txt");
                if (File.Exists(log)) Console.Write(File.ReadAllText(log));
            }
        }
        finally { CloseDesktop(desktop); }
    }

    [DllImport("user32.dll")]
    private static extern nint GetActiveWindow();
    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint hwnd, uint command);
    [DllImport("user32.dll")]
    private static extern nint GetDlgItem(nint dialog, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SendMessage(nint hwnd, uint msg, nint wParam, nint lParam);

    // La boucle modale de MessageBox traite les messages du minuteur WinForms.
    // Ne répondre qu'à la boîte active du thread de test, propriétaire vérifié.
    public static async Task StayAfterClose(Form owner)
    {
        bool refused = false;
        using var timer = new System.Windows.Forms.Timer { Interval = 100 };
        timer.Tick += (_, _) =>
        {
            var dialog = GetActiveWindow();
            if (dialog == 0 || GetWindow(dialog, 4 /* GW_OWNER */) != owner.Handle) return;
            var no = GetDlgItem(dialog, (int)DialogResult.No);
            if (no == 0 || GetDlgItem(dialog, (int)DialogResult.Yes) == 0) return;
            timer.Stop();
            refused = true;
            SendMessage(no, 0x00F5 /* BM_CLICK */, 0, 0);
        };
        timer.Start();
        owner.Close();
        for (int i = 0; i < 50 && !refused && !owner.IsDisposed; i++) await Task.Delay(100);
        if (!refused || owner.IsDisposed) throw new Exception("La fermeture doit proposer de rester.");
        Console.WriteLine("OK avertissement Windows, réponse Non");
    }
}
