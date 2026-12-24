using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace NotPipeWP
{
    /// <summary>
    /// string URL -> BitmapImage decoded at a small size (ConverterParameter = pixel width).
    /// Keeps memory low in long video lists.
    /// </summary>
    public class ThumbConverter : IValueConverter
    {
        // The last images are kept, so scrolling back through a list does not decode them again.
        private const int CacheSize = 48;
        private static readonly Dictionary<string, BitmapImage> cache = new Dictionary<string, BitmapImage>();
        private static readonly Queue<string> cacheOrder = new Queue<string>();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string url = value as string;
            if (string.IsNullOrEmpty(url)) return null;
            try
            {
                int width = 0;
                if (parameter != null) int.TryParse(parameter.ToString(), out width);
                string key = width + "|" + url;
                BitmapImage image;
                if (cache.TryGetValue(key, out image)) return image;

                image = new BitmapImage();
                image.CreateOptions = BitmapCreateOptions.BackgroundCreation;
                if (width > 0) image.DecodePixelWidth = width;
                image.UriSource = new Uri(url, UriKind.Absolute);

                cache[key] = image;
                cacheOrder.Enqueue(key);
                while (cacheOrder.Count > CacheSize) cache.Remove(cacheOrder.Dequeue());
                return image;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>Non-empty string -> Visible, otherwise Collapsed.</summary>
    public class NotEmptyToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string s = value as string;
            return string.IsNullOrEmpty(s) ? Visibility.Collapsed : Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
