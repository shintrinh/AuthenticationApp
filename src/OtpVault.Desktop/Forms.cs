using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using OtpVault.Core;
using OtpVault.Infrastructure;
using OtpVault.Platforms;

namespace OtpVault.Desktop;

public sealed partial class MainWindow
{
    static string Value(TextBox box) => box.Text ?? "";
    static string Trim(TextBox box) => Value(box).Trim();
    static ComboBox Choices<T>(IEnumerable<T> choices, T selected) => new()
    {
        ItemsSource = choices.ToList(),
        SelectedItem = selected,
        MinWidth = 100,
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch
    };
    void Page(string title, params Control[] items)
    {
        overlaid = true; notice = ""; status = Hint("");
        status.Foreground = Violet;
        var heading = GridOf("*,Auto", "Auto", Text(title, 23, Ink, true), Btn("Đóng", Render));
        var box = Box(Stack(14, [heading, .. items, status]), PanelColor, 16, 26);
        box.MaxWidth = 650; box.Margin = new(18);
        var scroll = new ScrollViewer { Content = box, VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center };
        Content = scroll;
    }

    async void Run(Func<Task> job)
    {
        if (Content is not Control page || !page.IsEnabled) return;
        page.IsEnabled = false;
        try { await job(); }
        catch (Exception ex) { if (Content == page) Notify(Error(ex)); }
        finally { page.IsEnabled = true; }
    }
    void Login()
    {
        bool exists = File.Exists(CurrentPath);
        var pass = Field("Mật khẩu chính", null, true);
        var confirm = Field("Nhập lại mật khẩu", null, true); confirm.IsVisible = !exists;
        void Submit() => Run(async () =>
        {
            string pw = Value(pass);
            if (pw.Length is < 12 or > 512 || string.IsNullOrWhiteSpace(pw)) { Notify("Dùng mật khẩu từ 12 đến 512 ký tự."); return; }
            if (!exists && pw != Value(confirm)) { Notify("Hai mật khẩu chưa khớp."); return; }
            pass.Text = confirm.Text = "";
            Notify("Đang mở kho…");
            var file = CurrentPath;
            var opened = await Task.Run(() => exists ? Vault.Open(file, pw) : Vault.Create(file, pw));
            Enter(opened);
        });
        var submit = Btn(exists ? "Mở khóa" : "Tạo kho cá nhân", Submit, true);
        submit.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
        var actions = Row(4, Btn("Khôi phục bản sao", () => PickVault(true)), Btn("Chọn kho khác", () => PickVault(false)));
        var lead = Stack(12, Text("◈", 58, Brushes.White, true), Text("OTP Vault", 31, Brushes.White, true), Text("Mã xác thực trên thiết bị", 16, Pale),
            Text("Ngoại tuyến   •   AES-256-GCM", 13, Pale));
        lead.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        var form = Stack(14, Text(exists ? "Mở khóa kho" : "Tạo kho đầu tiên", 26, Ink, true),
            Hint(exists ? settings.File : "Chọn mật khẩu từ 12 ký tự. Nếu quên, bạn có thể mất quyền truy cập. Hãy giữ mã khôi phục của từng dịch vụ ở nơi riêng."),
            pass, confirm, submit, actions, status);
        form.MaxWidth = 375; form.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        var frame = GridOf("320,*", "*", Box(lead, Navy, 0, 36), Box(form, PanelColor, 0, 30));
        frame.MaxWidth = 830; frame.MaxHeight = 510; frame.Margin = new(25); Content = frame;
        pass.KeyDown += (_, e) => { if (e.Key == Key.Enter) { if (exists) Submit(); else confirm.Focus(); e.Handled = true; } };
        confirm.KeyDown += (_, e) => { if (e.Key == Key.Enter) Submit(); };
        pass.Focus();
    }
    void Enter(Vault opened)
    {
        if (exit) { opened.Dispose(); return; }
        vault = opened; epoch++; idle.Restart(); lastTick = DateTimeOffset.UtcNow;
        vm.Load(opened.Accounts, opened.Groups); notice = ""; Render();
    }
    async Task<string?> Pick(string title, params string[] patterns)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(title) { Patterns = patterns }]
        });
        return files.FirstOrDefault()?.TryGetLocalPath();
    }
    void PickVault(bool restore) => Run(async () =>
    {
        var source = await Pick(restore ? "Chọn bản sao để khôi phục" : "Chọn kho trong thư mục OTP Vault", "*.otpvault");
        if (source == null) return;
        if (!restore)
        {
            if (Path.GetDirectoryName(source) != Root) { Notify("Chọn kho trong " + Root + " hoặc dùng Khôi phục bản sao."); return; }
            SaveOptions(settings with { File = Path.GetFileName(source) }); notice = ""; Render(); return;
        }
        var password = Field("Mật khẩu của bản sao", null, true);
        Page("Khôi phục bản sao", Hint("Ứng dụng tạo kho mới. Kho cũ vẫn còn trong " + Root), password,
            Btn("Xác minh và khôi phục", () => Run(async () =>
            {
                var target = "restored-" + Guid.NewGuid().ToString("N") + ".otpvault";
                var pw = Value(password); password.Text = "";
                var opened = await Task.Run(() => Vault.Restore(source, Path.Combine(Root, target), pw));
                try { SaveOptions(settings with { File = target }); }
                catch { opened.Dispose(); throw; }
                Enter(opened);
            }), true));
    });

    void Persist(IEnumerable<Account> accounts, IEnumerable<string>? groups = null)
    {
        if (!Unlocked) throw new InvalidOperationException();
        var data = accounts.ToList(); var labels = (groups ?? vm.Groups).ToList();
        vault?.Save(data, labels);
        vm.Load(data, labels);
    }
    void Upsert(Account a)
    {
        if (!Unlocked) return;
        a = a.Normalize();
        if (vm.Accounts.Any(x => x.Id != a.Id && a.Secret == x.Secret)) { Notify("Khóa này đã có trong kho."); return; }
        var data = vm.Accounts.ToList();
        int i = data.FindIndex(x => x.Id == a.Id);
        if (i >= 0) data[i] = a with {LastUsed = data[i].LastUsed}; else { data.Add(a); vm.Query = ""; vm.Category = ""; }
        Persist(data); notice = "Đã lưu tài khoản."; Render();
    }
    void NewGroup()
    {
        var g = Field("Tên nhóm");
        Page("Tạo nhóm", g, Btn("Tạo", () =>
        {
            var name = Trim(g);
            if (name.Length is 0 or > 80 || name is "★" or "↻" || vm.Groups.Contains(name)) { Notify("Tên nhóm không hợp lệ hoặc đã tồn tại."); return; }
            Persist(vm.Accounts, vm.Groups.Append(name)); vm.Category = name; vm.Query = ""; Render();
        }, true));
    }
    void Delete(Account a) => Page("Xóa tài khoản?", Hint($"{a.Issuer}  ·  {a.Name}"),
        Hint("Bạn sẽ cần khóa thiết lập hoặc bản sao để tạo lại mã. Hãy kiểm tra phương thức khôi phục trước khi xóa."),
        Btn("Xác nhận xóa", () => { Persist(vm.Accounts.Where(x => x.Id != a.Id)); notice = "Đã xóa tài khoản."; Render(); }, true));
    void Edit(Account? a = null)
    {
        var issuer = Field("Dịch vụ", a?.Issuer);
        var name = Field("Email hoặc tên tài khoản", a?.Name);
        var secret = Field(a == null ? "Khóa bí mật Base32" : "Để trống nếu giữ khóa hiện tại", null, true);
        var group = Field("Gõ tên nhóm mới hoặc chọn nhóm", a?.Group);
        var existing = Choices(vm.Groups.Prepend("Chọn nhóm"), "Chọn nhóm");
        existing.SelectionChanged += (_, _) => { if (existing.SelectedIndex > 0) group.Text = (string?)existing.SelectedItem; };
        var notes = Field("Ghi chú", a?.Notes);
        var algo = Choices(["SHA1", "SHA256", "SHA512"], a?.Algorithm ?? "SHA1");
        var digits = Choices([6, 8], a?.Digits ?? 6);
        var period = Field("Giây", (a?.Period ?? 30).ToString());
        var advanced = GridOf("*,*,*", "Auto", Stack(5, Hint("Thuật toán"), algo), Stack(5, Hint("Số chữ số"), digits), Stack(5, Hint("Chu kỳ (giây)"), period));
        advanced.ColumnSpacing = 10;
        var remove = Btn("Xóa tài khoản", () => Delete(a!)); remove.IsVisible = a != null;
        var groupRow = GridOf("*,Auto", "Auto", group, existing); groupRow.ColumnSpacing = 10;
        var save = Btn("Lưu tài khoản", () =>
        {
            if (!int.TryParse(Value(period), out var p)) { Notify("Chu kỳ phải là số giây."); return; }
            Upsert(new(a?.Id ?? Guid.NewGuid(), Trim(issuer), Trim(name), Trim(secret) == "" ? a?.Secret ?? "" : Trim(secret), Trim(group),
                Trim(notes), (string)algo.SelectedItem!, (int)digits.SelectedItem!, p, a?.Favorite ?? false, a?.LastUsed ?? 0));
        }, true);
        save.IsDefault = true;
        Page(a == null ? "Thêm tài khoản" : "Sửa tài khoản", issuer, name, secret, groupRow, notes,
            new Expander { Header = "Thông số TOTP", Content = advanced, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch },
            Row(10, save, remove));
        Avalonia.Threading.Dispatcher.UIThread.Post(() => { issuer.Focus(); issuer.SelectAll(); });
    }

    void BackupMenu()
    {
        if (demo) { Notify("Bản mẫu không tạo tệp. Hãy mở kho cá nhân."); return; }
        var pw = Field("Nhập mật khẩu hiện tại để xác minh", null, true);
        Page("Sao lưu và khôi phục", Hint("Tạo bản sao mã hóa ở vị trí mới. Giữ mật khẩu hiện tại để mở bản sao sau này."), pw,
            Btn("Lưu bản sao", () => Run(async () =>
            {
                int before = epoch;
                var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = "Sao lưu",
                    DefaultExtension = "otpvault",
                    SuggestedFileName = $"OTP-{DateTime.Now:yyyyMMdd-HHmmss}.otpvault"
                });
                if (before != epoch || file?.TryGetLocalPath() is not string target) return;
                if (!target.EndsWith(".otpvault", StringComparison.OrdinalIgnoreCase)) target += ".otpvault";
                string password = Value(pw); pw.Text = "";
                vault!.Backup(target, password); notice = "Đã xác minh và lưu bản sao."; Render();
            }), true), Hint("Khôi phục từ màn hình khóa. Kho hiện tại vẫn được giữ lại."), Btn("Khóa và khôi phục", () => { Lock(); PickVault(true); }));
    }
    void ChangePassword()
    {
        var old = Field("Mật khẩu hiện tại", null, true); var next = Field("Mật khẩu mới từ 12 ký tự", null, true);
        var check = Field("Nhập lại mật khẩu mới", null, true);
        Page("Đổi mật khẩu", Hint("Các bản sao đã tạo vẫn cần mật khẩu cũ."), old, next, check,
            Btn("Xác nhận", () =>
            {
                if (Value(next) != Value(check) || Value(next).Length < 12) { Notify("Kiểm tra độ dài và xác nhận mật khẩu."); return; }
                vault!.ChangePassword(Value(old), Value(next)); Lock(); Notify("Đã đổi mật khẩu. Mở kho bằng mật khẩu mới.");
            }, true));
    }
    void Settings()
    {
        var theme = Choices(["Hệ thống", "Sáng", "Tối"], settings.Theme);
        var timeout = Choices([1, 5, 10, 15], settings.Timeout);
        var key = Choices(["A", "O", "V", "Tắt"], settings.Shortcut);
        var tray = new CheckBox { Content = "Đóng xuống khay hệ thống", IsChecked = settings.Tray, IsEnabled = trayAvailable };
        var auto = new CheckBox { Content = "Mở khi đăng nhập", IsChecked = settings.AutoStart, IsEnabled = !demo };
        var change = Btn("Đổi mật khẩu", ChangePassword); change.IsEnabled = !demo;
        Page("Cài đặt", Hint("Giao diện"), theme, Hint("Tự khóa sau số phút không hoạt động"), timeout,
            Hint("Phím mở nhanh  ·  Ctrl + Alt + phím đã chọn"), key,
            Hint(demo ? "Bản mẫu chỉ thay đổi giao diện." : shortcutStatus), tray, auto,
            Row(8, Btn("Lưu cài đặt", () =>
            {
                if (!demo && auto.IsChecked != settings.AutoStart) Integration.AutoStart(auto.IsChecked == true);
                SaveOptions(settings with
                {
                    Theme = (string)theme.SelectedItem!,
                    Timeout = (int)timeout.SelectedItem!,
                    Shortcut = (string)key.SelectedItem!,
                    Tray = tray.IsChecked == true && trayAvailable,
                    AutoStart = auto.IsChecked == true
                });
                if (!demo) RegisterKey();
                ApplyTheme(settings.Theme);
            }, true), change, Btn("Thoát ứng dụng", Quit)),
            Hint(demo ? "Không lưu dữ liệu mẫu." : "Thư mục kho  ·  " + Root));
    }

    void Import()
    {
        var text = Field("Dán liên kết otpauth hoặc mỗi dòng một khóa Base32");
        text.AcceptsReturn = true; text.Height = 125; text.MaxLength = Imports.MaxBytes; text.TextWrapping = TextWrapping.Wrap;
        Page("Nhập dữ liệu", Hint("Chỉ dùng tệp từ nguồn tin cậy. Tệp văn bản và QR có thể chứa khóa bí mật."),
            Row(4, Btn("Chọn tệp", ImportFile), Btn("QR từ clipboard", PasteQR), Btn("Quét màn hình", Scan)),
            Hint("TXT, CSV, JSON, PNG hoặc JPEG, tối đa 8 MiB. Bản sao mã hóa của extension chưa được hỗ trợ."),
            text, Btn("Xem trước", () => Preview(Value(text), ".txt"), true));
    }
    void ImportFile() => Run(async () =>
    {
        int e = epoch;
        var file = await Pick("Chọn dữ liệu", "*.txt", "*.csv", "*.json", "*.png", "*.jpg", "*.jpeg");
        if (e != epoch || file == null) return;
        if (new FileInfo(file).Length > Imports.MaxBytes) throw new InvalidDataException();
        var ext = Path.GetExtension(file).ToLowerInvariant();
        if (ext is ".png" or ".jpg" or ".jpeg")
        {
            using var bitmap = new Bitmap(file); Preview(Qr.Decode(bitmap), ".txt");
        }
        else Preview(File.ReadAllText(file), ext);
    });
    void Scan()
    {
        Import();
        if (!Integration.Capture()) { Notify("Dùng công cụ chụp vùng của hệ thống rồi chọn QR từ clipboard."); return; }
        Notify("Chọn vùng mã QR, sau đó nhấn QR từ clipboard.");
    }
    void PasteQR() => Run(async () =>
    {
        int before = epoch;
        using var bmp = await Clipboard!.TryGetBitmapAsync();
        if (before != epoch) return;
        if (bmp == null) { Notify("Clipboard chưa có ảnh QR."); return; }
        Preview(Qr.Decode(bmp), ".txt");
    });
    void Preview(string input, string ext)
    {
        var values = Imports.Parse(input, ext, vm.Accounts);
        var good = values.Where(x => x.Valid).ToList();
        if (good.Count == 0) { Notify(values.FirstOrDefault()?.Status ?? "Không có tài khoản."); return; }
        var selected = good.ToHashSet();
        var rows = new ListBox
        {
            Height = 260,
            ItemsSource = values,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<ImportItem>((i, _) =>
            {
                if (i is null) return new Border();
                var check = new CheckBox { Content = i.ToString(), IsChecked = selected.Contains(i), IsEnabled = i.Valid };
                check.IsCheckedChanged += (_, _) => { if (check.IsChecked == true) selected.Add(i); else selected.Remove(i); };
                return check;
            }, false)
        };
        Page("Kiểm tra trước khi nhập", Hint($"{good.Count} hợp lệ  ·  {values.Count - good.Count} lỗi hoặc trùng. Bỏ chọn mục không muốn nhập."), rows,
            Btn("Nhập mục đã chọn", () =>
            {
                if (selected.Count == 0) { Notify("Chưa chọn mục nào."); return; }
                Persist(vm.Accounts.Concat(good.Where(selected.Contains).Select(i => i.Value!)));
                vm.Category = ""; vm.Query = ""; notice = $"Đã nhập {selected.Count} tài khoản."; Render();
            }, true));
    }
}
