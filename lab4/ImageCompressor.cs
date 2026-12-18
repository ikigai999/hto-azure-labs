// Файл: ImageCompressor.cs — логіка стиснення, винесена окремо для повторного використання і тестування
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;

namespace MenuPhotoProcessing
{
    public static class ImageCompressor
    {
        // Максимальна ширина стиснутого зображення (px)
        public const int MaxWidth = 800;

        // Якість стиснення JPEG у відсотках (1-100)
        public const int JpegQuality = 75;

        /// <summary>
        /// Зменшує ширину зображення до MaxWidth (зберігаючи пропорції)
        /// та перекодовує його в JPEG із якістю JpegQuality.
        /// </summary>
        public static async Task<byte[]> CompressAsync(Stream input, CancellationToken ct = default)
        {
            using var image = await Image.LoadAsync(input, ct);

            // Пропорційне зменшення, якщо ширина перевищує максимально дозволену
            if (image.Width > MaxWidth)
            {
                int newHeight = (int)(image.Height * (MaxWidth / (double)image.Width));
                image.Mutate(x => x.Resize(MaxWidth, newHeight));
            }

            using var output = new MemoryStream();
            await image.SaveAsync(output, new JpegEncoder { Quality = JpegQuality }, ct);
            return output.ToArray();
        }
    }
}
