using System.Drawing.Imaging;
namespace PhoneBookApp.Services;

public static class PhotoImages
{
    public const int MaxBytes = 10 * 1024 * 1024;
    public static Image Decode(byte[] bytes)
    {
        if (bytes.Length == 0 || bytes.Length > MaxBytes) throw new ArgumentException("Оберіть зображення до 10 МіБ.");
        try
        {
            using var stream = new MemoryStream(bytes);
            using var source = Image.FromStream(stream, false, true);
            if (source.Width > 6000 || source.Height > 6000 || (long)source.Width * source.Height > 16_000_000)
                throw new ArgumentException();
            return new Bitmap(source); // Копія не залежить від потоку.
        }
        catch (Exception ex) when (ex is ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
        { throw new ArgumentException("Непридатне зображення. Оберіть JPEG, PNG або BMP до 16 мегапікселів і 6000 пікселів на сторону."); }
    }
    public static byte[] ToPng(Image image)
    {
        using var stream = new MemoryStream();
        image.Save(stream, ImageFormat.Png);
        if (stream.Length > MaxBytes) throw new ArgumentException("Після перетворення фото перевищує 10 МіБ. Оберіть менше зображення.");
        return stream.ToArray();
    }
}
