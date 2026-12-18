using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using OtpVault.Core;
using OtpVault.Infrastructure;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace OtpVault.Desktop;

public sealed partial class MainWindow : Window
{
    readonly VaultViewModel vm = new();
    readonly bool demo;
    Vault? vault;
    readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromMilliseconds(500) };
    readonly Stopwatch idle = Stopwatch.StartNew();
    long lastDraw = -1;
    DateTimeOffset lastTick = DateTimeOffset.UtcNow;
    int epoch;
    bool quick, exit;
    string notice = "";
    TextBlock status = new();
    ListBox list = new();
    TextBox search = new();
    TextBlock count = new();
    readonly HashSet<Action<DateTimeOffset>> ticks = [];
    bool Dark => ActualThemeVariant == ThemeVariant.Dark;
    IBrush Ink => Brush(Dark ? "#EFF1FA" : "#1A233B");
    IBrush Muted => Brush(Dark ? "#B0B8CF" : "#62708B");
    IBrush PanelColor => Brush(Dark ? "#1D2538" : "#FFFFFF");
    IBrush Line => Brush(Dark ? "#333E54" : "#E2E7F2");
    IBrush Violet => Brush(Dark ? "#BAB1FF" : "#5945D5");
    static IBrush Brush(string s) => Avalonia.Media.Brush.Parse(s);
    static readonly IBrush Purple = Brush("#604BDC");
    static readonly IBrush Pale = Brush("#C2CCE2");
    static readonly IBrush Navy = Brush("#131D35");
    readonly string Root;
    const string DefaultName = "main.otpvault";
    string CurrentPath => Path.Combine(Root, settings.File);
    bool Unlocked => demo || vault != null;
    sealed record Options(string File = DefaultName, string Theme = "Hệ thống", int Timeout = 5, bool Tray = false, string Shortcut = "A", bool AutoStart = false);
    Options settings = new();

    public MainWindow(bool demo = false, string? dataDirectory = null)
    {
        Root = dataDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "OtpVault");
        this.demo = demo;
        Title = demo ? "OTP Vault   /   Dữ liệu mẫu" : "OTP Vault";
        Width = 1100; Height = 730; MinWidth = 900; MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        if (!Path.IsPathFullyQualified(Root)) throw new IOException("Không xác định được thư mục dữ liệu.");
        if (demo) vm.Load(Samples.Generate(8), []);
        else
        {
            Directory.CreateDirectory(Root);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            try
            {
                var saved = JsonSerializer.Deserialize<Options>(File.ReadAllText(Path.Combine(Root, "settings.json")));
                if (saved != null && !string.IsNullOrWhiteSpace(saved.File) && Path.GetFileName(saved.File) == saved.File && saved.File.EndsWith(".otpvault") &&
                    saved.Timeout is 1 or 5 or 10 or 15 && saved.Shortcut is "A" or "V" or "O" or "Tắt") settings = saved;
            }
            catch (Exception e) when (e is IOException or JsonException) { }
        }
        AddHandler(KeyDownEvent, Keys, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, (_, _) => Touch(), RoutingStrategies.Tunnel);
        AddHandler(PointerWheelChangedEvent, (_, _) => Touch(), RoutingStrategies.Tunnel);
        clock.Tick += (_, _) => Tick();
        clock.Start();
        Closed += (_, _) => { exit = true; clock.Stop(); hotkey?.Dispose(); session?.Dispose(); vault?.Dispose(); };
        ApplyTheme(settings.Theme);
    }

    void SaveOptions(Options updated)
    {
        if (!demo)
        {
            var file = Path.Combine(Root, "settings.json");
            File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(updated));
            File.Move(file + ".tmp", file, true);
        }
        settings = updated;
    }
    public void ApplyTheme(string name)
    {
        RequestedThemeVariant = name switch { "Tối" => ThemeVariant.Dark, "Sáng" => ThemeVariant.Light, _ => ThemeVariant.Default };
        Render();
    }

    void Touch()
    {
        if (!demo && Unlocked && (idle.Elapsed >= TimeSpan.FromMinutes(settings.Timeout) || (DateTimeOffset.UtcNow - lastTick).Duration() > TimeSpan.FromSeconds(20))) Lock();
        idle.Restart();
    }
    void Tick()
    {
        var now = DateTimeOffset.UtcNow;
        if (!demo && Unlocked && (idle.Elapsed >= TimeSpan.FromMinutes(settings.Timeout) ||
            (now - lastTick).Duration() > TimeSpan.FromSeconds(20))) Lock();
        lastTick = now;
        if (!IsVisible || WindowState == WindowState.Minimized || now.ToUnixTimeSeconds() == lastDraw) return;
        lastDraw = now.ToUnixTimeSeconds();
        foreach (var tick in ticks.ToArray()) tick(now);
    }
    void Keys(object? sender, KeyEventArgs e)
    {
        Touch();
        if (!Unlocked) { if (overlaid && e.Key == Key.Escape && Content is Control { IsEnabled: true }) Render(); return; }
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.L) { Lock(); e.Handled = true; return; }
        if (overlaid) { if (e.Key == Key.Escape && Content is Control { IsEnabled: true }) { e.Handled = true; Render(); } return; }
        Action? action = (e.KeyModifiers, e.Key) switch
        {
            (KeyModifiers.Control, Key.F) => () => { search.Focus(); search.SelectAll(); }
            ,
            (KeyModifiers.None, Key.F2) when (search.IsFocused || list.IsKeyboardFocusWithin) && list.SelectedItem is Account selected => () => Edit(selected),
            (KeyModifiers.Control, Key.N) => () => Edit(),
            (KeyModifiers.Control | KeyModifiers.Shift, Key.Q) => Scan,
            (_, Key.Escape) when quick => LeaveQuick,
            (_, Key.Enter) when (search.IsFocused || list.IsKeyboardFocusWithin) && list.SelectedItem is Account a => () => Copy(a),
            (_, Key.Down or Key.Up) when search.IsFocused && list.ItemCount > 0 => () =>
            {
                list.SelectedIndex = Math.Clamp(list.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, list.ItemCount - 1);
                list.ScrollIntoView(list.SelectedIndex);
            }
            ,
            _ => null
        };
        if (action != null) { e.Handled = true; action(); }
    }

    void Lock()
    {
        if (demo) { Notify("Bản mẫu không lưu dữ liệu. Mở ứng dụng bình thường để tạo kho."); return; }
        epoch++; vault?.Dispose(); vault = null;
        recentCount = null;
        vm.Load([], []); vm.Query = ""; vm.Category = "";
        list.ItemsSource = null; search.Text = ""; notice = "";
        status = new(); ticks.Clear(); ClearClipboard();
        if (quick) FullSize();
        Render();
    }
    void Notify(string message) { notice = message; status.Text = message; }
    void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex) { Notify(Error(ex)); }
    }
    static string Error(Exception ex) => ex switch
    {
        CryptographicException => "Mật khẩu sai hoặc dữ liệu không còn nguyên vẹn.",
        FormatException => "Kiểm tra lại tên, khóa Base32 và thông số TOTP.",
        IOException => "Không đọc hoặc ghi được tệp. Hãy chọn tên mới và kiểm tra quyền.",
        InvalidDataException => "Dữ liệu sai định dạng, bị trùng hoặc vượt giới hạn.",
        _ => "Thao tác thất bại. Kiểm tra dữ liệu, quyền truy cập hoặc mở lại kho."
    };

    TextBlock Text(string text, double size = 14, IBrush? color = null, bool bold = false) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = color ?? Ink,
        FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis
    };
    Button Btn(object content, Action action, bool primary = false, string? tip = null)
    {
        var b = new Button
        {
            Content = content,
            CornerRadius = new(8),
            Padding = new(14, 9),
            BorderThickness = new(0),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            Foreground = primary ? Brushes.White : Ink,
            Background = primary ? Purple : Brushes.Transparent,
            FontWeight = FontWeight.Medium
        };
        if (tip != null) ToolTip.SetTip(b, tip);
        b.Click += (_, e) => { e.Handled = true; Guard(action); }; return b;
    }
    static StackPanel Stack(double gap, params Control[] items)
    {
        var p = new StackPanel { Spacing = gap }; foreach (var i in items) p.Children.Add(i); return p;
    }
    static StackPanel Row(double gap, params Control[] items) { var p = Stack(gap, items); p.Orientation = Orientation.Horizontal; return p; }
    static Grid GridOf(string cols, string rows, params Control[] controls)
    {
        var g = new Grid { ColumnDefinitions = new(cols), RowDefinitions = new(rows) };
        int i = 0; foreach (var c in controls) { Grid.SetRow(c, i / g.ColumnDefinitions.Count); Grid.SetColumn(c, i++ % g.ColumnDefinitions.Count); g.Children.Add(c); }
        return g;
    }
    Border Box(Control c, IBrush color, double radius = 12, int pad = 0) => new() { Child = c, Background = color, CornerRadius = new(radius), Padding = new(pad) };
    TextBox Field(string hint, string? value = null, bool password = false) => new() { Watermark = hint, Text = value, PasswordChar = password ? '●' : '\0', CornerRadius = new(7), MinHeight = 39, MaxLength = 2048 };
    TextBlock Hint(string s)
    {
        var t = Text(s, 13, Muted); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.None; return t;
    }
    bool overlaid;
    void Render()
    {
        overlaid = false; Background = Brush(Dark ? "#141B2D" : "#F4F6FB");
        status = Hint(notice);
        if (!Unlocked) { Login(); return; }
        if (vm.Category != "" && vm.Category != "★" && vm.Category != "↻" && !vm.Groups.Contains(vm.Category)) vm.Category = "";
        var title = vm.Category switch { "" => "Tất cả tài khoản", "★" => "Yêu thích", "↻" => "Gần đây", _ => vm.Category };
        count = Text("", 13, Muted);
        var add = Btn("＋  Thêm tài khoản", () => Edit(), true);
        var toolbar = GridOf("*,Auto,Auto", "Auto", Stack(3, Text(title, 26, Ink, true), count), Btn("Nhập dữ liệu", Import), add);
        search = Field("Tìm dịch vụ, tài khoản hoặc ghi chú", vm.Query);
        search.TextChanged += (s, _) => { if (s == search) { vm.Query = search.Text ?? ""; Filter(); } };
        list = new ListBox
        {
            Background = PanelColor,
            BorderThickness = new(0),
            Padding = new(0),
            ItemTemplate = new FuncDataTemplate<Account>((a, _) => a is null ? new Border() : AccountRow(a), false)
        };
        list.Styles.Add(new Style(x => x.OfType<ListBoxItem>())
        {
            Setters ={new Setter(ListBoxItem.PaddingProperty,new Thickness(0)),new Setter(ListBoxItem.MarginProperty,new Thickness(0)),
                new Setter(ListBoxItem.HorizontalContentAlignmentProperty,Avalonia.Layout.HorizontalAlignment.Stretch)}
        });
        list.Styles.Add(new Style(x => x.OfType<ListBoxItem>().Class(":selected").Template().OfType<ContentPresenter>()) { Setters = { new Setter(ContentPresenter.BackgroundProperty, Brush(Dark ? "#2A3150" : "#F1EFFF")) } });
        var searchRow = GridOf("*,Auto", "Auto", search, quick ? Btn("Mở đầy đủ", Full) : Btn("Thu gọn", Quick));
        var empty = Text("Chưa có tài khoản", 15, Muted);
        empty.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
        this.empty = empty;
        var cells = new Grid { Children = { list, empty } };
        var card = Box(cells, PanelColor, 10); card.ClipToBounds = true; card.BorderBrush = Line; card.BorderThickness = new(1);
        var content = GridOf("*", "Auto,Auto,*,Auto", quick ? new Border() : toolbar, searchRow, card, status);
        content.RowSpacing = quick ? 10 : 18; content.Margin = new(quick ? 14 : 25);
        Content = quick ? content : GridOf("216,*", "*", Sidebar(), content);
        Filter(); search.Focus();
    }
    TextBlock empty = new();
    void Filter()
    {
        var items = vm.Filter(); list.ItemsSource = items;
        count.Text = $"{items.Count} tài khoản  ·  {(demo ? "Dữ liệu mẫu" : "Lưu trên thiết bị")}";
        empty.IsVisible = items.Count == 0;
        empty.Text = vm.Query.Length > 0 ? "Không tìm thấy tài khoản" : "Chưa có tài khoản trong mục này";
        if (items.Count > 0) list.SelectedIndex = 0;
    }

    TextBlock? recentCount;
    Control Sidebar()
    {
        var nav = Stack(5);
        void Link(string id, string label, int n)
        {
            var badge = Text(n.ToString(), 13, Pale);
            if (id == "↻") recentCount = badge;
            var line = GridOf("*,Auto", "Auto", Text(label, 14, Brushes.White), badge);
            var b = Btn(line, () => { vm.Category = id; vm.Query = ""; notice = ""; Render(); });
            b.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch; b.HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
            b.Background = id == vm.Category ? Purple : Brushes.Transparent; b.Height = 41; nav.Children.Add(b);
        }
        Link("", "Tất cả tài khoản", vm.Accounts.Count);
        Link("★", "Yêu thích", vm.Accounts.Count(a => a.Favorite));
        Link("↻", "Gần đây", vm.Accounts.Count(a => a.LastUsed > 0));
        var label = Text("NHÓM", 11, Pale, true); label.Margin = new(13, 23, 0, 6); nav.Children.Add(label);
        var totals = vm.Accounts.CountBy(a => a.Group).ToDictionary();
        foreach (var g in vm.Groups) Link(g, g, totals.GetValueOrDefault(g));
        Button Side(string s, Action action) { var b = Btn(Text(s, 14, Pale), action); return b; }
        nav.Children.Add(Side("＋  Tạo nhóm", NewGroup));
        var brand = Row(11, Box(Text("  ◈  ", 24, Brushes.White, true), Purple, 10, 4), Text("OTP Vault", 20, Brushes.White, true));
        brand.Margin = new(8, 10, 0, 30);
        var bottom = Stack(2, Side("Sao lưu và khôi phục", BackupMenu), Side("Cài đặt", Settings), Side(demo ? "Chế độ thử nghiệm" : "Khóa kho   Ctrl+L", Lock));
        return Box(GridOf("*", "Auto,*,Auto", brand, new ScrollViewer { Content = nav }, bottom), Navy, 0, 14);
    }

    Control AccountRow(Account a)
    {
        var title = Text(a.Issuer == "" ? a.Name : a.Issuer, 15, Ink, true);
        var sub = Text(a.Issuer == "" ? a.Group : a.Name, 13, Muted);
        var icon = Box(Text(System.Globalization.StringInfo.GetNextTextElement(title.Text!).ToUpperInvariant(), 17, Violet, true), Brush(Dark ? "#333353" : "#EDEAFF"), 11);
        icon.Width = icon.Height = 40; icon.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        ((TextBlock)icon.Child!).HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
        var code = Text("", quick ? 19 : 22, Violet, true);
        var time = Text("", 12, Muted);
        var bar = new ProgressBar { Maximum = a.Period, MinWidth = 0, Height = 4, Foreground = Purple, Background = Line, Width = 52 };
        var countdown = Stack(4, time, bar); countdown.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        string last = ""; long step = -1;
        void Update(DateTimeOffset now)
        {
            var current = now.ToUnixTimeSeconds() / a.Period;
            if (step != current) { step = current; last = a.Code(now); code.Text = last.Insert(last.Length / 2, " "); }
            int left = a.Remaining(now); time.Text = $"{left} giây"; bar.Value = left;
            bar.Foreground = left < 5 ? Brush("#E67B36") : Purple;
        }
        var copy = Btn("Sao chép", () => Copy(a), false, "Sao chép mã OTP"); copy.Foreground = Violet;
        var favorite = Btn(a.Favorite ? "★" : "☆", () => Upsert(a with { Favorite = !a.Favorite }), false, "Yêu thích");
        favorite.FontSize = 19; favorite.Foreground = a.Favorite ? Brush("#DC941F") : Muted; favorite.Padding = new(6);
        var menu = Btn("•••", () => Edit(a), false, "Sửa hoặc xóa (F2)"); menu.Padding = new(7);
        var name = Stack(3, title, sub); name.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        var grid = quick ? GridOf("*,116,65,90", "*", name, code, countdown, copy) :
            GridOf("52,*,40,127,68,97,36", "*", icon, name, favorite, code, countdown, copy, menu);
        var row = Box(grid, Brushes.Transparent, 0); row.BorderThickness = new(0, 0, 0, 1); row.BorderBrush = Line;
        row.Padding = new(quick ? 9 : 16, 0); row.Height = quick ? 60 : 74;
        row.AttachedToVisualTree += (_, _) => { ticks.Add(Update); Update(DateTimeOffset.UtcNow); };
        row.DetachedFromVisualTree += (_, _) => ticks.Remove(Update);
        row.DoubleTapped += (_, _) => Copy(a);
        var context = new ContextMenu();
        void Item(string label, Action act) { var i = new MenuItem { Header = label }; i.Click += (_, _) => { if (Unlocked && vm.Accounts.Any(x => x.Id == a.Id)) Guard(act); }; context.Items.Add(i); }
        Item("Sao chép", () => Copy(a)); Item("Sửa tài khoản", () => Edit(a)); Item("Xóa", () => Delete(a));
        row.ContextMenu = context; return row;
    }
}
