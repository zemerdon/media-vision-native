using System;
using System.IO;
using MediaVision.Common.Disk;
using MediaVision.Common.EnvironmentInfo;
using SkiaSharp;

namespace MediaVision.Core.MediaCover
{
    public interface IImageResizer
    {
        void Resize(string source, string destination, int height);
    }

    public class ImageResizer : IImageResizer
    {
        private readonly IDiskProvider _diskProvider;

        public ImageResizer(IDiskProvider diskProvider, IPlatformInfo platformInfo)
        {
            _diskProvider = diskProvider;
        }

        public void Resize(string source, string destination, int height)
        {
            try
            {
                if (height <= 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(height), "Image height must be positive.");
                }

                using var original = SKBitmap.Decode(source);

                if (original == null || original.Width <= 0 || original.Height <= 0)
                {
                    throw new InvalidDataException("Image could not be decoded.");
                }

                // Preserve aspect ratio, as the original ImageSharp Resize(0, height) did.
                var width = Math.Max(1, (int)Math.Round((double)original.Width * height / original.Height));

                var format = Path.GetExtension(destination).ToLowerInvariant() switch
                {
                    ".jpg" or ".jpeg" => SKEncodedImageFormat.Jpeg,
                    ".png" => SKEncodedImageFormat.Png,
                    ".webp" => SKEncodedImageFormat.Webp,
                    _ => throw new NotSupportedException("Unsupported media cover image format.")
                };

                using var resized = new SKBitmap(width, height);
                using (var canvas = new SKCanvas(resized))
                {
                    canvas.Clear(format == SKEncodedImageFormat.Jpeg ? SKColors.White : SKColors.Transparent);
                    canvas.DrawBitmap(
                        original,
                        new SKRect(0, 0, width, height),
                        new SKSamplingOptions(SKCubicResampler.Mitchell));
                    canvas.Flush();
                }

                using var image = SKImage.FromBitmap(resized);
                using var encoded = image.Encode(format, 92);

                if (encoded == null)
                {
                    throw new InvalidDataException("Image encoding failed.");
                }

                using var output = File.Create(destination);
                encoded.SaveTo(output);
            }
            catch
            {
                if (_diskProvider.FileExists(destination))
                {
                    _diskProvider.DeleteFile(destination);
                }

                throw;
            }
        }
    }
}
