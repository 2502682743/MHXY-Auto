using OpenCvSharp;
using OpenCvSharp.Extensions;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Liang.Common.Win
{
    public static class ImageExtensions
    {

        /// <summary>
        /// 将Bitmap转换为Base64字符串
        /// </summary>
        /// <param name="bitmap">位图对象</param>
        /// <param name="format">图像格式（默认为PNG）</param>
        /// <returns>Base64编码的图片字符串</returns>
        public static string ToBase64String(this Bitmap bitmap, ImageFormat format = null)
        {
            format = format ?? ImageFormat.Png; // 默认使用PNG格式

            using (var memoryStream = new MemoryStream())
            {
                // 保存图像到内存流
                bitmap.Save(memoryStream, format);

                // 转换为Base64字符串
                return Convert.ToBase64String(memoryStream.ToArray());
            }
        }

        /// <summary>
        /// 将Base64字符串转换为Bitmap
        /// </summary>
        /// <param name="base64String">Base64编码的图片字符串</param>
        /// <returns>Bitmap对象</returns>
        public static Bitmap Base64ToBitmap(this string base64String)
        {
            // 移除可能存在的Base64前缀（如"data:image/png;base64,"）
            var cleanBase64 = base64String.Contains(",")
                ? base64String.Substring(base64String.IndexOf(',') + 1)
                : base64String;

            // 从Base64转换为字节数组
            byte[] imageBytes = Convert.FromBase64String(cleanBase64);

            // 创建内存流并生成Bitmap
            using (var ms = new MemoryStream(imageBytes))
            {
                return new Bitmap(ms);
            }
        }

        public static BitmapImage BitmapToBitmapImage(this System.Drawing.Bitmap temp_m)
        {
            BitmapImage bitmapImage = new BitmapImage();

            if (temp_m != null)
            {
                // 直接转换为 BitmapImage  
                using (var bitmap = temp_m)
                {
                    bitmapImage.BeginInit();
                    bitmapImage.CacheOption = BitmapCacheOption.OnLoad; // 使用OnLoad选项以允许释放bitmap的资源  
                    bitmapImage.StreamSource = new MemoryStream();
                    bitmap.Save(bitmapImage.StreamSource, System.Drawing.Imaging.ImageFormat.Png);
                    bitmapImage.StreamSource.Position = 0; // 重置流的位置  
                    bitmapImage.EndInit();
                }
            }

            return bitmapImage;

        }

        /// <summary>
        /// 将Base64字符串转换为BitmapImage
        /// </summary>
        /// <param name="base64String">Base64编码的图片字符串</param>
        /// <returns>BitmapImage对象</returns>
        public static BitmapImage Base64ToBitmapImage(this string base64String)
        {
            if (string.IsNullOrEmpty(base64String))
            {
                return null;
            }

            try
            {
                // 移除可能存在的Base64前缀（如"data:image/png;base64,"）
                var cleanBase64 = base64String.Contains(",")
                    ? base64String.Substring(base64String.IndexOf(',') + 1)
                    : base64String;

                // 从Base64转换为字节数组
                byte[] imageBytes = Convert.FromBase64String(cleanBase64);

                // 创建BitmapImage
                using (MemoryStream stream = new MemoryStream(imageBytes))
                {
                    BitmapImage bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.StreamSource = stream;
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    return bitmap;
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
