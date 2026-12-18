using Avalonia.Input.Platform;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using OtpVault.Desktop;
using OtpVault.Core;
using Xunit;
using ZXing;
using ZXing.QrCode;

public class DesktopTests
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    [Fact]
    public async Task CreateAddFilterLockAndReopen()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(DesktopTests));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        await session.Dispatch(async () =>
        {
            var dir = Directory.CreateTempSubdirectory();
            var w = new MainWindow(false, dir.FullName);
            try
            {
                w.Show();
                IEnumerable<T> All<T>() where T : Control => w.GetVisualDescendants().OfType<T>();
                void Fill(string hint, string text) => All<TextBox>().First(x => x.Watermark!.StartsWith(hint)).Text = text;
                void Click(string label) => All<Button>().First(x => (x.Content as string)?.Contains(label) == true)
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                async Task WaitFor(string button)
                {
                    for (int i = 0; i < 250; i++)
                    {
                        await Task.Delay(25);
                        if (All<Button>().Any(x => (x.Content as string)?.Contains(button) == true)) return;
                    }
                    throw new Exception("Missing control " + button);
                }
                const string pw = "only-for-ui-tests";
                await WaitFor("Tạo kho cá nhân");
                Fill("Mật khẩu chính", pw); Fill("Nhập lại", pw); Click("Tạo kho cá nhân");
                await WaitFor("Thêm tài khoản");
                Click("Thêm tài khoản");
                await WaitFor("Lưu tài khoản");
                Fill("Dịch vụ", "Example"); Fill("Email", "test@example.org"); Fill("Khóa bí mật", "JBSWY3DPEHPK3PXP"); Click("Lưu tài khoản");
                await WaitFor("Thêm tài khoản");
                Assert.Single(All<ListBox>().Single().Items);
                await WaitFor("Sao chép");
                for (int repeat = 0; repeat < 2; repeat++)
                {
                    await w.Clipboard!.SetTextAsync("old");
                    Click("Sao chép");
                    await Task.Delay(100);
                    Assert.Matches("^[0-9]{6}$", await w.Clipboard!.TryGetTextAsync());
                }
                await w.Clipboard!.SetTextAsync("user content");
                Fill("Tìm dịch vụ", "missing"); await Task.Delay(150);
                Assert.Empty(All<ListBox>().Single().Items);
                w.KeyPressQwerty(Avalonia.Input.PhysicalKey.L, Avalonia.Input.RawInputModifiers.Control);
                await WaitFor("Mở khóa");
                Assert.Empty(All<ListBox>());
                Assert.Equal("user content", await w.Clipboard!.TryGetTextAsync());
                Fill("Mật khẩu chính", pw); Click("Mở khóa"); await WaitFor("Thêm tài khoản");
                Assert.Single(All<ListBox>().Single().Items);
                string uri = "otpauth://totp/Test?secret=JBSWY3DPEHPK3PXP";
                var data = new BarcodeWriterPixelData { Format = BarcodeFormat.QR_CODE, Options = new QrCodeEncodingOptions { Width = 300, Height = 300 } }.Write(uri);
                using var bitmap = new WriteableBitmap(new PixelSize(300, 300), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Opaque);
                using (var pixels = bitmap.Lock()) System.Runtime.InteropServices.Marshal.Copy(data.Pixels, 0, pixels.Address, data.Pixels.Length);
                Assert.Equal(uri, Qr.Decode(bitmap));
            }
            finally { w.Close(); dir.Delete(true); }
        }, timeout.Token);
    }
}
