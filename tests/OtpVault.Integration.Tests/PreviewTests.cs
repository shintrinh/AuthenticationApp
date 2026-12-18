using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OtpVault.Core;
using OtpVault.Desktop;
using Xunit;

[Collection("Desktop")]
public class PreviewTests
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    [Fact]
    public async Task DemoKeyboardAndLayout()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(PreviewTests));
        await session.Dispatch(Exercise, CancellationToken.None);
    }

    static void Exercise()
    {
        var window = new MainWindow(demo: true, dataDirectory: Path.GetTempPath());
        void Pump() => Dispatcher.UIThread.RunJobs();
        void Press(PhysicalKey key, RawInputModifiers modifiers = RawInputModifiers.None)
        {
            window.KeyPressQwerty(key, modifiers);
            window.KeyReleaseQwerty(key, modifiers);
            Pump();
        }
        void Type(string value)
        {
            window.KeyTextInput(value);
            Pump();
        }
        ListBox Rows() => window.GetVisualDescendants().OfType<ListBox>().Single();
        try
        {
            window.Show();
            Pump();
            foreach (var (theme, width, height) in new[] { ("Sáng", 1100, 730), ("Tối", 900, 560) })
            {
                window.Width = width;
                window.Height = height;
                window.ApplyTheme(theme);
                Pump();
                using var frame = window.CaptureRenderedFrame();
                Assert.NotNull(frame);
                Assert.Equal(width, frame.PixelSize.Width);
                Assert.Equal(height, frame.PixelSize.Height);
                Assert.Equal(8, Rows().ItemCount);
                if (Environment.GetEnvironmentVariable("OTP_PREVIEW_DIR") is string dir)
                    frame.Save(Path.Combine(dir, $"preview-{width}.png"));
            }
            Press(PhysicalKey.F, RawInputModifiers.Control);
            Type("missing.example");
            Assert.Equal(0, Rows().ItemCount);
            Press(PhysicalKey.N, RawInputModifiers.Control);
            Press(PhysicalKey.Enter);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Text?.Contains("Base32") == true);
            Assert.IsType<TextBox>(window.FocusManager!.GetFocusedElement());
            Type("Ví dụ");
            Press(PhysicalKey.Tab);
            Type("demo@example.invalid");
            Press(PhysicalKey.Tab);
            Type(Samples.Generate(1)[0].Secret);
            Press(PhysicalKey.Enter);
            Assert.Equal(9, Rows().ItemCount);
            Press(PhysicalKey.F, RawInputModifiers.Control);
            Assert.IsType<TextBox>(window.FocusManager!.GetFocusedElement());
            Type("Ví dụ");
            Assert.Equal(1, Rows().ItemCount);
            Press(PhysicalKey.F2);
            Type("Đã sửa");
            Press(PhysicalKey.Enter);
            Press(PhysicalKey.F, RawInputModifiers.Control);
            Type("Đã sửa");
            Assert.Equal("demo@example.invalid", Assert.IsType<Account>(Rows().SelectedItem).Name);
        }
        finally { window.Close(); }
    }
}
