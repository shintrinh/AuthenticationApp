using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace OtpVault.Platforms;

public static class Integration
{
    public static void AutoStart(bool enabled)
    {
        var exe = Environment.ProcessPath!;
        if (Path.GetFileNameWithoutExtension(exe) == "dotnet" || exe.Any(char.IsControl)) throw new InvalidOperationException();
        if (OperatingSystem.IsWindows())
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if (enabled) key.SetValue("OtpVault", $"\"{exe}\""); else key.DeleteValue("OtpVault", false);
        }
        else
        {
            var dir = Directory.CreateDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "autostart"));
            var path = Path.Combine(dir.FullName, "otp-vault.desktop");
            if (exe.IndexOfAny(['"', (char)96, '$', '%', '\\']) >= 0) throw new InvalidOperationException();
            if (enabled) File.WriteAllText(path, $"[Desktop Entry]\nType=Application\nName=OTP Vault\nExec=\"{exe}\"\n"); else File.Delete(path);
        }
    }
    public static bool Capture()
    {
        if (OperatingSystem.IsWindows())
        {
            Process.Start(new ProcessStartInfo("ms-screenclip:") { UseShellExecute = true })?.Dispose(); return true;
        }
        foreach (var (cmd, args) in new[] { ("/usr/bin/gnome-screenshot", "-a -c"), ("/usr/bin/spectacle", "-r -b -c -n") })
            if (File.Exists(cmd)) { Process.Start(cmd, args)?.Dispose(); return true; }
        return false;
    }
    [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(int flags, bool inherit, int access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr handle);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    public static uint ClipboardVersion() => OperatingSystem.IsWindows() ? GetClipboardSequenceNumber() : 0;

    public static IDisposable WatchSession(Action onLock)
    {
        if (OperatingSystem.IsWindows())
            return new Timer(_ =>
            {
                var handle = OpenInputDesktop(0, false, 1);
                if (handle == IntPtr.Zero) onLock(); else CloseDesktop(handle);
            }, null, 1000, 1500);
        return new LinuxWatcher(onLock);
    }
    sealed class LinuxWatcher : IDisposable
    {
        readonly List<Process> active = [];
        public LinuxWatcher(Action onLock)
        {
            if (!File.Exists("/usr/bin/dbus-monitor")) return;
            foreach (var (bus, filter) in new[]{
                ("--session","type='signal',member='ActiveChanged',interface='org.freedesktop.ScreenSaver'"),
                ("--session","type='signal',member='ActiveChanged',interface='org.gnome.ScreenSaver'"),
                ("--system","type='signal',member='PrepareForSleep',interface='org.freedesktop.login1.Manager'"),
                ("--system","type='signal',member='Lock',interface='org.freedesktop.login1.Session'")})
            {
                var info = new ProcessStartInfo("/usr/bin/dbus-monitor") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, ArgumentList = { bus, filter } };
                var p = new Process { StartInfo = info };
                p.OutputDataReceived += (_, a) => { if (a.Data?.Trim() == "boolean true" || a.Data?.Contains("member=Lock") == true) onLock(); };
                try { p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine(); active.Add(p); }
                catch { p.Dispose(); }
            }
        }
        public void Dispose() { foreach (var p in active) { try { if (!p.HasExited) p.Kill(); } catch (InvalidOperationException) { } p.Dispose(); } }
    }
}

// Register just one shortcut. No keyboard hooks or input logging.
public sealed class Hotkey : IDisposable
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll", EntryPoint = "PeekMessageW")] static extern bool PeekMessage(IntPtr msg, IntPtr h, uint min, uint max, uint remove);
    const string X = "libX11.so.6";
    const string B = "libxcb.so.1";
    [DllImport(X)] static extern IntPtr XOpenDisplay(IntPtr name);
    [DllImport(X)] static extern byte XKeysymToKeycode(IntPtr display, nuint symbol);
    [DllImport(X)] static extern nuint XDefaultRootWindow(IntPtr display);
    [DllImport(X)] static extern int XCloseDisplay(IntPtr display);
    [DllImport(B)] static extern IntPtr xcb_connect(IntPtr name, IntPtr screen);
    [DllImport(B)] static extern void xcb_disconnect(IntPtr c);
    [DllImport(B)] static extern uint xcb_grab_key_checked(IntPtr c, byte owner, uint window, ushort mods, byte code, byte pointer, byte keyboard);
    [DllImport(B)] static extern IntPtr xcb_request_check(IntPtr c, uint cookie);
    [DllImport(B)] static extern IntPtr xcb_poll_for_event(IntPtr c);
    [DllImport("libc")] static extern void free(IntPtr p);

    volatile bool stop;
    readonly Thread worker;
    public Hotkey(char letter, Action pressed, Action<bool> ready)
    {
        worker = new Thread(() =>
        {
            try
            {
                if (OperatingSystem.IsWindows()) Win(letter, pressed, ready);
                else if (OperatingSystem.IsLinux() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"))) Linux(letter, pressed, ready);
                else ready(false);
            }
            catch { ready(false); }
        })
        { IsBackground = true };
        worker.Start();
    }
    void Win(char letter, Action pressed, Action<bool> ready)
    {
        if (!RegisterHotKey(0, 1, 0x4003, letter)) { ready(false); return; }
        var msg = Marshal.AllocHGlobal(64);
        try
        {
            ready(true);
            while (!stop) { if (PeekMessage(msg, 0, 0x312, 0x312, 1)) pressed(); Thread.Sleep(80); }
        }
        finally { Marshal.FreeHGlobal(msg); UnregisterHotKey(0, 1); }
    }
    void Linux(char letter, Action pressed, Action<bool> ready)
    {
        var d = XOpenDisplay(0);
        if (d == 0) { ready(false); return; }
        var code = XKeysymToKeycode(d, char.ToLowerInvariant(letter));
        uint root = (uint)XDefaultRootWindow(d);
        XCloseDisplay(d);
        if (code == 0) { ready(false); return; }
        var c = xcb_connect(0, 0);
        if (c == 0) { ready(false); return; }
        try
        {
            foreach (ushort m in new ushort[] { 12, 14, 28, 30 })
            {
                var error = xcb_request_check(c, xcb_grab_key_checked(c, 0, root, m, code, 1, 1));
                if (error != 0) { free(error); ready(false); return; }
            }
            ready(true);
            while (!stop)
            {
                var e = xcb_poll_for_event(c);
                if (e == 0) { Thread.Sleep(80); continue; }
                if (Marshal.ReadByte(e) == 2) pressed();
                free(e);
            }
        }
        finally { xcb_disconnect(c); }
    }
    public void Dispose() { stop = true; worker.Join(400); }
}
