using Liang.Common.Min;
using Liang.Model;
using Liang.Model.Win;
using Newtonsoft.Json;
using OpenCvSharp;
using OpenCvSharp.Aruco;
using OpenCvSharp.Extensions;
using RestSharp;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Policy;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using yolo目标检测;
using Liang.Model;
using static System.Net.Mime.MediaTypeNames;

namespace Liang.Common.Win
{
    public class YoloShiBieWeb
    {
        public static YoloShiBieWeb Instance = new Lazy<YoloShiBieWeb>(() => new YoloShiBieWeb()).Value;
        private RestClient _client;
        private TimeSpan _timeout;

        private readonly object LockObj = new object();

        public string[] 标签组 { get; set; }

        public string[] GetTagGroup()
        {
            var response = GetForecast(null, "getTagGroup");

            标签组 = JsonConvert.DeserializeObject<string[]>(response.Content);

            return 标签组;
        }

        public void YoloShiBieWebInit(string baseUrl, TimeSpan? timeout = null)
        {
            _client = new RestClient(baseUrl);
            _timeout = timeout ?? TimeSpan.FromSeconds(60);
            GetTagGroup();
        }

        public ApiResponse GetForecast(ShiBieModel request, string resource)
        {
            var restRequest = CreateRequest(request, resource);
            var response = _client.Execute(restRequest);
            return HandleResponse(response);
        }

        public async Task<ApiResponse> GetForecastAsync(ShiBieModel request, string resource)
        {
            var restRequest = CreateRequest(request, resource);
            var response = await _client.ExecuteAsync(restRequest);
            return HandleResponse(response);
        }
        //
        private RestRequest CreateRequest(ShiBieModel request, string resource)
        {
            var restRequest = new RestRequest(resource, Method.Post);
            restRequest.Timeout = _timeout;
            if (request != null)
                restRequest.AddJsonBody(request);
            return restRequest;
        }

        private ApiResponse HandleResponse(RestResponse response)
        {
            return new ApiResponse
            {
                StatusCode = response.StatusCode,
                IsSuccessful = response.IsSuccessful,
                Content = response.Content,
                ErrorMessage = response.ErrorMessage,
                ErrorException = response.ErrorException
            };
        }

        public (List<yolo数据>, bool, List<string> labs) ShiBie(BW_yolo yoloAll, List<string> BiaoQian = null, bool 不启用精准比对 = true, bool 中心区域识别 = false, bool IsDraw = false, float 置信度 = 0.5f, int 循环次数 = 1, Bitmap 图片 = null)
        {
            lock (LockObj)
            {
                if (图片 == null)
                    图片 = CaptureScreenToMat(APPData.Instance.MainRectangle).ToBitmap();

                List<yolo数据> 返回数据 = new List<yolo数据>(0);

                //图片.Save($"H:\\Image\\{DateTime.Now.ToYYYYMMddHHmmss()}.png");


                // 创建请求对象
                var request = new ShiBieModel
                {
                    图片 = 图片.ToBase64String().CompressToBase64(),
                    置信度 = 置信度,
                    循环次数 = 循环次数,
                    BiaoQian = BiaoQian,
                    不启用精准比对 = 不启用精准比对,
                    中心区域识别 = 中心区域识别,
                    CentreRect = APPWinData.Instance.GetCenterRect()

                };

                // 同步调用
                var response = GetForecast(request, "weatherforecast");

                var res = JsonConvert.DeserializeObject<(List<yolo数据>, bool, List<string> labs)>(response.Content);

                if (BiaoQian != null)
                {
                    var Dicres = ConvertToDictionaryOptimized(res.Item1, res.labs);

                    if (不启用精准比对)
                    {
                        Dicres = ContainsMatch(Dicres, BiaoQian);
                    }
                    else
                    {
                        Dicres = ExactMatch(Dicres, BiaoQian);
                    }

                    var sortedList = SortYoloDictionary(Dicres, APPData.Instance.MainRectangle.Height);


                    res.labs = sortedList.Select(kvp => kvp.Key).ToList();
                    res.Item2 = res.labs.Count != 0;
                    res.Item1 = sortedList.Select(kvp => kvp.Value).ToList();
                }

                for (int i = 0; i < res.Item1.Count; i++)
                {
                    string lab = 标签组[(int)res.Item1[i].基本数据[5]] + $"_{res.Item1[i].基本数据[4].ToString("_0.00")}";

                    if (IsDraw)
                    {

                        System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)res.Item1[i].基本数据[0], (int)res.Item1[i].基本数据[1], (int)res.Item1[i].基本数据[2], (int)res.Item1[i].基本数据[3]);

                        //var CenreX = 返回数据[i].基本数据[0] + 返回数据[i].基本数据[2] / 2;
                        //var CenreY = 返回数据[i].基本数据[1] + 返回数据[i].基本数据[3] / 2;
                        System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            DrawContent(矩形, lab);  // 使 Canvas 重新绘制

                        }));
                    }

                }


                return res;
            }
        }

        /// <summary>
        /// 包含匹配：标签包含BiaoQian中的任何项
        /// </summary>
        public Dictionary<string, yolo数据> ContainsMatch(
     Dictionary<string, yolo数据> dicRes,
     List<string> BiaoQian)
        {
            if (dicRes == null || BiaoQian == null)
                return new Dictionary<string, yolo数据>();

            var result = new Dictionary<string, yolo数据>();
            var lockObj = new object();

            // 优化：使用并行处理提高性能
            Parallel.ForEach(BiaoQian, tag =>
            {
                // 查找所有包含当前标签的键
                var matchingKeys = dicRes.Keys
                    .Where(key => key.Contains(tag))
                    .ToList();

                if (matchingKeys.Count > 0)
                {
                    lock (lockObj)
                    {
                        foreach (var key in matchingKeys)
                        {
                            // 添加所有匹配的键值对
                            result[key] = dicRes[key];
                        }
                    }
                }
            });

            return result;
        }
        /// <summary>
        /// 精准匹配：完全相等的标签
        /// </summary>
        public Dictionary<string, yolo数据> ExactMatch(
            Dictionary<string, yolo数据> dicRes,
            List<string> BiaoQian)
        {
            if (dicRes == null || BiaoQian == null)
                return new Dictionary<string, yolo数据>();

            // 使用HashSet提高查找效率
            var biaoQianSet = new HashSet<string>(BiaoQian);

            return dicRes
                .Where(kvp => biaoQianSet.Contains(kvp.Key.Split('_')[0]))
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        }

        /// <summary>
        /// 高性能版本（大数据集优化）
        /// </summary>
        public Dictionary<string, yolo数据> ConvertToDictionaryOptimized(
            List<yolo数据> yoloList,
            List<string> labs)
        {
            // 验证输入
            if (yoloList == null || labs == null)
                return new Dictionary<string, yolo数据>();

            if (yoloList.Count != labs.Count)
                throw new ArgumentException("两个列表的长度必须相同");

            // 预先分配容量
            var dictionary = new Dictionary<string, yolo数据>(labs.Count);

            for (int i = 0; i < labs.Count; i++)
            {
                string key = labs[i];
                yolo数据 value = yoloList[i];

                // 处理重复键（使用后缀区分）
                if (dictionary.ContainsKey(key))
                {
                    key = $"{key}_{i}"; // 添加索引后缀
                }

                dictionary[key] = value;
            }

            return dictionary;
        }

        /// <summary>
        /// 对字典中的yolo数据进行排序（保持键值关联）
        /// </summary>
        /// <param name="dictionary">要排序的字典</param>
        /// <param name="imageHeight">图像高度（像素）</param>
        /// <returns>排序后的键值对列表</returns>
        public static List<KeyValuePair<string, yolo数据>> SortYoloDictionary(
            Dictionary<string, yolo数据> dictionary,
            float imageHeight)
        {
            if (dictionary == null || dictionary.Count == 0)
                return new List<KeyValuePair<string, yolo数据>>();

            // 计算行高阈值（图像高度的5%）
            float threshold = imageHeight * 0.05f;

            // 转换为键值对列表
            var keyValueList = dictionary.ToList();

            // 排序
            keyValueList.Sort((a, b) =>
            {
                var dataA = a.Value;
                var dataB = b.Value;

                // 处理无效位置数据
                bool aValid = dataA.基本数据 != null && dataA.基本数据.Length >= 2;
                bool bValid = dataB.基本数据 != null && dataB.基本数据.Length >= 2;

                if (!aValid && !bValid) return 0;
                if (!aValid) return 1;  // a无效，排到后面
                if (!bValid) return -1; // b无效，a排前面

                // 获取中心点坐标
                float ay = dataA.基本数据[1];
                float ax = dataA.基本数据[0];
                float by = dataB.基本数据[1];
                float bx = dataB.基本数据[0];

                // 按y坐标从上到下排序
                if (Math.Abs(ay - by) <= threshold)
                {
                    // y在同行：按x坐标从左到右排序
                    return ax.CompareTo(bx);
                }
                // 不同行：按y升序（y值小在上）
                return ay.CompareTo(by);
            });

            return keyValueList;
        }

        public void DrawContent(System.Drawing.Rectangle 矩形, string lab, bool isFill = false)
        {
            if (APPWinData.Instance.Canvas == null)
                return;
            System.Windows.Shapes.Rectangle rectangle = new System.Windows.Shapes.Rectangle
            {
                Width = 矩形.Width,
                Height = 矩形.Height,
                Stroke = System.Windows.Media.Brushes.Red, // 矩形边框颜色
                StrokeThickness = 2
            };
            if (isFill)
                rectangle.Fill = System.Windows.Media.Brushes.Red;
            Canvas.SetLeft(rectangle, 矩形.X);
            Canvas.SetTop(rectangle, 矩形.Y);
            // 将矩形添加到 Canvas 中
            APPWinData.Instance.Canvas.Children.Add(rectangle);


            // 创建文本
            TextBlock textBlock = new TextBlock
            {
                Text = lab,
                Foreground = System.Windows.Media.Brushes.Red,
                FontSize = 12,
                Width = 100,
                Height = 30,
                FontFamily = new System.Windows.Media.FontFamily("Arial")
            };

            // 设置文本的位置
            Canvas.SetLeft(textBlock, 矩形.X + textBlock.Width / 2 - 1);
            Canvas.SetTop(textBlock, 矩形.Y + textBlock.Height - textBlock.Width / 2 - 1); // 矩形下方留点空隙


            // 创建背景矩形（黑色背景）
            System.Windows.Shapes.Rectangle backgroundRect = new System.Windows.Shapes.Rectangle
            {
                Width = textBlock.ActualWidth,
                Height = textBlock.ActualHeight,
                Fill = System.Windows.Media.Brushes.Black
            };

            // 设置背景矩形的位置
            Canvas.SetLeft(backgroundRect, Canvas.GetLeft(textBlock));
            Canvas.SetTop(backgroundRect, Canvas.GetTop(textBlock));

            // 将背景矩形添加到 Canvas 中
            APPWinData.Instance.Canvas.Children.Add(backgroundRect);


            // 将文本添加到 Canvas 中
            APPWinData.Instance.Canvas.Children.Add(textBlock);



        }

        public (bool res, string text) ShieBieText(yolo数据 返回数据)
        {
            // 清空UI画布（如果需要）
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                APPWinData.Instance.Canvas?.Children.Clear();
            });
            System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)返回数据.基本数据[0], (int)返回数据.基本数据[1], (int)返回数据.基本数据[2], (int)返回数据.基本数据[3]);

            string text = "";
            Mat mat = YoloShiBie.Instance.CaptureScreenToMat(矩形);

            //// 创建请求对象
            //var request = new ShiBieModel
            //{
            //    图片 = mat.ToBitmap().ToBase64String(),
            //};

            //// 同步调用
            //var response = GetForecast(request, "detectText");

            //var res = JsonConvert.DeserializeObject<(bool res, string Text)>(response.Content); 

            var res = PaddleOCRHlep.DetectText(mat.ToBitmap());
            if (res.res)
            {
                string Leve = res.Text;

                return (true, Leve);

            }

            mat.Dispose();

            return (false, text);
        }


        public (bool res, string text) ShieBieLeve(yolo数据 返回数据, int 怪物最高等级, int minLeve = 1)
        {
            // 清空UI画布（如果需要）
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                APPWinData.Instance.Canvas?.Children.Clear();
            });
            System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)返回数据.基本数据[0], (int)返回数据.基本数据[1], (int)返回数据.基本数据[2], (int)返回数据.基本数据[3]);

            string text = "";
            //Mat mat = YoloShiBie.Instance.CaptureScreenToMat(矩形);
            //// 创建请求对象
            //var request = new ShiBieModel
            //{
            //    图片 = mat.ToBitmap().ToBase64String(),
            //};
            //// 同步调用
            //var response = GetForecast(request, "detectText");

            //var res = JsonConvert.DeserializeObject<(bool res, string Text)>(response.Content);

            Mat mat = YoloShiBie.Instance.CaptureScreenToMat(矩形);

            // 等级为数字：默认使用高精度引擎识别
            var res = PaddleOCRHlep.DetectText(mat.ToBitmap(), 高精度优先: true);

            if (res.res)
            {
                decimal Leve = res.Text.ExtractNumbers();

                text = $"怪物等级:{Leve}";

                if (Leve <= 怪物最高等级 && Leve >= minLeve)
                {
                    mat.Dispose();

                    return (true, text);
                }
            }

            mat.Dispose();

            return (false, text);
        }

        public (bool res, decimal[] Nums, string text) ShieBieNums(yolo数据 返回数据)
        {
            // 清空UI画布（如果需要）
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                APPWinData.Instance.Canvas?.Children.Clear();
            });
            System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)返回数据.基本数据[0] - 20, (int)返回数据.基本数据[1], (int)返回数据.基本数据[2] + 30, (int)返回数据.基本数据[3] + 20);

            Mat mat = YoloShiBie.Instance.CaptureScreenToMat(矩形);
            //// 创建请求对象
            //var request = new ShiBieModel
            //{
            //    图片 = mat.ToBitmap().ToBase64String(),
            //};
            //// 同步调用
            //var response = GetForecast(request, "detectText");

            //var res = JsonConvert.DeserializeObject<(bool res, string Text)>(response.Content);
            // 多数字识别：默认使用高精度引擎识别
            var res = PaddleOCRHlep.DetectText(mat.ToBitmap(), 高精度优先: true);
            if (res.res)
            {
                decimal[] Nums = res.Text.Replace(",", "").ExtractNumberArr();

                mat.Dispose();

                if (Nums.Count() == 0)
                {
                    return (false, Nums, res.Text);
                }

                return (true, Nums, res.Text);

            }

            mat.Dispose();

            return (false, null, "");
        }

        public (bool res, decimal Nums, string text) ShieBieNum(yolo数据 返回数据)
        {
            // 清空UI画布（如果需要）
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                APPWinData.Instance.Canvas?.Children.Clear();
            });
            System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)返回数据.基本数据[0] - 20, (int)返回数据.基本数据[1], (int)返回数据.基本数据[2] + 30, (int)返回数据.基本数据[3] + 20);

            Mat mat = YoloShiBie.Instance.CaptureScreenToMat(矩形);

            //mat.SaveImage("G:\\Code\\AI\\WebCilke\\Liang.Model\\Liang.MHSY\\bin\\Debug\\net8.0-windows\\pic\\00.jpg");
            // 创建请求对象
            //var request = new ShiBieModel
            //{
            //    图片 = mat.ToBitmap().ToBase64String(),
            //};
            //// 同步调用
            //var response = GetForecast(request, "detectText");

            //var res = JsonConvert.DeserializeObject<(bool res, string Text)>(response.Content);
            // 单个数字识别：默认使用高精度引擎识别
            var res = PaddleOCRHlep.DetectText(mat.ToBitmap(), 高精度优先: true);
            if (res.res)
            {
                decimal Nums = res.Text.ExtractNumbers();

                mat.Dispose();

                return (true, Nums, res.Text);

            }

            mat.Dispose();

            return (false, -1, "");
        }

        public (bool exist, System.Drawing.Point maxLoc, string FileName) IsImageMatch(string sourceImagePath, double threshold = 0.8, string[] Files = null)
        {
            if (APPData.Instance.APPStop)
                return (false, new System.Drawing.Point(), string.Empty);

            Mat templateImage = CaptureScreenToMat(APPData.Instance.MainRectangle);

            if (APPData.Instance.SX_WCmaxLoc.Count != 0)
                casaddrectangle(templateImage);

            if (Directory.Exists(sourceImagePath))
            {

                string[] jpgFiles = Directory.GetFiles(sourceImagePath);

                foreach (var item in jpgFiles)
                {
                    if (Files != null)
                    {

                        bool Canbreak = false;

                        for (int i = 0; i < 3; i++)
                        {
                            if (item.Contains(Files[i]))
                            {
                                Canbreak = true;
                                break;
                            }
                        }

                        if (Canbreak)
                            continue;
                    }

                    string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(item);

                    // 读取源图像和模板图像
                    Mat sourceImage = Cv2.ImRead(item, ImreadModes.Color);

                    // 进行模板匹配
                    Mat result = new Mat();

                    Cv2.MatchTemplate(sourceImage, templateImage, result, TemplateMatchModes.CCoeffNormed);


                    // 获取最佳匹配位置
                    double minVal, maxVal;
                    OpenCvSharp.Point minLocCv, maxLocCv;

                    Cv2.MinMaxLoc(result, out minVal, out maxVal, out minLocCv, out maxLocCv);

                    System.Drawing.Point minLoc = new System.Drawing.Point(minLocCv.X, maxLocCv.Y), maxLoc = new System.Drawing.Point(maxLocCv.X, maxLocCv.Y);


                    // 设置一个阈值判断匹配是否成功
                    //double threshold = 0.8; // 你可以根据需要调整此阈值

                    if (maxVal >= threshold)
                    {
                        // 生成一个矩形区域
                        Rectangle rectangle = new Rectangle(new System.Drawing.Point(maxLoc.X + 5, maxLoc.Y + 5), new System.Drawing.Size(sourceImage.Width, sourceImage.Height));

                        //System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                        //{
                        //    DrawContent(rectangle, "----");  // 使 Canvas 重新绘制

                        //}));

                        // 计算矩形的中心
                        System.Drawing.Point center = new System.Drawing.Point(
                            rectangle.Left + rectangle.Width / 5,
                            rectangle.Top + rectangle.Height / 5
                        );

                        return (true, center, fileNameWithoutExtension);
                    }
                }
            }

            return (false, new System.Drawing.Point(), string.Empty);

        }



        // 获取所有屏幕
        Screen[] screens = Screen.AllScreens;

        /// <summary>
        /// 捕获全屏并将截图保存到 Mat 对象。
        /// </summary>
        /// <returns>返回一个 Mat 对象，包含屏幕截图。</returns>
        public Mat CaptureScreenToMat1(string flie = "")
        {
            Mat mat = null;

            System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(() =>
            {
                APPWinData.Instance.Canvas?.Children.Clear();
            }));

            Thread.Sleep(200);

            try
            {
                // 如果没有屏幕，直接返回 null
                if (screens.Length == 0)
                {
                    Console.WriteLine("未检测到任何屏幕。");
                    return null;
                }
                // 计算总的截图区域（包括所有屏幕的最左、最右、最上、最下边界）
                int minLeft = int.MaxValue;
                int maxRight = int.MinValue;
                int minTop = int.MaxValue;
                int maxBottom = int.MinValue;

                foreach (Screen screen in screens)
                {
                    minLeft = Math.Min(minLeft, screen.Bounds.Left);
                    maxRight = Math.Max(maxRight, screen.Bounds.Right);
                    minTop = Math.Min(minTop, screen.Bounds.Top);
                    maxBottom = Math.Max(maxBottom, screen.Bounds.Bottom);
                }

                int totalWidth = maxRight - minLeft;
                int totalHeight = maxBottom - minTop;

                // 创建一张大图
                Bitmap combinedBitmap = new Bitmap(totalWidth, totalHeight);

                // 使用 Graphics 对象将每个屏幕的内容绘制到大图中
                using (Graphics graphics = Graphics.FromImage(combinedBitmap))
                {
                    foreach (Screen screen in screens)
                    {
                        // 计算当前屏幕相对于总区域的偏移量
                        int offsetX = screen.Bounds.Left - minLeft;
                        int offsetY = screen.Bounds.Top - minTop;

                        // 绘制当前屏幕的内容
                        graphics.CopyFromScreen(screen.Bounds.Left, screen.Bounds.Top, offsetX, offsetY, screen.Bounds.Size);
                    }
                }



                // 如果文件路径有效，则保存 Bitmap
                if (!string.IsNullOrEmpty(flie))
                {
                    combinedBitmap.Save(flie);
                }

                // 将 Bitmap 转换为 Mat 对象
                mat = BitmapToMat(combinedBitmap).Clone();

                // 释放 Bitmap 资源
                combinedBitmap.Dispose();

            }
            catch (Exception)
            {

            }
            return mat;
        }

        /// <summary>
        /// 捕获屏幕指定区域（或全屏）并将截图保存到 Mat 对象。
        /// </summary>
        /// <param name="region">可选参数，指定截图区域（X,Y,Width,Height）。如果为null，则截取全屏。</param>
        /// <param name="savePath">可选参数，截图保存路径。如果为空则不保存。</param>
        /// <returns>返回包含截图的 Mat 对象，失败时返回null。</returns>
        public Mat CaptureScreenToMat(Rectangle region, string flie = "")
        {
            try
            {
                // 清空UI画布（如果需要）
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    APPWinData.Instance.Canvas?.Children.Clear();
                });

                // 确保屏幕存在
                if (Screen.AllScreens.Length == 0)
                {
                    Console.WriteLine("未检测到屏幕。");
                    return null;
                }

                // 确定截图区域
                Rectangle captureArea = region;

                // 执行截图
                using (Bitmap bitmap = new Bitmap(captureArea.Width, captureArea.Height))
                {
                    using (Graphics graphics = Graphics.FromImage(bitmap))
                    {
                        graphics.CopyFromScreen(
                            captureArea.Left,
                            captureArea.Top,
                            0, 0,
                            captureArea.Size,
                            CopyPixelOperation.SourceCopy
                        );
                    }

                    // 如果文件路径有效，则保存 Bitmap
                    if (!string.IsNullOrEmpty(flie))
                    {
                        bitmap.Save(flie);
                    }
                    // 转换为Mat对象
                    return BitmapToMat(bitmap);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"截图失败: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 获取所有屏幕的合并边界（全屏区域）
        /// </summary>
        private Rectangle GetFullScreenBounds()
        {
            int minLeft = Screen.AllScreens.Min(s => s.Bounds.Left);
            int maxRight = Screen.AllScreens.Max(s => s.Bounds.Right);
            int minTop = Screen.AllScreens.Min(s => s.Bounds.Top);
            int maxBottom = Screen.AllScreens.Max(s => s.Bounds.Bottom);

            return new Rectangle(
                minLeft,
                minTop,
                maxRight - minLeft,
                maxBottom - minTop
            );
        }

        Mat BitmapToMat(System.Drawing.Bitmap bitmap)
        {
            // 创建一个 MemoryStream 用于保存 Bitmap 的数据
            System.IO.MemoryStream stream = null;
            byte[] bytes = null;

            try
            {
                // 将 Bitmap 保存到 MemoryStream
                stream = new System.IO.MemoryStream();
                bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Bmp);
                bytes = stream.ToArray();  // 获取字节数据

                // 使用 FromImageData 方法将字节数据转换为 Mat 对象
                return Mat.FromImageData(bytes);
            }
            finally
            {
                // 释放资源
                if (stream != null)
                {
                    stream.Dispose();
                }
            }
        }

        private void casaddrectangle(Mat Image)
        {

            for (int i = 0; i < APPData.Instance.SX_WCmaxLoc.Count; i++)
            {
                // 生成一个矩形区域
                System.Drawing.Rectangle rectangle = new System.Drawing.Rectangle(new System.Drawing.Point(APPData.Instance.SX_WCmaxLoc[i].X - 15, APPData.Instance.SX_WCmaxLoc[i].Y - 5), new System.Drawing.Size(30, 10));

                // 左上角点
                OpenCvSharp.Point topLeft = new OpenCvSharp.Point(
                    rectangle.Location.X,
                    rectangle.Location.Y
                );

                // 右下角点（左上角 + 宽高）
                OpenCvSharp.Point bottomRight = new OpenCvSharp.Point(
                    rectangle.Left + rectangle.Width,
                    rectangle.Top + rectangle.Height - 2
                );

                // 设置矩形的颜色 (BGR 格式)
                Scalar color = new Scalar(0, 0, 255);  // 红色

                // 设置矩形的线条宽度
                int thickness = 2;  // 线条宽度为2

                Cv2.Rectangle(Image, topLeft, bottomRight, color, thickness);

            }

            //Image.SaveImage("F:\\Code\\AI\\sd.jpg");
        }

    }

    public class ApiResponse
    {
        public System.Net.HttpStatusCode StatusCode { get; set; }
        public bool IsSuccessful { get; set; }
        public string Content { get; set; }
        public string ErrorMessage { get; set; }
        public Exception ErrorException { get; set; }

        public bool HasError => !string.IsNullOrEmpty(ErrorMessage) || ErrorException != null;
    }
}
