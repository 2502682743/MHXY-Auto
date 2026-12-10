using Liang.Common;
using Liang.Common.Min;
using Liang.Common.Win;
using Liang.ConfigIni;
using Liang.Model;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using Newtonsoft.Json;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using yolo目标检测;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.Tab;

namespace Liang.Model.AiAgent
{
    public class AiAgentService : IAiAgentService, IDisposable
    {
        private string BaseUrl => string.IsNullOrWhiteSpace(Liang.Model.APPData.Instance.DeepSeekBaseUrl)
         ? "https://api.deepseek.com"
         : Liang.Model.APPData.Instance.DeepSeekBaseUrl;

        private string apiKey = string.IsNullOrWhiteSpace(Liang.Model.APPData.Instance.DeepSeekApiKey)
             ? "sk-REPLACE_WITH_YOUR_KEY"
             : Liang.Model.APPData.Instance.DeepSeekApiKey;

        private Kernel _kernel;
        private IChatCompletionService _chat;
        private ChatHistory _history;
        private BW_yolo _yoloModel;
        private string _tempDir;

        public void Initialize(bool IsWpf)
        {
            // 检测 DeepSeekBaseUrl 是否为空
            if (string.IsNullOrWhiteSpace(Liang.Model.APPData.Instance.DeepSeekBaseUrl))
            {
                Console.WriteLine("=== C# AI Agent 初始化失败：DeepSeekBaseUrl 为空 ===");
                return;
            }

            // 正确、不超时的 SK 初始化方式
            var builder = Kernel.CreateBuilder();

            var httpClient = new HttpClient();
            httpClient.Timeout = Timeout.InfiniteTimeSpan; // 🔥 关键代码


            builder.AddOpenAIChatCompletion(

                modelId: "frob/qwen3.5-instruct:27b",
                    //modelId: "qwen3:14b",
                    //modelId: "qwen2.5:14b-instruct",
                    apiKey: apiKey,
                    endpoint: new Uri(BaseUrl),
                    //endpoint: new Uri(BaseUrl"http://127.0.0.1:11434/v1"),
                    httpClient: httpClient
            );

            _kernel = builder.Build();

            // 导入插件
            _kernel.ImportPluginFromType<MyTools>();
            _kernel.ImportPluginFromType<ImageTools>("ImageTools");
            _kernel.ImportPluginFromType<SimulatorControlSkill>("SimulatorControlSkill");
            _kernel.ImportPluginFromObject(new APPDataAIPlugin(), "APPData");
            _kernel.ImportPluginFromType<ApplicationStateAndMethods>("StateAndMethods");
            _kernel.ImportPluginFromType<LiangMHSYAgentTasks>("LiangMHSYAgentTasks");

            if (!IsWpf)
            {
                // OCR初始化
                if (!PaddleOCRHlep.IniPaddleOCR())
                {
                    System.Windows.MessageBox.Show("识别文字相关功能，将不启用", "文字识别加载失败");
                }

                APPData.Instance.MainRectangle = System.Windows.Forms.Screen.PrimaryScreen.Bounds;

                _yoloModel = new BW_yolo(
                    Path.Combine(SysSeting.Instance.模型路径, SysSeting.Instance.模型名),
                    SysSeting.Instance.版本号,
                    SysSeting.Instance.显卡索引,
                    false
                );

                YoloShiBie.Instance.yoloAll = _yoloModel;

            }

            _kernel.ImportPluginFromObject(new YoloVisionTools(), "YoloVision");

            // 聊天服务
            _chat = _kernel.GetRequiredService<IChatCompletionService>();
            _history = new ChatHistory();

            _history.AddSystemMessage(@"
你是一个全自动执行的游戏智能助手AI Agent，必须严格遵守：
1. 你会自动思考、自动调用工具、自动完成整个流程
4. 只有任务全部完成，你才回复最终结果：全部完成
");
            // 临时目录
            _tempDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AICaptures");
            if (!Directory.Exists(_tempDir))
                Directory.CreateDirectory(_tempDir);

            Console.WriteLine("=== C# AI Agent 已初始化 ===");
        }

        private void ManageHistoryContext(int maxMessages = 100)
        {
            // 保留系统消息和最近的几条消息，确保上下文不超过 2K 限制
            // 保留最近的 100 条消息

            if (_history.Count > maxMessages + 1) // +1 是系统消息
            {
                // 保留系统消息（第一条消息通常是系统消息）
                var messagesToKeep = _history.Take(1).Concat(_history.Skip(_history.Count - maxMessages)).ToList();

                // 重建历史
                _history.Clear();
                foreach (var message in messagesToKeep)
                {
                    if (message.Role == AuthorRole.System)
                    {
                        _history.AddSystemMessage(message.Content);
                    }
                    else if (message.Role == AuthorRole.User)
                    {
                        _history.AddUserMessage(message.Content);
                    }
                    else if (message.Role == AuthorRole.Assistant)
                    {
                        _history.AddAssistantMessage(message.Content);
                    }
                }

                Console.WriteLine($"【历史管理】已清理历史消息，保留最近 {maxMessages} 条");
            }
        }

        public async Task<string> ChatAsync(string message, System.Threading.CancellationToken cancellationToken = default)
        {
            try
            {
                if (_history == null)
                    return "_history==null全部完成";
                message += "\r\n结束请回复：全部完成";
                _history.AddUserMessage(message);

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromMinutes(10));

                int maxLoop = 200;
                int loop = 0;
                string finalReply = "";

                while (loop < maxLoop && !cts.Token.IsCancellationRequested)
                {
                    loop++;
                    Console.WriteLine($"\n==================================");
                    Console.WriteLine($"🤖 AI 自主执行轮次：{loop}");
                    Console.WriteLine("==================================");

                    var settings = new OpenAIPromptExecutionSettings
                    {
                        ToolCallBehavior = ToolCallBehavior.AutoInvokeKernelFunctions,
                        MaxTokens = 2048,
                        Temperature = 0.1f
                    };

                    // 1. AI 执行
                    var result = await _chat.GetChatMessageContentAsync(_history, settings, _kernel, cts.Token);
                    string raw = result.Content ?? "";
                    //Console.WriteLine($"\n📝 【AI 原始完整输出】：{raw}");

                    // 2. ✅ 修复：正确提取 Qwen 模型的  思考过程
                    var thinkMatch = Regex.Match(raw, @"(.*?)", RegexOptions.Singleline);
                    if (thinkMatch.Success)
                    {
                        string aiThought = thinkMatch.Groups[1].Value.Trim();
                        if (!string.IsNullOrWhiteSpace(aiThought))
                        {
                            Console.WriteLine("\n==================================");
                            Console.WriteLine($"💡 AI 思考过程：");
                            Console.WriteLine(aiThought);
                            Console.WriteLine("==================================n");
                        }
                    }

                    // 3. ✅ 修复：正确清理脏数据，不删除AI正常回复
                    string clean = Regex.Replace(raw, @".*?|<\|.*?\|>|{\s*""name"":.+?}", "", RegexOptions.Singleline).Trim();

                    // 4. 加入历史
                    _history.AddAssistantMessage(clean);

                    // 5. ✅ 修复：执行完成后再清理历史（绝对不能刚加完消息就清！）
                    ManageHistoryContext(maxLoop + 1);

                    // 6. 终止条件
                    if (!string.IsNullOrWhiteSpace(clean) && Regex.IsMatch(clean, @"完成|成功|结束|全部完成", RegexOptions.IgnoreCase))
                    {
                        finalReply += "\r\n" + clean;

                        break;
                    }
                    else
                    {
                        if (loop >= 1000)
                        {
                            Console.WriteLine("❌❌❌❌❌❌❌❌超出最大单次回话限制！1000次！强制结束❌❌❌❌❌❌❌❌❌❌");

                            break;
                        }
                        if (loop >= maxLoop)
                            maxLoop++;

                    }

                    Console.WriteLine("→ 任务未完成，AI 自动继续执行...");
                }

                return string.IsNullOrWhiteSpace(finalReply) ? "操作已完成" : finalReply;
            }
            catch (OperationCanceledException)
            {
                return "⏹️ 任务已取消";
            }
            catch (Exception ex)
            {
                return $"❌ Agent执行异常：{ex.Message}";
            }
        }// ==========================================
        // 新增：完整资源释放（安全无泄漏）
        // ==========================================
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                _yoloModel = null;
                _history?.Clear();
                _kernel = null;
                _chat = null;
            }
        }

        ~AiAgentService()
        {
            Dispose(false);
        }
    }

    public class APPDataAIPlugin
    {
        private APPData _app => APPData.Instance;

        #region 基础状态
        [KernelFunction]
        [Description("获取当前主机唯一标识")]
        public string GetHostIdentity() => _app.HostIdentity ?? "未知";

        [KernelFunction]
        [Description("获取软件是否已到期，true=已过期，false=正常")]
        public bool IsExpirationTime() => _app.ISExpirationTime;

        [KernelFunction]
        [Description("获取软件当前运行状态：0=暂停,1=运行,2=错误,3=未知")]
        public int GetAppStatus() => _app.Status;

        [KernelFunction]
        [Description("获取软件当前是否处于暂停状态")]
        public bool IsAppStopped() => _app.APPStop;

        [KernelFunction]
        [Description("获取软件当前是否开开启轻享服")]
        public bool IsQXF() => _app.IsQXF;
        #endregion

        #region 鼠标/界面
        [KernelFunction]
        [Description("获取鼠标是否正在移动中")]
        public bool IsMouseMoving() => _app.MouseMoveing;

        [KernelFunction]
        [Description("获取当前主窗口区域大小位置")]
        public string GetMainRectangle()
        {
            var rect = _app.MainRectangle;
            return $"X={rect.X}, Y={rect.Y}, Width={rect.Width}, Height={rect.Height}";
        }

        #endregion

        #region 功能开关
        [KernelFunction]
        [Description("获取是否开启GPU加速")]
        public bool IsGPUEnabled() => _app.OpenGPU;

        [KernelFunction]
        [Description("获取是否开启自动SVN")]
        public bool IsAutoSVNEnabled() => _app.OpenAUTOSVN;

        [KernelFunction]
        [Description("获取是否启用时空功能")]
        public bool IsShiKongEnabled() => _app.GetIS时空;

        [KernelFunction]
        [Description("获取是否启用帮派分红分红")]
        public bool IsBPHongEnabled() => _app.BP分红;

        [KernelFunction]
        [Description("获取是否启用押镖功能")]
        public bool IsYaBiaoEnabled() => _app.GJ押镖;
        #endregion

        #region 任务/队列状态
        [KernelFunction]
        [Description("获取当前任务队列名称")]
        public string GetCurrentTaskQueueName() => _app.CurrTaskQueueName?.ToString() ?? "无";

        [KernelFunction]
        [Description("获取所有任务队列名称列表")]
        public List<string> GetAllTaskQueueNames()
        {
            var list = new List<string>();
            foreach (var name in _app.AllTaskQueueName) list.Add(name);
            return list;
        }

        [KernelFunction]
        [Description("获取所有角色任务完成状态列表")]
        public string GetRoleTaskStatus()
        {
            var status = "";
            foreach (var item in _app.角色任务完成状态)
                status += $"{item.Name}: {item.Status}\n";
            return string.IsNullOrWhiteSpace(status) ? "无任务" : status;
        }
        #endregion

        #region 邮件/配置
        [KernelFunction]
        [Description("获取发送方邮箱")]
        public string GetFromEmail() => _app.fromEmail;

        [KernelFunction]
        [Description("获取接收方邮箱")]
        public string GetToEmail() => _app.ToEmail;

        [KernelFunction]
        [Description("获取当前游戏服务器名字")]
        public string GetRegion() => _app.Region;
        #endregion
    }

    // 内部工具类
    public class MyTools
    {
        [KernelFunction]
        [Description("获取当前系统时间")]
        public string GetNowTime()
        {
            Console.WriteLine("\n【AI 调用 C# 方法：GetNowTime()】");
            return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        [KernelFunction]
        [Description("读取本地文本文件内容，参数：filePath 文件完整路径")]
        public string ReadFile(string filePath)
        {
            try
            {
                Console.WriteLine($"\n【AI 正在读取文件：{filePath}】");
                return File.ReadAllText(filePath);
            }
            catch (Exception ex)
            {
                return $"读取文件失败：{ex.Message}";
            }
        }

        [KernelFunction]
        [Description("写入文本到本地文件，会覆盖原有内容，参数：filePath 文件路径，content 要写入的文本")]
        public string WriteFile(string filePath, string content)
        {
            try
            {
                Console.WriteLine($"\n【AI 正在写入文件：{filePath}】");
                File.WriteAllText(filePath, content);
                return $"文件写入成功！路径：{filePath}";
            }
            catch (Exception ex)
            {
                return $"写入文件失败：{ex.Message}";
            }
        }

        [KernelFunction]
        [Description("获取某个文件夹下的所有文件列表，参数：folderPath 文件夹路径")]
        public string GetFilesInFolder(string folderPath)
        {
            try
            {
                Console.WriteLine($"\n【AI 正在浏览文件夹：{folderPath}】");
                var files = Directory.GetFiles(folderPath);
                return string.Join("\n", files);
            }
            catch (Exception ex)
            {
                return $"获取文件列表失败：{ex.Message}";
            }
        }

        #region 鼠标
        // 鼠标实例（你的单例）
        private readonly MouseClike _mouse = MouseClike.Instance;

        // ==========================================
        // 1. 鼠标移动（你要新增的方法）AI 最常用
        // ==========================================
        [KernelFunction]
        [Description("将鼠标移动到指定坐标 (x,y)，不点击")]
        public void MoveMouse(
            [Description("目标X坐标")] int x,
            [Description("目标Y坐标")] int y)
        {
            try
            {
                Console.WriteLine($"🖱️ 移动鼠标到：({x},{y})");
                _mouse.ClickMouse(x, y, 200, type: 0, CanClick: false);
                Thread.Sleep(100);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ 移动鼠标失败：{ex.Message}");
            }
        }

        // ==========================================
        // 2. 坐标点击（AI 最容易调用）
        // ==========================================
        [KernelFunction]
        [Description("在指定坐标 (x,y) 执行鼠标左键点击")]
        public void ClickAt(
            [Description("点击X坐标")] int x,
            [Description("点击Y坐标")] int y,
            [Description("点击后等待时间")] int sleep = 200)
        {
            try
            {
                Console.WriteLine($"🖱️ 点击坐标：({x},{y})");
                _mouse.ClickMouse(x, y, sleep, type: 0, CanClick: true);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ 点击失败：{ex.Message}");
            }
        }

        // ==========================================
        // 3. YOLO 数据点击（接收字符串数组格式）
        // ==========================================
        [KernelFunction]
        [Description("点击识别返回的目标中心点，参数传入 6位数字字符串，用逗号分隔：x,y,w,h,conf,label")]
        public void ClickRecognizedTarget(
            [Description("识别数据：x,y,w,h,conf,label")] string dataStr,
            [Description("等待时间")] int sleep = 300)
        {
            try
            {
                Console.WriteLine($"🖱️ 点击识别目标：{dataStr}");
                var parts = dataStr.Split(',');
                float[] data = Array.ConvertAll(parts, float.Parse);
                _mouse.ClickMouse(data, SleepTime: sleep);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ 点击识别目标失败：{ex.Message}");
            }
        }

        // ==========================================
        // 4. 鼠标滚轮（上下滚动）
        // ==========================================
        [KernelFunction]
        [Description("鼠标滚轮滚动")]
        public void MouseWheel(
            [Description("true=向上滚，false=向下滚")] bool up,
            [Description("滚动次数")] int count = 1)
        {
            try
            {
                Console.WriteLine($"🖱️ 鼠标滚轮：{(up ? "向上" : "向下")} {count} 次");
                _mouse.WHEELMouse(up, count);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ 滚轮失败：{ex.Message}");
            }
        }
        #endregion
    }

    public class ImageTools
    {
        private readonly string _tempDir;

        public ImageTools()
        {
            _tempDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AICaptures");
            if (!Directory.Exists(_tempDir))
                Directory.CreateDirectory(_tempDir);
        }

        [KernelFunction]
        [Description("截取屏幕指定区域并保存为图片，返回文件路径")]
        public string CaptureScreenToFile(int x, int y, int width, int height)
        {
            try
            {
                Console.WriteLine($"\n📸 AI 调用：区域截图 X={x},Y={y},W={width},H={height}");

                using var bmp = new Bitmap(width, height);
                using var g = Graphics.FromImage(bmp);
                g.CopyFromScreen(x, y, 0, 0, bmp.Size);

                string fileName = $"capture_{DateTime.Now:yyyyMMddHHmmss}.png";
                string path = Path.Combine(_tempDir, fileName);
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);

                Console.WriteLine($"✅ 截图已保存：{path}");
                return $"截图已保存至：{path}";
            }
            catch (Exception ex)
            {
                string err = $"❌ 截图失败：{ex.Message}";
                Console.WriteLine(err);
                return err;
            }
        }

        [KernelFunction]
        [Description("获取图片的宽度、高度、大小信息")]
        public string GetImageInfo(string imagePath)
        {
            try
            {
                Console.WriteLine($"\n📄 AI 调用：获取图片信息 {imagePath}");

                using var bmp = new Bitmap(imagePath);
                FileInfo info = new FileInfo(imagePath);
                string res = $"路径：{imagePath}\n分辨率：{bmp.Width}x{bmp.Height}\n大小：{info.Length / 1024}KB";

                Console.WriteLine($"✅ {res}");
                return res;
            }
            catch (Exception ex)
            {
                string err = $"❌ 获取信息失败：{ex.Message}";
                Console.WriteLine(err);
                return err;
            }
        }

        [KernelFunction]
        [Description("删除指定路径的图片文件")]
        public string DeleteImage(string imagePath)
        {
            try
            {
                Console.WriteLine($"\n🗑️ AI 调用：删除图片 {imagePath}");

                if (File.Exists(imagePath)) File.Delete(imagePath);
                string res = $"✅ 图片已删除：{imagePath}";
                Console.WriteLine(res);
                return res;
            }
            catch (Exception ex)
            {
                string err = $"❌ 删除失败：{ex.Message}";
                Console.WriteLine(err);
                return err;
            }
        }
    }


    public class ApplicationStateAndMethods
    {
        /// <summary>
        /// 🔥 AI 能看懂的：获取所有窗口列表（返回 string）
        /// </summary>
        [KernelFunction]
        [Description("获取所有可操作的模拟器窗口句柄，返回逗号分隔的字符串，例如：123456,789012,13579")]
        public string GetAllSimulatorWindows()
        {
            try
            {
                Console.WriteLine("【AI 调用】获取所有模拟器窗口句柄");

                if (APPData.Instance.windows == null || APPData.Instance.windows.Count == 0)
                {
                    APPData.Instance.windows = ProcessWindowActivator.GetWindows();
                }

                // 🔥 关键：返回 逗号分隔字符串，不是 List！
                string handleStr = string.Join(",",
                    APPData.Instance.windows.Select(w => w.Handle.ToString()));

                Console.WriteLine($"✅ 窗口句柄：{handleStr}");
                return handleStr;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ 获取窗口句柄失败：{ex.Message}");
                return "";
            }
        }

        /// <summary>
        /// 等待游戏中出现指定的按钮/文字，出现后可自动点击
        /// </summary>
        /// <returns>执行结果</returns>
        [KernelFunction]
        [Description("等待游戏界面出现指定文字或按钮，出现后可自动点击。用于等待弹窗、确认键、选项按钮出现。")]
        public string WaitForButtonAndClick(
            [Description("要等待的目标文字，例如：确认、取消、下一步、接受")] string targetText = "",
            [Description("找到后是否自动点击，true=点击，false=不点击")] bool autoClick = true,
            [Description("最大等待次数，默认3次，每次约(afterClickSleepMs+0.5)秒")] int retryCount = 3,
            [Description("点击后等待的毫秒数，默认1000")] int afterClickSleepMs = 1000
        )
        {
            try
            {
                // 调用你原来的逻辑
                YoloShiBie.Instance.Dengdai出现按钮标识(
                    falg: targetText,
                    CanClick: autoClick,
                    count: retryCount,
                    BiaoQian: null,
                    falgs: null,
                    SleepCount: afterClickSleepMs
                );

                return $"成功等待并执行：目标文字={targetText}，已点击={autoClick}";
            }
            catch (Exception ex)
            {
                return $"执行失败：{ex.Message}";
            }
        }

        [KernelFunction]
        [Description("程序等待X秒数，程序休眠X秒")]
        public bool WaitTime([Description("要等待时间，单位秒")] int seconds)
        {
            Console.WriteLine($"要等待时间，{seconds}秒");
            (seconds * 1000).SleepThread();
            return true;
        }

        // 🔥 AI 只传字符串，内部自动转 IntPtr（修复核心）
        [KernelFunction]
        [Description("恢复窗口（从最小化还原），参数传入窗口句柄字符串")]
        public void RestoreWindow([Description("窗口句柄字符串")] string handleStr)
        {
            IntPtr hWnd = ConvertStringToIntPtr(handleStr);
            ProcessWindowActivator.ShowWindow(hWnd, 9);
            Console.WriteLine($"✅ 恢复窗口：{handleStr}");
        }

        [KernelFunction]
        [Description("激活窗口到前台，并严格验证是否成功显示在最顶层，返回最终激活结果")]
        public string SetForegroundWindow([Description("窗口句柄字符串")] string handleStr)
        {
            try
            {
                IntPtr hWnd = ConvertStringToIntPtr(handleStr);

                // 第一步：校验窗口有效性
                if (!ProcessWindowActivator.IsWindow(hWnd))
                {
                    string msg = $"❌ 窗口无效：{handleStr}";
                    Console.WriteLine(msg);
                    return msg;
                }

                // 第二步：如果窗口最小化，先还原窗口（关键！很多激活失败是因为窗口最小化）
                if (ProcessWindowActivator.IsIconic(hWnd))
                {
                    ProcessWindowActivator.ShowWindow(hWnd, 9); // 9 = SW_RESTORE 还原窗口
                    Thread.Sleep(300); // 等待还原动画完成
                }

                // 第三步：尝试激活窗口到前台
                ProcessWindowActivator.SetForegroundWindow(hWnd);
                Thread.Sleep(200); // 短暂等待系统响应

                // 第四步：【核心验证】获取当前真正的前台窗口，对比是否一致
                IntPtr currentForegroundWindow = ProcessWindowActivator.GetForegroundWindow();
                bool isReallyTop = currentForegroundWindow == hWnd && ProcessWindowActivator.IsWindowVisible(hWnd);

                Console.WriteLine($"currentForegroundWindow == hWnd:{currentForegroundWindow == hWnd} && ProcessWindowActivator.IsWindowVisible(hWnd)");

                // 最终结果：严格确认窗口在最顶层
                if (isReallyTop)
                {
                    string msg = $"✅ 窗口已成功激活并显示在最顶层：{handleStr}";
                    Console.WriteLine(msg);
                    return msg;
                }
                else
                {
                    string msg = $"⚠️ 窗口激活失败，未显示在最顶层：{handleStr}";
                    Console.WriteLine(msg);
                    return msg;
                }
            }
            catch (Exception ex)
            {
                return $"❌ 激活异常：{handleStr} | 错误信息：{ex.Message}";
            }
        }


        [KernelFunction]
        [Description("最小化窗口，参数传入窗口句柄字符串")]
        public void MinimizeWindow([Description("窗口句柄字符串")] string handleStr)
        {
            IntPtr hWnd = ConvertStringToIntPtr(handleStr);
            ProcessWindowActivator.ShowWindow(hWnd, 6);
            Console.WriteLine($"✅ 最小化窗口：{handleStr}");
        }

        // 🔥 内部转换：字符串 → IntPtr（AI 完全无感）
        private IntPtr ConvertStringToIntPtr(string handleStr)
        {
            if (string.IsNullOrWhiteSpace(handleStr))
                throw new Exception("窗口句柄不能为空！");

            return new IntPtr(long.Parse(handleStr));
        }
        [KernelFunction]
        [Description("发送邮件通知，可用于发送告警、日志、状态提醒")]
        public bool SendMail(
      [Description("邮件标题，必填")] string subject,
      [Description("邮件正文内容，必填")] string body)
        {
            try
            {
                var mail = new System.Net.Mail.MailMessage
                {
                    Subject = subject,
                    Body = body,
                    IsBodyHtml = false // 纯文本更稳定
                };

                // 使用你全局配置的邮箱发送
                QQMail.Instance.SendMail(QQMail.Instance.ToEmail, mail);
                Console.WriteLine($"✅ 邮件发送成功：{subject}");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ 邮件发送失败：{ex.Message}");
                return false;
            }
        }
    }

    public class YoloVisionTools
    {
        private readonly YoloShiBie _yolo = YoloShiBie.Instance;

        [KernelFunction]
        [Description("截取全屏并使用YOLO识别界面上的所有目标，可指定标签、区域、置信度、是否绘制框，同时返回【标签+数据一一对应】的完整识别结果")]
        public string DetectScreenObjects(
        [Description("要识别的标签列表，用逗号分隔，例如：确认,取消,列表项目,头像")] string labels = null,
        [Description("是否不启用精准比对，默认 true.false启用精准比对")] bool disablePreciseMatch = true,
        [Description("识别区域，格式：x,y,width,height，为空则全屏识别")] string area = null,
        [Description("是否绘制识别框，默认 false")] bool drawRect = false,
        [Description("识别置信度，默认 0.3f，值越高越严格")] float confidence = 0.3f)
        {
            try
            {
                Console.WriteLine("\n======================================");
                Console.WriteLine($"👁️【AI 调用】YOLO 全屏识别开始");
                Console.WriteLine($"📛 目标标签：{(string.IsNullOrEmpty(labels) ? "全部识别" : labels)}");
                Console.WriteLine($"🎯 置信度：{confidence}");
                Console.WriteLine($"📍 识别区域：{(string.IsNullOrEmpty(area) ? "全屏" : area)}");
                Console.WriteLine($"🔍 精准比对：{(disablePreciseMatch ? "关闭" : "开启")}");
                Console.WriteLine($"🖼️ 绘制框：{(drawRect ? "是" : "否")}");
                Console.WriteLine("======================================");

                List<string> labelList = null;
                if (!string.IsNullOrWhiteSpace(labels))
                    labelList = labels.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();

                float[] areaRect = null;
                if (!string.IsNullOrWhiteSpace(area))
                {
                    var parts = area.Split(',').Select(float.Parse).ToArray();
                    if (parts.Length == 4) areaRect = parts;
                }

                // 调用原生识别
                var (data, hasResult, labelsFound, closeLabels) = _yolo.ShiBie(
                    BiaoQian: labelList,
                    不启用精准比对: disablePreciseMatch,
                    区域识别: areaRect,
                    IsDraw: drawRect,
                    置信度: confidence);

                if (!hasResult)
                {
                    string msg = "❌ 识别完成：未找到任何目标物体";
                    Console.WriteLine(msg);
                    return msg;
                }

                // ===================== 【核心修复】data 与 labelsFound 一一对应绑定 =====================
                var resultLines = new List<string>();
                resultLines.Add($"✅ 识别成功！共找到 {data.Count} 个目标");
                resultLines.Add($"📋 识别到的标签列表：{string.Join(", ", labelsFound)}");
                resultLines.Add("--------------------------------------------------");

                // 按索引匹配：标签顺序 = 数据顺序，AI 100% 对应
                for (int i = 0; i < data.Count; i++)
                {
                    var item = data[i];
                    // 绑定对应标签
                    string label = i < labelsFound.Count ? labelsFound[i] : "未知标签";
                    string baseData = item.基本数据 != null ? string.Join(", ", item.基本数据) : "无";
                    string poseInfo = item.关键点 != null ? $"关键点数量={item.关键点.Length}" : "无关键点";

                    // 关键：每个目标都带上【标签名称】+ 数据，AI 完全看懂
                    resultLines.Add($"🔹 目标{i + 1} | 标签：{label} | 基本数据=[{baseData}] | {poseInfo} | 小于标准值={item.Lessthan}");
                }

                string finalResult = string.Join("\n", resultLines);
                Console.WriteLine(finalResult);
                return finalResult;
            }
            catch (Exception ex)
            {
                string err = $"❌ 识别异常：{ex.Message}";
                Console.WriteLine(err);
                return err;
            }
        }

        [KernelFunction]
        [Description("识别屏幕指定区域的文字")]
        public string DetectTextInArea(int x, int y, int width, int height)
        {
            try
            {
                Console.WriteLine($"\n🔍 AI 调用：区域OCR文字识别 X={x},Y={y},W={width},H={height}");

                var rect = new Rectangle(x, y, width, height);
                using var mat = _yolo.CaptureScreenToMat(rect);
                var (success, text) = PaddleOCRHlep.DetectText(mat.ToBitmap());

                string res = success ? $"识别结果：{text}" : "未识别到文字";
                Console.WriteLine($"✅ {res}");
                return res;
            }
            catch (Exception ex)
            {
                string err = $"❌ OCR 失败：{ex.Message}";
                Console.WriteLine(err);
                return err;
            }
        }

        [KernelFunction]
        [Description("全屏OCR文字识别")]
        public string OCRDetectTextInArea()
        {
            try
            {
                Console.WriteLine($"\n🔍 AI 调用：全屏OCR文字识别 ");

                using var mat = _yolo.CaptureScreenToMat(APPData.Instance.MainRectangle);
                var (success, OCRtext) = PaddleOCRHlep.OCRDetectText(mat.ToBitmap());

                string res = success ? $"识别结果：{OCRtext.ToJsonText()}" : "未识别到文字";
                Console.WriteLine($"✅ {res}");
                return res;
            }
            catch (Exception ex)
            {
                string err = $"❌ OCR 失败：{ex.Message}";
                Console.WriteLine(err);
                return err;
            }
        }

        [KernelFunction]
        [Description("在屏幕中查找指定文件夹中的图片")]
        public string FindImageOnScreen(string imageFolder, double threshold = 0.8)
        {
            try
            {
                Console.WriteLine($"\n🔎 AI 调用：屏幕模板匹配 目录={imageFolder}");

                var (found, location, name) = _yolo.IsImageMatch(imageFolder, threshold);
                string res = found
                    ? $"找到图片：{name}，坐标：({location.X},{location.Y})"
                    : "未找到匹配图片";

                Console.WriteLine($"✅ {res}");
                return res;
            }
            catch (Exception ex)
            {
                string err = $"❌ 查找失败：{ex.Message}";
                Console.WriteLine(err);
                return err;
            }
        }

        [KernelFunction]
        [Description("识别指定区域中的数字")]
        public string DetectNumberInArea(int x, int y, int width, int height)
        {
            try
            {
                Console.WriteLine($"\n🔢 AI 调用：区域数字识别 X={x},Y={y},W={width},H={height}");

                var dummyData = new yolo数据
                {
                    基本数据 = new float[] { x, y, width, height }
                };

                var (success, nums, text) = _yolo.ShieBieNums(dummyData);
                string res = success
                    ? $"识别数字：{string.Join(",", nums)}，原文：{text}"
                    : $"未识别到数字，原文：{text}";

                Console.WriteLine($"✅ {res}");
                return res;
            }
            catch (Exception ex)
            {
                string err = $"❌ 数字识别失败：{ex.Message}";
                Console.WriteLine(err);
                return err;
            }
        }

        [KernelFunction]
        [Description("在屏幕上识别指定文字/按钮，并自动点击。用于点击按钮、菜单、选项、确认键等。")]
        public bool RecognizeAndClick(
        [Description("要识别并点击的文字，例如：确认、返回、进入游戏、列表项目")] string targetText,
        [Description("最大尝试次数，默认3次")] int retryCount = 3,
        [Description("是否允许点击，true=点击，false=只识别")] bool canClick = true,
        [Description("是否左键点击，true=左键，false=右键（默认）")] bool leftClick = false,
        [Description("是否不使用精准比对，默认true")] bool disablePreciseMatch = true,
        [Description("是否启用活动分类，默认true")] bool enableActivityFilter = true)
        {
            try
            {
                // 📝 日志输出
                Console.WriteLine($"【工具调用】开始识别并点击：{targetText}，尝试次数：{retryCount}，是否点击：{canClick}");

                // 调用你的原生方法
                bool result = _yolo.Shibie点击(
                    strings: targetText,
                    Count: retryCount,
                    CanClick: canClick,
                    LeftClick: leftClick,
                    不启用精准比对: disablePreciseMatch,
                    CanHDFL: enableActivityFilter
                );

                // 📝 执行结果日志
                if (result)
                    Console.WriteLine($"【工具结果】✅ 识别并点击成功：{targetText}");
                else
                    Console.WriteLine($"【工具结果】❌ 识别并点击失败：{targetText}");

                return result;
            }
            catch (Exception ex)
            {
                // 📝 异常日志
                Console.WriteLine($"【工具异常】⚠️ 点击工具发生异常：{ex.Message}");
                return false;
            }
        }

        [KernelFunction]
        [Description("循环等待并识别指定按钮/文本出现，可自动点击，是自动化必备的等待确认工具")]
        public bool WaitForButtonAppearAndClick(
    [Description("要识别的单个目标文本，例如：确认、开始、关闭")] string falg = "",
    [Description("识别到后是否自动点击，true=点击，false=不点击")] bool CanClick = true,
    [Description("最大循环检测次数，默认30次")] int count = 30,
    [Description("要识别的YOLO标签列表，用逗号分隔，例如：按钮,弹窗,标题")] string BiaoQian = "按钮",
    [Description("要匹配的多个文本列表，用逗号分隔，满足任意一个即可")] string falgs = "",
    [Description("每次检测后的等待毫秒数，默认1000")] int SleepCount = 1000)
        {
            try
            {
                // 字符串转 List<string>
                List<string> biaoqianList = string.IsNullOrWhiteSpace(BiaoQian)
                    ? new List<string> { "按钮" }
                    : BiaoQian.Split(',').Select(s => s.Trim()).ToList();

                List<string> falgsList = string.IsNullOrWhiteSpace(falgs)
                    ? null
                    : falgs.Split(',').Select(s => s.Trim()).ToList();

                // 直接调用你原来的方法
                return _yolo.Dengdai出现按钮标识(
                    falg: falg,
                    CanClick: CanClick,
                    count: count,
                    BiaoQian: biaoqianList,
                    falgs: falgsList,
                    SleepCount: SleepCount);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ WaitForButtonAppearAndClick 异常：{ex.Message}");
                return false;
            }
        }
    }

    /// <summary>
    /// AI 专用 · 梦幻游戏任务中心
    /// 所有任务 = AI 可直接调用的工具
    /// </summary>
    public class LiangMHSYAgentTasks
    {
        #region 单例模式（安全、线程安全、全局唯一）
        private static readonly Lazy<LiangMHSYAgentTasks> _instance =
            new Lazy<LiangMHSYAgentTasks>(() => new LiangMHSYAgentTasks());

        public static LiangMHSYAgentTasks Instance => _instance.Value;

        #endregion
        #region 委托定义
        public delegate bool RoutedboolEventHandler(object sender, RoutedEventArgs e);
        #endregion

        #region 窗体控制事件（已全部重命名、去重）
        public event RoutedboolEventHandler OnStartTask;          // 开始任务
        public event RoutedboolEventHandler OnScreenshot;        // 截图
        public event RoutedboolEventHandler OnClearData;         // 清除
        public event RoutedboolEventHandler OnTestRun;           // 测试
        public event RoutedboolEventHandler OnShowOrHideWindow;  // 显示/隐藏
        public event RoutedboolEventHandler OnArrangeWindows;    // 排列窗口
        public event RoutedboolEventHandler OnRestoreWindow;     // 还原窗口


        public event RoutedboolEventHandler OnAddTop;            // 置顶添加
        public event RoutedboolEventHandler OnAddBottom;         // 末尾添加
        public event RoutedboolEventHandler OnInsertAbove;        // 上方插入
        public event RoutedboolEventHandler OnDeleteItem;         // 删除
        #endregion

        #region AI 调用方法 → 全部强制走 Instance（解决 null）
        [KernelFunction, Description("开始/结束流程")]
        public bool StartTask()
        {
            Console.WriteLine("【AI 调用】开始/结束流程");
            return Instance.OnStartTask?.Invoke(Instance, new RoutedEventArgs()) ?? false;
        }

        [KernelFunction, Description("执行截图")]
        public bool TakeScreenshot()
        {
            Console.WriteLine("【AI 调用】执行截图");
            return Instance.OnScreenshot?.Invoke(Instance, new RoutedEventArgs()) ?? false;
        }

        [KernelFunction, Description("清除yolo在界面上画出的矩形识别框")]
        public bool ClearData()
        {
            Console.WriteLine("【AI 调用】清除YOLO识别框");
            return Instance.OnClearData?.Invoke(Instance, new RoutedEventArgs()) ?? false;
        }

        [KernelFunction, Description("调用yolo识别，并在界面上画出识别框")]
        public bool TestRun()
        {
            Console.WriteLine("【AI 调用】执行YOLO识别");
            return Instance.OnTestRun?.Invoke(Instance, new RoutedEventArgs()) ?? false;
        }

        [KernelFunction, Description("显示或隐藏窗口状态控件")]
        public bool ShowOrHideWindow()
        {
            Console.WriteLine("【AI 调用】显示或隐藏窗口状态控件");
            return Instance.OnShowOrHideWindow?.Invoke(Instance, new RoutedEventArgs()) ?? false;
        }

        [KernelFunction, Description("自动排列窗口全部，会将全部窗口平铺在桌面")]
        public bool ArrangeWindows()
        {
            Console.WriteLine("【AI 调用】自动排列所有窗口");
            return Instance.OnArrangeWindows?.Invoke(Instance, new RoutedEventArgs()) ?? false;
        }

        [KernelFunction, Description("将全部窗口还原默认状态")]
        public bool RestoreWindow()
        {
            Console.WriteLine("【AI 调用】还原所有窗口");
            // 🔥 核心修复：永远走单例 Instance，不会 null！
            return Instance.OnRestoreWindow?.Invoke(Instance, new RoutedEventArgs()) ?? false;
        }
        #endregion
        //<ComboBox
        //                              Margin = "10"
        //                              materialDesign:HintAssist.HelperTextFontSize="16"
        //                              materialDesign:HintAssist.Hint="全部任务"
        //                              FontSize="16"
        //                              ItemsSource="{Binding AllTaskQueueName}"
        //                              SelectedIndex="{Binding SelectAddTaskQueueName}" />


    }
}
