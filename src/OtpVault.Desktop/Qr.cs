using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using ZXing;

namespace OtpVault.Desktop;

public static class Qr
{
    public static string Decode(Bitmap bitmap)
    {
        var size = bitmap.PixelSize;
        if ((long)size.Width * size.Height > 16000000 || bitmap.Format is not { } format ||
            format != PixelFormat.Bgra8888 && format != PixelFormat.Rgba8888) throw new InvalidDataException();
        var bytes = new byte[size.Width * size.Height * 4];
        var pin = System.Runtime.InteropServices.GCHandle.Alloc(bytes, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(size), pin.AddrOfPinnedObject(), bytes.Length, size.Width * 4);
            var reader = new BarcodeReaderGeneric { Options = { PossibleFormats = [BarcodeFormat.QR_CODE], TryHarder = true } };
            var result = reader.Decode(bytes, size.Width, size.Height, format == PixelFormat.Bgra8888
                ? RGBLuminanceSource.BitmapFormat.BGRA32 : RGBLuminanceSource.BitmapFormat.RGBA32);
            if (result?.Text.StartsWith("otpauth://totp/", StringComparison.OrdinalIgnoreCase) != true) throw new InvalidDataException();
            return result.Text;
        }
        finally { pin.Free(); Array.Clear(bytes); }
    }
}
