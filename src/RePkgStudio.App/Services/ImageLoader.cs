using System.IO;
using System.Windows.Media.Imaging;

namespace RePkgStudio.App.Services;

/// <summary>只读方式加载图片并生成冻结的 BitmapSource，可安全跨线程使用且不锁定文件。</summary>
public static class ImageLoader
{
    public static BitmapSource? Load(string? path, int decodePixelWidth = 0)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            var full = Path.GetFullPath(path);
            if (!File.Exists(full))
            {
                return null;
            }

            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile | BitmapCreateOptions.IgnoreImageCache;
            image.UriSource = new Uri(full, UriKind.Absolute);
            if (decodePixelWidth > 0)
            {
                image.DecodePixelWidth = decodePixelWidth;
            }

            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }
}
