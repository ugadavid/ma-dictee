using Microsoft.Web.WebView2.WinForms;
using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace MaDictee;

// Fenêtre sans propriétaire : la réduction de Studio n'affecte pas le flottant.
internal sealed class FloatingPanel : Form
{
    internal readonly WebView2 View = new() { Dock = DockStyle.Fill };
    private bool slim,remote;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool Remote
    {
        get=>remote;
        set{
            remote=value;
            if(IsHandleCreated)UpdateStyles();
        }
    }
    protected override CreateParams CreateParams{
        get{var p=base.CreateParams;if(remote)p.ExStyle|=0x08000000;return p;}
    }
    protected override bool ShowWithoutActivation=>remote;
    protected override void WndProc(ref Message m){
        if(remote&&m.Msg==0x21){m.Result=3;return;} // WM_MOUSEACTIVATE / MA_NOACTIVATE
        base.WndProc(ref m);
    }

    internal FloatingPanel()
    {
        Text = "Ma Dictée · Audio simulé";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = true;
        TopMost = true;
        Controls.Add(View);
        DpiChanged += (_, _) => BeginInvoke(() => Fit(Location));
        SystemEvents.DisplaySettingsChanged += ScreensChanged;
        SystemEvents.UserPreferenceChanged += WorkAreaChanged;
    }

    private void WorkAreaChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.Desktop) ScreensChanged(sender, e);
    }

    private void ScreensChanged(object? sender, EventArgs e)
    {
        if (IsHandleCreated && !IsDisposed) BeginInvoke(() => Fit(Location));
    }

    internal void Present(bool capsule, Rectangle main)
    {
        slim = capsule;
        var origin = Visible ? Location : new Point(main.Right - LogicalToDeviceUnits(438),
            main.Top + main.Height / 3);
        Fit(origin);
        if (!Visible)
        {
            Show();
            if(!remote){Activate();View.Focus();}
        }
    }

    internal void MoveWithPointer(int x, int y)
    {
        var p = Cursor.Position;
        Fit(new Point(p.X - LogicalToDeviceUnits(x), p.Y - LogicalToDeviceUnits(y)), Screen.FromPoint(p));
    }

    private void Fit(Point origin, Screen? screen = null)
    {
        var work = (screen ?? Screen.FromPoint(origin)).WorkingArea;
        int w = Math.Min(work.Width, LogicalToDeviceUnits(slim ? 375 : 408));
        int h = Math.Min(work.Height, LogicalToDeviceUnits(slim ? 76 : 352));
        Bounds = new Rectangle(Math.Clamp(origin.X, work.Left, work.Right - w),
            Math.Clamp(origin.Y, work.Top, work.Bottom - h), w, h);
        if (Region != null && maskSize == Size) return;
        maskSize = Size;
        using var contour = new GraphicsPath();
        int diameter = slim ? h : LogicalToDeviceUnits(42);
        contour.AddArc(0, 0, diameter, diameter, 180, 90);
        contour.AddArc(w - diameter, 0, diameter, diameter, 270, 90);
        contour.AddArc(w - diameter, h - diameter, diameter, diameter, 0, 90);
        contour.AddArc(0, h - diameter, diameter, diameter, 90, 90);
        contour.CloseFigure();
        Region = new Region(contour);
    }

    private Size maskSize;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.DisplaySettingsChanged -= ScreensChanged;
            SystemEvents.UserPreferenceChanged -= WorkAreaChanged;
        }
        base.Dispose(disposing);
    }
}
