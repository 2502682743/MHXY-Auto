using Liang.Common.Min;
using Liang.Model;
using Liang.Model.Win;
using OpenCvSharp;
using OpenCvSharp.Extensions;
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
using static OpenCvSharp.ML.LogisticRegression;
using static System.Net.Mime.MediaTypeNames;
using Liang.ConfigIni;

namespace Liang.Common.Win
{
    public class Closelabs
    {
        public bool IS活动提示 = false;
        /// <summary>
        /// 存在小于0.5
        /// </summary>
        public bool lessthan = false;
        /// <summary>
        /// 存在活动分类
        /// </summary>
        public bool HaveHDFL = false;
        /// <summary>
        /// 提示框
        /// </summary>
        public bool HaveTSK = false;
        /// <summary>
        /// 死亡标志
        /// </summary>
        public bool HaveSWBZ = false;
        /// <summary>
        /// 拓印标志
        /// </summary>
        public bool HaveTY = false;

        /// <summary>
        /// 活跃值
        /// </summary>
        public bool HYZ = false;
        /// <summary>
        /// 玩家发布信息声明
        /// </summary>
        public bool PlayerInfoDeclaration = false;
        /// <summary>
        /// 金银币
        /// </summary>
        public bool GoldSilverCoins = false;
        /// <summary>
        /// 快进
        /// </summary>
        public bool HasFastForward = false;
        /// <summary>
        /// 帮战开启
        /// </summary>
        public bool BangZhanStart = false;
        
    }


    public class YoloShiBie
    {

        public static YoloShiBie Instance = new Lazy<YoloShiBie>(() => new YoloShiBie()).Value;

        object LockObj = new object();

        public BW_yolo yoloAll { get; set; }

        public (List<yolo数据>, bool, List<string> labs, Closelabs Closelabs) ShiBie(List<string> BiaoQian = null, bool 不启用精准比对 = true, float[] 区域识别 = null, bool IsDraw = false, float 置信度 = 0.3f, int 循环次数 = 1, Bitmap 图片 = null)
        {
            lock (LockObj)
            {
                Closelabs Closelabs = new Closelabs();

                if (图片 == null)
                    图片 = CaptureScreenToMat(APPData.Instance.MainRectangle).ToBitmap();

                List<yolo数据> 返回数据 = new List<yolo数据>(0);
                List<string> labs = new List<string>();

                for (int i = 0; i < 循环次数; i++)
                {
                    返回数据 = yoloAll.模型推理(图片, 置信度, SysSeting.Instance.iou, SysSeting.Instance.全局iou, SysSeting.Instance.高速模式);

                    Closelabs.lessthan = 返回数据.Where(W =>
                    {
                        bool isLessThan = W.基本数据[4] < 0.5f;
                        W.Lessthan = isLessThan;
                        return isLessThan;
                    }).Count() > 0;



                    if (返回数据.Count != 0)
                    {
                        break;
                    }

                }

                yoloAll.还原画图坐标(ref 返回数据);

                var res = (返回数据, 返回数据.Count != 0, labs, Closelabs);


                for (int i = 0; i < res.Item1.Count; i++)
                {
                    string lab = yoloAll.标签组[(int)res.Item1[i].基本数据[5]];
                    labs.Add(lab);
                }

                Closelabs.IS活动提示 = labs.Any(W => W == "活动提示");

                Closelabs.HaveHDFL = labs.Any(W => W == "任务分类");

                Closelabs.HaveTSK = labs.Any(W => W == "提示框");

                Closelabs.HaveSWBZ = labs.Any(W => W == "死亡标志");
                
                Closelabs.HYZ = labs.Any(W => W == "活跃值");

                Closelabs.HaveTY = labs.Any(W => W.Contains("拓印"));
                
                Closelabs.PlayerInfoDeclaration = labs.Any(W => W == "玩家发布信息声明");

                Closelabs.GoldSilverCoins = labs.Any(W => (W == "金币" || W == "银币"));


                Closelabs.BangZhanStart = labs.Any(W => W == "帮战开启");
                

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

                    var sortedList = SortYoloDictionary(Dicres, APPData.Instance.MainRectangle.Height, 区域识别);

                    res.labs = sortedList.Select(kvp => kvp.Key).ToList();
                    res.Item2 = res.labs.Count != 0;
                    res.Item1 = sortedList.Select(kvp => kvp.Value).ToList();

                }

                for (int i = 0; i < res.Item1.Count; i++)
                {
                    string lab = yoloAll.标签组[(int)res.Item1[i].基本数据[5]] + $"_{res.Item1[i].基本数据[4].ToString("_0.00")}";

                    if (IsDraw)
                    {

                        System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)res.Item1[i].基本数据[0], (int)res.Item1[i].基本数据[1], (int)res.Item1[i].基本数据[2], (int)res.Item1[i].基本数据[3]);

                        //var CenreX = 返回数据[i].基本数据[0] + 返回数据[i].基本数据[2] / 2;
                        //var CenreY = 返回数据[i].基本数据[1] + 返回数据[i].基本数据[3] / 2;
                        if (System.Windows.Application.Current != null)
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
            float imageHeight, float[] 区域识别 = null)
        {
            if (dictionary == null || dictionary.Count == 0)
                return new List<KeyValuePair<string, yolo数据>>();

            // 计算行高阈值（图像高度的5%）
            float threshold = imageHeight * 0.05f;

            // 转换为键值对列表
            var keyValueList = dictionary.ToList();

            // 排序
            //keyValueList.Sort((a, b) =>
            //{
            //    var dataA = a.Value;
            //    var dataB = b.Value;

            //    // 处理无效位置数据
            //    bool aValid = dataA.基本数据 != null && dataA.基本数据.Length >= 2;
            //    bool bValid = dataB.基本数据 != null && dataB.基本数据.Length >= 2;

            //    if (!aValid && !bValid) return 0;
            //    if (!aValid) return 1;  // a无效，排到后面
            //    if (!bValid) return -1; // b无效，a排前面

            //    // 获取中心点坐标
            //    float ay = dataA.基本数据[1];
            //    float ax = dataA.基本数据[0];
            //    float by = dataB.基本数据[1];
            //    float bx = dataB.基本数据[0];

            //    // 按y坐标从上到下排序
            //    if (Math.Abs(ay - by) <= threshold)
            //    {
            //        // y在同行：按x坐标从左到右排序
            //        return ax.CompareTo(bx);
            //    }

            //    // 不同行：按y升序（y值小在上）
            //    return ay.CompareTo(by);
            //});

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

                // 获取坐标
                float ay = dataA.基本数据[1];
                float ax = dataA.基本数据[0];
                float by = dataB.基本数据[1];
                float bx = dataB.基本数据[0];

                // 按x坐标从左到右排序
                if (Math.Abs(ax - bx) <= threshold)
                {
                    // x在同行：按y坐标从上到下排序
                    return ay.CompareTo(by);
                }

                // 不同行：按x升序（x值小在左）
                return ax.CompareTo(bx);
            });



            // 区域识别筛选
            if (区域识别 != null && 区域识别.Length >= 4)
            {
                // 创建矩形区域
                var rect = new System.Drawing.RectangleF(
                    x: 区域识别[0],
                    y: 区域识别[1],
                    width: 区域识别[2],
                    height: 区域识别[3]
                );

                // 筛选位于矩形区域内的数据
                keyValueList = keyValueList.Where(kv =>
                {
                    var data = kv.Value;

                    // 跳过无效数据
                    if (data.基本数据 == null || data.基本数据.Length < 2)
                        return false;

                    System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)data.基本数据[0], (int)data.基本数据[1], (int)data.基本数据[2], (int)data.基本数据[3]);

                    // 计算中心点
                    int centerX = 矩形.X + (矩形.Width / 2);
                    int centerY = 矩形.Y + (矩形.Height / 2);

                    // 检查点是否在矩形区域内
                    return rect.Contains(centerX, centerY);
                }).ToList();
            }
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
            if (System.Windows.Application.Current != null)
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    APPWinData.Instance.Canvas?.Children.Clear();
                });
            System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)返回数据.基本数据[0], (int)返回数据.基本数据[1], (int)返回数据.基本数据[2], (int)返回数据.基本数据[3]);

            string text = "";
            Mat mat = YoloShiBie.Instance.CaptureScreenToMat(矩形);
            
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
            if (System.Windows.Application.Current != null)
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    APPWinData.Instance.Canvas?.Children.Clear();
                });
            System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)返回数据.基本数据[0], (int)返回数据.基本数据[1], (int)返回数据.基本数据[2], (int)返回数据.基本数据[3]);

            string text = "";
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

        public (bool res, decimal[] Nums, string text) ShieBieNums(yolo数据 返回数据, bool CanSave = false)
        {
            // 清空UI画布（如果需要）
            if (System.Windows.Application.Current != null)
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    APPWinData.Instance.Canvas?.Children.Clear();
                });
            System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)返回数据.基本数据[0], (int)返回数据.基本数据[1], (int)返回数据.基本数据[2], (int)返回数据.基本数据[3]);
            //System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)返回数据.基本数据[0] - 20, (int)返回数据.基本数据[1], (int)返回数据.基本数据[2] + 30, (int)返回数据.基本数据[3] + 10);

            Mat mat = YoloShiBie.Instance.CaptureScreenToMat(矩形);
            if (CanSave)
            {
                string Path = AppDomain.CurrentDomain.BaseDirectory + "pic1";

                if (!Directory.Exists(Path))
                    Directory.CreateDirectory(Path);

                mat.SaveImage($"{Path}\\{DateTime.Now.ToYYYYMMddHHmmss()}.png");
            }

            // 多数字识别：默认使用高精度引擎识别
            var res = PaddleOCRHlep.DetectText(mat.ToBitmap(), 高精度优先: true);
            if (res.res)
            {
                decimal[] Nums = res.Text.Replace(",", "").Replace(".", "").ExtractNumberArr();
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
            if (System.Windows.Application.Current != null)
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    APPWinData.Instance.Canvas?.Children.Clear();
                });
            System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)返回数据.基本数据[0] - 20, (int)返回数据.基本数据[1], (int)返回数据.基本数据[2] + 30, (int)返回数据.基本数据[3] + 20);

            Mat mat = YoloShiBie.Instance.CaptureScreenToMat(矩形);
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

            if (System.Windows.Application.Current != null)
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
                if (System.Windows.Application.Current != null)
                    // 清空UI画布（如果需要）
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        APPWinData.Instance.Canvas?.Children.Clear();
                    });

                // 确保屏幕存在 识别桌面，将结果保存在桌面json文件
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

        public Mat CaptureScreenToMat(yolo数据 返回数据)
        {
            System.Drawing.Rectangle region = new System.Drawing.Rectangle((int)返回数据.基本数据[0], (int)返回数据.基本数据[1], (int)返回数据.基本数据[2], (int)返回数据.基本数据[3]);

            try
            {
                // 清空UI画布（如果需要）
                if (System.Windows.Application.Current != null)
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

        /// <summary>
        /// 识别并点击指定标签
        /// </summary>
        /// <param name="strings">标签名称</param>
        /// <param name="Count">尝试次数</param>
        /// <param name="CanClick">是否点击</param>
        /// <param name="LeftClick">是否左键点击</param>
        /// <param name="不启用精准比对">是否启用精准比对</param>
        /// <param name="CanHDFL">是否启用活动分类</param>
        /// <returns>是否识别成功</returns>
        public bool Shibie点击(string strings, int Count = 3, bool CanClick = true, bool LeftClick = false, bool 不启用精准比对 = true, bool CanHDFL = true)
        {
            return Shibie点击(new List<string> { strings }, Count, CanClick, LeftClick, 不启用精准比对, CanHDFL);
        }

        /// <summary>
        /// 识别并点击指定标签列表
        /// </summary>
        /// <param name="strings">标签名称列表</param>
        /// <param name="Count">尝试次数</param>
        /// <param name="CanClick">是否点击</param>
        /// <param name="LeftClick">是否左键点击</param>
        /// <param name="不启用精准比对">是否启用精准比对</param>
        /// <param name="CanHDFL">是否启用活动分类</param>
        /// <returns>是否识别成功</returns>
        public bool Shibie点击(List<string> strings, int Count = 6, bool CanClick = true, bool LeftClick = false, bool 不启用精准比对 = true, bool CanHDFL = true)
        {
            try
            {
                for (int i = 0; i < Count; i++)
                {
                    var 返回数据 = ShiBie(strings, 不启用精准比对, 置信度: 0.5f);

                    if (返回数据.Item2)
                    {
                        if (CanClick)
                            MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 100, LeftClick);
                        return true;
                    }

                    Thread.Sleep(200);
                }

                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"识别点击失败：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 等待出现按钮标识
        /// </summary>
        /// <param name="falg">要识别的文本</param>
        /// <param name="CanClick">是否点击</param>
        /// <param name="count">尝试次数</param>
        /// <param name="BiaoQian">标签列表</param>
        /// <param name="falgs">文本列表</param>
        /// <param name="NoClickClose">是否在不点击时关闭</param>
        /// <param name="SleepCount">点击后的睡眠时间</param>
        /// <returns>是否识别成功</returns>
        public bool Dengdai出现按钮标识(string falg = "", bool CanClick = true, int count = 30, List<string> BiaoQian = null, List<string> falgs = null, int SleepCount = 1000)
        {
            try
            {
                if (BiaoQian == null || BiaoQian.Count == 0)
                {
                    BiaoQian = new List<string> { "按钮" };
                }

                for (int i1 = 0; i1 < count; i1++)
                {
                    if (APPData.Instance.APPStop)
                        return false;

                    var 返回数据 = ShiBie(BiaoQian, false, 置信度: 0.5f);

                    if (返回数据.Item2)
                    {
                        for (int i = 0; i < 返回数据.Item1.Count; i++)
                        {
                            if (falgs != null)
                            {
                                var rt = ShieBieText(返回数据.Item1[i]);

                                if (APPData.Instance.APPStop)
                                    return false;

                                for (int i2 = 0; i2 < falgs.Count; i2++)
                                {
                                    if (rt.res && rt.text.Contains(falgs[i2]))
                                    {
                                        if (CanClick)
                                            MouseClike.Instance.ClickMouse(返回数据.Item1[i].基本数据, SleepCount);
                                        return true;
                                    }
                                }
                            }
                            else
                            {
                                if (string.IsNullOrEmpty(falg))
                                {
                                    foreach (var item in 返回数据.Item1)
                                    {
                                        if (item.基本数据[0] > 521 && item.基本数据[1] > 521)
                                        {
                                            MouseClike.Instance.ClickMouse(item.基本数据, SleepCount);
                                            break;
                                        }
                                    }
                                    return true;
                                }
                                else
                                {
                                    var rt = ShieBieText(返回数据.Item1[i]);

                                    if (rt.res && rt.text.Contains(falg))
                                    {
                                        if (CanClick)
                                            MouseClike.Instance.ClickMouse(返回数据.Item1[i].基本数据, SleepCount);
                                        return true;
                                    }
                                }
                            }
                        }
                    }

                    Thread.Sleep(SleepCount);
                }
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"等待按钮标识失败：{ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 等待出现按钮标识（重载）
        /// </summary>
        /// <param name="BiaoQian">标签列表</param>
        /// <param name="Shibiefalg">要识别的文本</param>
        /// <param name="Clickcount">点击次数</param>
        /// <param name="count">尝试次数</param>
        /// <returns>是否识别成功</returns>
        public bool Dengdai出现按钮标识(List<string> BiaoQian, string Shibiefalg, int Clickcount, int count = 3)
        {
            try
            {
                for (int Cu = 0; Cu < count; Cu++)
                {
                    var 返回数据 = ShiBie(BiaoQian, false, 置信度: 0.5f);

                    if (返回数据.Item2)
                    {
                        int Tc = 0;

                        for (int i = 0; i < 返回数据.Item1.Count; i++)
                        {
                            var rt = ShieBieText(返回数据.Item1[i]);

                            if (APPData.Instance.APPStop)
                                return false;

                            if (rt.res && rt.text.Contains(Shibiefalg))
                            {
                                Tc++;

                                if (Tc == Clickcount)
                                {
                                    MouseClike.Instance.ClickMouse(返回数据.Item1[i].基本数据);
                                    return true;
                                }
                            }
                        }
                    }

                    Thread.Sleep(500);
                }

                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"等待按钮标识失败：{ex.Message}");
                return false;
            }
        }

    }
}
