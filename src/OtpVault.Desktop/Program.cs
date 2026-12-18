using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.Media.Imaging;

namespace OtpVault.Desktop;

public static class Program
{
    [STAThread]
    public static int Main(string[] args) => AppBuilder.Configure<App>().UsePlatformDetect().With(new X11PlatformOptions { RenderingMode = [X11RenderingMode.Software] }).StartWithClassicDesktopLifetime(args);
}
public class App : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            bool smoke = desktop.Args?.Contains("--smoke") == true;
            bool demo = smoke || desktop.Args?.Contains("--demo") == true;
            var window = new MainWindow(demo);
            desktop.MainWindow = window;
            if (!demo) window.ConnectDesktop(desktop);
            if (smoke) window.Opened += async (_, _) =>
            {
                try
                {
                    foreach (var dark in new[] { false, true })
                    {
                        window.ApplyTheme(dark ? "Tối" : "Sáng");
                        await Task.Delay(750);
                        var size = window.ClientSize;
                        if (size.Width < 700 || size.Height < 450) throw new Exception("Unexpected window size");
                        using var image = new RenderTargetBitmap(new PixelSize((int)size.Width, (int)size.Height));
                        image.Render(window);
                        image.Save(dark ? "smoke-dark.png" : "smoke-light.png");
                    }
                    desktop.Shutdown(0);
                }
                catch (Exception ex) { Console.Error.WriteLine(ex.GetType().Name); desktop.Shutdown(1); }
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
