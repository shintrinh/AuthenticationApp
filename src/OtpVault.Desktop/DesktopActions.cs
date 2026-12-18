using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.Media.Imaging;
using OtpVault.Core;
using OtpVault.Platforms;

namespace OtpVault.Desktop;

public sealed partial class MainWindow
{
    IDisposable? hotkey, session;
    bool trayAvailable;
    string shortcutStatus = "";
    string? copied;
    uint sequence;
    int generation;
    async void Copy(Account a)
    {
        if (!Unlocked || !vm.Accounts.Any(x => x.Id == a.Id && x.Secret == a.Secret) || Clipboard == null || overlaid) return;
        int ticket = ++generation;
        try
        {
            var now = DateTimeOffset.UtcNow;
            var code = a.Code(now);
            await Clipboard.SetTextAsync(code);
            if (ticket != generation) return;
            sequence = Integration.ClipboardVersion(); copied = code;
            if (!Unlocked) { ClearClipboard(); return; }
            _ = Expire(ticket);
            Persist(vm.Accounts.Select(x => x.Id == a.Id ? x with { LastUsed = now.ToUnixTimeMilliseconds() } : x));
            if (recentCount != null) recentCount.Text = vm.Accounts.Count(x => x.LastUsed > 0).ToString();
            if (vm.Category == "↻") Filter();
            Notify(a.Remaining(now) < 5 ? "Đã sao chép • Mã sắp hết hạn." : "Đã sao chép • Tự dọn clipboard sau 15 giây.");
            if (quick) LeaveQuick();
        }
        catch { Notify("Không thể sao chép hoặc cập nhật lịch sử."); }
    }
    async Task Expire(int ticket) { await Task.Delay(15000); if (ticket == generation) ClearClipboard(); }
    async void ClearClipboard()
    {
        var old = copied; copied = null; int ticket = generation;
        try
        {
            if (old != null && Clipboard is { } clipboard && await clipboard.TryGetTextAsync() == old
                && generation == ticket && sequence == Integration.ClipboardVersion()) await clipboard.ClearAsync();
        }
        catch { Notify("Không dọn được clipboard. Hãy xóa thủ công."); }
    }

    void RestoreWindow()
    {
        if (!IsVisible) Show();
        WindowState = WindowState.Normal;
        Activate();
    }
    void Quick()
    {
        Tick(); RestoreWindow();
        if (!Unlocked || overlaid) return;
        quick = true; MinWidth = 530; MinHeight = 320; Width = 590; Height = 440;
        vm.Query = ""; vm.Category = ""; Render(); search.Focus();
    }
    void FullSize() { quick = false; MinWidth = 900; MinHeight = 560; Width = 1100; Height = 730; }
    void Full() { FullSize(); Render(); }
    void LeaveQuick() { Full(); WindowState = WindowState.Minimized; }
    void Quit() { exit = true; ClearClipboard(); Close(); }
    void RegisterKey()
    {
        hotkey?.Dispose(); hotkey = null; shortcutStatus = "Đã tắt phím toàn cục.";
        if (settings.Shortcut == "Tắt") return;
        hotkey = new Hotkey(settings.Shortcut[0], () => Dispatcher.UIThread.Post(Quick),
            ready => Dispatcher.UIThread.Post(() =>
            {
                shortcutStatus = ready ? "Đã bật Ctrl + Alt + " + settings.Shortcut : "Phím tắt không khả dụng. Hãy đổi phím hoặc dùng nút Thu gọn.";
                if (!ready && Unlocked) Notify(shortcutStatus);
            }));
    }
    bool connected;
    public void ConnectDesktop(IClassicDesktopStyleApplicationLifetime lifetime)
    {
        Opened += (_, _) =>
        {
            if (connected) return;
            connected = true;
            RegisterKey();
            session = Integration.WatchSession(() => Dispatcher.UIThread.Post(() => { if (Unlocked) Lock(); }));
            try
            {
                var menu = new NativeMenu();
                void Link(string name, Action action) { var item = new NativeMenuItem(name); item.Click += (_, _) => action(); menu.Add(item); }
                Link("Mở OTP Vault", RestoreWindow); Link("Tìm nhanh", Quick); Link("Khóa", Lock); Link("Thoát", Quit);
                using var stream = typeof(MainWindow).Assembly.GetManifestResourceStream("OtpVault.Desktop.logo.png")!;
                Icon = new WindowIcon(stream);
                var tray = new TrayIcon { Icon = Icon, ToolTipText = "OTP Vault", Menu = menu, IsVisible = true };
                tray.Clicked += (_, _) => RestoreWindow();
                TrayIcon.SetIcons(Application.Current!, new TrayIcons { tray });
                trayAvailable = OperatingSystem.IsWindows() || OperatingSystem.IsLinux() && HasTrayHost();
                lifetime.Exit += (_, _) => tray.Dispose();
            }
            catch { trayAvailable = false; }
        };
        Closing += (_, e) =>
        {
            if (!exit && settings.Tray && trayAvailable && e.CloseReason == WindowCloseReason.WindowClosing)
            { e.Cancel = true; Lock(); Hide(); }
            else ClearClipboard();
        };
    }
    static bool HasTrayHost()
    {
        if (!File.Exists("/usr/bin/gdbus")) return false;
        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/usr/bin/gdbus",
            "call --session --dest org.freedesktop.DBus --object-path /org/freedesktop/DBus --method org.freedesktop.DBus.NameHasOwner org.kde.StatusNotifierWatcher")
        { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false });
        return p != null && p.WaitForExit(500) && p.StandardOutput.ReadToEnd().Contains("true");
    }
}
