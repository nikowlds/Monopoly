using System;
using System.IO;
using Avalonia;
using Avalonia.Media.Imaging;

namespace Monopoly.Client.Services
{
    /// <summary>Turns a picture file into a small PNG (longest side 128 px) for the pawn.</summary>
    public static class AvatarImage
    {
        public const int MaxSide = 128;
        public const int MaxBytes = 250000;

        /// <summary>Throws InvalidOperationException with a message for the player when the picture cannot be used.</summary>
        public static byte[] ToPngBytes(Stream input)
        {
            try
            {
                using (Bitmap original = new Bitmap(input))
                {
                    double scale = Math.Min(1.0, (double)MaxSide / Math.Max(original.PixelSize.Width, original.PixelSize.Height));
                    int width = Math.Max(1, (int)Math.Round(original.PixelSize.Width * scale));
                    int height = Math.Max(1, (int)Math.Round(original.PixelSize.Height * scale));
                    using (Bitmap small = original.CreateScaledBitmap(new PixelSize(width, height), BitmapInterpolationMode.HighQuality))
                    using (MemoryStream output = new MemoryStream())
                    {
                        small.Save(output);
                        byte[] bytes = output.ToArray();
                        if (bytes.Length > MaxBytes)
                        {
                            throw new InvalidOperationException("Zdjęcie po zmniejszeniu jest nadal za duże. Wybierz prostsze zdjęcie.");
                        }
                        return bytes;
                    }
                }
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (Exception)
            {
                throw new InvalidOperationException("Nie udało się wczytać tego pliku jako zdjęcia.");
            }
        }
    }
}
