using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Backgammon.Client.Tests.Views
{
    internal static class AvatarImageTestData
    {
        public const int Width = 2;
        public const int Height = 1;

        public static byte[] CreatePng()
        {
            const int bytesPerPixel = 4;
            var pixels = new byte[] { 255, 0, 0, 255, 0, 0, 255, 255 };
            BitmapSource bitmap = BitmapSource.Create(
                Width, Height, 96, 96, PixelFormats.Bgra32, null, pixels, Width * bytesPerPixel);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));

            using (var stream = new MemoryStream())
            {
                encoder.Save(stream);
                return stream.ToArray();
            }
        }
    }
}
