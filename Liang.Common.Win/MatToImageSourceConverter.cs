using OpenCvSharp;
using OpenCvSharp.Extensions;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Liang.Common.Win
{
    public class MatToImageSourceConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Mat mat && !mat.Empty())
            {
                try
                {
                    // 将 Mat 转换为 BitmapImage
                    return MatToBitmapSource(mat);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Mat转换失败: {ex.Message}");
                    return null;
                }
            }

            return null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }

        private BitmapSource MatToBitmapSource(Mat mat)
        {
            // 确保 Mat 是 8位 3通道 (BGR) 或 4通道 (BGRA)
            Mat imageToConvert = mat;

            if (mat.Type() != MatType.CV_8UC3 && mat.Type() != MatType.CV_8UC4)
            {
                // 转换为通用的 BGR 格式
                imageToConvert = new Mat();
                Cv2.CvtColor(mat, imageToConvert, ColorConversionCodes.BGR2BGRA);
            }

            // 使用更安全的方法
            byte[] imageData = imageToConvert.ToBytes(".png");

            using (var memoryStream = new MemoryStream(imageData))
            {
                var bitmapImage = new BitmapImage();
                bitmapImage.BeginInit();
                bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                bitmapImage.StreamSource = memoryStream;
                bitmapImage.EndInit();
                bitmapImage.Freeze();

                return bitmapImage;
            }
        }

        private BitmapSource CreatePlaceholderImage(int width, int height)
        {
            // 创建简单的占位图像
            var drawingVisual = new DrawingVisual();
            using (var drawingContext = drawingVisual.RenderOpen())
            {
                drawingContext.DrawRectangle(System.Windows.Media.Brushes.LightGray, null, new System.Windows.Rect(0, 0, width, height));
                drawingContext.DrawLine(new System.Windows.Media.Pen(System.Windows.Media.Brushes.Gray, 1), new System.Windows.Point(0, 0), new System.Windows.Point(width, height));
                drawingContext.DrawLine(new System.Windows.Media.Pen(System.Windows.Media.Brushes.Gray, 1), new System.Windows.Point(width, 0), new System.Windows.Point(0, height));
            }

            var renderTarget = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            renderTarget.Render(drawingVisual);
            renderTarget.Freeze();

            return renderTarget;
        }
    }

    // 转换器：将布尔值转换为Brush
    public class BooleanToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool isSelected = (bool)value;
            return isSelected ? System.Windows.Media.Brushes.DodgerBlue : System.Windows.Media.Brushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    // 转换器：将布尔值转换为Thickness
    public class BooleanToThicknessConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool isSelected = (bool)value;
            return isSelected ? new Thickness(2) : new Thickness(1);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    // 转换器：将布尔值转换为Color
    public class BooleanToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool isSelected = (bool)value;
            return isSelected ? System.Windows.Media.Color.FromRgb(45, 45, 60) : System.Windows.Media.Color.FromRgb(45, 45, 45);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    // 转换器：将状态值转换为状态文本
    public class StatusConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            int status = (int)value;
            switch (status)
            {
                case 1:
                    return "暂停";
                case 2:
                    return "运行";
                case 3:
                    return "关闭";
                default:
                    return "未知";
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    // 转换器：将状态值转换为字体样式
    public class StatusStyleConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            int status = (int)value;
            if (status == 1) // 暂停状态
            {
                return new Style(typeof(TextBlock))
                {
                    Setters = {
                        new Setter(TextBlock.FontSizeProperty, 14.0),
                        new Setter(TextBlock.FontWeightProperty, FontWeights.Bold),
                        new Setter(TextBlock.ForegroundProperty, System.Windows.Media.Brushes.Red)
                    }
                };
            }
            return null; // 使用默认样式
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    // 转换器：将Base64截图字符串转换为ImageSource
    public class ScreenshotConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string screenshot = value as string;
            return screenshot.Base64ToBitmapImage();
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class ByteToImageConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var bytes = value as byte[];
            if (bytes == null || bytes.Length == 0) return null;

            return BitmapImageFromBytes(bytes);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }

        private static BitmapImage BitmapImageFromBytes(byte[] bytes)
        {
            using var stream = new MemoryStream(bytes);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
    }
}
