using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

internal static class Screenshot
{
    internal static Bitmap Capture(Rectangle desktop)
    {
        var image = new Bitmap(desktop.Width, desktop.Height, PixelFormat.Format24bppRgb);
        try
        {
            using (Graphics graphics = Graphics.FromImage(image)) Native.CopyDesktop(graphics, desktop);
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    internal static void Copy(Bitmap image)
    {
        using (var png = new MemoryStream())
        {
            image.Save(png, ImageFormat.Png);
            png.Position = 0;
            var data = new DataObject();
            data.SetData(DataFormats.Bitmap, true, image);
            data.SetData("PNG", false, png);
            Clipboard.SetDataObject(data, true, 10, 50);
        }
    }

    internal static void Save(Bitmap image, string directory)
    {
        Directory.CreateDirectory(directory);
        string name = String.Format("Screenshot-{0:yyyy-MM-dd_HH-mm-ss-fff}.png", DateTime.Now);
        using (var png = new MemoryStream())
        {
            image.Save(png, ImageFormat.Png);
            png.Position = 0;
            using (var file = new FileStream(Path.Combine(directory, name), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                png.CopyTo(file);
        }
    }
}
