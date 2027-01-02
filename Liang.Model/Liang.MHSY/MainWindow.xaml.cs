using DeepSeekService;
using Liang.Common;
using Liang.Common.Min;
using Liang.Common.Win;
using Liang.ConfigIni;
using Liang.IAbstraction;
using Liang.Login;
using Liang.MHSY.Controller;
using Liang.Model;
using Liang.Model.AiAgent;
using Liang.Model.Win;
using Liang.NotificationLib;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using System.Collections.ObjectModel;
using System.Diagnostics.Metrics;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Xml.Linq;
using WindowsInput;
using yolo目标检测;
using static Liang.Model.AiAgent.LiangMHSYAgentTasks;
using Path = System.IO.Path;

namespace Liang.MHSY
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : System.Windows.Window
    {
        // 用于精确定位鼠标点击时命中的顶层窗口（重叠窗口场景下坐标匹配会误判为列表第一个）
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(POINT point);

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            CleanupMouseSync();
            base.OnClosing(e);
        }

        #region 字段
        int ZGC = 0;

        // 头像上传队列
        private readonly Queue<(int ClientId, string Name, string TempPath)> _headPicUploadQueue = new Queue<(int, string, string)>();
        private bool _isProcessingUploadQueue = false;

        ClientStatus clientStatus = null;

        InputSimulator simulator = new InputSimulator();

        ShapePointsComparer comparer = new ShapePointsComparer();

        bool IsOneFB = true;
        bool CanNextFB = true;

        /// <summary>
        /// 三副本3中是否已确认进入过战斗（检测到过队友按钮）
        /// </summary>
        bool HasEnteredBattle = false;

        bool CanOneAll = true;

        int RestartCount = 0;

        private DateTime LastTime = DateTime.Now;


        Dictionary<IntPtr, bool> 副本满对 = new Dictionary<nint, bool>();

        MainWindowModel model;

        DispatcherTimer GetALL;
        // 创建全局键盘钩子实例
        GlobalKeyboardHook globalKeyboardHook = new GlobalKeyboardHook();

        ILiangConfigIni liangConfigIni { get; set; }

        DateTime executiontime_活跃值 = DateTime.Now;
        DateTime executiontime_金银币 = DateTime.Now;

        /// <summary>
        /// 活跃值复核最大轮数（不足 100 的窗口重新打开任务界面读取活跃值）
        /// </summary>
        private const int 活跃值复核最大轮数 = 3;

        /// <summary>
        /// 活跃值达成目标值（完成检测的结束条件）
        /// </summary>
        private const decimal 活跃值目标值 = 100;

        /// <summary>
        /// 程序是否正在退出（窗口关闭时置位，用于拦截后台线程继续执行关机等操作）
        /// </summary>
        private volatile bool _正在退出 = false;

        int InCount = 0;

        private object _lockObject = new object();
        private bool _isRunning = false;

        AiAgentWindow aiAgentWindow = new AiAgentWindow();
        MouseSyncOverlay mouseSyncOverlay = new MouseSyncOverlay();

        private MessageDebounceHelper _messageDebounceHelper;

        // 鼠标同步相关字段
        private List<(IntPtr Handle, System.Drawing.Rectangle Rect)> _syncedWindows = new List<(IntPtr, System.Drawing.Rectangle)>();
        private System.Drawing.Point _firstWindowStartPoint;
        private bool _isMouseSyncEnabled = false;
        private IntPtr _masterWindowHandle = IntPtr.Zero;

        // 拖动同步状态：按下(触发窗口) -> 移动(PostMouseMove 到其他窗口) -> 抬起(结束)
        private bool _isDragSyncing = false;
        private System.Windows.Forms.MouseButtons _dragButton = System.Windows.Forms.MouseButtons.Left;
        private int _dragOffsetX = 0;
        private int _dragOffsetY = 0;
        private IntPtr _dragTriggerHandle = IntPtr.Zero; // 拖动发起窗口句柄

        // 窗口列表刷新节流（鼠标移动为高频事件，避免频繁枚举窗口与刷 Console 日志）
        private DateTime _lastSyncedWindowsRefresh = DateTime.MinValue;

        // 窗口收集诊断日志去重（仅窗口数量/主窗口变化时输出一次）
        private int _lastSyncLogCount = -1;
        private IntPtr _lastSyncLogMaster = IntPtr.Zero;

        // 鼠标同步遮罩层开关（绿色半透明标记）。开启后遮罩贴在绿色主窗口（第一个窗口）上，
        // 明确标识"只有该窗口的点击才会同步给其他窗口"；遮罩本身不拦截鼠标（穿透），不影响点击命中。默认开启。
        private static bool _showSyncOverlay = true;
        #endregion

        #region 属性
        private AdvertisingServiceHelper _signalRHelper = null;
        // 信号R消息发送定时器
        private DispatcherTimer _signalRMessageTimer;

        public bool CanGo { get; private set; } = true;
        public int Logline { get; private set; }

        public ILiangMySQLHelper LiangSQLiteHelper { get; private set; }

        // 本地 SQLite 题库（QuestionMH.db，随程序输出目录）：LoadInit 检查到文件后置为 true，物品规则与答题题库恢复可用
        private bool _dbAvailable = false;
        private static readonly string 本地题库路径 = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "QuestionMH.db");
        private static readonly string 本地题库连接串 = $"Data Source={本地题库路径};Mode=ReadWrite;";

        public ILogin LiangLogin { get; private set; }

        public ILiangLog LiangLog { get; set; }

        public INotificationService _notification { get; private set; }

        OneTimeTaskScheduler timeWheel { get; set; } = new OneTimeTaskScheduler();

        #endregion

        #region yolo

        BW_yolo yolo;
        private string LogtimeOut = "日志停滞超时";

        (List<yolo数据>, bool, List<string> labs, Closelabs Closelabs) 返回数据 { get; set; }
        public bool CanZG_C { get; private set; }


        #endregion

        #region 主要方法

        private void AddEvent()
        {
            model.CurrTaskQueueNameChange += (str) =>
            {
                SignalRMessageTimer_Tick(null, EventArgs.Empty);
            };

            // 鼠标同步属性变化监听
            model.PropertyChanged += (sender, e) =>
            {
                if (e.PropertyName == nameof(MainWindowModel.MouseSync))
                {
                    this.Dispatcher.Invoke(new Action(() =>
                    {
                        _isMouseSyncEnabled = model.MouseSync;
                        UpdateMouseSyncUI();
                    }));
                }
            };


            model.开启 += () => { 开启(); };
            model.选区 += () => { 选区(); };
            model.登陆 += () => { 登陆(); };
            model.轻享补全 += () => { 轻享补全(); };
            model.福利 += () => { 福利(); };
            model.检测提醒 += () => { 检测提醒(); };
            model.退出队伍 += () => { 退出队伍(); };
            model.邀请入队 += () => { 邀请入队(); };
            model.帮派签到 += () => { 帮派签到(); };
            model.秘境降妖 += () => { 秘境降妖(); };
            model.三副本 += () => { 三副本1(); };
            model.三副本2 += () =>
            {
                if (model.ThreeReplicaTwoComplete)
                    三副本1();
                else
                    三副本3();
            };
            model.出售商品 += () => { 出售商品(); };
            model.回家烹饪 += () => { 回家烹饪(); };
            model.宠物寿命 += () => { 宠物寿命(); };
            model.商品摆摊 += () => { 商品摆摊(); };
            model.师门 += () => { 师门(); };
            model.三界奇缘 += () => { 三界奇缘(); };
            model.趣闻鉴赏 += () => { 趣闻鉴赏(); };
            model.领取挂机 += () => { 领取挂机(); };
            model.捉鬼 += () => { 捉鬼(); };
            model.科举考试 += () => { 科举考试(); };
            model.押镖 += () => { 押镖(); };
            model.宝图任务 += () => { 宝图任务(); };
            model.使用宝图 += () => { 使用宝图(); };
            model.领取活动 += () => { 领取活动(); };
            model.活动校验 += () => { 活动校验(); };
            model.第二轮 += () => { 第二轮(); };
            model.帮派任务 += () => { 帮派任务(); };
            model.补充血蓝 += () => { 补充血蓝(); };
            model.召唤灵乐园 += () => { 召唤灵乐园(); };
            model.勇闯迷魂塔 += () => { 勇闯迷魂塔(); };
            model.风云竞技场 += () => { 风云竞技场(); };
            model.门派争霸 += () => { 门派争霸(); };
            model.决战华山 += () => { 决战华山(); };
            model.百草谷 += () => { 百草谷(); };
            model.环装换装 += () => { 环装换装(); };
            model.新手试炼 += () => { 新手试炼(); };
            model.完成检测 += () => { 完成检测(); };
            LiangMHSYAgentTasks.Instance.OnStartTask += (e, s) =>
            {
                this.Dispatcher.Invoke(new Action(() => startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent))));
                return true;
            };

            LiangMHSYAgentTasks.Instance.OnScreenshot += (e, s) =>
            {
                this.Dispatcher.Invoke(new Action(() => Screenbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent))));
                return true;
            };

            LiangMHSYAgentTasks.Instance.OnClearData += (e, s) =>
            {
                this.Dispatcher.Invoke(new Action(() => Clearbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent))));
                return true;
            };

            LiangMHSYAgentTasks.Instance.OnTestRun += (e, s) =>
            {
                this.Dispatcher.Invoke(new Action(() => TestRunbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent))));
                return true;
            };

            LiangMHSYAgentTasks.Instance.OnShowOrHideWindow += (e, s) =>
            {
                this.Dispatcher.Invoke(new Action(() => ShowHideBtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent))));
                return true;
            };

            LiangMHSYAgentTasks.Instance.OnRestoreWindow += (e, s) =>
            {
                this.Dispatcher.Invoke(new Action(() => HY.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent))));
                return true;
            };

            LiangMHSYAgentTasks.Instance.OnArrangeWindows += (e, s) =>
            {
                this.Dispatcher.Invoke(new Action(() => PLBtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent))));
                return true;
            };

            GetALL = new DispatcherTimer();
            GetALL.Tick += new EventHandler(GetGetALLTimer_Handler);//订阅事件  
            GetALL.Interval = TimeSpan.FromSeconds(2);

            // 初始化信号R消息发送定时器
            _signalRMessageTimer = new DispatcherTimer();
            _signalRMessageTimer.Tick += new EventHandler(SignalRMessageTimer_Tick);
            _signalRMessageTimer.Interval = TimeSpan.FromMinutes(1); // 每隔1分钟发送一次
        }

        private (List<yolo数据>, bool, List<string> labs, Closelabs Closelabs) ShiBieCGPU(List<string> BiaoQian = null,
            bool 不启用精准比对 = true, float[] 区域识别 = null, bool IsDraw = false, float 置信度 = 0.3f, int 循环次数 = 1, Bitmap 图片 = null)
        {
            (List<yolo数据>, bool, List<string> labs, Closelabs Closelabs) 返回数据 = new();
            if (model.OpenGPU)
            {
                返回数据 = YoloShiBie.Instance.ShiBie(BiaoQian, 不启用精准比对, 区域识别, IsDraw, 置信度, 循环次数, 图片);
                //if (!返回数据.Item2)
                //    返回数据 = YoloShiBie.Instance.ShiBie(Cyolo, BiaoQian, 不启用精准比对, 区域识别, IsDraw, 置信度, 循环次数, 图片);
            }
            else
            {
                返回数据 = YoloShiBie.Instance.ShiBie(BiaoQian, 不启用精准比对, 区域识别, IsDraw, 置信度, 循环次数, 图片);
            }

            if (返回数据.Closelabs.IS活动提示)
            {
                关闭活动提示();
            }

            if (返回数据.Closelabs.lessthan)
            {
                zidong标注json("小于0.5");
            }

            if (返回数据.Closelabs.HaveHDFL)
            {
                隐藏任务分类();
            }

            if (返回数据.Closelabs.HaveSWBZ)
            {
                if (model.CurrTaskQueueName.Name != EmTaskQueue.秘境降妖)
                    Click死亡标志();
            }

            if (返回数据.Closelabs.HaveTSK)
            {
                var 提示框 = TiQuText("提示框");

                if (提示框.res && 提示框.Text.Contains("重连失败"))
                {
                    QueRen();
                    int flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击("大区", 30, false), "大区", (nint)ProcessWindowActivator.CurrPtr, () =>
                    {
                        var 开始游戏 = YoloShiBie.Instance.Dengdai出现按钮标识("游戏", count: 6);
                        flowControl = QueRen检测到指定目标(开始游戏, "游戏", (nint)ProcessWindowActivator.CurrPtr, () =>
                        {
                            1000.SleepThread();
                            YoloShiBie.Instance.Dengdai出现按钮标识("游戏", count: 3);
                        });
                    });
                }
            }

            var T角色任务完成状态 = Get角色任务完成状态(ProcessWindowActivator.CurrPtr);

            GetActivityValue(返回数据, T角色任务完成状态);

            if (返回数据.Closelabs.PlayerInfoDeclaration)
                YoloShiBie.Instance.Dengdai出现按钮标识("同意");

            GetGoldCoinAmount(返回数据, T角色任务完成状态);

            if (返回数据.Closelabs.HasFastForward)
                YoloShiBie.Instance.Shibie点击("快进", 1);

            if (返回数据.Closelabs.BangZhanStart)
                BackMain();

            // 换纸检测：识别到"换纸"按钮则触发暂停流程并发送通知邮件
            // 优先复用本次识别结果中的 labs（零额外推理）；labs 未包含时最多每 15 秒做一次针对性识别，避免每次识别都额外推理拖垮性能
            bool 检测到换纸 = 返回数据.Closelabs.HaveTY;
            if (检测到换纸 && (DateTime.Now - _上次换纸检测).TotalSeconds > 15)
            {
                _上次换纸检测 = DateTime.Now;
                addlog("检测到[换纸]按钮，触发暂停流程");
                暂停();
                // 邮件去重：暂停后主循环即停不会再调用本方法；兜底 1 分钟内不重复发送，避免极端重入刷屏
                if ((DateTime.Now - _上次换纸邮件).TotalMinutes >= 1)
                {
                    _上次换纸邮件 = DateTime.Now;
                    QQMail.Instance.SendMail(QQMail.Instance.ToEmail, new System.Net.Mail.MailMessage
                    {
                        Subject = $"{Environment.MachineName}--换纸检测",
                        Body = "换纸检测 请在2分钟内完成操作"
                    });

                    //执行拓印小游戏();

                }
            }



            // 使用弹窗自动处理：识别到"使用弹窗"时回调 处理使用弹窗()（含"上古/记刊"自动关闭弹窗）
            // 优先复用本次识别结果中的 labs（零额外推理）；冷却 15 秒，避免高频调用下重复触发、阻塞识别循环
            bool 检测到使用弹窗 = 返回数据.labs != null && 返回数据.labs.Contains("使用弹窗");
            if (检测到使用弹窗 /*&& (DateTime.Now - _上次使用弹窗处理).TotalSeconds > 使用弹窗处理冷却秒*/)
            {
                _上次使用弹窗处理 = DateTime.Now;
                处理使用弹窗();
            }

            //if (APPData.Instance.random.Next(0, 100) < 5 && DateTime.Now >= _下次清理操作时间)
            //{
            //    执行清理操作();
            //    // 冷却 3-6 分钟后才允许再次执行
            //    _下次清理操作时间 = DateTime.Now.AddMinutes(APPData.Instance.random.Next(3, 7));
            //}

            return 返回数据;
        }

        /// <summary>
        /// 清理操作冷却截止时间，执行后需等待 3-6 分钟才能再次执行
        /// </summary>
        private DateTime _下次清理操作时间 = DateTime.MinValue;

        /// <summary>
        /// 换纸检测：针对性识别与邮件通知的去重时间戳（避免每次识别都额外推理、避免重复发邮件）
        /// </summary>
        private DateTime _上次换纸检测 = DateTime.MinValue;
        private DateTime _上次换纸邮件 = DateTime.MinValue;

        /// <summary>
        /// 使用弹窗自动处理：回调冷却时间戳与冷却秒数（ShiBieCGPU 被高频调用，必须节流）
        /// </summary>
        private const int 使用弹窗处理冷却秒 = 15;
        private DateTime _上次使用弹窗处理 = DateTime.MinValue;

        /// <summary>
        /// 拓印轨迹：检测冷却（最多每 15 秒针对性识别一次，避免每次识别都额外推理拖垮性能）
        /// 与执行节流（成功回放后 30 秒内不再重复执行，避免小游戏持续在屏时反复跑 Python 提取）
        /// </summary>
        private DateTime _上次拓印检测 = DateTime.MinValue;
        private DateTime _上次拓印执行 = DateTime.MinValue;

        /// <summary>
        /// 使用宝图：全部窗体完成后的「多轮确认」计数器。
        /// 需连续 使用宝图完成确认轮数上限 轮（每轮间隔 使用宝图完成确认间隔秒 秒）全部窗体均完成，才判定任务完成，
        /// 避免瞬时误判（如刚好切界面/弹窗遮挡）导致任务过早结束。
        /// </summary>
        private const int 使用宝图完成确认轮数上限 = 1;   // 用户要求：三轮改为一轮，全部窗体首次确认完成即判定任务完成
        private const int 使用宝图完成确认间隔秒 = 30;
        private int _使用宝图完成确认轮数 = 0;
        private DateTime _使用宝图上次确认时间 = DateTime.MinValue;
        /// <summary>
        /// 使用宝图：最近一次「清空窗体状态、启动重新检测」的时刻。
        /// 重新检测期间（5 个窗体逐个开背包验证，串行耗时可达 1~3 分钟）必然长期处于「未全部完成」状态，
        /// 此时不能作废已累计的确认轮数，否则轮数永远在 0→1→0→1 打转、任务无法结束（无限循环开背包）。
        /// 仅当重新检测持续超过 使用宝图重检超时秒 秒（判定为真有窗体卡住）才作废重计。
        /// </summary>
        private const int 使用宝图重检超时秒 = 300;
        private DateTime _使用宝图重检开始时间 = DateTime.MinValue;

        /// <summary>
        /// 识别次数达到阈值后执行清理操作
        /// </summary>
        private void 执行清理操作()
        {
            // 跳过标签：直接跳过整个方法，不执行任何操作
            string[] 跳过标签 = { "开启", "选区", "登陆", "轻享补全", "三界奇缘", "趣闻鉴赏", "科举考试" }; // 填入需要跳过的任务名
            string 当前任务 = model.CurrTaskQueueName?.Name.ToString() ?? "";
            if (跳过标签.Contains(当前任务))
                return;

            // 排除标签：只检测战斗菜单，不执行随机标签选择
            string[] 排除标签 = { "三副本", "三副本2", "押镖" };
            bool 排除任务 = 排除标签.Contains(当前任务);

            // 优先检测战斗功能菜单
            if (ShiBieCGPUT(new List<string> { "战斗功能菜单" }, 不启用精准比对: false).Item2)
            {
                addlog("检测到战斗功能菜单");
                YoloShiBie.Instance.Shibie点击("战斗功能菜单", 不启用精准比对: false);
                APPData.Instance.random.Next(300, 900).SleepThread();

                string[] 战斗子标签 = { "包裹", "排行", "助战", "挂机", "技能", "帮派", "指引", "强化", "福利", "商城", "系统", "任务", "家园", "坐骑", "节日" };
                string 随机标签 = 战斗子标签[APPData.Instance.random.Next(0, 战斗子标签.Length)];
                addlog($"随机选择标签: {随机标签}");
                YoloShiBie.Instance.Dengdai出现按钮标识(随机标签, count: 3);
                APPData.Instance.random.Next(300, 900).SleepThread();
                BackMain(count: 3);
            }
            else if (!排除任务)
            {
                // 随机选择一类标签列表（true=Shibie点击类，false=Dengdai类）
                bool 使用Shibie点击 = APPData.Instance.random.Next(0, 2) == 0;
                string[] 标签列表 = 使用Shibie点击
                    ? new[] { "指引", "排行", "人物", "宠物", "操作提示", "包裹" }
                    : new[] { "商城", "新手试炼", "首充礼包", "节日活动" };

                // 随机选择一个标签，识别失败则重新随机（最多5次）
                for (int 尝试 = 0; 尝试 < 5; 尝试++)
                {
                    string 随机标签 = 标签列表[APPData.Instance.random.Next(0, 标签列表.Length)];
                    addlog($"尝试识别标签: {随机标签}");

                    if (ShiBieCGPUT(new List<string> { 随机标签 }).Item2)
                    {
                        if (使用Shibie点击)
                            YoloShiBie.Instance.Shibie点击(随机标签);
                        else
                            YoloShiBie.Instance.Dengdai出现按钮标识(随机标签, count: 1);

                        APPData.Instance.random.Next(300, 900).SleepThread();

                        BackMain(count: 3);

                        break;
                    }
                }
            }

        }


        private (List<yolo数据>, bool, List<string> labs, Closelabs Closelabs) ShiBieCGPUT(List<string> BiaoQian = null, bool 不启用精准比对 = true, float[] 区域识别 = null, bool IsDraw = false, float 置信度 = 0.2f, int 循环次数 = 1, Bitmap 图片 = null)
        {
            (List<yolo数据>, bool, List<string> labs, Closelabs Closelabs) 返回数据 = new();
            if (model.OpenGPU)
            {
                返回数据 = YoloShiBie.Instance.ShiBie(BiaoQian, 不启用精准比对, 区域识别, IsDraw, 置信度, 循环次数, 图片);
                //if (!返回数据.Item2)
                //    返回数据 = YoloShiBie.Instance.ShiBie(Cyolo, BiaoQian, 不启用精准比对, 区域识别, IsDraw, 置信度, 循环次数, 图片);
            }
            else
            {
                返回数据 = YoloShiBie.Instance.ShiBie(BiaoQian, 不启用精准比对, 区域识别, IsDraw, 置信度, 循环次数, 图片);
            }

            return 返回数据;
        }


        public MainWindow(ILiangLog liangLog, ILiangMySQLHelper liangSQLiteHelper)
        {
            string Paths = AppDomain.CurrentDomain.BaseDirectory + "pic/T1";

            if (!Directory.Exists(Paths))
                Directory.CreateDirectory(Paths);

            Paths = AppDomain.CurrentDomain.BaseDirectory + "Log";

            if (!Directory.Exists(Paths))
                Directory.CreateDirectory(Paths);

            ShutdownHelper.OnErrorOccurred += (sender, e) =>
            {
                System.Windows.MessageBox.Show($"错误: {e.ErrorMessage}");
                if (e.Exception != null)
                    System.Windows.MessageBox.Show($"异常详情: {e.Exception.Message}");
            };

            liangConfigIni = ((App)System.Windows.Application.Current).ServiceProvider
         .GetRequiredService<ILiangConfigIni>();
            LiangLogin = ((App)System.Windows.Application.Current).ServiceProvider
         .GetRequiredService<ILogin>();
            _notification = ((App)System.Windows.Application.Current).ServiceProvider
        .GetRequiredService<INotificationService>();

            APPData.Instance.windows = ProcessWindowActivator.GetWindows();

            this.LiangSQLiteHelper = liangSQLiteHelper;
            this.LiangLog = liangLog;
            model = new MainWindowModel(liangConfigIni);
            Reset角色任务完成状态();

            this.DataContext = model;
            InitializeComponent();

            _messageDebounceHelper = new MessageDebounceHelper((message) =>
            {
                this.Dispatcher.BeginInvoke(() =>
                {
                    aiAgentWindow.AddMessage(message);
                    aiAgentWindow.SendButtonMessage();
                    _messageDebounceHelper.Clear();
                });

            }, 5000);

            APPWinData.Instance.Canvas = this.MianCanvas;

            // 创建客户端实例（通常放在DI容器中）
            //YoloShiBie.Instance.YoloShiBieWebInit("http://192.168.10.254:5557", TimeSpan.FromSeconds(30));
            if (model.OpenGPU)
                yolo = new BW_yolo(Path.Combine(SysSeting.Instance.模型路径, SysSeting.Instance.模型名), SysSeting.Instance.版本号, SysSeting.Instance.显卡索引, true);
            else
                yolo = new BW_yolo(Path.Combine(SysSeting.Instance.模型路径, SysSeting.Instance.模型名), SysSeting.Instance.版本号, SysSeting.Instance.显卡索引, false);

            YoloShiBie.Instance.yoloAll = yolo;

            AddEvent();

            globalKeyboardHook.SetHook();
            globalKeyboardHook.KeyPressed += (sender, e) =>
            {
                if (e.Key == System.Windows.Input.Key.D2)
                {
                    if (APPData.Instance.APPStop)
                    {
                        model.MouseSync = !model.MouseSync;
                        addlog(model.MouseSync ? "鼠标同步已开启" : "鼠标同步已关闭");
                    }
                    else
                    {
                        暂停();
                    }
                }


            };

            timeWheel.AddChanged += TimeWheel_AddChanged;


            LiangLogin.ShowLogin(liangConfigIni);

            if (APPData.Instance.ISExpirationTime)
            {
                _notification.ShowErrorDialog($"您的软件授权已到期！");

                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.IsAutoLoginEnabled.ToString(), false.ToString());

                Environment.Exit(0);  // 退出程序，返回0表示正常退出
            }

        }

        private async Task LoadInit(ILiangMySQLHelper liangSQLiteHelper)
        {
            await Task.Run(async () =>
            {
                if (!string.IsNullOrWhiteSpace(QQMail.Instance.ToEmail))
                {
                    _signalRHelper = new AdvertisingServiceHelper();

                    _signalRHelper.PrivateMessageReceived += OnPrivateMessageReceived;
                    _signalRHelper.TaskQueueUpdateReceived += OnTaskQueueUpdateReceived;

                    var Users = await _signalRHelper.GetUsersAsync(QQMail.Instance.ToEmail);

                    if (Users != null && Users.Count > 0)
                    {
                        APPData.Instance.hubsModel.GroupName = QQMail.Instance.ToEmail;

                        int userId = Users[0].Id;

                        try
                        {
                            await _signalRHelper.ConnectAsync();

                        }
                        catch (Exception ex)
                        {
                            //StatusText.Foreground = System.Windows.Media.Brushes.Red;
                            //MessageListBox.Items.Add($"{DateTime.Now:HH:mm:ss} [系统]: 连接失败: {ex.Message}");
                        }

                        try
                        {
                            await _signalRHelper.JoinGroupAsync(APPData.Instance.hubsModel.UserName, APPData.Instance.hubsModel.GroupName);
                        }
                        catch (Exception ex)
                        {
                        }

                        try
                        {

                            var Clients = await _signalRHelper.GetClientsAsync(userId, APPData.Instance.hubsModel.UserName);

                            if (Clients == null)
                            {
                                5000.SleepThread();
                                Clients = await _signalRHelper.GetClientsAsync(userId, APPData.Instance.hubsModel.UserName);
                            }

                            var ClientStatuses = await _signalRHelper.GetClientStatusesAsync(userId, APPData.Instance.hubsModel.UserName);

                            if (ClientStatuses != null && ClientStatuses.Count > 0)
                            {
                                clientStatus = ClientStatuses[0];
                            }
                            else
                            {
                                string json = GetAllTaskQueueJson();

                                clientStatus = new ClientStatus()
                                {
                                    ClientId = Clients[0].Id,
                                    GameRegion = model.Region,
                                    IsLuxuryClothing = model.IsQXF,
                                    CurrentTask = "无",
                                    Status = 0,
                                    Screenshot = json,
                                    UploadedAt = DateTime.Now,
                                    CreatedAt = DateTime.Now
                                };
                            }

                            // 初始化完成后，删除该客户端的所有任务状态
                            try
                            {
                                await _signalRHelper.DeleteTaskStatusesByClientIdAsync(clientStatus.ClientId);
                            }
                            catch (Exception ex)
                            {
                                // 忽略异常，避免影响主流程
                            }

                            await _signalRHelper.SendMessageToGroupAsync(APPData.Instance.hubsModel.UserName, APPData.Instance.hubsModel.GroupName, clientStatus);
                            // 启动信号R消息发送定时器
                            _signalRMessageTimer.Start();

                            //if (!string.IsNullOrEmpty(clientStatus.Screenshot))
                            //{
                            //    if (clientStatus.UploadedAt.Date == DateTime.Now.Date && clientStatus.UploadedAt.Hour > 1 && !model.IsDay)
                            //    {
                            //        var AllTaskQueueT = JsonConvert.DeserializeObject<ObservableCollection<TaskQueue>>(clientStatus.Screenshot);
                            //        if (AllTaskQueueT != null && AllTaskQueueT.Count > 1)
                            //        {
                            //            model.AllTaskQueue = AllTaskQueueT;
                            //        }
                            //    }

                            //}

                            this.Dispatcher.Invoke(() =>
                            {
                                model.startbtnIsEnabled = true;
                            });

                            if (model.ContainsTask("开启").exist)
                            {
                                timeWheel.AddTask("10S后开始程序", DateTime.Now.AddSeconds(1), () =>
                                {
                                    this.Dispatcher.Invoke(new Action(() => startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent))));
                                });
                            }

                        }
                        catch (Exception ex)
                        {
                        }
                    }
                }

                // 本地 SQLite 题库（QuestionMH.db）：不再连接 MySQL，物品规则与答题题库从本地库读取
                _dbAvailable = File.Exists(本地题库路径);
                APPData.Instance.AllSetting = _dbAvailable ? QuerySetting() : new List<Setting>();
                this.addlog(_dbAvailable ? "本地题库已启用：物品规则与答题题库可用" : "未找到本地题库 QuestionMH.db，物品规则与答题题库不可用");

                if (!PaddleOCRHlep.IniPaddleOCR())
                {
                    System.Windows.MessageBox.Show("识别文字相关功能，将不启用", "文字识别加载失败", MessageBoxButton.OK, (MessageBoxImage)MessageBoxIcon.Error);
                }
            });
        }

        private void GetGetALLTimer_Handler(object sender, EventArgs e)
        {
            if (!CanGo || _isRunning)
                return;

            if (APPData.Instance.APPStop)
            {
                this.Dispatcher.Invoke(() =>
                {
                    GetALL.Stop();
                    model.startbtnIsEnabled = true;
                });
            }

            ThreadPool.QueueUserWorkItem(state =>
            {
                // 使用锁确保只有一个线程执行
                lock (_lockObject)
                {
                    if (_isRunning) return;
                    _isRunning = true;

                    try
                    {
                        model.AllTasks = new System.Collections.ObjectModel.ObservableCollection<OneTimeActionInfo>(timeWheel.GetTasks());

                        if (!model.ContainsTask("开启").exist && model.CurrTaskQueueName != null &&
                            model.CurrTaskQueueName.Name >= (EmTaskQueue)4 && model.CurrTaskQueueName.Name != EmTaskQueue.轻享补全)
                        {
                            if (InCount % 20 == 0 && ProcessWindowActivator.GetWindows().Count != 5)
                            {
                                TimeoutDetection("程序数量不足5", DateTime.Now.AddSeconds(1), "程序数量不足5");
                            }
                        }

                        if (Return_Fun() == 0) return;

                        InCount++;

                        if (model.CurrTaskQueueName == null)
                        {
                            System.Windows.MessageBox.Show("model.CurrTaskQueueName == null");
                        }

                        if (model.CurrTaskQueueName?.TaskQueueAction.GetInvocationList().Length == 0)
                        {
                            重新开始();

                            return;
                        }

                        addlog($"------执行：{model.CurrTaskQueueName?.Name}");

                        // 开启/选区/登陆 三个启动环节强制真实鼠标点击：
                        // 这些阶段窗口刚打开，登录/选区界面常不响应后台 PostMessage。
                        var currTaskName = model.CurrTaskQueueName?.Name;
                        bool 启动环节 = currTaskName == EmTaskQueue.开启
                                     || currTaskName == EmTaskQueue.选区
                                     || currTaskName == EmTaskQueue.登陆;
                        if (启动环节)
                            MouseClike.强制真实鼠标 = true;
                        try
                        {
                            model.CurrTaskQueueName?.TaskQueueAction?.Invoke();
                        }
                        finally
                        {
                            // 任务结束后务必复位，避免影响后续走后台点击的任务
                            if (启动环节)
                                MouseClike.强制真实鼠标 = false;
                        }

                        addlog($"------执行完毕：{model.CurrTaskQueueName?.Name}");

                        model.AllTasks = new System.Collections.ObjectModel.ObservableCollection<OneTimeActionInfo>(timeWheel.GetTasks());
                    }
                    catch (Exception ex)
                    {
                        addlog(ex.ToString(), 1);
                        // 可以根据需要决定是否重新抛出异常
                        throw new Exception(ex.ToString());

                    }
                    finally
                    {
                        _isRunning = false;
                    }
                }
            });
        }
        #endregion

        #region 自定义方法


        private bool 环装换装()
        {
            string taskName = $"环装换装Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(20), $"环装换装");

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            this.addlog("开始环装换装");
            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                校验(Ptr, true, () =>
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;

                    BackMain(count: 1);

                    返回数据 = ShiBieCGPU(new List<string> { "包裹" }, false);

                    if (返回数据.Item2)
                    {
                        this.addlog("点击包裹");
                        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                        500.SleepThread();

                        MouseClike.Instance.ClickMouse(1300, 400, 500, CanClick: false);

                        MouseClike.Instance.WHEELMouse(true, 10);
                        if (model.GetIS时空)
                            MouseClike.Instance.WHEELMouse(true, 10);

                        1000.SleepThread();

                        flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;

                        var 武器 = ShiBieCGPU(new List<string> { "武器" });
                        if (武器.Item2)
                            foreach (var item in 武器.Item1)
                            {
                                flowControl = Return_Fun();

                                if (flowControl == 0)
                                    return;

                                MouseClike.Instance.ClickMouse(item.基本数据, 200);
                                var 物品名称 = ShiBieCGPU(new List<string> { "物品名称" });
                                if (物品名称.Item2 && 物品名称.Item1.Count >= 2)
                                {
                                    var rt0 = YoloShiBie.Instance.ShieBieText(物品名称.Item1[0]);
                                    var rt1 = YoloShiBie.Instance.ShieBieText(物品名称.Item1[1]);

                                    if (rt0.text.Equals(rt1.text))
                                    {
                                        YoloShiBie.Instance.Dengdai出现按钮标识("装备", count: 3);

                                        QueRen();
                                    }

                                }

                            }

                        for (int i = 0; i < 5; i++)
                        {
                            YoloShiBie.Instance.Shibie点击("包裹", 不启用精准比对: false);

                            if (!YoloShiBie.Instance.Shibie点击("物品名称", CanClick: false))
                                break;
                            200.SleepThread();
                        }

                        BackMain();

                    }

                    Set角色任务完成状态(Ptr);

                });
            });

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;


            if (任务完成(taskName))
                timeWheel.CancelTask(taskName);
            this.addlog("环装换装完成");
            return true;
        }

        private bool 新手试炼()
        {
            string taskName = $"新手试炼Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(30), $"新手试炼");

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            this.addlog("开始新手试炼");

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                flowControl = Return_Fun();
                if (flowControl == 0)
                    return;
                BackMain(count: 3);

                YoloShiBie.Instance.Dengdai出现按钮标识("新手试炼", count: 3);

                500.SleepThread();

                返回数据 = ShiBieCGPU(new List<string> { "已成熟" });

                if (返回数据.Item2)
                {
                    foreach (var item in 返回数据.Item1)
                    {
                        flowControl = Return_Fun();
                        if (flowControl == 0)
                            return;

                        MouseClike.Instance.ClickMouse(item.基本数据, 1000);

                        500.SleepThread();

                        YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);

                    }
                }

                var 领取 = ShiBieCGPU(new List<string> { "领取" }, false);

                while (领取.Item2)
                {
                    flowControl = Return_Fun();
                    if (flowControl == 0)
                        return;
                    MouseClike.Instance.ClickMouse(领取.Item1[0].基本数据, 800);
                    var 一键领取 = ShiBieCGPU(new List<string> { "一键领取" });

                    if (一键领取.Item2)
                    {
                        MouseClike.Instance.ClickMouse(一键领取.Item1[0].基本数据, 1000);
                        1000.SleepThread();

                        var 新手试炼 = ShiBieCGPU(new List<string> { "新手试炼" });

                        while (!新手试炼.Item2)
                        {
                            flowControl = Return_Fun();
                            if (flowControl == 0)
                                return;
                            BackMain();
                            500.SleepThread();
                            新手试炼 = ShiBieCGPU(new List<string> { "新手试炼" });
                        }
                    }
                    领取 = ShiBieCGPU(new List<string> { "领取" }, false);
                }

                Set角色任务完成状态(Ptr);

            });
            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;


            if (任务完成(taskName))
                timeWheel.CancelTask(taskName);
            this.addlog("新手试炼完成");
            return true;
        }

        private void 完成检测()
        {
            string taskName = $"完成检测Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(20), $"完成检测超时");

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return;

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                校验(Ptr, true, () =>
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;

                    ShiYong();

                    BackMain(count: 2);

                    flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击(new List<string> { "功能活动" }), "完成检测-功能活动", Ptr, () =>
                    {
                        500.SleepThread();

                        YoloShiBie.Instance.Dengdai出现按钮标识("日常", count: 1, BiaoQian: new List<string> { "活动类型" });

                        for (int m = 0; m < 2; m++)
                        {
                            返回数据 = ShiBieCGPU(new List<string> { "活动奖励" }, false);

                            if (返回数据.Item2)
                            {
                                flowControl = Return_Fun();

                                if (flowControl == 0)
                                    return;

                                for (int i = 0; i < 返回数据.Item1.Count; i++)
                                {
                                    flowControl = Return_Fun();

                                    if (flowControl == 0)
                                        return;
                                    MouseClike.Instance.ClickMouse(返回数据.Item1[i].基本数据, 1000);
                                    CloseLingLong();
                                }

                            }


                        }

                        var rest = TiQu数字(new List<string> { "活跃值" });
                        var T角色任务完成状态 = Get角色任务完成状态(Ptr);

                        // 首轮只负责取值，不再“<100 才更新”，避免变量里残留旧值影响后续复核判断
                        if (rest.res)
                            T角色任务完成状态.HYZ = rest.Nums;
                        else
                            addlog($"完成检测：窗口[{Ptr}]活跃值识别失败，沿用上一次值 {T角色任务完成状态.HYZ}");

                    });


                });

            });

            if (flowControl == 0)
                return;

            // 完成检测最后：活跃值不足 100 的窗口逐个重新打开任务界面取值，直到全部复核完
            // 设置页「完成检测复核活跃值」关闭时整段跳过（也不做关机判定）
            bool 全部满活跃 = false;

            if (model.复核活跃值)
                全部满活跃 = 复核活跃值();
            else
                addlog("完成检测：设置中已关闭活跃值复核，跳过复核与关机判定");

            var 未满列表 = model.角色任务完成状态.Where(W => W.HYZ < 活跃值目标值).ToList();

            string SendMsg = string.Join(string.Empty, model.角色任务完成状态.Select(W => W.Title + $"--{W.HYZ}、"));

            QQMail.Instance.SendMail(QQMail.Instance.ToEmail, new System.Net.Mail.MailMessage { Subject = $"{Environment.MachineName}--活跃值完成情况", Body = SendMsg });

            var startDate = APPData.Instance.NewbieTrialStartDate.Date;
            var currentDate = DateTime.Now.Date;
            var daysDiff = (currentDate - startDate).Days;

            if ((daysDiff == 7 || daysDiff == 14 || daysDiff == 30) && currentDate != model.NewbieTrialLastSendDate)
            {
                QQMail.Instance.SendMail(QQMail.Instance.ToEmail, new System.Net.Mail.MailMessage { Subject = $"{Environment.MachineName}--新手试炼提醒", Body = $"新手试炼的第{daysDiff}天，请先领取奖励" });
                model.NewbieTrialLastSendDate = currentDate;
            }

            flowControl = Return_Fun();

            if (flowControl == 0)
                return;

            if (任务完成(taskName))
            {
                timeWheel.CancelTask(taskName);

                this.Dispatcher.Invoke(() =>
                {
                    PLBtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));

                    MainUniGrid.Visibility = Visibility.Collapsed;
                });
            }

            // 全部窗口满活跃则关机（默认关闭，需在设置里手动开启），有窗口不足 100 时不关机
            if (全部满活跃)
            {
                addlog($"完成检测：所有窗口活跃值均达到{活跃值目标值}");

                if (!model.AutoShutdownWhenAllActive)
                {
                    addlog("完成检测：自动关机未开启，跳过");
                }
                else if (APPData.Instance.APPStop || _正在退出)
                {
                    // 已暂停或程序正在退出：后台线程不允许再发出关机命令
                    addlog("完成检测：已暂停或程序正在退出，取消关机");
                }
                else
                {
                    addlog("完成检测：自动关机已开启，准备关机");
                    2000.SleepThread(); // 留出日志落盘/邮件收尾时间

                    // 等待期间用户可能已点暂停或关闭程序，发出关机命令前最后一次确认
                    if (APPData.Instance.APPStop || _正在退出)
                    {
                        addlog("完成检测：等待期间已暂停或程序正在退出，取消关机");
                    }
                    else if (!ShutdownHelper.Shutdown())
                    {
                        addlog("完成检测：关机命令执行失败");
                    }
                }
            }
            else
            {
                addlog($"完成检测：仍有 {未满列表.Count} 个窗口活跃值不足{活跃值目标值}，不关机");
            }

        }

        /// <summary>
        /// 复核活跃值不足 100 的窗口：逐个激活窗口 → 回主界面 → 打开任务界面 → 重新读取活跃值并写回对应变量。
        /// 打开界面或识别失败视为本轮未确认，留到下一轮重试，最多 活跃值复核最大轮数 轮。
        /// </summary>
        /// <returns>是否所有窗口的活跃值都达到目标值</returns>
        private bool 复核活跃值()
        {
            if (model.角色任务完成状态.Count == 0)
                return false;

            var 待复核 = model.角色任务完成状态.Where(W => W.HYZ < 活跃值目标值).ToList();

            for (int 轮 = 1; 轮 <= 活跃值复核最大轮数 && 待复核.Count > 0; 轮++)
            {
                if (Return_Fun() == 0)
                    return false;

                addlog($"活跃值复核第{轮}轮：待复核窗口 {待复核.Count} 个");

                var 复核表 = 待复核.GroupBy(W => W.Handle).ToDictionary(G => G.Key, G => G.First());
                var 本轮失败 = new List<TaskStatusItem>();

                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    if (!复核表.TryGetValue(Ptr, out var item))
                        return;

                    if (Return_Fun() == 0)
                        return;

                    for (int i = 0; i < 3; i++)
                    {

                        BackMain(count: 2);

                        500.SleepThread();

                        // 打开任务界面（功能活动）
                        if (!YoloShiBie.Instance.Shibie点击(new List<string> { "功能活动" }, 3))
                        {
                            addlog($"活跃值复核：窗口[{Ptr}]未找到[功能活动]");
                            本轮失败.Add(item);
                        }
                        else
                            break;
                    }

                    500.SleepThread();

                    YoloShiBie.Instance.Dengdai出现按钮标识("日常", count: 1, BiaoQian: new List<string> { "活动类型" });

                    var rest = TiQu数字(new List<string> { "活跃值" });

                    if (rest.res)
                    {
                        item.HYZ = rest.Nums;
                        addlog($"活跃值复核：窗口[{Ptr}]活跃值={rest.Nums}");
                    }
                    else
                    {
                        addlog($"活跃值复核：窗口[{Ptr}]活跃值识别失败");
                        本轮失败.Add(item);
                    }

                    BackMain(count: 2);
                }, h => 复核表.ContainsKey(h));

                待复核 = 本轮失败;
            }

            if (待复核.Count > 0)
                addlog($"活跃值复核：仍有 {待复核.Count} 个窗口未确认，按当前已取到的活跃值判定");

            return model.角色任务完成状态.All(W => W.HYZ >= 活跃值目标值);
        }

        private void 百草谷()
        {
            #region 帮派百草谷

            if (DateTime.Now.Hour >= 12 && DateTime.Now.Minute >= 30)
            {
                帮派百草谷();
            }
            else
            {
                int hour = 12;
                timeWheel.AddTask("暂停帮派百草谷", DateTime.Now.Date.AddHours(hour).AddMinutes(10), () =>
                {
                    this.Dispatcher.Invoke(new Action(() => startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent))));
                });

                timeWheel.AddTask("开始帮派百草谷", DateTime.Now.Date.AddHours(hour).AddMinutes(30), () =>
                {
                    model.AddToTop(new TaskQueue { Name = EmTaskQueue.退出队伍 });
                    model.AddToTop(new TaskQueue { Name = EmTaskQueue.百草谷 });

                    this.Dispatcher.Invoke(new Action(() => startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent))));
                });

                任务完成("");
            }
            #endregion
        }

        private void 决战华山()
        {
            //晚21点 6
            //TODO  决战华山 -> 等待 参加 -》竞技场风云-》开始匹配  -》等待出现队友-》点击自动
            //TODO->  判断有无队友  -》无-》-》判断按钮点击 知道了-》判断匹配次数-》是-》开始匹配-》
            //                                                                      否-》领取奖励 ->竞技场主持人-》离开赛场-》结束        
            任务完成("");
        }

        private void 轻享补全()
        {
            int flowControl = Return_Fun();

            if (flowControl == 0)
                return;

            addlog($"第{model.IsQXF},{model.ALLUsers.Count}个账号登录");

            model.CurrTaskQueueName.Executed = true;

            if (model.IsQXF)
            {
                this.Dispatcher.Invoke(() =>
                {
                    MainUniGrid.Visibility = Visibility.Collapsed;
                    aiAgentWindow.WindowState = WindowState.Minimized;
                });

                if (model.ALLUsers.Count >= 2)
                {
                    // 使用用户配置的 2Box 路径
                    string twoBoxPath = model.TwoBoxPath;
                    string qxfPath = string.Empty;
                    string workingDir = string.Empty;

                    if (!string.IsNullOrEmpty(twoBoxPath) && File.Exists(twoBoxPath))
                    {
                        qxfPath = Path.Combine(twoBoxPath, "2Box.exe");
                        workingDir = Path.GetDirectoryName(twoBoxPath);
                    }
                    else
                    {
                        // 如果用户未配置，使用默认路径
                        string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                        qxfPath = Path.Combine(desktopDir, "2Box", "2Box.exe");
                        workingDir = Path.Combine(desktopDir, "2Box");
                    }

                    var res = qxfPath.Runexe("", workingDir);

                    1000.SleepThread();

                    var reswindows = ProcessWindowActivator.GetWindows2Box();

                    for (int i = 0; i < reswindows.Count; i++)
                    {
                        ProcessWindowActivator.SetWin(new Rectangle(160, 40, 800, 500), reswindows[i].Handle);
                    }

                    for (int i1 = 0; i1 < 2; i1++)
                    {
                        ProcessWindowActivator.ActivateTaskbarAppsHide();

                        addlog($"第{i1 + 3}个账号登录");

                        flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;

                        addlog($"第{i1 + 3}个Box2打开成功");

                        500.SleepThread();
                        MouseClike.Instance.ClickMouse(185, 80);
                        500.SleepThread();
                        MouseClike.Instance.ClickMouse(185, 125);
                        addlog($"第{i1 + 3}个游戏界面打开成功,等待登陆界面");
                        5000.SleepThread();

                        while (true)
                        {
                            if (APPData.Instance.APPStop)
                                break;
                            if (YoloShiBie.Instance.Shibie点击("登陆界面", 3, false))
                                break;
                        }

                        addlog($"第{i1 + 3}个登陆界面等待完成");

                        if (!YoloShiBie.Instance.Shibie点击("二维码", 3, false))
                            YoloShiBie.Instance.Shibie点击("使用其他账号", 3);

                        500.SleepThread();

                        var 切换 = ShiBieCGPU(new List<string> { "切换" });
                        if (切换.Item2)
                        {
                            addlog($"第{i1 + 3}个，循环点击切换");

                            for (int i2 = 0; i2 < 5; i2++)
                            {
                                addlog($"第{i2}次，循环点击切换");

                                if (YoloShiBie.Instance.Shibie点击("账号", 3, false))
                                {
                                    addlog($"第{i1 + 3}个，循环点击切换检测成功");
                                    break;
                                }

                                for (int i = 0; i < 切换.Item1.Count; i++)
                                {
                                    MouseClike.Instance.ClickMouse(切换.Item1[0].基本数据, RightClick: true);
                                }
                            }


                        }
                        else
                        {
                            addlog($"第{i1 + 3}个，循环点击切换检测失败");
                        }


                        addlog($"第{i1 + 3}个，开始登陆");

                        flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;

                        //MouseClike.Instance.ClickMouse(818, 728);

                        var 同意协议 = ShiBieCGPU(new List<string> { "同意协议" });

                        QueRen检测到指定目标(同意协议.Item2, "密码", 0, () =>
                        {
                            addlog($"第{i1 + 3}个，同意协议");

                            MouseClike.Instance.ClickMouse(同意协议.Item1[0].基本数据, 200, true);
                        });


                        addlog($"第{i1 + 3}个，输入账号");
                        if (!YoloShiBie.Instance.Shibie点击("账号"))
                        {
                            this.Dispatcher.Invoke(() =>
                            {
                                Screenbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                            });
                        }


                        SetClipboardWithRetry(model.ALLUsers[i1].Name);

                        for (int i = 0; i < 2; i++)
                        {
                            YoloShiBie.Instance.Shibie点击("密码");
                            500.SleepThread();
                        }
                        //flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击("账号"), "账号", 0, () =>
                        //{
                        //    SetClipboardWithRetry(model.ALLUsers[i1].Name);
                        //    1000.SleepThread();
                        //    YoloShiBie.Instance.Shibie点击("进入游戏");
                        //});

                        addlog($"第{i1 + 3}个，输入密码");

                        if (!YoloShiBie.Instance.Shibie点击("密码"))
                        {
                            this.Dispatcher.Invoke(() =>
                            {
                                Screenbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                            });
                        }

                        for (int i = 0; i < 2; i++)
                        {
                            MouseClike.Instance.ClickMouse(860, 518);
                            500.SleepThread();
                        }

                        SetClipboardWithRetry(model.ALLUsers[i1].Password);
                        //flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击("密码", 10), "密码", 0, () =>
                        //{
                        //    SetClipboardWithRetry(model.ALLUsers[0].Password);
                        //});

                        if (flowControl == 0)
                        {
                            return;
                        }
                        addlog($"第{i1 + 3}个，点击登录");

                        YoloShiBie.Instance.Shibie点击("进入游戏");

                        addlog($"第{i1 + 3}个，登陆成功");

                        if (flowControl == 0)
                        {
                            return;
                        }

                        for (int i = 0; i < 100; i++)
                        {
                            if (APPData.Instance.APPStop)
                                break;
                            var 返回数据 = ShiBieCGPU(new List<string> { "大区" });
                            if (返回数据.Item2)
                            {
                                var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[0]);
                                if (rt.res)
                                {
                                    addlog(rt.text);
                                    if (!string.IsNullOrWhiteSpace(rt.text))
                                    {
                                        break;
                                    }
                                }
                            }

                            1000.SleepThread();
                        }

                        5000.SleepThread();

                        SingleLogin();

                    }
                }
                else
                {
                    System.Windows.MessageBox.Show("请在设置界面添加2组账号密码后重试");
                }
            }

            if (任务完成("轻享补全完成", 0))
            {
                this.Dispatcher.Invoke(() =>
                {
                    MainUniGrid.Visibility = Visibility.Visible;
                    aiAgentWindow.WindowState = WindowState.Normal;
                });

                model.角色任务完成状态.Clear();
                副本满对.Clear();

                addlog("完成开启");
                重新开始();
            }
        }

        private void 第二轮()
        {
            model.AddToTop(new TaskQueue { Name = EmTaskQueue.领取活动 });
            if (DateTime.Now.Hour <= 18)
            {
                model.AddToTop(new TaskQueue { Name = EmTaskQueue.退出队伍 });
                model.AddToTop(new TaskQueue { Name = EmTaskQueue.捉鬼 });
                model.AddToTop(new TaskQueue { Name = EmTaskQueue.领取挂机 });
                model.AddToTop(new TaskQueue { Name = EmTaskQueue.邀请入队 });
            }

            model.AddToTop(new TaskQueue { Name = EmTaskQueue.出售商品 });

            任务完成("");
        }

        private bool 选区()
        {
            addlog("-------------开始执行选区-------------");

            int flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            int i2 = 0;

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                if (model.IsAccountLogin)
                {
                    addlog($"一个账号选区");
                    if (YoloShiBie.Instance.Shibie点击("进入游戏"))
                        for (int i = 0; i < 2; i++)
                        {
                            if (YoloShiBie.Instance.Shibie点击("进入游戏"))
                                1000.SleepThread();
                            else
                                break;
                        }


                }
                else
                {
                    addlog($"常规选区");
                    addlog($"第{i2}次");
                    if (i2 == 0)
                    {
                        YoloShiBie.Instance.Shibie点击("返回");
                        500.SleepThread();

                        500.SleepThread();
                        if (YoloShiBie.Instance.Shibie点击("进入游戏"))
                            for (int i = 0; i < 2; i++)
                            {
                                if (YoloShiBie.Instance.Shibie点击("进入游戏"))
                                    1000.SleepThread();
                                else
                                    break;
                            }
                    }
                    else
                    {
                        500.SleepThread();
                        if (YoloShiBie.Instance.Shibie点击("返回"))
                            500.SleepThread();

                        YoloShiBie.Instance.Shibie点击("当前下标");

                        float 置信度 = 0.5f;

                        var 返回数据 = ShiBieCGPU(new List<string> { "列表项目" }, 置信度: 置信度);

                        for (int i1 = 0; i1 < 2; i1++)
                        {
                            if (YoloShiBie.Instance.Shibie点击("返回"))
                                500.SleepThread();
                            for (int i2 = 0; i2 < 5; i2++)
                            {
                                返回数据 = ShiBieCGPU(new List<string> { "列表项目" }, 置信度: 置信度);
                                if (!返回数据.Item2)
                                    YoloShiBie.Instance.Shibie点击("当前下标");
                                else
                                    500.SleepThread();
                            }

                            if (返回数据.Item2)
                            {
                                if (i2 >= 3)
                                {
                                    System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)返回数据.Item1[0].基本数据[0], (int)返回数据.Item1[0].基本数据[1], (int)返回数据.Item1[0].基本数据[2], (int)返回数据.Item1[0].基本数据[3]);

                                    // 计算中心点
                                    int centerX = 矩形.X + (矩形.Width / 2);
                                    int centerY = 矩形.Y + (矩形.Height / 2);
                                    MouseClike.Instance.ClickMouse(centerX, centerY, 500, CanClick: false);

                                    MouseClike.Instance.WHEELMouse(false, 10);
                                    break;
                                }
                                else
                                {
                                    置信度 = 0.3f;
                                }
                            }
                            else
                            {
                                置信度 += 0.1f;
                                addlog("未识别到列表项目，降低置信度继续尝试");
                            }

                        }


                        flowControl = QueRen检测到指定目标(返回数据.Item2, "列表项目", 0, () =>
                        {
                            返回数据 = ShiBieCGPU(new List<string> { "列表项目" });
                            flowControl = QueRen检测到指定目标(返回数据.Item1.Count == 3, "列表项目数量小于3", 0, () =>
                            {
                                for (int i1 = 0; i1 < 2; i1++)
                                {
                                    if (i2 == 1)
                                        MouseClike.Instance.ClickMouse(返回数据.Item1[1].基本数据, 100);
                                    else if (i2 == 2)
                                        MouseClike.Instance.ClickMouse(返回数据.Item1[2].基本数据, 100);
                                    else if (i2 == 3)
                                        MouseClike.Instance.ClickMouse(返回数据.Item1[1].基本数据, 100);
                                    else if (i2 == 4)
                                        MouseClike.Instance.ClickMouse(返回数据.Item1[2].基本数据, 100);

                                    500.SleepThread();

                                    if (!ShiBieCGPU(new List<string> { "列表项目" }).Item2)
                                    {
                                        break;
                                    }
                                }

                                if (YoloShiBie.Instance.Shibie点击("进入游戏"))
                                    for (int i = 0; i < 2; i++)
                                    {
                                        if (YoloShiBie.Instance.Shibie点击("进入游戏"))
                                            1000.SleepThread();
                                        else
                                            break;
                                    }

                            });
                        });

                        flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;
                    }
                    i2++;

                }

                200.SleepThread();
            });

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            if (model.IsAccountLogin)
                重新开始();

            任务完成("选区完成");


            return true;
        }

        private void 活动校验()
        {
            model.AddToTopVerification(new TaskQueue { Name = EmTaskQueue.使用宝图 });

            List<string> CurrSet = new List<string>() { "宝图", "三界奇缘", "趣闻鉴赏", "科举", "押镖" };
            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                var flowControl = Return_Fun();

                if (flowControl == 0)
                    return;

                for (int m = 0; m < 2; m++)
                {
                    if (ShibieQR("功能活动", "活动类型", 6))
                    {
                        var res = TiQu数字(new List<string> { "活跃值" });

                        if (res.Nums < 100)
                        {

                            var res自动接取任务 = 自动接取任务List(CurrSet);
                            if (res自动接取任务 != null && res自动接取任务.Count != 0)
                            {
                                foreach (var item in res自动接取任务)
                                {
                                    switch (item)
                                    {
                                        case "宝图":
                                            model.AddToTopVerification(new TaskQueue { Name = EmTaskQueue.宝图任务 });
                                            break;
                                        case "三界奇缘":
                                            if (!model.ContainsTask("三界奇缘").exist)
                                                model.AddToTop(new TaskQueue { Name = EmTaskQueue.三界奇缘 });
                                            break;
                                        case "趣闻鉴赏":
                                            if (!model.ContainsTask("趣闻鉴赏").exist)
                                                model.AddToTop(new TaskQueue { Name = EmTaskQueue.趣闻鉴赏 });
                                            break;
                                        case "科举":
                                            if (!model.ContainsTask("科举考试").exist)
                                                model.AddToTop(new TaskQueue { Name = EmTaskQueue.科举考试 });
                                            break;
                                        case "押镖":
                                            if (!model.ContainsTask("押镖").exist)
                                                model.AddToTop(new TaskQueue { Name = EmTaskQueue.押镖 });
                                            break;

                                    }

                                }
                            }
                        }

                        if (!res.res)
                        {
                            this.Dispatcher.Invoke(() =>
                            {
                                Screenbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                            });
                        }

                        break;
                    }
                    else
                    {
                        BackMain(count: 3);
                    }
                }

                Set角色任务完成状态(Ptr);

            });

            任务完成("活动校验");

        }

        private void 科举考试()
        {
            if (DateTime.Now.DayOfWeek != DayOfWeek.Sunday && DateTime.Now.DayOfWeek != DayOfWeek.Saturday)
            {
                if (DateTime.Now.Hour >= 17)
                {
                    答题Async("科举");
                    return;
                }
                else
                {
                    int hour = 17;

                    timeWheel.AddTask("科举考试", DateTime.Now.Date.AddHours(hour).AddMinutes(1), () =>
                    {
                        model.AddToTop(new TaskQueue { Name = EmTaskQueue.科举考试 });

                        this.Dispatcher.Invoke(new Action(() =>
                        {
                            if (startbtn.Content.ToString() == "开始")
                            {
                                //model.AddQueue(new TaskQueue { Name = EmTaskQueue.领取活动 });
                                model.AddQueue(new TaskQueue { Name = EmTaskQueue.完成检测 });
                                startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                            }
                        }));
                    });

                    任务完成("科举考试时间未到", 0);

                }

            }
            else
                任务完成("科举考试时间未到", 0);

        }

        private bool 宠物寿命()
        {
            string taskName = $"宠物寿命Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(20), $"宠物寿命超时");

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                校验(Ptr, true, () =>
                {
                    BackMain(count: 2);

                    var ress = YoloShiBie.Instance.Shibie点击("宠物");

                    flowControl = QueRen检测到指定目标(ress, "宠物", Ptr, () =>
                    {
                        flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Dengdai出现按钮标识(falgs: new List<string> { "培养", "养", "培" }, count: 6), "培养", Ptr, () =>
                        {
                            YoloShiBie.Instance.Shibie点击("食物");
                            500.SleepThread();

                            var 寿命 = ShiBieCGPU(new List<string> { "寿命" });
                            if (寿命.Item2)
                            {
                                var res = YoloShiBie.Instance.ShieBieNum(寿命.Item1[0]);

                                if (res.res)
                                {
                                    addlog("宠物寿命:" + res.text);

                                    if (res.Nums < 3000)
                                    {
                                        var 食物 = ShiBieCGPU(new List<string> { "食物" }, IsDraw: true);
                                        if (食物.Item2)
                                        {
                                            //循环食物
                                            for (int i = 0; i < 2; i++)
                                            {
                                                MouseClike.Instance.ClickMouse(食物.Item1[i].基本数据, 100);

                                                for (int i1 = 0; i1 < 5; i1++)
                                                {
                                                    YoloShiBie.Instance.Dengdai出现按钮标识(falgs: new List<string> { "使用", "用", "使" }, count: 6);

                                                    if (YoloShiBie.Instance.Shibie点击("物品名称"))
                                                    {
                                                        MouseClike.Instance.ClickMouse(寿命.Item1[0].基本数据, 100);
                                                        break;
                                                    }
                                                    500.SleepThread();
                                                }
                                            }


                                        }

                                    }
                                }
                            }

                            Set角色任务完成状态(Ptr);

                            BackMain();
                            BackMain();
                        });
                    });
                });

            });

            if (flowControl == 0)
                return false;

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            if (任务完成(taskName))
            {
                timeWheel.CancelTask(taskName);
            }
            return true;
        }

        private bool 补充血蓝()
        {
            int flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            string taskName = $"补充血蓝Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(10), $"补充血蓝超时");

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                校验(Ptr, true, () =>
                {
                    for (int ml = 0; ml < 2; ml++)
                    {
                        BackMain(count: 2);
                        flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;

                        flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击("人物"), "人物", Ptr, () =>
                        {
                            flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击("人物信息"), "人物信息", Ptr, () =>
                            {
                                addlog("检测魔气储备");
                                1000.SleepThread();

                                var 魔气储备 = ShiBieCGPU(new List<string> { "魔气储备" });
                                if (魔气储备.Item2 && 魔气储备.Item1.Count >= 2)
                                {
                                    {
                                        addlog($"购买储备检测价格+:{ml}");

                                        var 返回数据 = ShiBieCGPU(new List<string> { "价格+" }, IsDraw: false, 区域识别: 魔气储备.Item1[ml].基本数据);
                                        if (返回数据.Item2)
                                        {
                                            MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 500);
                                            1000.SleepThread();

                                            int BaseCount = 7;

                                            for (int i1 = 0; i1 < BaseCount; i1++)
                                            {
                                                addlog($"点击第{i1}次，价格+");
                                                YoloShiBie.Instance.Shibie点击("价格+");
                                            }

                                            YoloShiBie.Instance.Dengdai出现按钮标识("购买", count: 3);

                                            for (int i1 = 0; i1 < BaseCount + 1; i1++)
                                            {
                                                YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);
                                            }

                                            addlog($"点击第{ml}次，完成");

                                        }
                                    }

                                    Set角色任务完成状态(Ptr);
                                }

                            });
                        });
                    }

                    if (flowControl == 0)
                        return;
                });
            });

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            if (任务完成(taskName))
            {
                timeWheel.CancelTask(taskName);
                this.addlog("补充血蓝完成");
            }

            return true;

        }

        private bool 开启()
        {
            int flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            var StartAll = StartAllSimulators.Instance.StartAll(model.GetIS时空);

            if (model.GetIS时空)
            {
                int count = 5;
                if (model.IsQXF)
                    count = 3;

                for (int i = 0; i < count; i++)
                {
                    APPData.Instance.windows.Clear();
                    APPData.Instance.windows = ProcessWindowActivator.GetWindows();

                    5000.SleepThread();

                    ProcessWindowActivator.ActivateTaskbarAppsHide();
                    if (i != 0 && !APPData.Instance.APPStop)
                        StartAll = StartAllSimulators.Instance.StartAll(model.GetIS时空);
                    if (StartAll.Item1)
                    {
                        while (true)
                        {
                            if (APPData.Instance.APPStop)
                                break;
                            if (YoloShiBie.Instance.Dengdai出现按钮标识("游戏", count: 3))
                            {
                                5000.SleepThread();
                                YoloShiBie.Instance.Dengdai出现按钮标识("游戏", count: 3);
                                break;
                            }
                        }

                        while (true)
                        {
                            if (APPData.Instance.APPStop)
                                break;
                            if (YoloShiBie.Instance.Shibie点击("登陆界面", 3, false))
                                break;
                        }
                    }
                }


                APPData.Instance.windows.Clear();
                APPData.Instance.windows = ProcessWindowActivator.GetWindows();


            }
            else
            {

                if (!StartAll.Item1)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        StartAll = StartAllSimulators.Instance.StartAll();
                        if (StartAll.Item1)
                        {
                            break;
                        }
                        else
                            1000.SleepThread();

                    }
                }
            }

            flowControl = QueRen检测到指定目标(StartAll.Item1, "全开模拟器", 0, () =>
            {

                if (!model.GetIS时空)
                    30000.SleepThread();
                this.Dispatcher.Invoke(new Action(() =>
                {
                    APPData.Instance.windows.Clear();
                    APPData.Instance.windows = ProcessWindowActivator.GetWindows();
                    Reset角色任务完成状态();
                }));
            });

            if (flowControl == 0)
            {
                foreach (var item in StartAll.Logs)
                    addlog(item);
                return false;
            }

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            if (任务完成("开启模拟器完成", 0))
            {
                addlog("完成开启");
                // 还原(获取窗口句柄+SetHeadPic)已移至"登陆"任务完成后执行：
                // 开启后立即还原时客户端尚未进入稳定窗口模式，个别窗口画面会拉伸铺满
                // 重新开始() 也已移至"登陆"任务完成后执行：
                // 任务队列按 开启→…→登陆→重新开始→… 顺序推进，登陆完成后窗口归位再重启循环
                if (!model.GetIS时空)
                    YoloShiBie.Instance.Shibie点击("暂不更新");

            }
            this.addlog($"开启模拟器完成");

            return true;
        }

        private void 重新开始()
        {
            this.Dispatcher.Invoke(new Action(() =>
            {
                if (startbtn.Content.ToString() == "暂停")
                    startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            }));

            timeWheel.AddTask("重新开始程序-开始", DateTime.Now.AddSeconds(5), () =>
            {
                for (int i = 0; i < 100; i++)
                {
                    500.SleepThread();

                    if (model.startbtnIsEnabled)
                    {
                        break;
                    }
                }

                this.Dispatcher.Invoke(new Action(() =>
                {
                    if (startbtn.Content.ToString() == "开始")
                        startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                }));
            });

            5000.SleepThread();
        }

        private bool 福利()
        {
            string taskName = $"领取福利Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(30), $"领取福利超时");

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            addlog("排队检测，最多等待30分钟");

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                for (int i = 0; i < 1800; i++)
                {
                    if (!YoloShiBie.Instance.Shibie点击("排队中", 10, CanClick: false))
                    {
                        break;
                    }
                    else
                    {
                        addlog("排队中，等待进入游戏");
                        1000.SleepThread();
                    }
                }
            });

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                校验(Ptr, true, () =>
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;

                    BackMain();
                    BackMain();
                    BackMain();

                    for (int i = 0; i < 6; i++)
                    {
                        var 点击空白 = ShiBieCGPU(new List<string> { "点击空白" });
                        addlog($"点击空白:{点击空白.Item2},i:{i}");

                        if (点击空白.Item2)
                        {
                            if (i % 2 == 0)
                                MouseClike.Instance.DouClickMouse(1200, 120);
                            else
                                MouseClike.Instance.DouClickMouse(点击空白.Item1[0].基本数据, 100);
                        }


                        var falg = new List<string> { "按钮关闭", "按钮取消", "折叠" };

                        var guanbi = ShiBieCGPU(falg, false);

                        addlog($"guanbi:{guanbi.Item2},i:{i}");

                        BackMain(count: 3);

                        var 福利 = YoloShiBie.Instance.Shibie点击("福利", 3, CanClick: false);

                        if (福利)
                        {
                            break;
                        }

                        if (!guanbi.Item2 && !福利)
                            MouseClike.Instance.ClickMouse(1200, 120);
                    }

                    addlog($"点击福利");

                    if (!YoloShiBie.Instance.Shibie点击("福利", 6, false))
                        BackMain(count: 2);

                    bool B福利 = false;

                    for (int i = 0; i < 5; i++)
                    {
                        YoloShiBie.Instance.Shibie点击("任务提示信息");

                        YoloShiBie.Instance.Shibie点击("福利", 3);

                        B福利 = YoloShiBie.Instance.Dengdai出现按钮标识(falgs: new List<string> { "打开刮刮乐", "打开", "刮刮乐" }, CanClick: false, count: 6);

                        if (B福利)
                        {
                            break;
                        }
                    }

                    flowControl = QueRen检测到指定目标(B福利, "福利", Ptr, () =>
                    {
                        500.SleepThread();

                        flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Dengdai出现按钮标识(falgs: new List<string> { "打开刮刮乐", "打开", "刮刮乐" }, count: 6), "打开刮刮乐", Ptr, () =>
                        {
                            var 已滑动 = ShiBieCGPU(new List<string> { "已滑动" });

                            if (!已滑动.Item2)
                            {
                                var 滑动区域 = ShiBieCGPU(new List<string> { "滑动区域" });

                                flowControl = QueRen检测到指定目标(滑动区域.Item2, "滑动区域", Ptr, () =>
                                {
                                    System.Drawing.Rectangle slideArea = new System.Drawing.Rectangle((int)滑动区域.Item1[0].基本数据[0] + 15, (int)滑动区域.Item1[0].基本数据[1] + 5, (int)滑动区域.Item1[0].基本数据[2] - 15, (int)滑动区域.Item1[0].基本数据[3] - 15);
                                    MouseClike.Instance.SimulateNaturalMouseSlide(
                                        slideArea,
                                        stepHeight: 15,
                                        stepWidth: 15,
                                        randomOffset: 8,
                                        minDelay: 5,
                                        maxDelay: 25
                                    );

                                    var 累计奖励 = ShiBieCGPU(new List<string> { "累计奖励" });
                                    for (int i = 0; i < 5; i++)
                                    {
                                        累计奖励 = ShiBieCGPU(new List<string> { "累计奖励" });
                                        if (累计奖励.Item2)
                                            break;
                                        else
                                            500.SleepThread();
                                    }

                                    if (累计奖励.Item2)
                                        for (int i3 = 0; i3 < 累计奖励.Item1.Count; i3++)
                                        {
                                            MouseClike.Instance.ClickMouse(累计奖励.Item1[i3].基本数据, 1000);
                                            YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);
                                            MouseClike.Instance.ClickMouse(滑动区域.Item1[0].基本数据, 1000);
                                        }

                                    /// 存在节日礼包
                                    if (YoloShiBie.Instance.Shibie点击("节日礼包"))
                                    {
                                        YoloShiBie.Instance.Dengdai出现按钮标识("领取节日", count: 6);
                                        YoloShiBie.Instance.Shibie点击("礼包");
                                        YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);
                                        BackMain();
                                    }

                                    //领取新手计划
                                    if (YoloShiBie.Instance.Dengdai出现按钮标识("修炼计划", count: 3))
                                    {
                                        YoloShiBie.Instance.Shibie点击("领取奖励");
                                        YoloShiBie.Instance.Shibie点击("领取奖励");
                                        YoloShiBie.Instance.Dengdai出现按钮标识("宝石计划", count: 2);
                                    }

                                    BackMain();
                                    BackMain();
                                    BackMain();
                                    Set角色任务完成状态(Ptr);
                                });
                                if (flowControl == 0)
                                    return;
                            }
                            else
                                Set角色任务完成状态(Ptr);

                        });

                        if (flowControl == 0)
                            return;
                    });

                    if (flowControl == 0)
                        return;

                    BackMain();

                    500.SleepThread();

                });
            });

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            addlog("检测福利领取情况");

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                flowControl = Return_Fun();

                if (flowControl == 0)
                    return;
                Denglu();

                BackMain(count: 2);

                flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击("福利", 6), "福利", Ptr, () =>
                {
                    500.SleepThread();

                    flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Dengdai出现按钮标识(falgs: new List<string> { "打开刮刮乐", "打开", "刮刮乐" }, count: 6), "打开刮刮乐", Ptr, () =>
                    {
                        var 已滑动 = ShiBieCGPU(new List<string> { "已滑动" });

                        if (!已滑动.Item2)
                        {
                            var 滑动区域 = ShiBieCGPU(new List<string> { "滑动区域" });
                            var 累计奖励 = ShiBieCGPU(new List<string> { "累计奖励" });

                            flowControl = QueRen检测到指定目标(滑动区域.Item2, "滑动区域", Ptr, () =>
                            {
                                System.Drawing.Rectangle slideArea = new System.Drawing.Rectangle((int)滑动区域.Item1[0].基本数据[0] + 15, (int)滑动区域.Item1[0].基本数据[1] + 5, (int)滑动区域.Item1[0].基本数据[2] - 15, (int)滑动区域.Item1[0].基本数据[3] - 15);

                                MouseClike.Instance.SimulateNaturalMouseSlide(
                            slideArea,
                            stepHeight: 15,
                            stepWidth: 15,
                            randomOffset: 8,
                            minDelay: 5,
                            maxDelay: 25);

                                if (累计奖励.Item2)
                                    for (int i3 = 0; i3 < 累计奖励.Item1.Count; i3++)
                                    {
                                        MouseClike.Instance.ClickMouse(累计奖励.Item1[i3].基本数据, 1000);
                                        YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);
                                        MouseClike.Instance.ClickMouse(滑动区域.Item1[0].基本数据, 1000);
                                    }

                                //领取新手计划
                                //if (YoloShiBie.Instance.Dengdai出现按钮标识("修炼计划", count: 6))
                                //{
                                //    YoloShiBie.Instance.Shibie点击("领取奖励");
                                //    YoloShiBie.Instance.Shibie点击("领取奖励");
                                //    YoloShiBie.Instance.Dengdai出现按钮标识("宝石计划", count: 2);
                                //}

                                BackMain();
                                BackMain();
                                BackMain();
                            });
                            if (flowControl == 0)
                                return;
                        }
                        else
                        {

                            var 累计奖励 = ShiBieCGPU(new List<string> { "累计奖励" });
                            for (int i = 0; i < 5; i++)
                            {
                                累计奖励 = ShiBieCGPU(new List<string> { "累计奖励" });
                                if (累计奖励.Item2)
                                    break;
                                else
                                    500.SleepThread();
                            }

                            if (累计奖励.Item2)
                                for (int i3 = 0; i3 < 累计奖励.Item1.Count; i3++)
                                {
                                    MouseClike.Instance.ClickMouse(累计奖励.Item1[i3].基本数据, 1000);
                                    YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);
                                    MouseClike.Instance.ClickMouse(已滑动.Item1[0].基本数据, 1000);
                                }

                            BackMain();
                            BackMain();
                            BackMain();
                        }

                    });

                    if (flowControl == 0)
                        return;
                });

                if (flowControl == 0)
                    return;

                BackMain();

            });


            if (任务完成(taskName))
            {
                timeWheel.CancelTask(taskName);
                this.addlog("领取福利完成");
            }

            return true;
        }

        private bool 检测提醒()
        {
            string taskName = $"检测提醒Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(10), $"检测提醒超时");

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            string SendMsg = string.Empty;


            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                校验(Ptr, true, () =>
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;

                    Denglu();

                    BackMain(count: 2);

                    if (YoloShiBie.Instance.Shibie点击("操作提示", 6))
                    {
                        500.SleepThread();

                        var 返回数据 = ShiBieCGPU(new List<string> { "操作项目" });

                        if (返回数据.Item2)
                        {
                            for (int i = 0; i < 返回数据.Item1.Count; i++)
                            {
                                var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[i]);
                                if (rt.res && rt.text.Contains("修理"))
                                {
                                    string Th = string.Empty;
                                    if (model.AutoRepair)
                                    {
                                        YoloShiBie.Instance.Dengdai出现按钮标识("修理", count: 2);

                                        var 装备耐久 = ShiBieCGPU(new List<string> { "装备耐久" });

                                        for (int i1 = 0; i1 < 装备耐久.Item1.Count; i1++)
                                        {
                                            装备耐久 = ShiBieCGPU(new List<string> { "装备耐久" });

                                            if (装备耐久.Item2)
                                            {
                                                var item = 装备耐久.Item1[0];

                                                var rt0 = YoloShiBie.Instance.ShieBieNum(item);
                                                if (rt0.res && rt0.Nums < 30)
                                                {
                                                    MouseClike.Instance.ClickMouse(item.基本数据, 1000);

                                                    YoloShiBie.Instance.Shibie点击("已勾选珍珠");

                                                    var rest = TiQu数字(new List<string> { "修理失败次数" });

                                                    var 修理失败次数 = ShiBieCGPU(new List<string> { "修理失败次数" });

                                                    if (!修理失败次数.Item2 || (rest.res && rest.Nums < 3))
                                                    {
                                                        YoloShiBie.Instance.Shibie点击("所需炼金符");

                                                        YoloShiBie.Instance.Shibie点击("帮派技能");

                                                        var resArr = TiQu数字Arr(new List<string> { "制作炼金符活力信息" });

                                                        if (resArr.res && resArr.Nums.Count() >= 2)
                                                        {
                                                            if (resArr.Nums[1] >= resArr.Nums[0])
                                                            {
                                                                YoloShiBie.Instance.Dengdai出现按钮标识("制作", count: 3);
                                                                500.SleepThread();
                                                                BackMain();
                                                                500.SleepThread();
                                                                YoloShiBie.Instance.Dengdai出现按钮标识("修理", count: 3);
                                                                QueRen();
                                                            }
                                                        }

                                                    }
                                                    else
                                                    {
                                                        Th = "修理失败次数超过3次";
                                                        addlog(Th, 1);
                                                    }

                                                    500.SleepThread();
                                                }
                                            }
                                        }

                                        BackMain();

                                        break;
                                    }

                                    SendMsg += $"{Get角色任务完成状态(Ptr).Title},{Th}、";
                                    Get角色任务完成状态(Ptr).Repair = true;
                                }
                            }

                        }



                        YoloShiBie.Instance.Shibie点击("人物", 6);

                        500.SleepThread();


                        var 人物名 = TiQuText("人物名");

                        if (人物名.res)
                            Get角色任务完成状态(Ptr).Name = 人物名.Text;


                        BackMain();
                    }

                    Set角色任务完成状态(Ptr);

                });
            });

            if (!string.IsNullOrEmpty(SendMsg))
            {
                string computerName1 = Environment.MachineName;
                QQMail.Instance.SendMail(QQMail.Instance.ToEmail, new System.Net.Mail.MailMessage { Subject = $"{computerName1}需要修理", Body = SendMsg });
            }

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            if (任务完成(taskName))
            {
                timeWheel.CancelTask(taskName);
                this.addlog("检测提醒完成");
            }

            return true;
        }

        private void 门派争霸()
        {
            DateTime StopdateTime = "20:30".TODateTime().Restime;
            DateTime StratdateTime = "21:00".TODateTime().Restime;

            dingShiFun(DateTime.Now.Hour >= 21, "门派争霸", StopdateTime, StratdateTime, 24,
            () =>
            {
                ProcessWindowActivator.ActivateFirstWindow(title => title == model.duizhang.Handle);
                var flowControl = Return_Fun();

                if (flowControl == 0)
                    return;

                自动接取任务("门派争霸");

                flowControl = Return_Fun();

                if (flowControl == 0)
                    return;
                YoloShiBie.Instance.Dengdai出现按钮标识("门派闯关");
                YoloShiBie.Instance.Dengdai出现按钮标识("领取任务");

            },
            () =>
            {
                ProcessWindowActivator.ActivateFirstWindow(title => title == model.duizhang.Handle);

                var flowControl = Return_Fun();

                if (flowControl == 0)
                    return;

                返回数据 = ShiBieCGPU(new List<string> { "队友" });

                if (!返回数据.Item2)
                {
                    YoloShiBie.Instance.Shibie点击("任务提示信息", 3);
                    if (JuTi任务("门派", 6)) // TODO 待确认
                    {
                        YoloShiBie.Instance.Dengdai出现按钮标识("进入战斗", count: 6);
                    }
                }

                // TODO 有最后的领取奖励阶段

                任务完成("门派争霸", 5, new TaskQueue { Name = EmTaskQueue.科举考试 });

            }, 23, 43);
        }

        private void 风云竞技场()
        {
            //晚10点 1 3
            //TODO  风云竞技场 -> 等待参加活动 -》竞技场风云-》关闭按钮 1次-》开始匹配 -》等待出现队友-》点击自动
            //TODO->  检测对战次数-》小于10-》开始匹配-》等待出现队友-》点击自动
            //                    -》等于10-》点击奖励 -》（每次都需要判断是否有我知道啦）-》有-》点击知道啦-》继续奖励
            //                                                                                                         -》点击按钮关闭-》点击使用-》竞技场主持人-》离开赛场-》结束    
            //                                                                            -》无-》继续奖励      
            DateTime StopdateTime = "12:30".TODateTime().Restime;
            DateTime StratdateTime = "13:00".TODateTime().Restime;

            dingShiFun(DateTime.Now.Hour >= 13, "风云竞技场", StopdateTime, StratdateTime, 27, () =>
            {
                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    var flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;

                    自动接取任务("竞技场");

                    YoloShiBie.Instance.Dengdai出现按钮标识("参加活动", count: 15);

                    for (int i = 0; i < 3; i++)
                    {
                        YoloShiBie.Instance.Shibie点击("竞技场风云", 15);

                        if (BackMain(count: 1))
                        {
                            break;
                        }
                    }

                    YoloShiBie.Instance.Dengdai出现按钮标识("开始匹配");

                    YoloShiBie.Instance.Shibie点击("队友", 60, false);

                    YoloShiBie.Instance.Dengdai出现按钮标识("自动", true, 6);
                });
            },
            () =>
            {
                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    校验(Ptr, true, () =>
                    {
                        if (!YoloShiBie.Instance.Shibie点击("队友", 6, false))
                        {
                            var res = TiQu数字Arr(new List<string> { "按钮" }, 6);

                            if (res.res && res.Nums.Length >= 2)
                            {
                                if (res.Nums[0] < 10)
                                {
                                    YoloShiBie.Instance.Dengdai出现按钮标识("开始匹配", count: 6);
                                }
                                else
                                {
                                    Set角色任务完成状态(Ptr);

                                    返回数据 = ShiBieCGPU(new List<string> { "奖励" }, false);

                                    if (返回数据.Item2)
                                    {

                                        for (int i = 0; i < 返回数据.Item1.Count; i++)
                                        {
                                            var flowControl = Return_Fun();

                                            if (flowControl == 0)
                                                return;

                                            MouseClike.Instance.ClickMouse(返回数据.Item1[i].基本数据, 200);

                                            YoloShiBie.Instance.Dengdai出现按钮标识("我知道啦", count: 3);

                                        }
                                    }

                                    BackMain(count: 3);

                                    YoloShiBie.Instance.Shibie点击("竞技场主持人", 6);

                                    YoloShiBie.Instance.Dengdai出现按钮标识("离开赛场");

                                    for (int i = 0; i < 10; i++)
                                    {
                                        YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 1);
                                    }
                                }
                            }
                            else
                                YoloShiBie.Instance.Dengdai出现按钮标识("开始匹配");

                        }
                    });
                });

                任务完成("风云竞技场");

            }, 31, 50);
        }

        private void 勇闯迷魂塔()
        {
            //晚19点 5 需要组队
            //TODO 显示化生 ->  勇闯迷魂塔 -> 等待 前往迷魂塔 
            //TODO->  检测没有队友时-》按钮 离开迷魂塔 -》是-》完成结束
            //                                         -》否-》具体任务 勇闯迷魂塔-》确认传送
            //                                                                       
            //23

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return;
            DateTime StopdateTime = "18:30".TODateTime().Restime;
            DateTime StratdateTime = "19:00".TODateTime().Restime;

            dingShiFun(DateTime.Now.Hour >= 19, "勇闯迷魂塔", StopdateTime, StratdateTime, 28, () =>
            {
                ProcessWindowActivator.ActivateFirstWindow(title => title == model.duizhang.Handle);

                if (YoloShiBie.Instance.Shibie点击(new List<string> { "功能活动" }, 3, false))
                {
                    自动接取任务("勇闯迷魂塔");

                    YoloShiBie.Instance.Dengdai出现按钮标识("前往迷魂塔");
                }
            }, () =>
            {

                ProcessWindowActivator.ActivateFirstWindow(title => title == model.duizhang.Handle);

                flowControl = Return_Fun();

                if (flowControl == 0)
                    return;
                if (!YoloShiBie.Instance.Shibie点击(new List<string> { "队友" }, 3, false))
                {
                    if (YoloShiBie.Instance.Dengdai出现按钮标识("离开迷魂塔", count: 3))
                    {
                        for (int i = 0; i < model.角色任务完成状态.Count; i++)
                        {
                            model.角色任务完成状态[i].Status = true;
                        }

                        任务完成("勇闯迷魂塔", 0, new TaskQueue { Name = EmTaskQueue.勇闯迷魂塔 });
                    }
                    else
                    {
                        if (JuTi任务("勇闯迷魂塔"))
                        {
                            YoloShiBie.Instance.Dengdai出现按钮标识("确定传送");
                        }
                    }
                }

            }, 23);
        }

        private void 召唤灵乐园()
        {
            //TODO  接取召唤灵乐园 -> 单人竞技 -》擂台主持人-》擂台匹配-》选择宠物-》
            //添加血宠-》挑选宠物
            //TODO 检测是否战败-》是-》点击空白-》
            //                                      检测对战次数-》小于10-》开始匹配-》等待出现队友-》点击自动
            //                 -》否-》点击确认-》              -》等于10-》点击兑换奖励-》判断拥有是否大于消耗-》是=》点击投掷
            //
            //               -》否-》按钮关闭 2次-》点击擂台主持人-》按钮我要传送出去-》结束                   

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return;

            DateTime StopdateTime = "20:30".TODateTime().Restime;
            DateTime StratdateTime = "21:00".TODateTime().Restime;

            dingShiFun(DateTime.Now.Hour >= 21, "召唤灵乐园", StopdateTime, StratdateTime, 26, () =>
            {
                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    try
                    {

                        自动接取任务("召唤灵乐园");

                        YoloShiBie.Instance.Shibie点击("单人竞技", 12);

                        QueRen();

                        YoloShiBie.Instance.Shibie点击(new List<string> { "擂台主持人" });

                        YoloShiBie.Instance.Dengdai出现按钮标识("擂台匹配");

                        YoloShiBie.Instance.Shibie点击(new List<string> { "选择宠物" });

                        YoloShiBie.Instance.Shibie点击(new List<string> { "选择宠物" });

                        for (int i = 0; i < 3; i++)
                        {
                            返回数据 = ShiBieCGPU(new List<string> { "宠物模板" }, 置信度: 0.3f);

                            if (返回数据.Item2)
                            {
                                MouseClike.Instance.ClickMouse(返回数据.Item1[返回数据.Item1.Count - 1].基本数据, 300);
                                YoloShiBie.Instance.Dengdai出现按钮标识("确认", count: 3);
                                break;
                            }
                            200.SleepThread();
                        }

                        返回数据 = ShiBieCGPU(new List<string> { "宠物" }, 置信度: 0.3f);
                        if (返回数据.Item2)
                            MouseClike.Instance.ClickMouse(返回数据.Item1[返回数据.Item1.Count - 1].基本数据, 300);

                        YoloShiBie.Instance.Dengdai出现按钮标识("设置", count: 3);


                        // 挑选宠物
                        for (int i2 = 0; i2 < 3; i2++)
                        {
                            if (YoloShiBie.Instance.Shibie点击(new List<string> { "选择宠物" }))
                            {
                                500.SleepThread();
                                返回数据 = ShiBieCGPU(new List<string> { "宠物" }, 置信度: 0.3f);

                                if (返回数据.Item2)
                                {
                                    int count = 返回数据.Item1.Count - 1;
                                    for (int i = 0; i < 10; i++)
                                    {
                                        flowControl = Return_Fun();

                                        if (flowControl == 0)
                                            return;

                                        try
                                        {
                                            MouseClike.Instance.ClickMouse(返回数据.Item1[count].基本数据, 300);
                                        }
                                        catch (Exception ex)
                                        {

                                            throw;
                                        }

                                        var res = TiQu数字(new List<string> { "宠物等级" });

                                        if (res.res && res.Nums >= 70)
                                        {
                                            if (YoloShiBie.Instance.Dengdai出现按钮标识("设置", count: 3))
                                                break;
                                            else
                                                count--;

                                        }
                                        else
                                        {
                                            count--;
                                        }
                                    }
                                }
                            }
                        }

                        YoloShiBie.Instance.Dengdai出现按钮标识("开始匹配", count: 6);

                    }
                    catch (Exception ex)
                    {

                        throw;
                    }
                });

            },
            () =>
            {
                bool CanEnd = true;

                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    CanEnd = 校验(Ptr, CanEnd, () =>
                    {
                        if (!YoloShiBie.Instance.Shibie点击(new List<string> { "队友" }, 3, false))
                        {
                            QueRen();

                            var res = TiQu数字Arr(new List<string> { "按钮" });

                            if (res.res && res.Nums.Length >= 2)
                            {
                                if (res.Nums[0] < res.Nums[1])
                                {
                                    YoloShiBie.Instance.Dengdai出现按钮标识("开始匹配", count: 6);
                                }
                                else
                                {
                                    Set角色任务完成状态(Ptr);

                                    YoloShiBie.Instance.Shibie点击(new List<string> { "兑换奖励" });

                                    var YongYou = TiQu数字(new List<string> { "拥有" });
                                    var XiaoHao = TiQu数字(new List<string> { "消耗" });

                                    if (YongYou.Nums >= XiaoHao.Nums)
                                    {
                                        YoloShiBie.Instance.Dengdai出现按钮标识("投掷", count: 6);
                                    }
                                    else
                                    {
                                        BackMain();

                                        YoloShiBie.Instance.Shibie点击(new List<string> { "擂台主持人" });

                                        YoloShiBie.Instance.Dengdai出现按钮标识("我要传送出去");
                                    }
                                }
                            }
                            else
                                YoloShiBie.Instance.Dengdai出现按钮标识("开始匹配", count: 6);
                        }

                    });
                });

                任务完成("召唤灵乐园");

            }, 31);
        }

        private void 帮派百草谷()
        {
            var flowControl = Return_Fun();

            if (flowControl == 0)
                return;

            if (CanOneAll)
            {
                CanOneAll = false;

                string taskName = "帮派百草谷Timeout";

                TimeoutDetection(taskName, DateTime.Now.AddMinutes(20), "帮派百草谷完成");


                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;

                    ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                    {
                        flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;

                        自动接取任务("帮派百草谷");

                        for (int i = 0; i < 3; i++)
                        {
                            flowControl = Return_Fun();

                            if (flowControl == 0)
                                return;

                            if (YoloShiBie.Instance.Shibie点击(new List<string> { "神木" }))
                            {
                                YoloShiBie.Instance.Dengdai出现按钮标识("浇水");
                                break;
                            }
                            else
                            {
                                // TODO 点击寻找神木
                                MouseClike.Instance.ClickMouse(1338, 818);
                            }
                        }
                    });
                }
            }

            flowControl = Return_Fun();

            if (flowControl == 0)
                return;

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                flowControl = Return_Fun();

                if (flowControl == 0)
                    return;

                if (!YoloShiBie.Instance.Shibie点击(new List<string> { "队友" }, 3, false))
                {
                    var res = TiQu数字Arr(new List<string> { "任务提示信息" });

                    if (res.res && res.Nums.Length >= 3)
                    {
                        if (res.Nums[0] < 10) //浇水
                        {
                            YoloShiBie.Instance.Dengdai出现按钮标识("浇水");
                        }
                        else if (res.Nums[1] < 10) //施肥
                        {
                            YoloShiBie.Instance.Dengdai出现按钮标识("施肥");
                        }
                        else if (res.Nums[2] < 10) //除虫
                        {
                            YoloShiBie.Instance.Dengdai出现按钮标识("除虫");
                        }
                    }
                    else
                    {
                        string computerName1 = Environment.MachineName;

                        QQMail.Instance.SendMail(QQMail.Instance.ToEmail, new System.Net.Mail.MailMessage { Subject = $"{computerName1}{Get角色任务完成状态(Ptr).Title}", Body = "帮派百草谷状态识别错误" });

                        this.addlog($"{computerName1}{Get角色任务完成状态(Ptr).Title}。帮派百草谷状态识别错误");

                        this.Dispatcher.Invoke(new Action(() => startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent))));
                    }
                }

            });
        }

        private bool 帮派签到()
        {
            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            string taskName = "帮派签到Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(30), "帮派签到超时");

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                BackMain(count: 2);
                BackMain();
                BackMain();
            });

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                flowControl = Return_Fun();

                if (flowControl == 0)
                    return;

                BackMain(count: 2);

                返回数据 = ShiBieCGPU(new List<string> { "更多功能" });

                QueRen检测到指定目标(返回数据.Item2, "更多功能", Ptr, () =>
                {
                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                    for (int i = 0; i < 3; i++)
                    {
                        flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;

                        返回数据 = ShiBieCGPU(new List<string> { "帮派" });

                        if (返回数据.Item2)
                        {
                            MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                        }

                        500.SleepThread();
                        YoloShiBie.Instance.Dengdai出现按钮标识("知道了", count: 1);

                        返回数据 = ShiBieCGPU(new List<string> { "帮派标志" });

                        if (返回数据.Item2)
                            break;
                        else
                            BackMain(count: 1);
                    }
                });

                返回数据 = ShiBieCGPU(new List<string> { "帮派福利" });

                QueRen检测到指定目标(返回数据.Item2, "帮派福利", Ptr, () =>
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;
                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                    500.SleepThread();

                    YoloShiBie.Instance.Dengdai出现按钮标识("签到", count: 2);

                    if (model.BP分红)
                    {
                        QueRen检测到指定目标(YoloShiBie.Instance.Dengdai出现按钮标识("分红", count: 2), "分红", Ptr, () =>
                        {
                            YoloShiBie.Instance.Dengdai出现按钮标识("领取", count: 2);
                        });
                    }

                });

                BackMain();

            });

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            任务完成(taskName);

            return true;
        }

        private bool 登陆()
        {
            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            string taskName = "登陆Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(10), "登陆超时");

            if (model.GetIS时空)
            {
                int CurrLogin = 0;
                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    if (model.IsAccountLogin)
                    {
                        if (YoloShiBie.Instance.Shibie点击("大区", 50, false))
                        {
                            var 返回数据 = ShiBieCGPU(new List<string> { "大区" });
                            if (返回数据.Item2)
                            {
                                flowControl = QueRen检测到指定目标(ShibieQR("大区", "已有角色", 6), "已有角色", Ptr, () =>
                                {

                                    flowControl = QueRen检测到指定目标(ShibieQR("已有角色", "区服", 3), "选择区服", Ptr, () =>
                                    {
                                        var 返回数据QR = ShiBieCGPU(new List<string> { "区服" }, 置信度: 0.3f, 不启用精准比对: false);

                                        if (返回数据QR.Item2)
                                        {
                                            MouseClike.Instance.ClickMouse(1300, 400, 500, CanClick: false);

                                            MouseClike.Instance.WHEELMouse(false, 10);
                                        }

                                        500.SleepThread();

                                        返回数据QR = ShiBieCGPU(new List<string> { "区服" }, 置信度: 0.3f, 不启用精准比对: false);

                                        if (返回数据QR.Item2)
                                        {
                                            flowControl = QueRen检测到指定目标(返回数据QR.Item1.Count == 5, "区服数量小于5", Ptr, () =>
                                            {
                                                MouseClike.Instance.ClickMouse(返回数据QR.Item1[CurrLogin].基本数据, 500);
                                                CurrLogin++;
                                                500.SleepThread();
                                            });
                                        }
                                    });
                                });

                                if (flowControl == 0)
                                    return;
                            }
                        }
                    }
                    else
                        SingleLogin();
                });


            }
            else
            {

                MuMu队长同步();

                SingleLogin();

                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {

                    BackMain();
                    BackMain();

                    var 福利 = YoloShiBie.Instance.Shibie点击("福利", 3, CanClick: false);
                    var 包裹 = YoloShiBie.Instance.Shibie点击("包裹", CanClick: false);

                    if (!(福利 && 包裹))
                    {
                        SingleLogin();
                    }
                });

                MuMu队长同步结束();
            }

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            任务完成(taskName);

            // 登陆完成后窗口状态已稳定，此时再还原窗口（统一位置 + 逐窗口 SetHeadPic 拿句柄/传头像）。
            // 不放在"开启"后立即还原，是因为启动早期客户端尚未进入稳定窗口模式，
            // 个别窗口在改尺寸时不会重算渲染，导致登录界面被拉伸铺满（正常应居中+黑边）。
            try
            {
                ProcessWindowActivator.RestoreWindow((Prt) =>
                {
                    SetHeadPic(Prt);
                });
            }
            catch (Exception ex)
            {
                this.addlog($"登陆后还原窗口异常: {ex.Message}", 1);
            }

            // 登陆完成后重启任务循环(暂停→5秒后重新点"开始")：
            // 任务队列按 开启→…→登陆→重新开始→… 推进，后续任务(选区等)在窗口已还原归位后执行
            重新开始();

            return true;

        }

        private void MuMu队长同步结束()
        {
            ProcessWindowActivator.ActivateFirstWindow(title => title == model.duizhang.Handle);

            // 点击同步
            MouseClike.Instance.ClickMouse(1365, 71, 500);
            // 点击结束同步
            MouseClike.Instance.ClickMouse(1388, 71, 315);
        }

        private void MuMu队长同步()
        {
            ProcessWindowActivator.ActivateFirstWindow(title => title == model.duizhang.Handle);

            YoloShiBie.Instance.Shibie点击("暂不更新");

            BackMain();

            // 点击下拉
            MouseClike.Instance.ClickMouse(1525, 71, 500);
            // 点击同步
            MouseClike.Instance.ClickMouse(1640, 380, 500);
            // 点击全选
            MouseClike.Instance.ClickMouse(1400, 320, 500);
            // 点击开始同步
            MouseClike.Instance.ClickMouse(1588, 320, 500);
        }

        #region 师门

        private void 师门()
        {
            string taskName = "师门Timeout";


            if (CanOneAll)
            {
                CanOneAll = false;

                TimeoutDetection(taskName, DateTime.Now.AddMinutes(20), "师门超时");

                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    for (int i = 0; i < 3; i++)
                    {
                        BackMain(count: 2);

                        Click任务("师门");
                        if (YoloShiBie.Instance.Dengdai出现按钮标识("去完成", count: 10))
                            break;
                        else
                            1000.SleepThread();
                    }

                });

            }

            bool CanEnd = true;

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                CanEnd = 校验(Ptr, CanEnd, () =>
                {
                    Denglu();

                    //if (!等待出现按钮标识("使用", count: 1))
                    //{
                    //    BackMain();
                    //}

                    //if (!等待出现按钮标识("", count: 1, NoClickClose: true))
                    //{
                    //    返回数据 = YoloShiBie.Instance.ShiBie(yolo, new List<string> { "提示信息" });
                    //    if (返回数据.Item2)
                    //        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                    //}

                    //// 需要自动接取 任务
                    //具体任务("师门");

                    //bool click = false;

                    //for (int i = 0; i < 3; i++)
                    //{
                    //    返回数据 = YoloShiBie.Instance.ShiBie(yolo, new List<string> { "按钮" }, false);

                    //    if (返回数据.Item2)
                    //    {
                    //        for (int i1 = 0; i1 < 返回数据.Item1.Count; i1++)
                    //        {
                    //            MouseClike.Instance.ClickMouse(返回数据.Item1[i1].基本数据, 1000);
                    //            click = true;
                    //            break;
                    //        }
                    //    }
                    //}

                    //返回数据 = YoloShiBie.Instance.ShiBie(yolo, new List<string> { "提示信息" });


                    //if (!click && !返回数据.Item2)
                    {
                        BackMain(count: 1);

                        //YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);

                        var 返回数据1 = ShiBieCGPU(new List<string> { "任务完成" });
                        100.SleepThread();
                        bool res = false;

                        if (YoloShiBie.Instance.Shibie点击(new List<string> { "功能活动" }, CanClick: false))
                        {
                            this.addlog("检测师门具体任务");

                            for (int i = 0; i < 10; i++)
                            {
                                res = !Shibie对比Text(new List<string> { "具体任务" }, "师门").res;

                                if (!res)
                                {
                                    break;
                                }

                                300.SleepThread();
                            }

                        }

                        if (返回数据1.Item2 || res)
                        {

                            if (!QueRen())
                            {
                                BackMain(count: 1);

                                QueRen();
                            }

                            500.SleepThread();

                            // TODO 点击 师门任务礼包
                            返回数据 = ShiBieCGPU(new List<string> { "师门任务礼包" });

                            if (返回数据.Item2)
                                MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                            //YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);

                            BackMain();

                            if (!YoloShiBie.Instance.Shibie点击(new List<string> { "任务完成" }))
                                Set角色任务完成状态(Ptr);
                            else
                                BackMain();
                        }
                        else
                            CanEnd = false;

                    }
                    //else
                    //    CanEnd = false;

                });

            });

            if (!任务完成(taskName, 5))
                (1000 * 60).SleepThread();
            else
                timeWheel.CancelTask(taskName);
        }

        private int QueRen检测到指定目标(bool Flag, string msg, nint Ptr, Action? action = null)
        {
            if (Flag)
            {
                if (action != null)
                    action.Invoke();
                return 1;
            }
            else
            {
                zidong标注json(name: msg);

                bool return0 = false;

                if (model.CurrTaskQueueName.Name >= EmTaskQueue.福利)
                {
                    ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                    {
                        BackMain(count: 5);

                        if (!return0)
                        {
                            if (!YoloShiBie.Instance.Shibie点击("人物", 3, false) ||
                                !YoloShiBie.Instance.Shibie点击("地图", 3, false))
                            {
                                return0 = true; // 发生失败，永久标记失败
                            }
                        }
                    });

                }
                else
                    return0 = true;

                if (return0 || RestartCount >= 5 || model.CurrTaskQueueName.Name == EmTaskQueue.帮派签到 || APPData.Instance.ISUserClick)
                {

                    TimeoutDetection("目标检测失败", DateTime.Now.AddSeconds(1), $"检测不到{msg},{Ptr}", 1);
                    RestartCount = 0;

                    return 0;
                }
                else
                {
                    重新开始();
                    RestartCount++;

                    return 1;

                }
            }
        }

        private bool Click任务(string falg)
        {
            if (YoloShiBie.Instance.Shibie点击("任务展开"))
                2000.SleepThread();
            返回数据 = ShiBieCGPU(new List<string> { "任务列表" }, 置信度: 0.3f, IsDraw: false);
            if (返回数据.Item2)
            {
                var 任务 = ShiBieCGPU(new List<string> { "具体任务" }, IsDraw: false);

                if (!任务.Item2)
                {
                    addlog("不存在具体任务，点击具体任务");

                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 500);

                    BackMain(count: 2);
                }

                return JuTi任务(falg);
            }
            else
            {
                addlog("不存在任务列表！！！！");
            }

            return false;
        }

        private bool JuTi任务(string falg = "捉鬼", int count = 1)
        {
            addlog($"检索{falg}任务");

            for (int i1 = 0; i1 < count; i1++)
            {
                var 返回数据 = ShiBieCGPU(new List<string> { "具体任务" });

                if (!返回数据.Item2)
                {
                    if (YoloShiBie.Instance.Shibie点击("任务展开"))
                        1000.SleepThread();
                    var 任务 = ShiBieCGPU(new List<string> { "任务列表" });
                    if (任务.Item2)
                        MouseClike.Instance.ClickMouse(任务.Item1[0].基本数据, 1000);

                    BackMain();
                }

                返回数据 = ShiBieCGPU(new List<string> { "具体任务" });
                if (返回数据.Item2)
                {
                    this.addlog($"{falg}任务点击");

                    for (int i = 0; i < 返回数据.Item1.Count; i++)
                    {
                        var flowControl = Return_Fun();

                        if (flowControl == 0)
                            return false;

                        var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[i]);

                        this.addlog(rt.text);

                        if (rt.res && rt.text.Contains(falg))
                        {
                            MouseClike.Instance.ClickMouse(返回数据.Item1[i].基本数据, 1000);
                            return true;
                        }
                    }
                }
                else
                    addlog($"检索具体任务任务检索失败");


                200.SleepThread();
            }

            return false;
        }

        private bool JuTi任务(List<string> falg, int count = 1)
        {
            for (int i1 = 0; i1 < count; i1++)
            {
                返回数据 = ShiBieCGPU(new List<string> { "具体任务" }, IsDraw: false);

                if (返回数据.Item2)
                {
                    this.addlog($"{falg}任务点击");

                    for (int i = 0; i < 返回数据.Item1.Count; i++)
                    {
                        var flowControl = Return_Fun();

                        if (flowControl == 0)
                            return false;

                        var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[i]);

                        this.addlog(rt.text);
                        for (int j = 0; j < falg.Count; j++)
                        {
                            if (rt.res && rt.text.Contains(falg[j]))
                            {
                                MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                                return true;
                            }
                        }
                    }
                }

                200.SleepThread();
            }

            return false;
        }

        #endregion

        private bool 邀请入队()
        {
            string taskName = "邀请入队Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(2), "邀请入队超时");

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            ProcessWindowActivator.ActivateFirstWindow(title => title == model.duizhang.Handle);

            BackMain(count: 2);

            bool ClickOne = false;

            var 返回数据 = ShiBieCGPU(new List<string> { "队伍列表" });
            /// 进入队伍
            if (返回数据.Item2)
            {
                flowControl = Return_Fun();

                if (flowControl == 0)
                    return false;

                if (返回数据.Item2)
                {
                    addlog("双击队伍列表");
                    QueRen检测到指定目标(Show队伍状态(返回数据), "Show队伍状态", model.duizhang.Handle);
                }

                for (int I3 = 0; I3 < 3; I3++)
                {
                    addlog("建立队伍");

                    // TODO 建立队伍
                    返回数据 = ShiBieCGPU(new List<string> { "队伍状态" });
                    if (返回数据.Item2)
                    {
                        addlog("创建队伍");
                        var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[0]);

                        if (rt.res && !rt.text.Contains("退出"))
                        {
                            this.addlog($"成功建立队伍");

                            MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 200);
                            100.SleepThread();
                            break;
                        }

                    }
                    else
                    {
                        addlog("队伍状态检测失败");
                    }

                    1000.SleepThread();

                    返回数据 = ShiBieCGPU(new List<string> { "队伍状态" });
                    if (返回数据.Item2)
                    {
                        addlog("校验队伍是否创建成功");

                        var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[0]);

                        if (rt.res && rt.text.Contains("退出"))
                        {
                            break;
                        }
                    }

                }


                BackMain(count: 2);

                var 队员 = ShiBieCGPU(new List<string> { "队伍队员" });

                if (队员.Item1.Count == 5 && 队员.Item2)
                {
                    任务完成(taskName);

                    timeWheel.CancelTask(taskName);

                    this.addlog("入队完成");
                }
                else
                    flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击("邀请入队", 6), "邀请入队", model.duizhang.Handle);

            }

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            500.SleepThread();

            for (int i = 0; i < 3; i++)
            {
                返回数据 = ShiBieCGPU(new List<string> { "按钮" }, false);
                if (返回数据.Item1.Count >= model.角色任务完成状态.Count - 2)
                    break;
                else
                    500.SleepThread();
            }

            if (返回数据.Item2)
            {
                for (int i = 0; i < 返回数据.Item1.Count; i++)
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return false;
                    var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[i]);

                    if (rt.res && rt.text == ("邀请"))
                    {
                        MouseClike.Instance.ClickMouse(返回数据.Item1[i].基本数据, 0);
                    }
                }
            }



            for (int i = 0; i < 3; i++)
            {
                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    校验(Ptr, true, () =>
                    {
                        flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;

                        if (Get角色任务完成状态(Ptr).Handle != model.duizhang.Handle)
                        {
                            if (YoloShiBie.Instance.Dengdai出现按钮标识("接受", count: 2))
                            {
                                Set角色任务完成状态(Ptr);
                            }
                        }
                    });

                });

                flowControl = Return_Fun();

                if (flowControl == 0)
                    return false;

                ProcessWindowActivator.ActivateFirstWindow(title => title == model.duizhang.Handle);

                BackMain();

                返回数据 = ShiBieCGPU(new List<string> { "队伍列表" });
                /// 进入队伍
                if (返回数据.Item2)
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return false;

                    QueRen检测到指定目标(Show队伍状态(返回数据), "Show队伍状态", model.duizhang.Handle);

                    if (满队伍检测(5))
                    {
                        任务完成(taskName, 4);

                        timeWheel.CancelTask(taskName);

                        this.addlog("入队完成");
                        return true;

                    }
                    else
                    {
                        TimeoutDetection(taskName, DateTime.Now.AddSeconds(1), "邀请入队，队员缺失");
                    }
                }
            }

            return false;
        }

        private bool Show队伍状态((List<yolo数据>, bool, List<string> labs, Closelabs Closelabs) 返回数据)
        {
            bool res = false;

            for (int i = 0; i < 5; i++)
            {
                if (i % 2 == 0)
                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 200);
                else
                {
                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 200);
                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 200);
                }

                500.SleepThread();

                if (ShiBieCGPU(new List<string> { "队伍状态" }).Item2)
                {
                    res = true;
                    break;
                }
            }

            return res;
        }

        private bool 领取挂机()
        {
            string taskName = "领取挂机Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(2), "领取挂机超时");

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                flowControl = Return_Fun();

                if (flowControl == 0)
                    return;

                BackMain(count: 1);

                返回数据 = ShiBieCGPU(new List<string> { "挂机" });

                if (返回数据.Item2)
                {
                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                    500.SleepThread();

                    for (int i = 0; i < 2; i++)
                    {
                        YoloShiBie.Instance.Dengdai出现按钮标识("领取", count: 2);
                    }

                    BackMain();

                }

            });


            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;
            任务完成(taskName);

            return true;
        }

        private bool 捉鬼()
        {
            string taskName = "任务捉鬼Timeout";

            if (CanOneAll)
            {
                ZGC = 0;
                CanOneAll = false;
                CanZG_C = true;
                float AddHours = 3f;
                if (!model.ContainsTask("第二轮").exist)
                {
                    AddHours = 1f;
                }
                /// 帮派百草谷 防止参加不上
                var ss = DateTime.Today.DayOfWeek == DayOfWeek.Tuesday || DateTime.Today.DayOfWeek == DayOfWeek.Thursday;

                if (ss)
                    AddHours = 2;

                if (!model.ContainsTask("使用宝图").exist)
                {
                    AddHours = 20;
                }
                TimeoutDetection(taskName, DateTime.Now.AddHours(AddHours + 1), "任务捉鬼超时");

                timeWheel.AddTask("任务捉鬼", DateTime.Now.AddHours(AddHours), () =>
                {
                    CanZG_C = false;
                });

            }

            if (CanZG_C)
            {
                int TimeSleep = 1000 * 10;
                this.addlog($"按钮确认点击");
                var 队友 = ShiBieCGPU(new List<string> { "队友" });

                if (!队友.Item2)
                {
                    ProcessWindowActivator.ActivateFirstWindow(title => title == model.duizhang.Handle);

                    BackMain();

                    if (anniu取消() == 1)
                    {
                        YoloShiBie.Instance.Dengdai出现按钮标识("捉鬼");
                        YoloShiBie.Instance.Shibie点击(new List<string> { "任务提示信息" });
                        JuTi任务();
                    }

                    var flowControl = Return_Fun();

                    if (flowControl == 0)
                        return false;

                    var 返回数据 = ShiBieCGPU(new List<string> { "功能活动" });
                    var 包裹 = ShiBieCGPU(new List<string> { "包裹" });

                    var 具体任务 = ShiBieCGPU(new List<string> { "具体任务" });
                    if (!具体任务.Item2)
                    {
                        this.addlog($"不存在具体任务");
                        YoloShiBie.Instance.Shibie点击("任务列表");
                    }

                    YoloShiBie.Instance.Shibie点击(new List<string> { "任务提示信息" });

                    if (返回数据.Item2 && 包裹.Item2 && !YoloShiBie.Instance.Dengdai出现按钮标识(falgs: new List<string>() { "捉鬼" }, count: 3, BiaoQian: new List<string> { "具体任务" }))
                    {
                        ZGC++;
                        this.addlog($"第{ZGC}轮捉鬼");

                        自动接取任务("捉鬼");
                        YoloShiBie.Instance.Dengdai出现按钮标识("捉鬼");
                        YoloShiBie.Instance.Shibie点击(new List<string> { "任务提示信息" });
                        JuTi任务();
                    }

                    TimeSleep.SleepThread();
                }

            }
            else
            {
                int count = 0;
                this.addlog("等待本轮任务结束");

                for (int i1 = 0; i1 < 5; i1++)
                {
                    var flowControl = Return_Fun();

                    if (flowControl == 0)
                        return false;

                    this.addlog($"第{count}/3次轮询");

                    返回数据 = ShiBieCGPU(new List<string> { "包裹" });
                    var 活动 = ShiBieCGPU(new List<string> { "挂机" });

                    if (返回数据.Item2 || 活动.Item2)
                        count++;
                    else
                    {
                        i1 = 0;
                        count = 0;
                    }

                    5000.SleepThread();

                    YoloShiBie.Instance.Shibie点击(new List<string> { "按钮取消" });

                    if (count > 3)
                    {
                        任务完成(taskName);

                        return true;
                    }
                }

            }

            return true;
        }

        private bool 退出队伍()
        {
            string taskName = "退出队伍Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(3), "退出队伍超时");

            addlog("-------------开始执行退出队伍-------------");

            addlog($"退出队伍：当前任务队列={model.CurrTaskQueueName?.Name}，超时3分钟");

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                // 退出队伍前先消掉死亡界面：三副本战斗中死亡会盖在最上层，
                // 不先点掉死亡标志会导致下方识别不到"退出队伍"按钮而卡死。
                if (ShiBieCGPUT(new List<string> { "死亡标志" }).Item2)
                {
                    addlog("退出队伍：检测到死亡界面，先执行Click死亡标志");
                    Click死亡标志();
                    // 点掉死亡标志后强制回主界面，确保后续能识别到"退出队伍"按钮
                    BackMain(count: 3);
                }

                addlog("检测提示框");

                var 提示框 = TiQuText("提示框");

                if (提示框.res && 提示框.Text.Contains("捉鬼"))
                    YoloShiBie.Instance.Shibie点击("按钮取消");

                addlog("返回主界面");
                ShiYong();
                BackMain(count: 3);

                addlog("退出队伍：开始调用Quiteam执行退出");

                bool quiteam结果 = Quiteam();
                addlog($"退出队伍：Quiteam返回={quiteam结果}");

                flowControl = QueRen检测到指定目标(quiteam结果, "退出队伍", 0, () =>
                {
                    Set角色任务完成状态(Ptr);
                });

                addlog($"退出队伍：QueRen检测到指定目标返回flowControl={flowControl}");

                if (flowControl == 0)
                {
                    addlog("退出队伍：flowControl==0，退出队伍判定失败，return");
                    return;
                }
            });

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            addlog("-------------退出队伍任务完成-------------");
            addlog($"退出队伍：正常完成，取消超时任务[{taskName}]");

            timeWheel.CancelTask(taskName);

            任务完成(taskName);

            return true;
        }

        private void 宝图任务()
        {
            string taskName = "宝图Timeout";

            bool CanEnd = true;

            if (CanOneAll)
            {
                CanOneAll = false;
                TimeoutDetection(taskName, DateTime.Now.AddMinutes(50), "宝图超时");
                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    if (自动接取任务("宝图"))
                    {
                        //CanEnd = true;
                        //Set角色任务完成状态(Ptr);
                        YoloShiBie.Instance.Dengdai出现按钮标识("听听", count: 20);
                    }

                });
            }


            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                CanEnd = 校验(Ptr, CanEnd, () =>
                {
                    BackMain(count: 2);

                    YoloShiBie.Instance.Dengdai出现按钮标识("取消", count: 1);

                    var res = YoloShiBie.Instance.Dengdai出现按钮标识("宝图", true, 3, new List<string> { "具体任务" });

                    if (res)
                    {
                        // 已出现"宝图"具体任务（任务已接取/激活）：本窗口宝图任务本轮接取已生效，标记对应窗口完成状态并允许结束，
                        // 避免落入"res=true 仅 CanEnd=false"的空转导致任务永不结束。
                        CanEnd = true;
                        Set角色任务完成状态(Ptr);
                    }
                    else
                    {
                        if (自动接取任务("宝图"))
                        {
                            // 接取成功（点击了"参加"）：本窗口宝图任务本轮已接取，标记对应窗口完成状态并允许结束
                            YoloShiBie.Instance.Dengdai出现按钮标识("听听", count: 20);
                            CanEnd = true;
                            Set角色任务完成状态(Ptr);
                        }
                        else
                        {
                            // 接取失败（任务已"完成"/不存在/识别不到）：本窗口本轮已无可接取项，同样标记完成状态并允许结束。
                            // 原逻辑依赖"队友"按钮是否可点来决定是否结束，会导致对应窗口完成状态始终不被置位、
                            // 宝图任务无限循环无法结束，故改为无条件标记完成（"队友"点击保留为最佳努力动作）。
                            YoloShiBie.Instance.Shibie点击(new List<string> { "队友" }, 60, false);
                            CanEnd = true;
                            Set角色任务完成状态(Ptr);
                        }

                    }
                });

            });

            if (!任务完成(taskName, 5))
            {
                (1000 * 60).SleepThread();
            }
            else
                timeWheel.CancelTask(taskName);
        }

        /// <summary>
        /// 置完成前的背包验证：打开背包检测是否还有藏宝图。
        /// 返回 true = 已验证背包无藏宝图（允许置完成）；
        /// 返回 false = 仍有藏宝图（已点击，进入用图流程）或无法验证（背包打不开，如战斗中），调用方不应置完成。
        /// 修复根因：背包从未被打开的窗口永远等不到"使用"按钮，此前会在二段被假完成，导致藏宝图剩余。
        /// </summary>
        private bool 验证背包无藏宝图()
        {
            // 最多两次：先返回主界面，再检测并点击"包裹"打开背包
            for (int 重试 = 0; 重试 < 2; 重试++)
            {
                BackMain(count: 1);

                if (ShibieQR("包裹", "仓库", 3))
                {
                    MouseClike.Instance.ClickMouse(1300, 400, 500, CanClick: false);

                    MouseClike.Instance.WHEELMouse(true, 10);

                    if (model.GetIS时空)
                        MouseClike.Instance.WHEELMouse(true, 10);

                    1000.SleepThread();

                    返回数据 = ShiBieCGPU(new List<string> { "藏宝图" });

                    if (返回数据.Item2)
                    {
                        // 背包里还有藏宝图：点击它打开弹窗，并立即点击"使用"消耗掉
                        // 修复根因（10-23 日志实证）：此前只点图不点"使用"，设想"交由使用流程继续消耗"，
                        // 但下游没有任何一环会点（当天 12 分钟循环、0 次"藏宝图使用"记录，直到任务超时）；
                        // 弹窗随后还会被下一轮 BackMain 关掉，导致图永远用不掉。此处与一段（4171 行）保持同一模式。
                        int index = (返回数据.Item1.Count / 2);
                        MouseClike.Instance.ClickMouse(返回数据.Item1[index].基本数据, 1000);
                        YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);
                        addlog("使用宝图：完成前检测到藏宝图，已点击图并点击使用，本窗体暂不置完成");
                        return false;
                    }

                    // 背包已打开且没有藏宝图：验证通过（成功路径不打日志）
                    return true;
                }

                addlog($"使用宝图：完成前检测第{重试 + 1}次未能打开背包，返回主界面重试");
            }

            // 两次都打不开背包（可能处于战斗/异常界面）：无法验证，不置完成，等下一轮
            addlog("使用宝图：完成前检测未能打开背包，本窗体本轮不置完成");
            return false;
        }

        private void 使用宝图()
        {
            string taskName = "使用藏宝图Timeout";


            bool CanEnd = true;


            if (CanOneAll)
            {
                CanOneAll = false;
                TimeoutDetection(taskName, DateTime.Now.AddMinutes(40), "使用藏宝图超时");
                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    返回数据 = ShiBieCGPU(new List<string> { "队友" });

                    if (!返回数据.Item2)
                    {
                        var 使用弹窗Text = TiQuText("使用弹窗");

                        if (!使用弹窗Text.Text.Contains("宝图"))
                        {
                            ShiYong();

                            BackMain(count: 2);

                            addlog("进入包裹界面");

                            // 最多两次循环检测包裹：每次先返回主界面，检测到包裹就开背包处理并跳出循环
                            bool 包裹已识别 = false;
                            for (int 包裹重试 = 0; 包裹重试 < 2 && !包裹已识别; 包裹重试++)
                            {
                                BackMain(count: 1);

                                if (ShibieQR("包裹", "仓库", 3))
                                {
                                    包裹已识别 = true;
                                    addlog("已进入包裹界面");

                                    MouseClike.Instance.ClickMouse(1300, 400, 500, CanClick: false);

                                    MouseClike.Instance.WHEELMouse(true, 10);

                                    if (model.GetIS时空)
                                        MouseClike.Instance.WHEELMouse(true, 10);

                                    1000.SleepThread();
                                    for (int i = 0; i < 3; i++)
                                    {
                                        返回数据 = ShiBieCGPU(new List<string> { "藏宝图" });

                                        addlog("识别藏宝图");

                                        300.SleepThread();

                                        bool IS藏宝图 = false;

                                        var 物品名称 = ShiBieCGPU(new List<string> { "物品名称" });
                                        if (物品名称.Item2 && 物品名称.Item1.Count >= 2)
                                        {
                                            var rt0 = YoloShiBie.Instance.ShieBieText(物品名称.Item1[0]);

                                            IS藏宝图 = rt0.text.Contains("宝图");
                                        }


                                        if (返回数据.Item2 && IS藏宝图)
                                        {
                                            int index = (返回数据.Item1.Count / 2);
                                            MouseClike.Instance.ClickMouse(返回数据.Item1[index].基本数据, 1000);
                                            YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);

                                            // 打开背包后检测到藏宝图，置本窗体完成状态，避免任务无法结束
                                            Set角色任务完成状态(Ptr);
                                            break;
                                        }
                                        else
                                        {
                                            if (i == 2)
                                            {
                                                BackMain(count: 1);
                                                CanEnd = true;
                                                Set角色任务完成状态(Ptr);
                                            }
                                            else
                                            {
                                                MouseClike.Instance.ClickMouse(1200, 600, 200, 1);
                                                MouseClike.Instance.ClickMouse(1200, 388, 200, 2);

                                                800.SleepThread();
                                            }

                                        }
                                    }

                                    addlog("进入包裹界面点击藏宝图结束");
                                }
                                else
                                {
                                    addlog($"使用宝图：第{包裹重试 + 1}次未检测到包裹，返回主界面重试");
                                }
                            }

                        }
                        else
                        {
                            // 静默跳过点②：已有藏宝图弹窗，无需再开背包，交由二段使用流程继续消耗
                            addlog("使用宝图：使用弹窗文字含“宝图”，本窗体跳过开背包");
                        }
                    }
                    else
                    {
                        // 静默跳过点①：战斗/竞技状态下不开背包；转由二段“完成前验证背包”兜底，避免假完成
                        addlog("使用宝图：检测到队友（战斗/竞技状态），本窗体跳过开背包");
                    }

                });
            }

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                if (YoloShiBie.Instance.Dengdai出现按钮标识("使用", false, 1))
                    Set角色任务完成状态(Ptr, false);

                CanEnd = 校验(Ptr, CanEnd, () =>
                {

                    返回数据 = ShiBieCGPU(new List<string> { "功能活动" });
                    if (返回数据.Item2)
                    {
                        int count = model.角色任务完成状态.Where(W => W.Status).Count();

                        int counts = count > 4 ? 30 : 3;

                        if (!YoloShiBie.Instance.Dengdai出现按钮标识("使用", false, count: counts))
                        {
                            BackMain();

                            // 置完成前必须验证背包：确认背包里没有藏宝图，否则点击藏宝图继续使用。
                            // 修复根因：背包从未被打开的窗口永远等不到"使用"按钮，此前会在此处被假完成。
                            if (验证背包无藏宝图())
                            {
                                CanEnd = true;
                                Set角色任务完成状态(Ptr);
                            }
                            else
                            {
                                // 仍有藏宝图（已点击）或背包打不开（如战斗中）：本窗体本轮不置完成，下一轮继续
                                CanEnd = false;
                            }
                        }
                        else
                        {
                            ShiYong();
                            CanEnd = false;
                        }
                    }
                    else
                    {
                        BackMain(count: 1);

                        // 找不到功能活动：先检测是否有折叠（活动面板可能被收起），有则展开
                        if (YoloShiBie.Instance.Shibie点击("折叠", 1, CanClick: false))
                        {
                            addlog("使用宝图：检测到折叠，展开活动面板后重试");
                            YoloShiBie.Instance.Shibie点击("折叠", 1, true);
                        }

                        // 再次检测是否有功能活动
                        返回数据 = ShiBieCGPU(new List<string> { "功能活动" });
                        if (!返回数据.Item2)
                        {
                            // 仍找不到功能活动，检测是否有包裹
                            返回数据 = ShiBieCGPU(new List<string> { "包裹" });
                            if (返回数据.Item2)
                            {
                                // 同样先验证背包：看到"包裹"按钮不等于没有藏宝图
                                if (验证背包无藏宝图())
                                {
                                    addlog("使用宝图：找不到功能活动但检测到包裹，验证背包无藏宝图后置本窗体完成状态");
                                    Set角色任务完成状态(Ptr);
                                    CanEnd = true;
                                }
                                else
                                {
                                    CanEnd = false;
                                }
                            }
                        }
                    }
                });

            });

            // ===== 完成确认：全部窗体完成后，需连续多轮（每轮间隔30秒）均确认完成，才判定任务完成 =====
            int 窗体总数 = model.角色任务完成状态.Count;
            int 需完成数 = Math.Min(5, 窗体总数);   // 与 任务完成(taskName, 5) 的判定阈值保持一致
            int 已完成数 = model.角色任务完成状态.Count(W => W.Status);
            bool 本轮全部完成 = 窗体总数 > 0 && 已完成数 >= 需完成数;

            if (!本轮全部完成)
            {
                // 未全部完成分两种情况，处理方式不同：
                // ① 重新检测进行中（上一轮确认后清空了状态，窗体正逐个重新开背包验证）——
                //    这是预期内的瞬时状态，必须保持已累计轮数，否则每轮重检都会把轮数清零，永远无法累计到上限；
                // ② 重新检测持续超时（真有窗体卡住，如战斗中打不开背包）——才作废累计、重新开始。
                if (_使用宝图完成确认轮数 > 0)
                {
                    bool 重检进行中 = _使用宝图重检开始时间 != DateTime.MinValue;
                    bool 重检超时 = 重检进行中 &&
                        (DateTime.Now - _使用宝图重检开始时间).TotalSeconds > 使用宝图重检超时秒;

                    if (!重检进行中 || 重检超时)
                    {
                        addlog($"使用宝图：完成确认中断（本轮 {已完成数}/{需完成数} 未全部完成{(重检超时 ? $"，重新检测超过{使用宝图重检超时秒}秒" : "")}），确认轮数清零重新累计");
                        _使用宝图完成确认轮数 = 0;
                        _使用宝图上次确认时间 = DateTime.MinValue;
                        _使用宝图重检开始时间 = DateTime.MinValue;
                    }
                    // 重检进行中：不清零，等待本轮重新检测完成
                }
                return;
            }

            // 本轮全部完成：需距上次确认满 30 秒才计入新一轮（主循环每 2 秒一跳，此处做间隔节流）
            if (_使用宝图上次确认时间 != DateTime.MinValue &&
                (DateTime.Now - _使用宝图上次确认时间).TotalSeconds < 使用宝图完成确认间隔秒)
                return;

            _使用宝图完成确认轮数++;
            _使用宝图上次确认时间 = DateTime.Now;
            addlog($"使用宝图：完成确认第{_使用宝图完成确认轮数}/{使用宝图完成确认轮数上限}轮（{已完成数}/{需完成数} 全部完成）");

            if (_使用宝图完成确认轮数 < 使用宝图完成确认轮数上限)
            {
                // 清空各窗体完成状态，强制下一轮重新扫描校验；
                // 注：不用 Reset角色任务完成状态()，因为它会把 CanOneAll 置 true 导致首段（开包裹找藏宝图）被重复执行。
                for (int i = 0; i < model.角色任务完成状态.Count; i++)
                    model.角色任务完成状态[i].Status = false;

                // 标记重新检测开始时间：此后出现的「未全部完成」视为重检进行中，不清零已累计轮数
                _使用宝图重检开始时间 = DateTime.Now;

                addlog($"使用宝图：等待{使用宝图完成确认间隔秒}秒后进行下一轮完成确认");
                return;
            }

            addlog($"使用宝图：连续{使用宝图完成确认轮数上限}轮全部窗体均确认完成，判定任务完成");

            _使用宝图完成确认轮数 = 0;
            _使用宝图上次确认时间 = DateTime.MinValue;
            _使用宝图重检开始时间 = DateTime.MinValue;

            if (任务完成(taskName, 5))
            {
                timeWheel.CancelTask(taskName);
            }
        }

        private void 秘境降妖()
        {
            string taskName = "秘境降妖Timeout";

            if (CanOneAll)
            {
                CanOneAll = false;
                addlog("首次接取任务，进入秘境降妖");
                TimeoutDetection(taskName, DateTime.Now.AddMinutes(30), "秘境降妖超时");

                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    addlog($"{Ptr}，自动接取任务进入秘境降妖");

                    // 需要自动接取 任务
                    if (自动接取任务("秘境降妖"))
                    {
                        500.SleepThread();

                        QueRen检测到指定目标(YoloShiBie.Instance.Dengdai出现按钮标识(falgs: new List<string> { "秘境", "降妖" }), "进入秘境降妖按钮", Ptr, () =>
                        {
                            addlog($"{Ptr}，进入按钮");

                            YoloShiBie.Instance.Dengdai出现按钮标识("进入", count: 3);

                            addlog($"{Ptr}，点击确认按钮");

                            QueRen();

                            addlog($"{Ptr}，点击继续按钮");

                            YoloShiBie.Instance.Dengdai出现按钮标识("继续", count: 3);

                            addlog($"{Ptr}，点击具体任务");
                            YoloShiBie.Instance.Dengdai出现按钮标识("秘境降妖", count: 5, BiaoQian: new List<string> { "具体任务" });

                            addlog($"{Ptr}，首次接取任务，操作完成");

                        });
                    }
                });
            }
            else
            {

                bool CanEnd = true;
                int Count = 0;
                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    CanEnd = 校验(Ptr, CanEnd, () =>
                    {
                        返回数据 = ShiBieCGPU(new List<string> { "队友" });
                        addlog($"队友:{返回数据.Item2}");
                        if (!返回数据.Item2)
                        {
                            bool res = false;
                            int resCount = 0;
                            if (!YoloShiBie.Instance.Shibie点击("死亡标志"))
                            {
                                addlog($"不存在死亡标志");

                                for (int i = 0; i < 10; i++)
                                {
                                    var 具体任务 = TiQu数字(new List<string> { "具体任务" });

                                    addlog($"具体任务.res{具体任务.res} && 具体任务.Nums < 16{具体任务.Nums}");

                                    if (具体任务.res && 具体任务.Nums < 16)
                                    {
                                        res = false;

                                        if (!YoloShiBie.Instance.Dengdai出现按钮标识("进入", count: 3))
                                        {
                                            YoloShiBie.Instance.Dengdai出现按钮标识("秘境降妖", true, 3, BiaoQian: new List<string> { "具体任务" });
                                            YoloShiBie.Instance.Dengdai出现按钮标识("进入", count: 3);
                                        }

                                        break;
                                    }
                                    else
                                    {
                                        res = YoloShiBie.Instance.Dengdai出现按钮标识("秘境降妖", false, 3, BiaoQian: new List<string> { "具体任务" });
                                        if (!res)
                                        {
                                            BackMain();
                                            break;
                                        }
                                        else
                                            resCount++;
                                    }

                                }

                            }
                            else
                            {
                                res = true;
                                resCount = 10;
                            }

                            addlog($"resCount{resCount}");

                            if (resCount < 5)
                            {
                                res = false;
                            }

                            if (res)
                            {
                                CanEnd = true;
                                Set角色任务完成状态(Ptr);
                                Count++;
                            }
                            else
                            {
                                CanEnd = false;
                            }
                        }
                    });


                });

                if (任务完成(taskName, 5))
                {
                    ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                    {
                        MouseClike.Instance.ClickMouse(1200, 180);

                        YoloShiBie.Instance.Shibie点击(new List<string> { "任务提示信息" }, 3);

                        while (true)
                        {
                            YoloShiBie.Instance.Shibie点击("死亡标志");

                            BackMain();

                            if (YoloShiBie.Instance.Dengdai出现按钮标识("离开", count: 3))
                                break;
                        }

                        //YoloShiBie.Instance.Dengdai出现按钮标识("离开", count: 3);

                    });
                    model.AllTasks = new System.Collections.ObjectModel.ObservableCollection<OneTimeActionInfo>(timeWheel.GetTasks());

                    timeWheel.CancelTask(taskName);
                }
            }

        }

        #region 答题
        private void 三界奇缘(string type = "三界奇缘")
        {
            string taskName = $"{type}Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(30), $"{type}超时");

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                校验(Ptr, true, () =>
                {
                    if (!自动接取任务(type, false))
                    {
                        Set角色任务完成状态(Ptr);
                    }
                    else
                    {
                        500.SleepThread();

                        // 点击"参加"后校验是否真正进入答题界面（检测"题目"标签）。
                        // 防止误点相邻任务按钮后进入错误界面，却盲目继续答题导致死循环。
                        bool 进入答题界面 = false;
                        for (int 校验 = 0; 校验 < 5; 校验++)
                        {
                            var flowControl0 = Return_Fun();
                            if (flowControl0 == 0) return;

                            关闭活动提示();
                            var 校验数据 = ShiBieCGPU(new List<string> { "题目" });
                            if (校验数据.Item2)
                            {
                                进入答题界面 = true;
                                break;
                            }
                            800.SleepThread();
                        }

                        if (!进入答题界面)
                        {
                            // 未进入答题界面：回主界面后重试一次接取，仍失败则判定完成
                            addlog($"【{type}】点击参加后未检测到答题界面，回主界面重试接取");
                            BackMain(count: 3);
                            关闭活动提示();
                            if (!自动接取任务(type, false))
                            {
                                Set角色任务完成状态(Ptr);
                                return;
                            }
                            500.SleepThread();
                        }

                        int index = 0;
                        while (true)
                        {
                            index++;
                            this.addlog($"进入答题{index}");
                            string str = string.Empty;
                            关闭活动提示();
                            ShiYong();

                            var 返回数据 = ShiBieCGPU(new List<string> { "题目" });

                            var flowControl = Return_Fun();

                            if (flowControl == 0)
                                return;

                            if (返回数据.Item2)
                            {
                                this.addlog("存在题目");
                                100.SleepThread();
                                var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[0]);

                                if (rt.res)
                                {
                                    string Topic = rt.text;
                                    var match = ExtractQuestion(Topic);

                                    if (match.Success)
                                    {
                                        Topic = match.Value;
                                    }
                                    List<question_bank> results = QueryTopic(Topic);

                                    str = $"题目:{rt.text}。";

                                    this.addlog(str);

                                    var 答案 = ShiBieCGPU(new List<string> { "答案" });

                                    if (答案.Item2)
                                    {
                                        List<string> list = new List<string>();

                                        yolo数据 Existyolo = null;

                                        for (int i = 0; i < 答案.Item1.Count; i++)
                                        {
                                            flowControl = Return_Fun();

                                            if (flowControl == 0)
                                                return;

                                            rt = YoloShiBie.Instance.ShieBieText(答案.Item1[i]);

                                            if (rt.res)
                                            {
                                                if (results.Any())
                                                {
                                                    foreach (var item in results)
                                                    {
                                                        if (item.Answer.Contains(rt.text))
                                                        {
                                                            Existyolo = 答案.Item1[i];
                                                            break;
                                                        }
                                                    }
                                                }

                                                list.Add(rt.text);
                                            }
                                        }


                                        // 检查结果
                                        if (Existyolo != null)
                                        {
                                            MouseClike.Instance.ClickMouse(Existyolo.基本数据, 100);
                                        }
                                        else
                                        {

                                            string result = string.Join("、", list);
                                            str += $"请在下列答案选择一个:{result}";

                                            this.addlog(str);

                                            Random random = new Random();

                                            // 生成 0 到 Int32.MaxValue 之间的随机整数
                                            int randomInt = random.Next();

                                            // 生成 0 到 99 之间的随机整数
                                            int randomInRange = random.Next(list.Count - 1);

                                            flowControl = Return_Fun();

                                            if (flowControl == 0)
                                                return;
                                            this.addlog("点击答案");

                                            MouseClike.Instance.ClickMouse(答案.Item1[randomInRange].基本数据, 100);

                                        }


                                        for (int i1 = 0; i1 < 5; i1++)
                                        {
                                            flowControl = Return_Fun();

                                            if (flowControl == 0)
                                                return;
                                            //string Path = AppDomain.CurrentDomain.BaseDirectory + "pic";
                                            //YoloShiBie.Instance.CaptureScreenToMat(APPData.Instance.MainRectangle, $"{Path}\\答案{DateTime.Now.ToYYYYMMddHHmmss()}.png");

                                            var 返回数据1 = ShiBieCGPU(new List<string> { "正确答案" }, false);
                                            if (返回数据1.Item2)
                                            {
                                                System.Drawing.Rectangle 矩形1 = new System.Drawing.Rectangle(
                                                    (int)返回数据1.Item1[0].基本数据[0], (int)返回数据1.Item1[0].基本数据[1],
                                                    (int)返回数据1.Item1[0].基本数据[2], (int)返回数据1.Item1[0].基本数据[3]);

                                                for (int i = 0; i < 答案.Item1.Count; i++)
                                                {
                                                    flowControl = Return_Fun();

                                                    if (flowControl == 0)
                                                        return;
                                                    System.Drawing.Rectangle 矩形2 = new System.Drawing.Rectangle(
                                                        (int)答案.Item1[i].基本数据[0], (int)答案.Item1[i].基本数据[1],
                                                        (int)答案.Item1[i].基本数据[2], (int)答案.Item1[i].基本数据[3]);

                                                    if (矩形1.Contains(矩形2) || 矩形2.Contains(矩形1))
                                                    {
                                                        AddTopicIfNotExists(Topic, list[i]);
                                                    }
                                                }

                                                break;
                                            }

                                            100.SleepThread();
                                        }
                                    }

                                    if (答题完成())
                                    {
                                        break;
                                    }
                                    else
                                    {
                                        if (!答案.Item2)
                                        {
                                            this.addlog("答案识别失败,切答题并未完成");
                                            BackMain(count: 3);
                                        }
                                    }
                                }
                                else
                                {
                                    this.addlog("题目文字提取失败");
                                    BackMain(count: 3);
                                }

                            }
                            else
                            {
                                // 识别不到题目：先等待重试（题目界面切换/加载有延迟），
                                // 确认仍在答题界面后再继续，而不是立刻重新接取（会中断答题）。
                                bool 重试识别到题目 = false;
                                for (int 重试 = 0; 重试 < 4; 重试++)
                                {
                                    800.SleepThread();
                                    var flowControl2 = Return_Fun();
                                    if (flowControl2 == 0) return;

                                    var 重试数据 = ShiBieCGPU(new List<string> { "题目" });
                                    if (重试数据.Item2)
                                    {
                                        重试识别到题目 = true;
                                        break;
                                    }
                                }

                                if (重试识别到题目)
                                    continue;   // 题目再次出现，继续答题

                                // 重试后仍无题目：先确认是否已答完
                                if (答题完成())
                                    break;

                                // 确认已不在答题界面，才回主界面重新接取
                                addlog($"【{type}】答题循环识别不到题目且重试无果，回主界面重新接取");
                                BackMain(count: 3);
                                if (!自动接取任务(type, false))
                                {
                                    Set角色任务完成状态(Ptr);
                                    break;
                                }
                                500.SleepThread();
                            }
                        }

                        Set角色任务完成状态(Ptr);
                    }
                });

            });

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return;

            if (任务完成(taskName))
            {
                timeWheel.CancelTask(taskName);
            }
        }

        private bool 答题完成()
        {
            var 完成 = ShiBieCGPU(new List<string> { "题目" });

            //TODO 已完成所有题目
            if (完成.Item2)
            {
                var rt = YoloShiBie.Instance.ShieBieText(完成.Item1[0]);

                if (rt.res && rt.text.Contains("完成所有"))
                {
                    this.addlog("完成所有");

                    var 返回数据 = ShiBieCGPU(new List<string> { "奖励" });

                    if (返回数据.Item2)
                        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                    else
                    {
                        this.Dispatcher.Invoke(() =>
                        {
                            Screenbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                        });
                    }
                    BackMain();

                    return true;
                }
            }

            return false;
        }

        private void 答题Async(string type)
        {
            string taskName = $"{type}Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(30), $"{type}超时");
            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                校验(Ptr, true, () =>
                {
                    bool CanEnd = false;

                    if (!自动接取任务(type, false))
                    {
                        Set角色任务完成状态(Ptr);

                        CanEnd = true;
                    }
                    500.SleepThread();

                    string Last题目 = "";

                    for (int im = 0; im < 20; im++)
                    {
                        this.addlog("进入答题");
                        string str = string.Empty;

                        关闭活动提示();

                        var flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;

                        500.SleepThread();

                        返回数据 = ShiBieCGPU(new List<string> { "题目" }, 置信度: 0.3f);
                        if (返回数据.Item2)
                        {
                            this.addlog("存在题目");

                            var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[0]);

                            if (rt.res)
                            {
                                string Topic = rt.text;

                                var match = ExtractQuestion(Topic);

                                if (match.Success)
                                {
                                    Topic = match.Value;
                                }

                                List<question_bank> results = QueryTopic(Topic);

                                str = $"{rt.text}。";

                                var 答案 = ShiBieCGPU(new List<string> { "答案" });

                                if (答案.Item2 && 答案.Item1.Count >= 2)
                                {
                                    List<string> list = new List<string>();
                                    yolo数据 Existyolo = null;

                                    for (int i = 0; i < 答案.Item1.Count; i++)
                                    {
                                        flowControl = Return_Fun();

                                        if (flowControl == 0)
                                            return;
                                        rt = YoloShiBie.Instance.ShieBieText(答案.Item1[i]);

                                        if (rt.res)
                                        {
                                            if (results.Any())
                                            {
                                                foreach (var item in results)
                                                {
                                                    if (item.Answer.Contains(rt.text))
                                                    {
                                                        Existyolo = 答案.Item1[i];
                                                        break;
                                                    }
                                                }
                                            }
                                            list.Add(rt.text);
                                        }
                                    }

                                    if (Topic != Last题目)
                                    {
                                        Last题目 = Topic;

                                        // 检查结果
                                        if (Existyolo != null)
                                        {
                                            MouseClike.Instance.ClickMouse(Existyolo.基本数据, 200);
                                        }
                                        else
                                        {
                                            string result = string.Join("、", list);
                                            str += $"请在下列答案选择一个:{result}";

                                            this.addlog(str);

                                            var res = SCNetDeepSeekService.TestMethod1(str);

                                            if (string.IsNullOrWhiteSpace(res))
                                            {

                                                Random random = new Random();

                                                // 生成 0 到 Int32.MaxValue 之间的随机整数
                                                int randomInt = random.Next();

                                                // 生成 0 到 99 之间的随机整数
                                                int randomInRange = random.Next(list.Count - 1);

                                                flowControl = Return_Fun();

                                                if (flowControl == 0)
                                                    return;
                                                this.addlog("点击答案");

                                                MouseClike.Instance.ClickMouse(答案.Item1[randomInRange].基本数据, 100);
                                            }

                                            this.addlog(res);

                                            res = res.Replace("A", "");
                                            res = res.Replace("B", "");
                                            res = res.Replace("C", "");
                                            res = res.Replace("D", "");

                                            for (int i = 0; i < list.Count; i++)
                                            {
                                                flowControl = Return_Fun();

                                                if (flowControl == 0)
                                                    return;
                                                if (res.Contains(list[i]) || list[i].Contains(res))
                                                {
                                                    this.addlog("点击答案");

                                                    MouseClike.Instance.ClickMouse(答案.Item1[i].基本数据, 1000);

                                                    //ScreenButton_Click(null, null);

                                                    //MouseClike.Instance.ClickMouse(100, 100, CanClick: false);

                                                    break;
                                                }
                                            }
                                        }



                                        for (int i1 = 0; i1 < 5; i1++)
                                        {
                                            flowControl = Return_Fun();

                                            if (flowControl == 0)
                                                return;
                                            var 返回数据1 = ShiBieCGPU(new List<string> { "正确答案" });
                                            if (返回数据1.Item2)
                                            {
                                                System.Drawing.Rectangle 矩形1 = new System.Drawing.Rectangle(
                                                    (int)返回数据1.Item1[0].基本数据[0], (int)返回数据1.Item1[0].基本数据[1],
                                                    (int)返回数据1.Item1[0].基本数据[2], (int)返回数据1.Item1[0].基本数据[3]);

                                                for (int i2 = 0; i2 < 答案.Item1.Count; i2++)
                                                {
                                                    flowControl = Return_Fun();

                                                    if (flowControl == 0)
                                                        return;
                                                    System.Drawing.Rectangle 矩形2 = new System.Drawing.Rectangle(
                                                        (int)答案.Item1[i2].基本数据[0], (int)答案.Item1[i2].基本数据[1],
                                                        (int)答案.Item1[i2].基本数据[2], (int)答案.Item1[i2].基本数据[3]);

                                                    if (矩形1.Contains(矩形2))
                                                    {
                                                        var res = list[i2];
                                                        res = res.Replace("A", "");
                                                        res = res.Replace("B", "");
                                                        res = res.Replace("C", "");
                                                        res = res.Replace("D", "");

                                                        AddTopicIfNotExists(Topic, res);

                                                        addlog($"答案检测！！题目：{Topic}，答案：{res}");
                                                    }
                                                }

                                                break;
                                            }

                                            100.SleepThread();
                                        }

                                    }
                                    else
                                        MouseClike.Instance.ClickMouse(答案.Item1[0].基本数据, 1000);



                                    var 完成 = ShiBieCGPU(new List<string> { "题目" });

                                    //TODO 已完成所有题目
                                    if (完成.Item2)
                                    {
                                        rt = YoloShiBie.Instance.ShieBieText(完成.Item1[0]);

                                        if (rt.res && (rt.text.Contains("完成所有") || rt.text.Contains("每周六")))
                                        {
                                            this.addlog("完成所有");

                                            返回数据 = ShiBieCGPU(new List<string> { "奖励" });

                                            if (返回数据.Item2)
                                                MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                                            BackMain();
                                            CanEnd = true;
                                        }
                                    }
                                }
                                else
                                {
                                    if (答题完成(im, ref CanEnd, type))
                                    {
                                        break;
                                    }
                                }
                            }

                        }
                        else
                        {
                            if (答题完成(im, ref CanEnd, type))
                            {
                                break;
                            }
                        }


                        if (CanEnd)
                        {
                            break;
                        }
                    }

                    Set角色任务完成状态(Ptr);
                });

            });
            任务完成(taskName);
        }

        private bool 答题完成(int im, ref bool CanEnd, string type)
        {
            if (im >= 8)
            {
                this.addlog("完成所有");

                返回数据 = ShiBieCGPU(new List<string> { "奖励" });

                if (返回数据.Item2)
                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                BackMain();
                CanEnd = true;
                return true;
            }
            else
            {
                if (!自动接取任务(type, false))
                {
                    CanEnd = true;
                }

                return false;
            }
        }
        public (bool Success, string Value) ExtractQuestion(string topic)
        {
            // 预处理：规范问号并去除两端空格
            string normalized = topic.Trim()
                .Replace("？？", "?")
                .Replace("？？", "?");

            // 五级匹配策略
            Match match = Regex.Match(normalized,
                // 1. 题号格式：第X题：内容？
                @"(?:第\d+题[:：]\s*)([^？?]+\??)|" +

                // 2. 标准格式：：内容？
                @"(?:[:：]\s*)([^？?]+\??)|" +

                // 3. 无前缀问题：内容？
                @"(^[^：？?]+[？?])|" +

                // 4. 括号或结束前的内容
                @"(.+?)(?=[(（]|$)|" +

                // 5. 保底：整个字符串
                @"(.*)");

            // 提取最优先的有效匹配组
            string result = "";
            if (match.Groups[1].Success)
                result = match.Groups[1].Value;
            else if (match.Groups[2].Success)
                result = match.Groups[2].Value;
            else if (match.Groups[3].Success)
                result = match.Groups[3].Value;
            else if (match.Groups[4].Success)
                result = match.Groups[4].Value;
            else
                result = match.Groups[5].Value;

            // 清理结尾的标点
            result = Regex.Replace(result, @"[？?）)\s]+$", "").Trim();

            return (true, result);
        }

        public List<question_bank> QueryTopic(string topic)
        {
            var results = new List<question_bank>();
            if (!_dbAvailable)
                return results;

            topic = ExtractQuestion(topic).Value;

            try
            {
                using var connection = new SqliteConnection(本地题库连接串);
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT Id, Topic, Answer FROM question_bank WHERE Topic LIKE @TopicPattern";
                command.Parameters.AddWithValue("@TopicPattern", $"%{topic}%");
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    results.Add(new question_bank
                    {
                        Id = reader.GetInt32(0),
                        Topic = reader.GetString(1),
                        Answer = reader.GetString(2),
                    });
                }
            }
            catch (SqliteException ex)
            {
                addlog($"本地题库查询失败：{ex.Message}");
            }

            return results;
        }

        public List<Setting> QuerySetting()
        {
            var results = new List<Setting>();
            if (!_dbAvailable)
                return results;

            try
            {
                using var connection = new SqliteConnection(本地题库连接串);
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT Name, Value, Note FROM Setting";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    results.Add(new Setting
                    {
                        Name = reader.IsDBNull(0) ? string.Empty : reader.GetString(0),
                        Value = reader.IsDBNull(1) ? string.Empty : reader.GetString(1),
                        Note = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                    });
                }
            }
            catch (SqliteException ex)
            {
                addlog($"本地物品规则读取失败：{ex.Message}");
            }

            return results;
        }

        /// <summary>
        /// 检查Topic是否存在，不存在则添加
        /// </summary>
        public void AddTopicIfNotExists(string Topic, string Answer)
        {
            if (!_dbAvailable)
                return;

            Topic = ExtractQuestion(Topic).Value;

            List<question_bank> results = QueryTopic(Topic);

            // 检查结果
            if (results.Any())
            {
                UPDATEQuestion_bank(Answer, results);
            }
            else
            {
                INSERTQuestion_bank(Topic, Answer);
            }
        }

        private void INSERTQuestion_bank(string Topic, string Answer)
        {
            if (!_dbAvailable)
                return;

            try
            {
                using var connection = new SqliteConnection(本地题库连接串);
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "INSERT INTO question_bank (Topic, Answer) VALUES (@Topic, @Answer)";
                command.Parameters.AddWithValue("@Topic", Topic);
                command.Parameters.AddWithValue("@Answer", Answer);
                var res = command.ExecuteNonQuery();
                if (res > 0)
                    addlog($"已添加新Topic: {Topic}");
                else
                    addlog($"添加失败Topic: {Topic}");
            }
            catch (SqliteException ex)
            {
                addlog($"本地题库写入失败：{ex.Message}");
            }
        }

        private void UPDATEQuestion_bank(string Answer, List<question_bank> results)
        {
            var firstMatch = results.First();

            if (!firstMatch.Answer.Contains(Answer))
            {
                try
                {
                    using var connection = new SqliteConnection(本地题库连接串);
                    connection.Open();
                    using var command = connection.CreateCommand();
                    command.CommandText = "UPDATE question_bank SET Answer = @Answer WHERE Id = @Id";
                    command.Parameters.AddWithValue("@Answer", $"{firstMatch.Answer},{Answer}");
                    command.Parameters.AddWithValue("@Id", firstMatch.Id);
                    var res = command.ExecuteNonQuery();

                    if (res > 0)
                        addlog($"已更新Topic: {firstMatch.Answer},{Answer}");
                    else
                        addlog($"更新失败Topic: {firstMatch.Answer},{Answer}");
                }
                catch (SqliteException ex)
                {
                    addlog($"本地题库更新失败：{ex.Message}");
                }
            }

        }

        #endregion

        private void 趣闻鉴赏()
        {
            string taskName = $"趣味鉴赏Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(25), $"趣味鉴赏超时");

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                bool CanEnd = false;

                if (!自动接取任务("趣闻鉴赏"))
                {
                    CanEnd = true;
                }

                int ClickCount = 0;

                while (!CanEnd)
                {
                    if (!YoloShiBie.Instance.Shibie点击("人物", 1, false))
                        BackMain();

                    YoloShiBie.Instance.Dengdai出现按钮标识("拒绝", count: 3);

                    var flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;

                    this.addlog("趣味鉴赏");

                    100.SleepThread();

                    返回数据 = ShiBieCGPU(new List<string> { "未点赞" }, 置信度: 0.8f);

                    if (返回数据.Item2)
                    {
                        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                        ClickCount++;
                    }
                    else
                    {
                        if (!YoloShiBie.Instance.Shibie点击("人物", 1, false))
                        {
                            BackMain();
                            ClickCount--;
                        }

                        MouseClike.Instance.ClickMouse(680, 800, 200, 1);
                        MouseClike.Instance.ClickMouse(680, 500, 200, 2);
                        100.SleepThread();
                    }

                    if (ClickCount >= 5)
                    {
                        if (!YoloShiBie.Instance.Shibie点击("人物", 1, false))
                            BackMain();

                        CanEnd = false;

                        break;
                    }


                }

                if (!YoloShiBie.Instance.Shibie点击("人物", 1, false))
                    BackMain();

            });


            var flowControl = Return_Fun();

            if (flowControl == 0)
                return;

            任务完成(taskName);
        }

        #region 运镖任务

        /// <summary>
        /// 执行运镖日常任务。
        /// </summary>
        private void 押镖()
        {
            string taskName = $"运镖Timeout";

            if (CanOneAll)
            {
                InitializeEscortTask(taskName);
            }


            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                校验(Ptr, true, () =>
                {
                    ExecuteEscortForWindow(Ptr);
                });
            });

            if (任务完成(taskName, 5))
            {
                timeWheel.CancelTask(taskName);
            }
        }

        /// <summary>
        /// 初始化运镖任务：设置超时检测、重置高级押镖状态、并为每个窗口首次接取任务。
        /// </summary>
        private void InitializeEscortTask(string taskName)
        {
            CanOneAll = false;
            TimeoutDetection(taskName, DateTime.Now.AddMinutes(50), $"运镖超时");

            if (model.GJ押镖)
            {
                foreach (var item in 副本满对)
                {
                    副本满对[item.Key] = true;
                }
            }

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                AcceptInitialEscortTask(Ptr);
            });
        }

        /// <summary>
        /// 首次进入运镖界面，尝试接取并选择押镖类型。
        /// </summary>
        private void AcceptInitialEscortTask(nint ptr)
        {
            BackMain(count: 1, CanClick任务提示信息: false);

            返回数据 = ShiBieCGPU(new List<string> { "功能活动" });
            if (!返回数据.Item2)
                return;

            Quiteam();
            // 若当日运镖已是 3/3（已完成），直接标记完成，避免整体押镖永远收不了尾
            if (运镖日常是否已完成())
            {
                Set角色任务完成状态(ptr);
                addlog("首次进入即检测到运镖当日已完成(3/3)，标记窗口押镖完成");
                return;
            }
            if (!自动接取任务(new List<string> { "运镖", "运", "镖" }))
            {
                // 接取失败不标记完成，留待下轮重试，避免窗口被永久丢弃（与 HYZ<50 分支保持一致）
                addlog("首次接取运镖失败，暂不标记完成，下轮重试");
                return;
            }
            var T角色任务完成状态 = Get角色任务完成状态(ptr);
            if (T角色任务完成状态.HYZ < 50)
            {
                // Set角色任务完成状态(ptr);
                return;
            }

            var 镖局运镖 = ShiBieCGPU(new List<string> { "镖局运镖" });
            if (镖局运镖.Item2)
            {
                addlog("存在镖局运镖");
                var 按钮识别 = ShiBieCGPU(new List<string> { "按钮" }, IsDraw: false, 区域识别: 镖局运镖.Item1[0].基本数据);
                if (按钮识别.Item2)
                {
                    addlog("点击镖局运镖按钮");
                    MouseClike.Instance.ClickMouse(按钮识别.Item1[0].基本数据, 500);
                    QueRen();
                }
            }

            string escortType = model.GJ押镖 ? "高级" : "普通";
            YoloShiBie.Instance.Dengdai出现按钮标识(escortType, count: 3);

            500.SleepThread();

            if (Shibie对比Text(new List<string>() { "提示框" }, "消费确认").res)
            {
                Set角色任务完成状态(ptr);
                BackMain();
            }

            QueRen();
        }

        /// <summary>
        /// 对单个窗口执行一轮运镖检测与操作。
        /// 返回 true 表示该窗口本轮已无需继续处理；false 表示仍需轮询。
        /// </summary>
        private bool ExecuteEscortForWindow(nint ptr)
        {
            BackMain(count: 2, CanClick任务提示信息: false);

            返回数据 = ShiBieCGPU(new List<string> { "功能活动" });
            if (!返回数据.Item2)
                return false;

            // 若当日运镖已是 3/3（已完成），直接标记完成，避免整体押镖永远收不了尾
            if (运镖日常是否已完成())
            {
                Set角色任务完成状态(ptr);
                addlog("轮询检测到运镖当日已完成(3/3)，标记窗口押镖完成");
                return true;
            }

            string escortType = (model.GJ押镖 && 副本满对[ptr]) ? "高级" : "普通";

            // 若押镖类型按钮已出现，说明当前可直接处理完成状态
            if (YoloShiBie.Instance.Dengdai出现按钮标识(escortType, count: 3))
            {
                return HandleEscortCompletion(ptr);
            }

            // 按钮未出现，尝试自动接取任务
            if (!自动接取任务("运镖"))
            {
                // 接取失败不标记完成，返回 false 表示该窗口本轮仍需继续处理，下轮重试（避免窗口被永久丢弃）
                addlog("轮询接取运镖失败，暂不标记完成，下轮重试");
                return false;
            }

            // 接取成功后再次尝试选择押镖类型
            return TrySelectEscortTypeAndConfirm(ptr, escortType);
        }

        /// <summary>
        /// 判断当日运镖是否已全部完成——只以游戏给出的【"完成"标签】这一权威信号判定，
        /// 不再解析会变化的"参加次数X/Y"数字（3/3 只是基础，分母可能随活动/事件增量变化，
        /// 解析数字既脆弱又易误判）。
        /// 逻辑：扫描活动列表（含翻页）里所有"运镖"条目，仅当【每条】运镖条目区域内都
        /// 检测到"完成"标签，才判定当日已完成；只要有一条运镖条目没有"完成"标签
        /// （即仍可接/进行中），就返回 false 继续接（避免漏接增量镖）。
        /// 这是区分"已完成窗口"与"暂时接取失败窗口"的正信号：
        ///  - 已完成窗口 → 应标记完成（否则整体押镖永远收不了尾）；
        ///  - 暂时接取失败窗口（弹窗遮挡/未识别/有增量镖未接）→ 不应标记，下轮重试。
        /// </summary>
        private bool 运镖日常是否已完成()
        {
            try
            {
                if (!进入活动界面()) return false;   // 复用已修复的清场逻辑，避免弹窗遮挡误判

                const int 最大翻页数 = 6;
                bool 找到运镖 = false;
                bool 存在未完成运镖 = false;
                List<string> 上一页活动列表 = new List<string>();
                for (int 页数 = 0; 页数 < 最大翻页数; 页数++)
                {
                    var 活动 = ShiBieCGPU(new List<string> { "活动" });
                    if (!活动.Item2) break;
                    var 当前页列表 = 获取当前页活动列表(活动.Item1);
                    if (是否翻到底(上一页活动列表, 当前页列表)) break;
                    上一页活动列表 = 当前页列表;

                    foreach (var 活动项 in 活动.Item1)
                    {
                        var rt = YoloShiBie.Instance.ShieBieText(活动项);
                        if (!rt.res || string.IsNullOrEmpty(rt.text)) continue;
                        if (!Regex.IsMatch(rt.text, "运镖")) continue;

                        找到运镖 = true;
                        // 可靠的"已完成"信号：活动条目区域内出现"完成"标签（与自动接取任务同源）
                        bool 按钮完成 = ShiBieCGPU(new List<string> { "完成" }, IsDraw: false, 区域识别: 活动项.基本数据).Item2;
                        if (!按钮完成)
                            存在未完成运镖 = true;
                    }

                    // 已确认存在未完成的运镖条目，结果必为 false，提前结束扫描
                    if (存在未完成运镖) break;
                    if (!翻页()) break;
                }

                if (找到运镖 && !存在未完成运镖)
                {
                    addlog("运镖所有活动条目均显示\"完成\"标签，判定当日已完成");
                    return true;
                }
            }
            catch (Exception ex)
            {
                addlog($"运镖日常是否已完成异常：{ex.Message}");
            }
            return false;
        }

        /// <summary>
        /// 选择押镖类型后处理消费确认或开始押镖。
        /// 返回 true 表示该窗口本轮已无需继续处理；false 表示仍需轮询。
        /// </summary>
        private bool TrySelectEscortTypeAndConfirm(nint ptr, string escortType)
        {
            if (!YoloShiBie.Instance.Dengdai出现按钮标识(escortType, count: 3))
                return false;

            if (Shibie对比Text(new List<string>() { "提示框" }, "消费确认").res)
            {
                Set角色任务完成状态(ptr);
                BackMain();
                return true;
            }

            if (QueRen())
                return false;

            // 既无消费确认、QueRen 也未命中，说明押镖已开始
            if (model.GJ押镖 && 副本满对[ptr])
            {
                副本满对[ptr] = false;
                addlog("高级押镖完成");
            }

            // 接取已开始/已开镖后，通过OCR进度文本可靠判定是否真正完成
            var 进度 = 获取押镖进度();
            if (进度.成功)
            {
                // 普通镖完成 = 押镖整体任务完成（普通镖为必做项，其完成即整体完成）
                if (进度.普通镖完成)
                {
                    Set角色任务完成状态(ptr);
                    addlog($"押镖进度判定：普通镖已完成({进度.普通镖文本})，标记押镖整体任务完成");
                    return true;
                }
                // 高级镖完成：GJ模式下标记高级部分完成（普通镖未完成则整体仍需继续）
                if (进度.高级镖完成 && model.GJ押镖 && 副本满对[ptr])
                {
                    副本满对[ptr] = false;
                    addlog($"押镖进度判定：高级镖已完成({进度.高级镖文本})，标记高级部分完成（普通镖未完成，继续）");
                }
            }

            return false;
        }

        /// <summary>
        /// 通过OCR识别"普通镖:0/3""高级镖:1/3"等文本并提取进度数字。
        /// 普通镖完成(当前>=上限)即代表押镖整体任务完成；高级镖完成代表高级部分完成。
        /// 返回：是否识别成功、普通镖是否完成、高级镖是否完成、以及各自匹配到的原文。
        /// </summary>
        private (bool 成功, bool 普通镖完成, bool 高级镖完成, string 普通镖文本, string 高级镖文本) 获取押镖进度()
        {
            try
            {
                var rect = APPData.Instance.MainRectangle;
                var 全屏 = new yolo数据 { 基本数据 = new float[] { 0, 0, rect.Width, rect.Height, 0, 0 } };
                var rt = YoloShiBie.Instance.ShieBieText(全屏);
                if (!rt.res) return (false, false, false, "", "");

                string text = rt.text ?? "";
                bool 普通完成 = false, 高级完成 = false;
                string 普通文本 = "", 高级文本 = "";

                // 普通镖:0/3 / 普通镖：1 / 3 / 普通镖0/3 均可匹配
                var m普通 = Regex.Match(text, @"普通镖[:：]?\s*(\d+)\s*/\s*(\d+)");
                if (m普通.Success)
                {
                    普通文本 = m普通.Value;
                    int cur = int.Parse(m普通.Groups[1].Value);
                    int max = int.Parse(m普通.Groups[2].Value);
                    if (max > 0 && cur >= max) 普通完成 = true;
                }
                var m高级 = Regex.Match(text, @"高级镖[:：]?\s*(\d+)\s*/\s*(\d+)");
                if (m高级.Success)
                {
                    高级文本 = m高级.Value;
                    int cur = int.Parse(m高级.Groups[1].Value);
                    int max = int.Parse(m高级.Groups[2].Value);
                    if (max > 0 && cur >= max) 高级完成 = true;
                }

                addlog($"获取押镖进度：原文=[{text}]，普通镖=[{普通文本}]完成={普通完成}，高级镖=[{高级文本}]完成={高级完成}");
                return (true, 普通完成, 高级完成, 普通文本, 高级文本);
            }
            catch (Exception ex)
            {
                addlog($"获取押镖进度异常：{ex.Message}");
                return (false, false, false, "", "");
            }
        }

        /// <summary>
        /// 处理押镖完成状态：提示信息、QueRen 确认、设置角色完成状态。
        /// 返回 true 表示该窗口本轮已无需继续处理；false 表示仍需轮询。
        /// </summary>
        private bool HandleEscortCompletion(nint ptr)
        {
            if (YoloShiBie.Instance.Shibie点击(new List<string>() { "提示信息" }, CanClick: false))
                return false;

            if (QueRen())
                return false;

            if (!副本满对[ptr])
            {
                Set角色任务完成状态(ptr);
            }
            else
            {
                副本满对[ptr] = false;
                addlog("高级押镖完成");
            }

            return false;
        }

        #endregion

        #region 三副本
        /// <summary>
        /// 三副本1 完成判定防抖：连续识别不到"姻缘绘"的轮次数。
        /// 仅当连续 3 轮都识别不到（挡住单次漏检 / 瞬时遮挡 / 死亡弹窗动画）且界面确认已回活动主界面后才判定完成，
        /// 避免副本还在进行中（剧情/加载/死亡遮挡）被一次漏检误判完成。
        /// </summary>
        private int _三副本1连续无姻缘绘 = 0;

        private bool 三副本1()
        {
            string taskName = $"三副本1Timeout";

            ProcessWindowActivator.ActivateFirstWindow(title => title == model.duizhang.Handle);

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;
            if (IsOneFB)
            {
                IsOneFB = false;

                TimeoutDetection(taskName, DateTime.Now.AddMinutes(50), $"三副本1超时");

                // 已在副本内检测：若开始执行三副本时就已经在副本中（姻缘绘已可见），
                // 无需重新接取任务，直接进入副本内流程，避免卡在接取循环
                if (ShiBieCGPU(new List<string> { "姻缘绘" }, 置信度: 0.3f).Item2)
                {
                    addlog("三副本1：检测到已在副本内（姻缘绘可见），跳过接取任务直接进入");
                    return true;
                }

                // 需要自动接取 任务
                if (自动接取任务("普通"))
                {
                    YoloShiBie.Instance.Dengdai出现按钮标识("选择副本", count: 30);

                    if (!YoloShiBie.Instance.Dengdai出现按钮标识("进入", count: 10))
                    {
                        addlog("三副本1：接取任务成功但等待[进入]按钮超时，判定任务完成");
                        if (任务完成(taskName, 0))
                        {
                            timeWheel.CancelTask(taskName);
                        }
                    }
                }
                else
                {
                    // 接取任务失败：可能因"已在副本内"导致活动界面无法打开。
                    // 若检测到姻缘绘（说明已在副本中），直接跳过接取进入副本内流程；
                    // 否则恢复 IsOneFB 下轮重试接取，避免掉入下方"识别不到姻缘绘"误判完成。
                    if (ShiBieCGPU(new List<string> { "姻缘绘" }, 置信度: 0.3f).Item2)
                    {
                        addlog("三副本1：接取失败但检测到已在副本内（姻缘绘可见），跳过接取直接进入");
                        return true;
                    }
                    IsOneFB = true;
                    addlog("三副本1：自动接取任务失败，下轮继续尝试");
                    return true;
                }
            }

            // 死亡弹窗优先处理：出现时点击关闭后继续当前副本，避免被弹窗遮挡导致误判任务完成而退出。
            // 用放宽置信度(0.2)+多次重试的检测，避免漏检后走到下方"识别不到姻缘绘"被误判完成。
            if (检测并处理死亡遮挡())
                return true;

            返回数据 = ShiBieCGPU(new List<string> { "姻缘绘" });
            var 挂机 = ShiBieCGPU(new List<string> { "挂机" });
            if (返回数据.Item2 && !挂机.Item2)
            {
                // 识别到姻缘绘（副本内正常推进）：清零完成判定防抖计数，避免前序漏检累加误判
                _三副本1连续无姻缘绘 = 0;

                if (YoloShiBie.Instance.Shibie点击(new List<string> { "死亡标志" }, Count: 1))
                    Click死亡标志();

                YoloShiBie.Instance.Shibie点击("快进", 1);

                for (int i = 0; i < 3; i++)
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return false;
                    返回数据 = ShiBieCGPU(new List<string> { "跳过剧情" }, 置信度: 0.3f);
                    if (返回数据.Item2)
                    {
                        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                    }
                    500.SleepThread();
                }

                if (YoloShiBie.Instance.Shibie点击("任务展开"))
                    1000.SleepThread();

                返回数据 = ShiBieCGPU(new List<string> { "任务列表" }, 置信度: 0.3f, IsDraw: false);
                if (返回数据.Item2)
                {
                    var 任务 = ShiBieCGPU(new List<string> { "具体任务" }, IsDraw: false);

                    if (!任务.Item2)
                    {
                        this.addlog("不存在具体任务");

                        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                        任务 = ShiBieCGPU(new List<string> { "具体任务" }, IsDraw: false);

                        if (任务.Item2)
                            MouseClike.Instance.ClickMouse(任务.Item1[0].基本数据, 1000);
                    }
                    else
                    {
                        YoloShiBie.Instance.Shibie点击("跳过剧情");
                        MouseClike.Instance.ClickMouse(任务.Item1[0].基本数据, 1000);
                    }
                }

                YoloShiBie.Instance.Dengdai出现按钮标识("", count: 10);

                for (int i = 0; i < 3; i++)
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return false;
                    返回数据 = ShiBieCGPU(new List<string> { "快进" }, 置信度: 0.3f);
                    if (返回数据.Item2)
                    {
                        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                    }
                }
            }
            else
            {
                // 死亡弹窗兜底：死亡界面会遮挡"姻缘绘"导致识别失败走到这里。
                // 先用放宽置信度(0.2)+多次重试检测死亡标志，处理掉弹窗后继续当前副本，绝不判定任务完成。
                if (检测并处理死亡遮挡())
                    return true;

                flowControl = Return_Fun();

                if (flowControl == 0)
                    return false;

                // 挂机分支：保持原判定完成行为（用户要求本次暂不动挂机逻辑）
                if (挂机.Item2)
                {
                    if (任务完成(taskName, 0))
                    {
                        addlog("三副本1：挂机中识别不到[姻缘绘]，判定副本已完成");
                        timeWheel.CancelTask(taskName);
                        IsOneFB = true;
                    }
                    return true;
                }

                // 非挂机：识别不到[姻缘绘]
                // 防抖：连续 3 轮都识别不到才进入完成确认，挡住单次漏检 / 瞬时遮挡 / 死亡弹窗动画
                _三副本1连续无姻缘绘++;
                if (_三副本1连续无姻缘绘 < 3)
                {
                    addlog($"三副本1：连续第{_三副本1连续无姻缘绘}次识别不到[姻缘绘]，继续等待(防瞬时遮挡)");
                    return true;
                }

                // 防抖通过：界面确认是否真的离开副本（回到活动主界面）。
                // 副本内不会出现"功能活动"/"活动类型"入口，活动主界面才有，借此区分"真完成"与"副本内过场/加载"。
                bool 已回活动界面 = ShiBieCGPU(new List<string> { "功能活动" }, 不启用精准比对: false).Item2
                                 || ShiBieCGPU(new List<string> { "活动类型" }, 不启用精准比对: false).Item2;

                if (已回活动界面)
                {
                    if (任务完成(taskName, 0))
                    {
                        addlog("三副本1：连续3次识别不到[姻缘绘]且确认已回活动界面，判定副本已完成");
                        timeWheel.CancelTask(taskName);
                        IsOneFB = true;
                    }
                }
                else
                {
                    addlog("三副本1：连续3次无[姻缘绘]但未确认回活动界面(仍在副本内过场/加载)，继续等待");
                }
                return true;
            }

            return true;
        }

        /// <summary>
        /// 检测死亡界面遮挡并处理（点击掉死亡标志），返回是否检测到死亡界面。
        /// 死亡界面会盖住"姻缘绘"等副本内标识，导致副本识别失败而掉进"判定副本已完成"分支。
        /// 关键点：必须用 ShiBieCGPUT（默认置信度 0.2，与退出队伍/Click死亡标志 一致），
        /// 且多次重试给死亡弹窗的出场动画留出时间；
        /// 原来用 Shibie点击(置信度 0.5) 且只识别 1 次，死亡弹窗带动画/部分遮挡时极易漏检，
        /// 一旦漏检就会被误判副本完成，直接跳到下一个任务（三副本1 → 三副本2）。
        /// </summary>
        private bool 检测并处理死亡遮挡()
        {
            for (int i = 0; i < 3; i++)
            {
                if (ShiBieCGPUT(new List<string> { "死亡标志" }).Item2)
                {
                    addlog("检测到死亡界面遮挡，处理死亡标志后继续当前副本");
                    Click死亡标志();
                    return true;
                }
                300.SleepThread();
            }
            return false;
        }

        private bool Click死亡标志()
        {
            var rnd = new Random();
            bool hasClicked = false;

            // 第1步：尝试直接点击死亡标志，若成功则尝试关闭弹窗
            if (YoloShiBie.Instance.Shibie点击(new List<string> { "死亡标志" }, Count: 3))
            {
                hasClicked = true;
                for (int i = 0; i < 2; i++)
                {
                    if (!YoloShiBie.Instance.Shibie点击("点击空白"))
                        break;
                }

                // 点击后若死亡标志已消失，直接返回成功
                if (!ShiBieCGPUT(new List<string> { "死亡标志" }).Item2)
                    return true;
                else
                {
                    var 死亡标志 = ShiBieCGPUT(new List<string> { "死亡标志" });
                    MouseClike.Instance.DouClickMouse(死亡标志.Item1[0].基本数据, 100);
                }
            }

            // 第2步：精确识别死亡标志并点击，使用随机偏移避免同一位置重复点击不触发
            for (int i = 0; i < 15; i++)
            {
                var 死亡标志 = ShiBieCGPUT(new List<string> { "死亡标志" });
                addlog($"死亡标志:{死亡标志.Item2},i:{i}");

                if (死亡标志.Item2)
                {
                    var data = 死亡标志.Item1[0].基本数据;
                    // 在识别坐标附近随机偏移，避免同一位置重复点击导致事件不触发
                    int offsetX = rnd.Next(-15, 16);
                    int offsetY = rnd.Next(-15, 16);
                    data[0] += offsetX;
                    data[1] += offsetY;

                    // 先单击再双击，提升点击成功率
                    MouseClike.Instance.ClickMouse(data, 100);
                    200.SleepThread();
                    MouseClike.Instance.DouClickMouse(data, 100);

                    hasClicked = true;
                    500.SleepThread();

                    // 点击后若死亡标志已消失，提前返回成功
                    if (!ShiBieCGPUT(new List<string> { "死亡标志" }).Item2)
                        return true;
                }
                else
                {
                    // 已经点过且现在检测不到了，认为成功
                    if (hasClicked)
                        return true;

                    break;
                }
            }

            // 第3步：最终确认，若死亡标志仍存在则继续尝试点击空白关闭
            int flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击("死亡标志", CanClick: false), "死亡标志依旧存在", model.duizhang.Handle, () =>
            {
                // 在确认过程中持续尝试点击空白处关闭弹窗
                for (int i = 0; i < 3; i++)
                {
                    if (!YoloShiBie.Instance.Shibie点击("点击空白"))
                        break;
                    300.SleepThread();
                }
            });

            return flowControl != 0;
        }

        bool DuiYouShow = false;
        private bool 三副本3()
        {
            string taskName = $"三副本3Timeout";

            ProcessWindowActivator.ActivateFirstWindow(title => title == model.duizhang.Handle);

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;
            if (IsOneFB)
            {
                DuiYouShow = false;
                HasEnteredBattle = false;
                IsOneFB = false;
                TimeoutDetection(taskName, DateTime.Now.AddMinutes(15), $"三副本3超时");

                // 已在副本内检测：若开始执行三副本3时就已经在副本中（姻缘绘已可见），
                // 无需重新接取任务，直接进入副本内流程，避免卡在接取循环
                if (ShiBieCGPU(new List<string> { "姻缘绘" }, 置信度: 0.3f).Item2)
                {
                    addlog("三副本3：检测到已在副本内（姻缘绘可见），跳过接取任务直接进入");
                    return true;
                }

                // 需要自动接取 任务
                if (自动接取任务("普通"))
                {
                    YoloShiBie.Instance.Dengdai出现按钮标识("选择副本", count: 30);

                    if (!YoloShiBie.Instance.Dengdai出现按钮标识("进入", count: 2))
                    {
                        addlog("三副本3：接取任务成功但等待[进入]按钮超时，判定任务完成");
                        if (任务完成(taskName, 0))
                        {
                            timeWheel.CancelTask(taskName);
                        }
                    }
                }
                else
                {
                    // 接取任务失败：可能因"已在副本内"导致活动界面无法打开。
                    // 若检测到姻缘绘（说明已在副本中），直接跳过接取进入副本内流程；
                    // 否则恢复 IsOneFB 下轮重试接取，避免掉入下方"识别不到姻缘绘"误判完成。
                    if (ShiBieCGPU(new List<string> { "姻缘绘" }, 置信度: 0.3f).Item2)
                    {
                        addlog("三副本3：接取失败但检测到已在副本内（姻缘绘可见），跳过接取直接进入");
                        return true;
                    }
                    IsOneFB = true;
                    addlog("三副本3：自动接取任务失败，下轮继续尝试");
                    return true;
                }
                //else
                //{
                //    if (任务完成(taskName, 0))
                //    {
                //        timeWheel.CancelTask(taskName);
                //    }
                //}
            }

            返回数据 = ShiBieCGPU(new List<string> { "姻缘绘" });
            var 挂机 = ShiBieCGPU(new List<string> { "挂机" });
            if (返回数据.Item2 && !挂机.Item2)
            {

                // 循环多次检测队友，避免进入副本瞬间被剧情遮挡导致漏检
                bool 当前检测到队友 = false;
                for (int i = 0; i < 3; i++)
                {
                    返回数据 = ShiBieCGPU(new List<string> { "队友" });
                    if (返回数据.Item2)
                    {
                        当前检测到队友 = true;
                        DuiYouShow = true;
                        HasEnteredBattle = true;
                        break;
                    }
                    500.SleepThread();
                }

                // 如果已经确认进入过战斗，且当前检测不到队友，说明一波已结束，返回长安城
                if (!当前检测到队友 && HasEnteredBattle)
                {
                    addlog("三副本3：已确认进入过战斗且队友消失，准备返回长安城");
                    flowControl = Fanhui长安城();

                    if (flowControl == 0)
                        return false;

                    if (任务完成(taskName, 0))
                    {
                        timeWheel.CancelTask(taskName);
                        IsOneFB = true;
                        DuiYouShow = false;
                        HasEnteredBattle = false;
                    }

                    return true;
                }

                for (int i = 0; i < 3; i++)
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return false;
                    返回数据 = ShiBieCGPU(new List<string> { "跳过剧情" }, 置信度: 0.3f);
                    if (返回数据.Item2)
                    {
                        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                    }
                    500.SleepThread();
                }

                if (YoloShiBie.Instance.Shibie点击("任务展开"))
                    1000.SleepThread();

                返回数据 = ShiBieCGPU(new List<string> { "任务列表" }, 置信度: 0.3f, IsDraw: false);
                if (返回数据.Item2)
                {
                    var 任务 = ShiBieCGPU(new List<string> { "具体任务" }, IsDraw: false);

                    if (!任务.Item2)
                    {
                        this.addlog("不存在具体任务");

                        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                        任务 = ShiBieCGPU(new List<string> { "具体任务" }, IsDraw: false);

                        if (!任务.Item2)
                            MouseClike.Instance.ClickMouse(任务.Item1[0].基本数据, 1000);


                    }
                    else
                    {
                        YoloShiBie.Instance.Shibie点击("跳过剧情");
                        MouseClike.Instance.ClickMouse(任务.Item1[0].基本数据, 1000);
                    }
                }

                YoloShiBie.Instance.Dengdai出现按钮标识("", count: 10);

                for (int i = 0; i < 3; i++)
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return false;
                    返回数据 = ShiBieCGPU(new List<string> { "快进" }, 置信度: 0.3f);
                    if (返回数据.Item2)
                    {
                        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                    }
                }

                返回数据 = ShiBieCGPU(new List<string> { "队友" });

                if (返回数据.Item2)
                {
                    DuiYouShow = true;
                    HasEnteredBattle = true;
                }
                else
                {
                    // 只要曾经进入过战斗且队友已消失，即判定为一波结束，返回长安城并完成任务
                    if (DuiYouShow || HasEnteredBattle)
                    {
                        addlog("三副本3：战斗结束队友消失，返回长安城");
                        flowControl = Fanhui长安城();

                        if (flowControl == 0)
                            return false;

                        if (任务完成(taskName, 0))
                        {
                            timeWheel.CancelTask(taskName);
                            IsOneFB = true;
                            DuiYouShow = false;
                            HasEnteredBattle = false;
                        }

                        return true;
                    }
                }
            }
            else
            {
                addlog("存在功能活动--即将结束");

                // 死亡界面会遮挡"姻缘绘"导致识别失败走到这里，先处理死亡弹窗后继续当前副本，
                // 绝不直接判定任务完成（任务完成(taskName, 0) 恒为 true，会导致副本被跳过）。
                if (检测并处理死亡遮挡())
                    return true;

                flowControl = Return_Fun();

                if (flowControl == 0)
                    return false;
                if (任务完成(taskName, 0))
                {
                    addlog("三副本3：识别不到[姻缘绘]且未进入副本，判定完成，跳过三副本3");
                    timeWheel.CancelTask(taskName);
                    IsOneFB = true;
                    DuiYouShow = false;
                    HasEnteredBattle = false;
                }
            }

            return true;
        }

        private int Fanhui长安城()
        {
            int flowControl;
            BackMain(count: 2);

            while (true)
            {
                flowControl = Return_Fun();

                if (flowControl == 0)
                    break;

                if (!ShiBieCGPU(new List<string> { "队友" }).Item2)
                {
                    break;
                }
            }


            flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击("地图"), "地图", model.duizhang.Handle, () =>
            {
                1000.SleepThread();
                flowControl = QueRen检测到指定目标(ShibieQR("长安城", "功能活动", 6), "长安城", model.duizhang.Handle);
                return;
            });
            return flowControl;
        }



        private bool 三副本2()
        {

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;
            if (IsOneFB)
            {
                IsOneFB = false;

                ProcessWindowActivator.ActivateFirstWindow(title => title == model.duizhang.Handle);


                返回数据 = ShiBieCGPU(new List<string> { "功能活动" });
                if (返回数据.Item2)
                {
                    BackMain();

                    Main解散队伍();
                    // 需要自动接取 任务
                    if (!自动接取任务("普通"))
                    {
                        Main解散队伍();
                    }
                    else
                    {
                        FormTeam2();

                        满队伍检测(300);
                    }
                }
            }

            bool CanEnd = true;

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                CanEnd = 校验(Ptr, CanEnd, () =>
                {
                    返回数据 = ShiBieCGPU(new List<string> { "功能活动" });
                    if (返回数据.Item2)
                    {
                        // 需要自动接取 任务
                        if (!自动接取任务("普通"))
                        {
                            Set角色任务完成状态(Ptr);

                            Main解散队伍();

                            任务完成("三副本任务已完成", 2);
                        }

                        YoloShiBie.Instance.Dengdai出现按钮标识("选择副本", count: 15);

                        if (!YoloShiBie.Instance.Dengdai出现按钮标识("进入", count: 5))
                        {
                            // TODO 结束
                            Set角色任务完成状态(Ptr);

                            Main解散队伍();
                        }
                    }
                    else
                    {
                        if (YoloShiBie.Instance.Shibie点击("任务展开"))
                            Thread.Sleep(2000);

                        返回数据 = ShiBieCGPU(new List<string> { "任务列表" }, 置信度: 0.3f, IsDraw: false);
                        if (返回数据.Item2)
                        {
                            var 任务 = ShiBieCGPU(new List<string> { "具体任务" }, IsDraw: false);

                            if (!任务.Item2)
                            {
                                this.addlog("不存在具体任务");

                                MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                            }

                            任务 = ShiBieCGPU(new List<string> { "具体任务" }, IsDraw: false);

                            if (任务.Item2)
                            {
                                返回数据 = ShiBieCGPU(new List<string> { "跳过剧情" }, 置信度: 0.3f);
                                if (返回数据.Item2)
                                {
                                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                                }

                                MouseClike.Instance.ClickMouse(任务.Item1[0].基本数据, 1000);

                            }

                            YoloShiBie.Instance.Dengdai出现按钮标识("", count: 10);

                        }

                        for (int i = 0; i < 3; i++)
                        {
                            flowControl = Return_Fun();

                            if (flowControl == 0)
                                return;
                            返回数据 = ShiBieCGPU(new List<string> { "快进" }, 置信度: 0.3f);
                            if (返回数据.Item2)
                            {
                                MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                            }
                        }

                    }
                });

            }, title => (title == model.duizhang.Handle || title == model.duizhang.Handle));

            if (任务完成("三副本任务已完成", 2, new TaskQueue { Name = EmTaskQueue.退出队伍 }))
            {
                IsOneFB = true;
            }

            return true;
        }

        private bool 三副本()
        {
            //ProcessWindowActivator.ActivateFirstWindow(title => title == model.duizhang.Handle);

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;
            if (IsOneFB)
            {

                IsOneFB = false;

                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;

                    返回数据 = ShiBieCGPU(new List<string> { "功能活动" });
                    if (返回数据.Item2)
                    {
                        // 需要自动接取 任务
                        if (!自动接取任务("普通"))
                        {
                            Set角色任务完成状态(Ptr);

                            Main解散队伍();
                        }


                        FormTeam2();
                    }
                });


                if (任务完成("三副本任务已完成", 0, new TaskQueue { Name = EmTaskQueue.退出队伍 }))
                {
                    return true;
                }
            }



            bool CanEnd = true;

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                if (副本满对[Ptr])
                {
                    CanEnd = 校验(Ptr, CanEnd, () =>
                    {
                        返回数据 = ShiBieCGPU(new List<string> { "功能活动" });
                        if (返回数据.Item2)
                        {
                            // 需要自动接取 任务
                            if (!自动接取任务("普通"))
                            {
                                Set角色任务完成状态(Ptr);

                                Main解散队伍();
                            }

                            YoloShiBie.Instance.Dengdai出现按钮标识("选择副本", count: 5);

                            if (!YoloShiBie.Instance.Dengdai出现按钮标识("进入", count: 5))
                            {
                                // TODO 结束
                                Set角色任务完成状态(Ptr);

                                Main解散队伍();
                            }
                        }
                        else
                        {

                            for (int i = 0; i < 3; i++)
                            {
                                flowControl = Return_Fun();

                                if (flowControl == 0)
                                    return;
                                返回数据 = ShiBieCGPU(new List<string> { "跳过剧情" }, 置信度: 0.3f);
                                if (返回数据.Item2)
                                {
                                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                                }
                                500.SleepThread();
                            }

                            // 开始 副本任务点击
                            返回数据 = ShiBieCGPU(new List<string> { "跳过剧情" }, 置信度: 0.3f);
                            if (返回数据.Item2)
                            {
                                for (int i = 0; i < 返回数据.Item1.Count; i++)
                                {
                                    flowControl = Return_Fun();

                                    if (flowControl == 0)
                                        return;
                                    var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[i]);

                                    if (rt.res && rt.text.Contains("跳过剧情"))
                                    {
                                        MouseClike.Instance.ClickMouse(返回数据.Item1[i].基本数据, 1000);
                                        break;
                                    }
                                }

                            }
                            if (YoloShiBie.Instance.Shibie点击("任务展开"))
                                Thread.Sleep(2000);

                            返回数据 = ShiBieCGPU(new List<string> { "任务列表" }, 置信度: 0.3f, IsDraw: false);
                            if (返回数据.Item2)
                            {
                                var 任务 = ShiBieCGPU(new List<string> { "具体任务" }, IsDraw: false);

                                if (!任务.Item2)
                                {
                                    this.addlog("不存在具体任务");

                                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                                }

                                任务 = ShiBieCGPU(new List<string> { "具体任务" }, IsDraw: false);

                                if (!任务.Item2)
                                    MouseClike.Instance.ClickMouse(任务.Item1[0].基本数据, 1000);

                                YoloShiBie.Instance.Dengdai出现按钮标识("", count: 10);

                            }

                            for (int i = 0; i < 3; i++)
                            {
                                flowControl = Return_Fun();

                                if (flowControl == 0)
                                    return;
                                返回数据 = ShiBieCGPU(new List<string> { "快进" }, 置信度: 0.3f);
                                if (返回数据.Item2)
                                {
                                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                                }
                            }

                        }
                    });
                }
                else
                {
                    if (满队伍检测(1))
                    {
                        副本满对[Ptr] = true;
                    }
                }

            });

            if (任务完成("三副本任务已完成"))
            {
                IsOneFB = true;
            }
            return true;
        }

        private bool 满队伍检测(int count = 30)
        {
            this.addlog($"满队伍检测{count}");
            //TODO 检测队伍人数，满了才能开
            for (int i1 = 0; i1 < count; i1++)
            {
                var flowControl = Return_Fun();

                if (flowControl == 0)
                    return false;
                bool Have助战 = false;
                返回数据 = ShiBieCGPU(new List<string> { "队伍门派" }, 置信度: 0.3f);
                if (返回数据.Item2)
                {
                    string[] 助战 = new string[] { "物攻型", "治疗型", "法攻型", "封印型", "辅助型" };

                    for (int i = 0; i < 返回数据.Item1.Count; i++)
                    {
                        flowControl = Return_Fun();

                        if (flowControl == 0)
                            return false;
                        var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[i]);

                        if (rt.res && 助战.Contains(rt.text))
                        {
                            Have助战 = true;
                            500.SleepThread();
                            break;
                        }
                    }
                }

                if (!Have助战 && 返回数据.Item1.Count >= 5)
                {
                    BackMain();
                    return true;
                }

            }


            return false;
        }

        #endregion

        private bool 领取活动()
        {
            string taskName = $"领取活动Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(10), $"领取活动超时");

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                flowControl = Return_Fun();

                if (flowControl == 0)
                    return;

                BackMain(count: 2);

                if (YoloShiBie.Instance.Shibie点击(new List<string> { "功能活动" }))
                {
                    500.SleepThread();

                    YoloShiBie.Instance.Dengdai出现按钮标识("日常", count: 1, BiaoQian: new List<string> { "活动类型" });

                    for (int m = 0; m < 2; m++)
                    {
                        返回数据 = ShiBieCGPU(new List<string> { "活动奖励" }, false);

                        if (返回数据.Item2)
                        {
                            flowControl = Return_Fun();

                            if (flowControl == 0)
                                return;

                            for (int i = 0; i < 返回数据.Item1.Count; i++)
                            {
                                flowControl = Return_Fun();

                                if (flowControl == 0)
                                    return;
                                MouseClike.Instance.ClickMouse(返回数据.Item1[i].基本数据, 1000);
                                CloseLingLong();
                            }

                        }

                        返回数据 = ShiBieCGPU(new List<string> { "活动提示" });
                        if (!返回数据.Item2)
                            break;
                    }

                }

                BackMain();

                CloseLingLong();
            });

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;
            if (任务完成(taskName))
            {

            }

            return true;
        }

        private bool 出售商品()
        {
            string taskName = $"出售Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(120), $"出售超时");

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            this.addlog("开始出售");
            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                校验(Ptr, true, () =>
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;

                    BackMain(count: 1);

                    返回数据 = ShiBieCGPU(new List<string> { "包裹" }, false);

                    if (返回数据.Item2)
                    {
                        this.addlog("点击包裹");
                        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                        500.SleepThread();

                        MouseClike.Instance.ClickMouse(1300, 400, 500, CanClick: false);

                        MouseClike.Instance.WHEELMouse(true, 10);
                        if (model.GetIS时空)
                            MouseClike.Instance.WHEELMouse(true, 10);

                        1000.SleepThread();

                        flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;

                        chushou宝石精铁制造书();


                        for (int i = 0; i < 5; i++)
                        {
                            flowControl = Return_Fun();

                            if (flowControl == 0)
                                return;
                            try
                            {
                                var 返回数据 = ShiBieCGPU(new List<string> { "包裹" });
                                if (返回数据.Item2)
                                {
                                    //zidong标注json(50);
                                    for (int il = 0; il < 返回数据.Item1.Count; il++)
                                    {
                                        flowControl = Return_Fun();

                                        if (flowControl == 0)
                                            return;

                                        if (返回数据.labs[il] == "包裹法宝")
                                        {
                                            continue;
                                        }

                                        MouseClike.Instance.ClickMouse(返回数据.Item1[il].基本数据, 200);

                                        var ShibieTextstr = TiQuText("物品名称");
                                        var 物品名称 = ShiBieCGPU(new List<string> { "物品名称" });

                                        if (ShibieTextstr.res && (物品名称.Item2 && 物品名称.Item1.Count == 1))
                                        {
                                            var ShibieTextdate = TiQuText("有效期");
                                            if (ShibieTextdate.res)
                                            {
                                                var date = ShibieTextdate.Text.TODateTime("yyyy-MM-ddHH:mm:ss");
                                                addlog($"有效期:{ShibieTextdate.Text},{date.Restime}");
                                                if (date.res && date.Restime < DateTime.Now)
                                                {
                                                    YoloShiBie.Instance.Dengdai出现按钮标识("丢弃", count: 3);
                                                    YoloShiBie.Instance.Dengdai出现按钮标识("定", count: 3);
                                                    YoloShiBie.Instance.Dengdai出现按钮标识("确", count: 3);
                                                    YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);

                                                    anniu取消();
                                                }


                                            }

                                            Getpackage(返回数据.Item1[il].基本数据, ShibieTextstr);

                                        }
                                        else
                                        {
                                            if (物品名称.Item2)
                                                MouseClike.Instance.ClickMouse(物品名称.Item1[0].基本数据, 200);
                                        }
                                        500.SleepThread();
                                    }

                                }

                                // 1200 600  388
                                MouseClike.Instance.ClickMouse(1200, 600, 200, 1);
                                MouseClike.Instance.ClickMouse(1200, 388, 200, 2);

                                800.SleepThread();

                            }
                            catch (Exception Ex)
                            {

                                throw;
                            }
                        }

                        BackMain();

                    }

                    Set角色任务完成状态(Ptr);

                });
            });

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;


            if (任务完成(taskName))
                timeWheel.CancelTask(taskName);
            this.addlog("出售完成");
            return true;
        }

        private bool 回家烹饪()
        {
            string taskName = $"回家烹饪Timeout";

            TimeoutDetection(taskName, DateTime.Now.AddMinutes(20), $"回家烹饪超时");

            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                BackMain(count: 1);

                //if (YoloShiBie.Instance.Shibie点击(new List<string> { "床" }))
                //{
                //    Set角色任务完成状态(Ptr);
                //}
                //else
                {
                    Quiteam();

                    YoloShiBie.Instance.Shibie点击(new List<string> { "任务提示信息" });

                    返回数据 = ShiBieCGPU(new List<string> { "更多功能" });

                    if (返回数据.Item2)
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            flowControl = Return_Fun();

                            if (flowControl == 0)
                                return;
                            MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                            返回数据 = ShiBieCGPU(new List<string> { "家园" });

                            if (返回数据.Item2)
                            {
                                addlog("点击家园");
                                MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                                break;
                            }
                            else
                            {
                                addlog("家园未识别");
                                BackMain(count: 2);
                                返回数据 = ShiBieCGPU(new List<string> { "更多功能" });
                            }
                        }

                        if (!YoloShiBie.Instance.Dengdai出现按钮标识(falgs: new List<string> { "回家", "回", "家" }, count: 10, CanClick: false))
                            BackMain(count: 2);

                        flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Dengdai出现按钮标识(falgs: new List<string> { "回家", "回", "家" }, count: 10), "回家", Ptr, () =>
                        {
                            for (int i = 0; i < 10; i++)
                            {
                                addlog("检测家门");

                                if (!YoloShiBie.Instance.Shibie点击(new List<string> { "门" }, Count: 6, CanClick: false))
                                {
                                    addlog("家门检测不到");
                                    BackMain(count: 2);
                                }
                                else
                                    break;
                            }

                            flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击(new List<string> { "门" }, Count: 6), "门", Ptr, () =>
                            {
                                YoloShiBie.Instance.Shibie点击(new List<string> { "门" }, Count: 6);

                                3000.SleepThread();

                                if (YoloShiBie.Instance.Shibie点击(new List<string> { "提示框" }, CanClick: false))
                                {
                                    QueRen();
                                }

                                BackMain(count: 1);

                                flowControl = Return_Fun();

                                if (flowControl == 0)
                                    return;
                                if (!YoloShiBie.Instance.Shibie点击(new List<string> { "床" }, CanClick: false))
                                    BackMain(count: 2);
                                flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击(new List<string> { "床" }), "床", Ptr, () =>
                                {
                                    YoloShiBie.Instance.Shibie点击(new List<string> { "任务提示信息" });

                                    for (int i = 0; i < 3; i++)
                                    {
                                        if (!YoloShiBie.Instance.Shibie点击(new List<string> { "使用" }, CanClick: false))
                                        {
                                            YoloShiBie.Instance.Shibie点击(new List<string> { "床" });
                                        }
                                        else
                                        {
                                            break;
                                        }
                                    }

                                    if (!YoloShiBie.Instance.Shibie点击(new List<string> { "使用" }, CanClick: false))
                                        BackMain(count: 2);
                                    flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击(new List<string> { "使用" }), "使用", Ptr, () =>
                                    {
                                        if (YoloShiBie.Instance.Shibie点击(new List<string> { "提示框" }, CanClick: false))
                                        {
                                            QueRen();
                                        }

                                        var res = TiQu数字(new List<string> { "修复次数" });

                                        if (res.res)
                                            for (int i = 0; i < res.Nums; i++)
                                            {
                                                flowControl = Return_Fun();

                                                if (flowControl == 0)
                                                    return;
                                                YoloShiBie.Instance.Dengdai出现按钮标识("休息", count: 5);
                                            }

                                        500.SleepThread();

                                        BackMain();

                                        500.SleepThread();

                                        YoloShiBie.Instance.Shibie点击(new List<string> { "任务提示信息" });

                                        if (!YoloShiBie.Instance.Shibie点击(new List<string> { "烹饪" }))
                                            BackMain(count: 2);

                                        flowControl = Return_Fun();

                                        if (flowControl == 0)
                                            return;

                                        flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击(new List<string> { "烹饪" }), "烹饪", Ptr, () =>
                                        {

                                            500.SleepThread();
                                            YoloShiBie.Instance.Shibie点击(new List<string> { "任务提示信息" });

                                            for (int i = 0; i < 3; i++)
                                            {
                                                if (!YoloShiBie.Instance.Shibie点击("使用"))
                                                {
                                                    YoloShiBie.Instance.Shibie点击(new List<string> { "烹饪" });
                                                }
                                                else
                                                    break;
                                            }

                                            YoloShiBie.Instance.Shibie点击(new List<string> { "消耗活力" }, 16, false);

                                            var 消耗活力 = TiQu数字(new List<string> { "消耗活力" });

                                            if (消耗活力.res)
                                            {
                                                for (int i = 0; i < 2; i++)
                                                {
                                                    flowControl = Return_Fun();

                                                    if (flowControl == 0)
                                                        return;
                                                    decimal Nums = 0;
                                                    for (int i3 = 0; i3 < 3; i3++)
                                                    {
                                                        flowControl = Return_Fun();

                                                        if (flowControl == 0)
                                                            return;
                                                        var 当前活力 = TiQu数字(new List<string> { "当前活力" });

                                                        if (当前活力.res)
                                                        {
                                                            Nums = 当前活力.Nums;
                                                            break;
                                                        }
                                                    }

                                                    if (Nums < 消耗活力.Nums)
                                                    {
                                                        Set角色任务完成状态(Ptr);
                                                        for (int i3 = 0; i3 < 10; i3++)
                                                        {
                                                            flowControl = Return_Fun();

                                                            if (flowControl == 0)
                                                                return;
                                                            YoloShiBie.Instance.Shibie点击(new List<string> { "任务提示信息" }, 2);

                                                            if (!YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 1))
                                                            {
                                                                break;
                                                            }
                                                        }
                                                        this.addlog("活力消耗完毕");

                                                        BackMain();
                                                        break;
                                                    }
                                                    else
                                                    {
                                                        int ClickCount = (int)(Nums / 消耗活力.Nums) + 1;

                                                        for (int i3 = 0; i3 < ClickCount; i3++)
                                                        {
                                                            flowControl = Return_Fun();

                                                            if (flowControl == 0)
                                                                return;
                                                            YoloShiBie.Instance.Shibie点击(new List<string> { "任务提示信息" }, 2);
                                                            YoloShiBie.Instance.Dengdai出现按钮标识("烹饪", count: 1);
                                                        }
                                                    }
                                                }
                                            }
                                            else
                                            {
                                                this.addlog("没有检测到当前活力值");

                                                Set角色任务完成状态(Ptr);
                                            }
                                        });

                                        if (flowControl == 0)
                                            return;
                                    });

                                });
                            });

                        });

                    }
                }

            });

            if (flowControl == 0)
                return false;

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            if (任务完成(taskName))
            {
                timeWheel.CancelTask(taskName);
            }
            return true;
        }

        #region 摆摊
        private bool 商品摆摊()
        {
            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            bool CanEnd = true;

            for (int Sum = 0; Sum < 3; Sum++)
            {
                flowControl = Return_Fun();

                if (flowControl == 0)
                    return false;
                /// 摆摊
                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    CanEnd = 校验(Ptr, CanEnd, () =>
                    {
                        flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;

                        QueRen();

                        YoloShiBie.Instance.Shibie点击(new List<string> { "任务提示信息" });

                        BackMain(count: 2);
                        返回数据 = ShiBieCGPU(new List<string> { "包裹" }, false);

                        if (返回数据.Item2)
                        {
                            this.addlog("点击包裹");
                            MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                            MouseClike.Instance.ClickMouse(1300, 400, 500, CanClick: false);

                            MouseClike.Instance.WHEELMouse(true, 10);
                            if (model.GetIS时空)
                                MouseClike.Instance.WHEELMouse(true, 10);

                            500.SleepThread();

                            YoloShiBie.Instance.Dengdai出现按钮标识("整理", count: 1);

                            500.SleepThread();

                            List<string> BiaoQian = new List<string> { "武器", "食物", "兽决", "法宝碎片", "变身卡", "星石精魄" };

                            var chushou = ShiBieCGPU(BiaoQian);

                            if (chushou.Item2)
                                for (int i = 0; i < chushou.Item1.Count; i++)
                                {
                                    flowControl = Return_Fun();

                                    if (flowControl == 0)
                                        return;

                                    MouseClike.Instance.ClickMouse(chushou.Item1[i].基本数据, 1000);

                                    var 物品名称 = TiQuText("物品名称");

                                    if (物品名称.res && (物品名称.Text.Contains("臭豆腐") || 物品名称.Text.Contains("佛跳墙")))
                                    {
                                        var res = TiQu数字(new List<string> { "品质", "等级" });

                                        if (res.res && res.Nums >= 61)
                                        {
                                            YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);
                                            continue;
                                        }
                                    }

                                    if (!YoloShiBie.Instance.Dengdai出现按钮标识("更多", count: 3))
                                    {
                                        continue;
                                    }

                                    if (YoloShiBie.Instance.Dengdai出现按钮标识("摆摊出售", count: 3))
                                    {
                                        var res = ChuShou();

                                        if (res != 1 || YoloShiBie.Instance.Shibie点击("上架数量", 3, false))
                                        {
                                            break;
                                        }
                                    }
                                }

                            chushou = ShiBieCGPU(BiaoQian);
                            if (chushou.Item2)
                            {
                                flowControl = Return_Fun();

                                if (flowControl == 0)
                                    return;

                                for (int i = chushou.Item1.Count - 1; i >= 0; i--)
                                {
                                    flowControl = Return_Fun();

                                    if (flowControl == 0)
                                        return;

                                    var 返回数据 = ShiBieCGPU(new List<string> { "已过期" });

                                    if (返回数据.Item2)
                                    {
                                        for (int i4 = 0; i4 < 返回数据.Item1.Count; i4++)
                                        {
                                            flowControl = Return_Fun();

                                            if (flowControl == 0)
                                                return;
                                            var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[i4]);
                                            if (rt.res && rt.text.Contains("已过期"))
                                            {
                                                MouseClike.Instance.ClickMouse(返回数据.Item1[i4].基本数据);
                                                100.SleepThread();
                                                YoloShiBie.Instance.Dengdai出现按钮标识("取回", count: 15);
                                            }
                                        }

                                    }


                                    flowControl = Return_Fun();

                                    if (flowControl == 0)
                                        return;

                                    返回数据 = ShiBieCGPU(new List<string> { "上架数量" });

                                    if (返回数据.Item2)
                                    {
                                        var rt = YoloShiBie.Instance.ShieBieNums(返回数据.Item1[0]);
                                        if (rt.res && rt.Nums.Length >= 2 && rt.Nums[0] == 8)
                                        {
                                            break;
                                        }
                                    }
                                    else
                                        break;

                                    for (int i5 = 0; i5 < 10; i5++)
                                    {
                                        MouseClike.Instance.ClickMouse(chushou.Item1[i].基本数据, 1000);

                                        if (i5 == 0)
                                        {
                                            if (YoloShiBie.Instance.Dengdai出现按钮标识("下架", false, count: 2))
                                            {
                                                YoloShiBie.Instance.Dengdai出现按钮标识("取消", count: 2);
                                            }
                                        }

                                        if (ChuShou(i5 == 0) == 2)
                                        {
                                            break;
                                        }
                                    }

                                    500.SleepThread();

                                    QueRen();

                                    GC.Collect();

                                    500.SleepThread();

                                }

                                500.SleepThread();
                            }
                            else
                            {
                                Set角色任务完成状态(Ptr);
                                CanEnd = true;
                            }


                            // 该窗口完成摆摊后，用完整 BackMain 强制退回主界面
                            // （循环点击关闭/折叠直到"福利&&包裹"主界面识别到），
                            // 避免残留包裹界面导致后续任务进入活动界面失败。
                            BackMain(count: 3);

                        }
                    });
                });
            }

            // 摆摊整体收尾：再次强制所有窗口退回主界面。
            // 否则部分窗口仍停在包裹/摆摊界面（屏幕残留银币金币数字），
            // 交棒给秘境降妖等后续任务时，进入活动界面会因识别不到"功能活动/活动类型"而误判"任务不存在"。
            ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
            {
                BackMain(count: 5);
            });

            flowControl = Return_Fun();

            if (flowControl == 0)
                return false;
            任务完成("摆摊完成", 0);
            return true;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="TJ">0 默认退出  1-false 2 出售成功</param>
        /// <returns></returns>
        private int ChuShou(bool TJ = true)
        {

            var 返回数据 = ShiBieCGPU(new List<string> { "不能出售" }, false);

            if (返回数据.Item2)
            {
                BackMain();
                return 2;
            }

            返回数据 = ShiBieCGPU(new List<string> { "售价" });

            if (!返回数据.Item2)
            {
                return 2;
            }

            {
                List<decimal> decimals = new List<decimal>();

                for (int i4 = 0; i4 < (TJ ? 3 : 1); i4++)
                {
                    var flowControl = Return_Fun();

                    if (flowControl == 0)
                        return 0;
                    返回数据 = ShiBieCGPU(new List<string> { "售价" });

                    if (返回数据.Item2)
                    {
                        for (int i1 = 0; i1 < 返回数据.Item1.Count; i1++)
                        {
                            flowControl = Return_Fun();

                            if (flowControl == 0)
                                return 0;

                            var rt = YoloShiBie.Instance.ShieBieNums(返回数据.Item1[i1]);
                            if (rt.res && rt.Nums.Length >= 1)
                            {
                                decimals.Add(rt.Nums[0]);
                            }
                        }
                        break;
                    }

                    200.SleepThread();
                }


                decimal price = 10;

                var decimalslist = decimals.Where(W => W >= 10);

                if (decimalslist != null && decimalslist.Count() > 0)
                {
                    price = decimalslist.Min();
                }

                for (int i1 = 0; i1 < 10; i1++)
                {
                    var flowControl = Return_Fun();

                    if (flowControl == 0)
                        return 0;
                    decimal Currprice = 0;


                    for (int i = 0; i < 10; i++)
                    {
                        var 价格 = ShiBieCGPU(new List<string> { "价格" }, false);
                        if (价格.Item2)
                        {
                            var rt = YoloShiBie.Instance.ShieBieNums(价格.Item1[0]);
                            if (rt.res && rt.Nums.Length >= 1)
                            {
                                addlog($"出售价格：{rt.text}");
                                Currprice = rt.Nums[0];
                                if (decimals.Count == 0)
                                    price = Currprice;

                                if (Currprice > 10)
                                    break;
                            }
                        }
                    }

                    if (Currprice < 10)
                        Currprice = price;

                    this.addlog($"Currprice：{Currprice}，price：{price}");

                    var flag = new List<string>();
                    if (Currprice < 10)
                    {
                        flag.Add("价格-");
                    }
                    else if (Currprice == price)
                    {
                        break;
                    }
                    else if (Currprice < price)
                    {
                        flag.Add("价格+");
                    }
                    else if (Currprice > price)
                    {
                        flag.Add("价格-");
                    }
                    返回数据 = ShiBieCGPU(flag, false);
                    if (返回数据.Item2)
                    {
                        int index = 0;
                        if (返回数据.Item1.Count >= 2)
                            index = 1;

                        MouseClike.Instance.ClickMouse(返回数据.Item1[index].基本数据, 1000);
                    }
                }

            }

            var 物品名称 = TiQuText("物品名称");


            var res = TiQu数字(new List<string> { "品质" });
            if (res.res)
            {
                if (物品名称.res && (物品名称.Text.Contains("臭豆腐") || 物品名称.Text.Contains("佛跳墙") || 物品名称.Text.Contains("纹饰")))
                {
                    if (res.Nums > 60)
                    {
                        BackMain();
                        return 2;
                    }

                }

                if (物品名称.Text.Contains("纹饰"))
                {
                    BackMain();
                    return 2;
                }

                if (YoloShiBie.Instance.Dengdai出现按钮标识("本服上架", count: 1, SleepCount: 10))
                {
                    if (YoloShiBie.Instance.Shibie点击("提示信息", 6, false))
                    {
                        return -1;
                    }
                }
                else
                {
                    YoloShiBie.Instance.Dengdai出现按钮标识("上架", count: 1, SleepCount: 10);
                }

                500.SleepThread();

                YoloShiBie.Instance.Shibie点击(new List<string> { "7天内不在提示" }, LeftClick: true);

                QueRen();

                return 1;

            }
            else
            {
                BackMain(count: 1);
            }

            return 0;
        }

        #endregion

        private void 帮派任务()
        {

            if (CanOneAll)
            {
                CanOneAll = false;

                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    try
                    {
                        自动接取任务("帮派任务");

                        500.SleepThread();

                        YoloShiBie.Instance.Dengdai出现按钮标识("领取帮派任务", count: 10);

                        YoloShiBie.Instance.Shibie点击(new List<string> { "任务提示信息" }, 2);

                        JuTi任务(new List<string> { "青龙", "玄武", "朱雀", "白虎" });

                    }
                    catch (Exception ex)
                    {

                    }
                });
            }

            bool CanEnd = true;
            if (DateTime.Now - LastTime > TimeSpan.FromMinutes(1))
            {
                ProcessWindowActivator.ActivateTaskbarApps((Ptr) =>
                {
                    //等待出现按钮标识(count: 1, BiaoQian: new List<string> { "具体任务" }, falgs: new List<string> { "青龙", "玄武", "朱雀", "白虎" });
                    CanEnd = 校验(Ptr, CanEnd, () =>
                    {
                        BackMain();

                        LastTime = DateTime.Now;

                        this.addlog("帮派等待出现按钮标识");

                        返回数据 = ShiBieCGPU(new List<string> { "功能活动" });

                        if (返回数据.Item2)
                        {
                            if (YoloShiBie.Instance.Shibie点击("任务展开"))
                                1000.SleepThread();

                            返回数据 = ShiBieCGPU(new List<string> { "任务列表" }, 置信度: 0.3f, IsDraw: false);
                            if (返回数据.Item2)
                            {
                                var 任务 = ShiBieCGPU(new List<string> { "具体任务" }, IsDraw: false);

                                if (!任务.Item2)
                                {
                                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 500);

                                    返回数据 = ShiBieCGPU(new List<string> { "按钮关闭" }, false);

                                    for (int i2 = 0; i2 < 返回数据.Item1.Count; i2++)
                                    {
                                        var flowControl = Return_Fun();

                                        if (flowControl == 0)
                                            return;
                                        MouseClike.Instance.ClickMouse(返回数据.Item1[i2].基本数据, 1000);
                                    }
                                }

                            }

                            if (!YoloShiBie.Instance.Dengdai出现按钮标识(count: 60 / APPData.Instance.windows.Count, BiaoQian: new List<string> { "具体任务" }, falgs: new List<string> { "青龙", "玄武", "朱雀", "白虎" }))
                            {
                                Set角色任务完成状态(Ptr);
                            }
                            CanEnd = false;
                        }
                        else
                        {
                            返回数据 = ShiBieCGPU(new List<string> { "任务完成" });

                            var 按钮 = ShiBieCGPU(new List<string> { "按钮" });

                            if (返回数据.Item2 && 按钮.labs.Count == 1)
                            {
                                MouseClike.Instance.ClickMouse(按钮.Item1[0].基本数据, 1000);
                                CanEnd = true;
                                Set角色任务完成状态(Ptr);
                            }
                        }
                    });

                    addlog("++++++++++++++++++++");
                });
            }

            if (任务完成("帮派已完成，已暂停"))
            {
                APPData.Instance.APPStop = true;

                GetALL.Stop();

            }
        }
        #endregion

        #region 帮助方法


        private void SetHeadPic(nint Prt)
        {
            if (_signalRHelper == null || clientStatus == null)
                return;

            var res = model.角色任务完成状态.FirstOrDefault(W => W.Handle == Prt);

            if (res != null && !res.IssetheadPic)
            {
                200.SleepThread();
                var 返回数据 = ShiBieCGPU(new List<string>() { "人物" }, false);
                if (返回数据.Item2)
                {
                    res.HeadPic = YoloShiBie.Instance.CaptureScreenToMat(返回数据.Item1[0]);
                    res.IssetheadPic = true;

                    // 保存头像为临时文件
                    string tempPath = Path.Combine(Path.GetTempPath(), $"headpic_{Guid.NewGuid()}.jpg");
                    res.HeadPic.SaveImage(tempPath);

                    // 将上传任务加入队列
                    _headPicUploadQueue.Enqueue((clientStatus.ClientId, res.Handle.ToString(), tempPath));
                    // 启动上传队列处理
                    ProcessUploadQueue();
                }
            }
        }

        private void ProcessUploadQueue()
        {
            if (_isProcessingUploadQueue || _headPicUploadQueue.Count == 0)
                return;

            _isProcessingUploadQueue = true;

            Task.Run(async () =>
            {
                try
                {
                    while (_headPicUploadQueue.Count > 0)
                    {
                        // 检查 clientStatus 是否为 null
                        if (clientStatus == null || _signalRHelper == null)
                        {
                            // 等待 30 秒后重试
                            await Task.Delay(30000);
                            continue;
                        }

                        // 取出队列中的第一个任务
                        var uploadTask = _headPicUploadQueue.Dequeue();
                        var (clientId, name, tempPath) = uploadTask;

                        try
                        {
                            // 上传头像
                            // 创建TaskStatus对象
                            var taskStatus = new Liang.Model.TaskStatus
                            {
                                ClientId = clientId,
                                Name = name
                            };

                            // 尝试从角色任务完成状态中查找对应的TaskStatusItem
                            var taskStatusItem = model.角色任务完成状态.FirstOrDefault(ts => ts.Handle.ToString() == name);
                            if (taskStatusItem != null)
                            {
                                taskStatus.Handle = taskStatusItem.Handle;
                                taskStatus.HandleValue = taskStatusItem.Handle.ToInt64();
                                taskStatus.Status = taskStatusItem.Status;
                                taskStatus.Repair = taskStatusItem.Repair;
                                taskStatus.Title = taskStatusItem.Title;
                                taskStatus.Iscaptain = taskStatusItem.Iscaptain;
                                taskStatus.IssetheadPic = taskStatusItem.IssetheadPic;
                                taskStatus.HYZ = taskStatusItem.HYZ;
                                taskStatus.GoldCoin = taskStatusItem.GoldCoin;
                                taskStatus.SilverCoin = taskStatusItem.SilverCoin;
                            }

                            if (!string.IsNullOrWhiteSpace(taskStatus.Handle.ToString()))
                                await _signalRHelper.UploadHeadPicAsync(taskStatus, tempPath);
                        }
                        catch (Exception ex)
                        {
                            // 忽略异常，避免影响主流程
                        }
                        finally
                        {
                            // 删除临时文件
                            if (File.Exists(tempPath))
                            {
                                try
                                {
                                    File.Delete(tempPath);
                                }
                                catch { }
                            }
                        }

                        // 间隔 30 秒发送一次
                        await Task.Delay(30000);
                    }
                }
                catch (Exception ex)
                {
                    // 忽略异常，避免影响主流程
                }
                finally
                {
                    _isProcessingUploadQueue = false;
                }
            });
        }

        private void 暂停()
        {
            // 换纸分支等可能在后台线程（线程池/计时器）调用本方法，而本方法会直接改写 UI 元素
            // （startbtn.Content 等 DependencyObject）。非 UI 线程触碰 DependencyObject 会抛
            // InvalidOperationException（调用线程无法访问此对象）。统一在此回 UI 线程执行，对所有调用点零行为变更。
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(new Action(暂停));
                return;
            }
            timeWheel.CancelTimeoutTask();
            if (!model.ContainsTask("捉鬼").exist)
                timeWheel.CancelTask("任务捉鬼");
            startbtn.Content = "开始";
            model.startbtnIsEnabled = false;
            timeWheel.CancelTask(LogtimeOut);
            APPData.Instance.APPStop = true;
            CanGo = true;

            if (model.CurrTaskQueueName?.Name != EmTaskQueue.开启)
            {
                model.AddToTopVerification(model.CurrTaskQueueName);

                //if (model.AllTaskQueue.Count() > 0 && model.AllTaskQueue[0].Name != model.CurrTaskQueueName?.Name && model.CurrTaskQueueName?.Name != EmTaskQueue.None)
                //{
                //    model.AddToTopVerification(model.CurrTaskQueueName);
                //}
            }

            this.addlog("已暂停");
        }


        private void Loadetask()
        {
            model.ClearQueue();
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.开启 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.选区 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.登陆 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.福利 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.检测提醒 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.帮派签到 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.秘境降妖 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.邀请入队 });
            //bool isMonday = DateTime.Today.DayOfWeek == DayOfWeek.Saturday;
            //if (!isMonday)
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.三副本 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.三副本2 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.退出队伍 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.出售商品 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.回家烹饪 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.宠物寿命 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.商品摆摊 });
            //if (isMonday || (model.IsQXF && DateTime.Today.DayOfWeek == DayOfWeek.Sunday))
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.师门 });

            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.三界奇缘 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.趣闻鉴赏 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.邀请入队 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.领取挂机 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.捉鬼 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.退出队伍 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.出售商品 });
            //if (!isMonday)
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.科举考试 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.押镖 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.宝图任务 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.使用宝图 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.领取活动 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.活动校验 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.第二轮 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.环装换装 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.商品摆摊 });
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.新手试炼 });
            //if (isMonday)
            model.AddQueue(new TaskQueue() { Name = EmTaskQueue.补充血蓝 });
        }

        private void SendAIMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            lock (_lockObject)
            {
                _messageDebounceHelper.AddMessage(message);
            }
        }

        private bool SingleLogin()
        {
            var flowControl = Return_Fun();

            if (flowControl == 0)
                return false;

            if (!model.GetIS时空)
            {
                BackMain();
                BackMain();

                YoloShiBie.Instance.Shibie点击("梦幻手游");

                while (true)
                {
                    var 检查下载 = YoloShiBie.Instance.Shibie点击("检查下载", 2, false);

                    var 快进 = YoloShiBie.Instance.Shibie点击(new List<string>() { "快进", "战斗" }, 2, false);

                    if (!检查下载 && 快进)
                    {
                        break;
                    }

                }

                500.SleepThread();

                MouseClike.Instance.ClickMouse(1300, 400, 200);
            }

            if (YoloShiBie.Instance.Shibie点击("大区", 50, false))
            {
                var 返回数据 = ShiBieCGPU(new List<string> { "大区" });
                if (返回数据.Item2)
                {
                    var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[0]);
                    if (rt.res && !rt.text.Contains(model.Region) && !string.IsNullOrEmpty(model.Region))
                    {
                        flowControl = QueRen检测到指定目标(ShibieQR("大区", "已有角色", 6), "已有角色", 0, () =>
                        {

                            flowControl = QueRen检测到指定目标(ShibieQR("已有角色", "区服", 3), "选择区服", 0, () =>
                            {
                                var 区服 = ShiBieCGPU(new List<string> { "区服" });
                                if (区服.Item2)
                                {
                                    for (int i = 0; i < 区服.Item1.Count; i++)
                                    {
                                        rt = YoloShiBie.Instance.ShieBieText(区服.Item1[i]);
                                        if (rt.res && rt.text.Contains(model.Region))
                                            MouseClike.Instance.ClickMouse(区服.Item1[i].基本数据, 100);
                                    }
                                }
                            });
                        });

                        if (flowControl == 0)
                            return false;
                    }
                    else
                    {
                        flowControl = QueRen检测到指定目标(YoloShiBie.Instance.Shibie点击("大区", 3, false), "大区", 0, () =>
                        {
                            var 开始游戏 = YoloShiBie.Instance.Dengdai出现按钮标识("游戏", count: 6);
                            flowControl = QueRen检测到指定目标(开始游戏, "游戏", 0, () =>
                            {
                                1000.SleepThread();
                                YoloShiBie.Instance.Dengdai出现按钮标识("游戏", count: 3);
                                5000.SleepThread();

                                if (YoloShiBie.Instance.Shibie点击("梦幻手游", CanClick: false))
                                    return;
                            });
                        });

                        if (flowControl == 0)
                            return false;
                    }

                }
            }
            else
            {
                QueRen检测到指定目标(false, "大区", 0);
            }

            return true;
        }

        private int anniu取消()
        {
            var 提示框 = TiQuText("提示框");

            if (提示框.res && 提示框.Text.Contains("捉鬼"))
            {
                QueRen();

                return 1;
            }
            else
            {
                var 返回数据 = ShiBieCGPU(new List<string> { "按钮取消" }, false);

                if (返回数据.Item2)
                {
                    //ScreenButton_Click(null, null);
                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                    return 0;

                }

                return -1;
            }
        }
        private bool Quiteam()
        {
            addlog($"任务展开");

            if (YoloShiBie.Instance.Shibie点击("任务展开"))
                1000.SleepThread();


            var 返回数据 = ShiBieCGPU(new List<string> { "队伍列表" });
            addlog($"检测队伍列表:{返回数据.Item2}");
            /// 进入队伍
            if (返回数据.Item2)
            {
                addlog($"双击队伍列表");

                QueRen检测到指定目标(Show队伍状态(返回数据), "退出队伍Show队伍状态", model.duizhang.Handle);

                500.SleepThread();

                addlog($"开始执行退出");

                var flowControl = Return_Fun();

                if (flowControl == 0)
                {
                    addlog($"Quiteam：Return_Fun返回0，手动停止/终止，return false");
                    return false;
                }


                var 队伍状态 = ShiBieCGPU(new List<string> { "队伍状态" });
                if (队伍状态.Item2)
                {
                    var rt = YoloShiBie.Instance.ShieBieText(队伍状态.Item1[0]);
                    addlog($"Quiteam：识别到队伍状态，文字识别res={rt.res}，text=[{rt.text}]");

                    if (rt.res && rt.text.Contains("退出"))
                    {
                        this.addlog($"退出队伍");
                        MouseClike.Instance.ClickMouse(队伍状态.Item1[0].基本数据, 200);
                        500.SleepThread();
                        BackMain();
                        return true;
                    }
                    else if (rt.res && rt.text.Contains("创建"))
                    {
                        addlog($"Quiteam：队伍状态为[创建]，说明已不在队伍中，BackMain后return true");
                        BackMain();
                        return true;
                    }
                    else
                    {
                        addlog($"队伍状态识别错误");
                        QueRen检测到指定目标(false, "队伍状态识别错误", 0);
                    }
                }
                else
                {
                    addlog($"Quiteam：未识别到队伍状态标签，可能队伍面板未展开");
                    QueRen检测到指定目标(队伍状态.Item2, "退出队伍-队伍状态", 0);
                }


                BackMain();
                addlog($"执行退出完毕");

            }
            else
            {
                addlog($"Quiteam：检测队伍列表为False（当前已无队伍），return false");
            }

            return false;
        }

        private bool QueRen()
        {
            if (!YoloShiBie.Instance.Shibie点击("按钮确认"))
            {
                return (YoloShiBie.Instance.Dengdai出现按钮标识("确定", count: 3) || YoloShiBie.Instance.Dengdai出现按钮标识("确认", count: 3));
            }
            else
            {
                return true;
            }
        }

        private void zidong标注json(string name = "", bool Canzidong = false)
        {
            if ((model.CurrTaskQueueName?.Name == EmTaskQueue.出售商品 || model.CurrTaskQueueName?.Name == EmTaskQueue.商品摆摊) && !Canzidong)
                return;
            string Path = AppDomain.CurrentDomain.BaseDirectory + "pic/T1";

            if (!Directory.Exists(Path))
                Directory.CreateDirectory(Path);

            DriveInfo drive = new DriveInfo(System.IO.Path.GetPathRoot(Path));
            if (drive.AvailableFreeSpace < 5 * 1024 * 1024) // 小于5MB 
            {
                addlog("磁盘空间不足，无法保存标注数据。");
                return;
            }
            // 检查文件数量 
            if (name == "小于0.5")
            {
                int fileCount = Directory.GetFiles(Path).Length;

                if (fileCount > 1000)
                    return;
            }

            string fileName = DateTime.Now.ToYYYYMMddHHmmss();
            if (!string.IsNullOrEmpty(name))
                fileName = name + fileName;
            Mat mat = YoloShiBie.Instance.CaptureScreenToMat(APPData.Instance.MainRectangle);

            var 返回数据T = ShiBieCGPUT(图片: mat.ToBitmap());
            if (返回数据T.Item2 && 返回数据T.Closelabs.lessthan || Canzidong)
            {
                mat.SaveImage($@"{Path}\{fileName}.png");
                ImageData imageData = new ImageData()
                {
                    version = "5.1.1",
                    flags = new Dictionary<string, object>(),
                    imagePath = fileName + ".png",
                    imageData = mat.ToBitmap().ToBase64String(),
                    imageHeight = mat.Height,
                    imageWidth = mat.Width,
                    shapes = new List<Model.Shape>(),
                };

                for (int mm = 0; mm < 返回数据T.Item1.Count; mm++)
                {
                    System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle(
                        (int)返回数据T.Item1[mm].基本数据[0], (int)返回数据T.Item1[mm].基本数据[1],
                        (int)返回数据T.Item1[mm].基本数据[2], (int)返回数据T.Item1[mm].基本数据[3]);
                    List<List<double>> points = new List<List<double>>() {
                                            new List<double> { 矩形.Left, 矩形.Top },
                                            new List<double> { 矩形.Right, 矩形.Bottom }
                                        };

                    string label = 返回数据T.labs[mm];

                    if (返回数据T.Item1[mm].Lessthan)
                        label += $"_0.5t";

                    imageData.shapes.Add(new Model.Shape()
                    {
                        shape_type = "rectangle",
                        flags = new Dictionary<string, object>(),
                        group_id = null,
                        label = label,
                        points = points
                    });
                }

                // 使用IOU-based去重逻辑替换GroupBy
                imageData.shapes = RemoveOverlappingShapes(imageData.shapes);

                string jsonStringed = JsonConvert.SerializeObject(imageData, Formatting.Indented);

                System.IO.File.WriteAllText($@"{Path}\{fileName}.json", jsonStringed);

            }
        }

        // IOU计算函数
        private double CalculateIOU(List<List<double>> box1, List<List<double>> box2)
        {
            // 确保box的坐标是[x1, y1, x2, y2]格式，其中x1 < x2, y1 < y2
            double x1_1 = Math.Min(box1[0][0], box1[1][0]);
            double y1_1 = Math.Min(box1[0][1], box1[1][1]);
            double x2_1 = Math.Max(box1[0][0], box1[1][0]);
            double y2_1 = Math.Max(box1[0][1], box1[1][1]);

            double x1_2 = Math.Min(box2[0][0], box2[1][0]);
            double y1_2 = Math.Min(box2[0][1], box2[1][1]);
            double x2_2 = Math.Max(box2[0][0], box2[1][0]);
            double y2_2 = Math.Max(box2[0][1], box2[1][1]);

            // 计算交集区域
            double x1 = Math.Max(x1_1, x1_2);
            double y1 = Math.Max(y1_1, y1_2);
            double x2 = Math.Min(x2_1, x2_2);
            double y2 = Math.Min(y2_1, y2_2);

            // 计算交集面积
            double intersection = Math.Max(0, x2 - x1) * Math.Max(0, y2 - y1);

            // 计算两个矩形的面积
            double area1 = (x2_1 - x1_1) * (y2_1 - y1_1);
            double area2 = (x2_2 - x1_2) * (y2_2 - y1_2);

            // 计算并集面积
            double union = area1 + area2 - intersection;

            // 计算IOU
            if (union == 0)
                return 0;
            return intersection / union;
        }

        // 移除重叠的标注框
        private List<Model.Shape> RemoveOverlappingShapes(List<Model.Shape> shapes)
        {
            List<Model.Shape> nonOverlappingShapes = new List<Model.Shape>();

            foreach (var shape in shapes)
            {
                // 检查当前标注框是否与已保留的标注框高度重合
                bool isOverlapping = false;
                foreach (var existingShape in nonOverlappingShapes)
                {
                    // 计算IOU
                    double iou = CalculateIOU(shape.points, existingShape.points);
                    // 如果IOU大于0.8，则认为是高度重合
                    if (iou > 0.5)
                    {
                        isOverlapping = true;
                        break;
                    }
                }
                // 如果不重合，则保留
                if (!isOverlapping)
                {
                    nonOverlappingShapes.Add(shape);
                }
            }

            return nonOverlappingShapes;
        }

        private void zidong标注(int count = -1)
        {
            var dialog = new FolderBrowserDialog
            {
                Description = "请选择保存图像的文件夹",
                UseDescriptionForTitle = true,
                SelectedPath = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                ShowNewFolderButton = true
            };

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                string Path = dialog.SelectedPath;

                // 获取指定目录下所有文件
                string[] Allfiles = Directory.GetFiles(Path, "*.json");

                for (int i = 0; i < Allfiles.Length; i++)
                {
                    string jsonStringed = System.IO.File.ReadAllText(Allfiles[i]);


                    ImageData imageData = JsonConvert.DeserializeObject<ImageData>(jsonStringed);
                    int OldCount = imageData.shapes.Count;
                    // 去重处理
                    imageData.shapes = imageData.shapes
                        .GroupBy(s => s, comparer)
                        .Select(g => g.First())
                        .ToList();

                    int NewCount = imageData.shapes.Count;

                    if (OldCount != NewCount)
                    {
                        jsonStringed = JsonConvert.SerializeObject(imageData, Formatting.Indented);
                        System.IO.File.WriteAllText(Allfiles[i], jsonStringed);
                    }

                }

                System.Windows.MessageBox.Show("OK");
            }
        }

        private void chushou宝石精铁制造书()
        {
            var flowControl = Return_Fun();

            if (flowControl == 0)
                return;

            var 返回数据 = ShiBieCGPU(new List<string> { "百炼精铁", "制造书" });

            if (返回数据.Item2)
            {
                this.addlog("循环点击出售");

                for (int i = 0; i < 返回数据.Item1.Count; i++)
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;
                    MouseClike.Instance.ClickMouse(返回数据.Item1[i].基本数据, 1000);

                    var 等级 = ShiBieCGPU(new List<string> { "等级" });
                    if (等级.Item2 && 等级.Item1.Count == 1)
                    {
                        var rt = YoloShiBie.Instance.ShieBieNum(等级.Item1[0]);
                        this.addlog($"判断等级{rt.Nums}");

                        if (rt.res && rt.Nums < 80)
                        {
                            this.addlog($"符合售卖条件：{rt.Nums}");

                            YoloShiBie.Instance.Dengdai出现按钮标识("商会出售", count: 2);

                            YoloShiBie.Instance.Dengdai出现按钮标识("出售", count: 2);
                            YoloShiBie.Instance.Dengdai出现按钮标识("出售", count: 2);

                        }
                    }
                    else
                    {
                        if (等级.Item2)
                            MouseClike.Instance.ClickMouse(等级.Item1[0].基本数据, 200);
                    }

                    500.SleepThread();

                }

                500.SleepThread();

                YoloShiBie.Instance.Dengdai出现按钮标识("整理", count: 2);

            }

            for (int i1 = 0; i1 < 3; i1++)
            {
                flowControl = Return_Fun();

                if (flowControl == 0)
                    return;

                返回数据 = ShiBieCGPU(new List<string> { "宝石" });

                if (返回数据.Item2)
                {
                    flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;

                    this.addlog("循环点击出售");

                    for (int i = 0; i < 返回数据.Item1.Count; i++)
                    {
                        flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;
                        MouseClike.Instance.ClickMouse(返回数据.Item1[i].基本数据, 1000);

                        YoloShiBie.Instance.Dengdai出现按钮标识("更多", count: 2);

                        if (YoloShiBie.Instance.Dengdai出现按钮标识("商会出售", count: 2))
                        {
                            YoloShiBie.Instance.Dengdai出现按钮标识("出售", count: 2);
                            YoloShiBie.Instance.Dengdai出现按钮标识("出售", count: 2);
                        }
                        else
                        {
                            var ShibieTextstr = TiQuText("物品名称");
                            if (ShibieTextstr.res && ShibieTextstr.Text.Contains("宝石"))
                            {
                                YoloShiBie.Instance.Dengdai出现按钮标识("分解", count: 2);
                                QueRen();
                            }
                        }

                        500.SleepThread();

                    }

                    500.SleepThread();

                    YoloShiBie.Instance.Dengdai出现按钮标识("整理", count: 2);

                }

            }

        }

        private void Getpackage(float[] 基本数据, (bool res, string Text) ShibieTextstr)
        {
            var packages = APPData.Instance.AllSetting.Where(W => W.Name.Contains("package"));

            foreach (var item in packages)
            {
                List<string> result = item.Value.Split(',')
                                    .Select(s => s.Trim())  // 移除每个元素前后的空格
                                    .Where(s => !string.IsNullOrWhiteSpace(s)) // 过滤空项
                                    .ToList();

                if (item.Name == "package1")
                {
                    if (result.Any(item => ShibieTextstr.Text.Contains(item)))
                    {
                        if (ShibieTextstr.Text.Contains("九转金丹") || ShibieTextstr.Text.Contains("修炼果"))
                        {
                            YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);
                            YoloShiBie.Instance.Dengdai出现按钮标识(falgs: new List<string> { "使用修炼果", "使用修炼丹" }, count: 3);
                            BackMain();
                            1000.SleepThread();

                        }
                        else if (ShibieTextstr.Text.Contains("阵法残卷"))
                        {
                            YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);
                        }
                        else if (ShibieTextstr.Text.Contains("洞冥记"))
                        {
                            YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);
                            500.SleepThread();
                            var 返回数据 = ShiBieCGPU(new List<string> { "锁" });
                            if (返回数据.Item2)
                            {
                                for (int i = 0; i < 返回数据.Item1.Count; i++)
                                    MouseClike.Instance.ClickMouse(返回数据.Item1[i].基本数据);
                                BackMain();
                            }


                        }
                        else if (ShibieTextstr.Text.Contains("阵法书"))
                        {
                            YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);

                            if (YoloShiBie.Instance.Dengdai出现按钮标识("提升", count: 3))
                            {
                                YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);
                                BackMain();
                                BackMain();
                            }
                            else
                            {
                                YoloShiBie.Instance.Dengdai出现按钮标识("学习", count: 3);
                                BackMain();
                            }

                        }
                        else
                        {
                            for (int i3 = 0; i3 < 100; i3++)
                            {
                                QueRen();
                                if (!YoloShiBie.Instance.Dengdai出现按钮标识(falgs: new List<string> { "使用", "批量使用" }, count: 3))
                                {
                                    break;
                                }
                            }
                        }
                        break;
                    }

                }
                else if (item.Name == "package2")
                {
                    if (result.Any(item => ShibieTextstr.Text.Contains(item)))
                    {
                        for (int i3 = 0; i3 < 20; i3++)
                        {
                            MouseClike.Instance.ClickMouse(基本数据, 200);

                            if (!YoloShiBie.Instance.Dengdai出现按钮标识("合成", count: 3))
                            {
                                break;
                            }
                        }

                        break;

                    }

                }
                else if (item.Name == "package3")
                {
                    if (result.Any(item => ShibieTextstr.Text.Contains(item)))
                    {
                        YoloShiBie.Instance.Dengdai出现按钮标识("查看", count: 3);
                        YoloShiBie.Instance.Dengdai出现按钮标识("收入", count: 6);
                        break;
                    }

                }
                else if (item.Name == "package4")
                {
                    if (result.Any(item => ShibieTextstr.Text.Contains(item)))
                    {
                        YoloShiBie.Instance.Dengdai出现按钮标识("丢弃", count: 3);
                        YoloShiBie.Instance.Dengdai出现按钮标识("定", count: 3);
                        YoloShiBie.Instance.Dengdai出现按钮标识("确", count: 3);
                        anniu取消();
                        break;
                    }

                }
                else if (item.Name == "package5")
                {
                    if (result.Any(item => ShibieTextstr.Text.Contains(item)))
                    {
                        YoloShiBie.Instance.Dengdai出现按钮标识("收入", count: 3);
                        break;
                    }

                }
            }
        }


        private void OnPrivateMessageReceived(string user, string message)
        {
            Dispatcher.Invoke(async () =>
            {
                // 处理接收到的私人消息
                Console.WriteLine($"收到私人消息来自 {user}: {message}");

                // 处理私人消息，与普通消息处理逻辑相同
                switch (message)
                {
                    case string msg when msg.Contains("关机"):
                        Console.WriteLine("执行关机相关操作");
                        // 执行关机操作
                        if (ShutdownHelper.Shutdown())
                            Console.WriteLine("关机命令已执行");
                        else
                            Console.WriteLine("关机命令执行失败");
                        break;

                    case string msg when msg.Contains("重启"):
                        Console.WriteLine("执行重启相关操作");
                        // 执行重启操作
                        if (ShutdownHelper.Restart())
                            Console.WriteLine("重启命令已执行");
                        else
                            Console.WriteLine("重启命令执行失败");
                        break;

                    case string msg when msg.Contains("暂停/开始"):
                        Console.WriteLine("执行暂停/开始相关操作");
                        // 执行暂停/开始操作
                        if (startbtn.Content.ToString() == "暂停")
                        {
                            暂停();
                            Console.WriteLine("程序已暂停");
                        }
                        else if (startbtn.Content.ToString() == "开始")
                        {
                            this.Dispatcher.Invoke(() =>
                            {
                                startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                            });
                            Console.WriteLine("程序已开始");
                        }
                        break;
                    case string msg when msg.Contains("重新发送任务队列"):
                        Console.WriteLine("执行重新发送任务队列操作");
                        // 重新发送任务队列
                        try
                        {
                            if (_signalRHelper != null && clientStatus != null)
                            {
                                string json = GetAllTaskQueueJson();
                                clientStatus.Screenshot = json;
                                clientStatus.UploadedAt = DateTime.Now;
                                await _signalRHelper.SendMessageToGroupAsync(APPData.Instance.hubsModel.UserName, APPData.Instance.hubsModel.GroupName, clientStatus);
                                Console.WriteLine($"任务队列已重新发送，内容: {json}");
                            }
                            else
                            {
                                Console.WriteLine("重新发送任务队列失败：_signalRHelper或clientStatus为null");
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"重新发送任务队列失败：{ex.Message}");
                        }
                        break;

                    case string msg when msg.Contains("截图"):
                        Console.WriteLine("执行截图相关操作");
                        // 执行截图操作
                        try
                        {
                            // 保存为临时文件
                            string tempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"screenshot_{System.Guid.NewGuid()}.png");

                            // 捕获屏幕并保存
                            Mat mat = YoloShiBie.Instance.CaptureScreenToMat(APPData.Instance.MainRectangle, tempPath);

                            // 上传截图
                            if (_signalRHelper != null && clientStatus != null)
                            {
                                var result = await _signalRHelper.UploadClientScreenshotAsync(clientStatus.ClientId, tempPath);
                                Console.WriteLine($"截图上传成功，ID: {result.Id}");
                            }
                            else
                            {
                                Console.WriteLine("截图上传失败：_signalRHelper或clientStatus为null");
                            }

                            // 清理临时文件
                            if (System.IO.File.Exists(tempPath))
                            {
                                System.IO.File.Delete(tempPath);
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"截图操作失败: {ex.Message}");
                        }
                        break;
                    case string msg when msg.Contains("显示"):
                        Console.WriteLine("执行显示相关操作");
                        // 执行显示操作
                        this.Dispatcher.Invoke(() =>
                        {
                            MainUniGrid.Visibility = MainUniGrid.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                        });
                        break;
                    case string msg when msg.Contains("排列"):
                        Console.WriteLine("执行排列相关操作");
                        // 执行排列操作
                        ProcessWindowActivator.PaiWindow();
                        break;
                    default:
                        Console.WriteLine("未识别指令");
                        break;
                }

            });

        }

        private void OnTaskQueueUpdateReceived(string taskQueueJson)
        {
            try
            {
                this.addlog("收到远程任务队列更新");

                RemoteUpdateTaskQueue(taskQueueJson);
            }
            catch (Exception ex)
            {
                this.addlog($"远程任务队列更新失败: {ex.Message}", 1);
            }
        }

        public void RemoteUpdateTaskQueue(string taskQueueJson)
        {
            try
            {
                var settings = new JsonSerializerSettings
                {
                    NullValueHandling = NullValueHandling.Ignore
                };

                var remoteTasks = JsonConvert.DeserializeObject<List<TaskQueue>>(taskQueueJson, settings);
                if (remoteTasks == null || remoteTasks.Count == 0)
                    return;

                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    model.AllTaskQueue.Clear();

                    foreach (var task in remoteTasks)
                    {
                        if (task.Name != EmTaskQueue.None)
                        {
                            var newTask = new TaskQueue
                            {
                                Id = Guid.NewGuid(),
                                Name = task.Name,
                                Executed = false
                            };
                            model.VerificationTaskQueueAction(newTask);
                            model.AllTaskQueue.Add(newTask);
                        }
                    }

                });

                this.addlog("任务队列已远程更新");
            }
            catch (Exception ex)
            {
                this.addlog($"远程更新任务队列失败: {ex.Message}", 1);
            }
        }

        /// <summary>
        /// 信号R消息发送定时器处理方法
        /// </summary>
        private async void SignalRMessageTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                if (ProcessWindowActivator.GetWindows().Count != 5)
                {
                    return;
                }


                if (_signalRHelper != null && clientStatus != null)
                {
                    //Mat mat = YoloShiBie.Instance.CaptureScreenToMat(APPData.Instance.MainRectangle);

                    //// 压缩截图
                    //string screenshotBase64 = CompressMatToBase64(mat, quality: 75, maxWidth: 1280, maxHeight: 720);

                    //screenshotBase64 = screenshotBase64.CompressToBase64();

                    //// 释放Mat资源
                    //mat?.Dispose();

                    // 准备角色任务完成状态
                    var taskStatusList = new List<Liang.Model.TaskStatus>();
                    foreach (var item in model.角色任务完成状态)
                    {
                        try
                        {
                            var taskStatus = new Liang.Model.TaskStatus
                            {
                                Handle = item.Handle,
                                HandleValue = item.Handle.ToInt64(),
                                ClientId = clientStatus.ClientId,
                                Status = item.Status,
                                Repair = item.Repair,
                                Name = item.Name,
                                Title = item.Title,
                                Iscaptain = item.Iscaptain,
                                IssetheadPic = item.IssetheadPic,
                                HYZ = item.HYZ,
                                GoldCoin = item.GoldCoin,
                                SilverCoin = item.SilverCoin
                            };
                            taskStatusList.Add(taskStatus);
                            if (!string.IsNullOrWhiteSpace(taskStatus.Handle.ToString()))
                                await _signalRHelper.CreateTaskStatusAsync(taskStatus);
                        }
                        catch (Exception ex)
                        {
                            // 忽略异常，避免影响主流程
                        }
                    }

                    //string taskStatusJson = Newtonsoft.Json.JsonConvert.SerializeObject(taskStatusList);
                    // 创建序列化设置
                    string json = GetAllTaskQueueJson();

                    clientStatus = new ClientStatus()
                    {
                        Id = clientStatus.Id,
                        ClientId = clientStatus.ClientId,
                        GameRegion = model.Region,
                        IsLuxuryClothing = model.IsQXF,
                        CurrentTask = model.CurrTaskQueueName?.Name.ToString(),
                        Status = APPData.Instance.Status,
                        Screenshot = json,
                        UploadedAt = DateTime.Now,
                        CreatedAt = DateTime.Now
                    };

                    await _signalRHelper.SendMessageToGroupAsync(APPData.Instance.hubsModel.UserName, APPData.Instance.hubsModel.GroupName, clientStatus);
                }
            }
            catch (Exception ex)
            {
                // 忽略异常，确保定时器继续运行
            }
        }

        private string GetAllTaskQueueJson()
        {
            var settings = new JsonSerializerSettings
            {
                // 指定日期格式，避免解析问题
                DateFormatString = "yyyy-MM-ddTHH:mm:ss.fff",
                Formatting = Formatting.None, // 美化格式，方便调试
                NullValueHandling = NullValueHandling.Ignore,

                // 如果 TaskQueue 有循环引用，需要处理
                ReferenceLoopHandling = ReferenceLoopHandling.Ignore
            };

            string json = JsonConvert.SerializeObject(model.AllTaskQueue, settings);
            return json;
        }

        /// <summary>
        /// 压缩Mat图像为Base64字符串
        /// </summary>
        /// <param name="mat">OpenCV Mat图像</param>
        /// <param name="quality">压缩质量，1-100，默认75</param>
        /// <param name="maxWidth">最大宽度，默认1280</param>
        /// <param name="maxHeight">最大高度，默认720</param>
        /// <returns>Base64编码的压缩截图</returns>
        private string CompressMatToBase64(Mat mat, int quality = 75, int maxWidth = 1280, int maxHeight = 720)
        {
            try
            {
                if (mat == null || mat.Empty())
                {
                    return string.Empty;
                }

                // 计算缩放后的尺寸
                int newWidth = mat.Width;
                int newHeight = mat.Height;

                if (mat.Width > maxWidth || mat.Height > maxHeight)
                {
                    double ratioX = (double)maxWidth / mat.Width;
                    double ratioY = (double)maxHeight / mat.Height;
                    double ratio = Math.Min(ratioX, ratioY);

                    newWidth = (int)(mat.Width * ratio);
                    newHeight = (int)(mat.Height * ratio);
                }

                // 缩放图像
                Mat resizedMat = new Mat();
                if (newWidth != mat.Width || newHeight != mat.Height)
                {
                    Cv2.Resize(mat, resizedMat, new OpenCvSharp.Size(newWidth, newHeight), 0, 0, InterpolationFlags.Area);
                }
                else
                {
                    resizedMat = mat.Clone();
                }

                // 转换为Bitmap
                using (Bitmap bitmap = resizedMat.ToBitmap())
                {
                    // 压缩为JPEG并转换为Base64
                    using (MemoryStream ms = new MemoryStream())
                    {
                        // 创建JPEG编码器参数
                        System.Drawing.Imaging.EncoderParameters encoderParams = new System.Drawing.Imaging.EncoderParameters(1);
                        encoderParams.Param[0] = new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);

                        // 获取JPEG编码器
                        System.Drawing.Imaging.ImageCodecInfo jpegCodec = GetEncoder(System.Drawing.Imaging.ImageFormat.Jpeg);

                        if (jpegCodec != null)
                        {
                            bitmap.Save(ms, jpegCodec, encoderParams);
                        }
                        else
                        {
                            bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
                        }

                        byte[] imageBytes = ms.ToArray();

                        // 释放资源
                        resizedMat.Dispose();

                        return System.Convert.ToBase64String(imageBytes);
                    }
                }
            }
            catch (Exception ex)
            {
                // 压缩失败，返回空字符串
                return string.Empty;
            }
        }

        /// <summary>
        /// 获取指定图像格式的编码器
        /// </summary>
        private System.Drawing.Imaging.ImageCodecInfo GetEncoder(System.Drawing.Imaging.ImageFormat format)
        {
            System.Drawing.Imaging.ImageCodecInfo[] codecs = System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders();
            foreach (System.Drawing.Imaging.ImageCodecInfo codec in codecs)
            {
                if (codec.FormatID == format.Guid)
                {
                    return codec;
                }
            }
            return null;
        }

        /// <summary>
        /// 按钮使用
        /// </summary>
        private void ShiYong(int count = 3)
        {
            List<string> strings = new List<string>() { "上古", "记刊" };
            for (int i1 = 0; i1 < count; i1++)
            {
                var 使用弹窗 = ShiBieCGPUT(new List<string> { "使用弹窗" });

                if (使用弹窗.Item2)
                {
                    var res = TiQuText("使用弹窗", 3);

                    if (res.res && strings.Any(S => res.Text.Contains(S)))
                    {
                        System.Drawing.Rectangle 矩形1 = new System.Drawing.Rectangle(
                            (int)使用弹窗.Item1[0].基本数据[0], (int)使用弹窗.Item1[0].基本数据[1],
                            (int)使用弹窗.Item1[0].基本数据[2], (int)使用弹窗.Item1[0].基本数据[3]);

                        var guanbi = ShiBieCGPUT(new List<string> { "按钮关闭" }, false);
                        if (guanbi.Item2)
                            for (int i2 = 0; i2 < guanbi.Item1.Count; i2++)
                            {
                                var flowControl = Return_Fun();

                                if (flowControl == 0)
                                    return;
                                System.Drawing.Rectangle 矩形2 = new System.Drawing.Rectangle(
                                    (int)guanbi.Item1[i2].基本数据[0], (int)guanbi.Item1[i2].基本数据[1],
                                    (int)guanbi.Item1[i2].基本数据[2], (int)guanbi.Item1[i2].基本数据[3]);

                                if (矩形1.IntersectsWith(矩形2))
                                {
                                    MouseClike.Instance.ClickMouse(guanbi.Item1[i2].基本数据, 200);
                                    break;
                                }
                            }

                        continue;
                    }

                    1000.SleepThread();
                    // 点击第一个
                    YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);
                    1000.SleepThread();
                }
            }
        }

        /// <summary>
        /// 使用弹窗自动处理（ShiBieCGPU 回调专用，优化版）。
        /// 相对 ShiYong() 的三点优化：
        /// 1) 关闭按钮判定改为「按钮中心点落在弹窗矩形内」，比原「矩形相交」更精确，避免点到弹窗外/相邻的关闭按钮；
        ///    找不到时再回退到矩形相交判定，保证兼容性不丢行为。
        /// 2) 命中"上古/记刊"并关闭弹窗后，继续下一轮尝试（不再像 ShiYong 那样白白消耗一次循环次数）。
        /// 3) 弹窗消失立即结束，不做多余等待。
        /// </summary>
        private void 处理使用弹窗()
        {
            List<string> 弹窗关键词 = new List<string>() { "上古", "记刊" };

            {
                var flowControl = Return_Fun();

                if (flowControl == 0)
                    return;

                var 使用弹窗 = ShiBieCGPUT(new List<string> { "使用弹窗" });

                // 弹窗已消失，无需继续
                if (!使用弹窗.Item2)
                    return;

                var res = TiQuText("使用弹窗", 1);

                if (res.res && 弹窗关键词.Any(S => res.Text.Contains(S)))
                {
                    System.Drawing.Rectangle 弹窗矩形 = new System.Drawing.Rectangle(
                        (int)使用弹窗.Item1[0].基本数据[0], (int)使用弹窗.Item1[0].基本数据[1],
                        (int)使用弹窗.Item1[0].基本数据[2], (int)使用弹窗.Item1[0].基本数据[3]);

                    var guanbi = ShiBieCGPUT(new List<string> { "按钮关闭" }, false);

                    bool 已点击关闭 = false;

                    if (guanbi.Item2)
                    {
                        // 优先：按钮中心点落在弹窗矩形内（更精确）
                        for (int i2 = 0; i2 < guanbi.Item1.Count; i2++)
                        {
                            int 中心X = (int)(guanbi.Item1[i2].基本数据[0] + guanbi.Item1[i2].基本数据[2] / 2);
                            int 中心Y = (int)(guanbi.Item1[i2].基本数据[1] + guanbi.Item1[i2].基本数据[3] / 2);

                            if (弹窗矩形.Contains(中心X, 中心Y))
                            {
                                MouseClike.Instance.ClickMouse(guanbi.Item1[i2].基本数据, 200);
                                已点击关闭 = true;
                                break;
                            }
                        }

                        // 回退：矩形相交（兼容关闭按钮部分落在弹窗外的情况）
                        if (!已点击关闭)
                        {
                            for (int i2 = 0; i2 < guanbi.Item1.Count; i2++)
                            {
                                System.Drawing.Rectangle 关闭矩形 = new System.Drawing.Rectangle(
                                    (int)guanbi.Item1[i2].基本数据[0], (int)guanbi.Item1[i2].基本数据[1],
                                    (int)guanbi.Item1[i2].基本数据[2], (int)guanbi.Item1[i2].基本数据[3]);

                                if (弹窗矩形.IntersectsWith(关闭矩形))
                                {
                                    MouseClike.Instance.ClickMouse(guanbi.Item1[i2].基本数据, 200);
                                    已点击关闭 = true;
                                    break;
                                }
                            }
                        }
                    }


                    return;
                }

                // 正常使用：等待并点击"使用"按钮
                YoloShiBie.Instance.Dengdai出现按钮标识("使用", count: 3);
            }
        }

        /// <summary>
        /// 定时任务
        /// </summary>
        private void dingShiFun(bool CanTime, string msg, DateTime StopexecuteTime, DateTime StratexecuteTime, int index, Action CanOneaction, Action action, int Twoindex = -1, int Timeout = 30)
        {
            if (CanTime)
            {
                string taskName = $"{msg}Timeout";

                var flowControl = Return_Fun();

                if (flowControl == 0)
                    return;
                if (CanOneAll)
                {
                    CanOneAll = false;
                    TimeoutDetection(taskName, DateTime.Now.AddMinutes(Timeout), $"{msg}超时");

                    CanOneaction.Invoke();
                }

                action.Invoke();

            }
            else
            {
                try
                {

                    timeWheel.AddTask($"Stop{msg}", StopexecuteTime, () =>
                    {
                        this.Dispatcher.Invoke(() =>
                        {
                            if (startbtn.Content.ToString() == "暂停")
                                startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                        });
                    });
                }
                catch (Exception ex)
                {

                    throw;
                }


                timeWheel.AddTask($"Strat{msg}", StratexecuteTime, () =>
                {
                    model.AddToTop(new TaskQueue { Name = model.StringToEmTaskQueue(msg) });

                    this.Dispatcher.Invoke(() =>
                    {
                        if (startbtn.Content.ToString() == "开始")
                            startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    });
                });
            }
        }

        /// <summary>
        /// 超时检测
        /// </summary>
        private void TimeoutDetection(string taskName, DateTime executeTime, string Body, int type = 0)
        {

            timeWheel.AddTask(taskName, executeTime, () =>
            {
                try
                {

                    if (taskName == "任务捉鬼Timeout")
                    {
                        任务完成(taskName);
                        return;
                    }
                    else if (taskName == "回家烹饪Timeout")
                    {
                        任务完成(taskName);
                        return;
                    }

                    string computerName1 = Environment.MachineName;
                    string title = "任务超时";
                    if (type == 0)
                        title = "任务超时";
                    else if (type == 1)
                        title = "目标检测失败";
                    QQMail.Instance.SendMail(QQMail.Instance.ToEmail, new System.Net.Mail.MailMessage { Subject = $"{computerName1}，{title}", Body = Body });
                    this.Dispatcher.Invoke(new Action(() =>
                    {
                        if (startbtn.Content.ToString() == "暂停")
                            startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    }));

                    SendAIMessage(@$"{computerName1}{title},{Body}.根据提示先初步分析原因，调用
                                    CheckAndStartGameWindow，获得操作提示进行排除问题");

                    this.addlog($"{computerName1}{title},{Body}", 1);
                }
                catch (Exception ex)
                {

                    throw;
                }

            });
        }

        private void Reset角色任务完成状态()
        {
            CanOneAll = true;

            if (model.角色任务完成状态.Count != 0)
            {
                model.duizhang = model.角色任务完成状态.FirstOrDefault(W => W.Iscaptain == true);
            }
            for (int i = 0; i < model.角色任务完成状态.Count; i++)
            {

                var curr = APPData.Instance.windows.Exists(W => W.Handle == model.角色任务完成状态[i].Handle);
                if (!curr)
                    model.角色任务完成状态.Remove(model.角色任务完成状态[i]);
                else
                    model.角色任务完成状态[i].Status = false;
            }
            for (int i = 0; i < APPData.Instance.windows.Count; i++)
            {
                if (model.角色任务完成状态.Count > i)
                {
                    var Exists = model.角色任务完成状态.Any(W => W.Handle == model.角色任务完成状态[i].Handle);
                    if (Exists)
                        continue;
                }

                var flowControl = Return_Fun();

                if (flowControl == 0)
                    return;
                Mat mat = new Mat();

                var curr = model.角色任务完成状态.FirstOrDefault(W => W.Handle == APPData.Instance.windows[i].Handle);
                if (curr != null)
                    mat = curr.HeadPic;

                model.角色任务完成状态.Add(new TaskStatusItem(APPData.Instance.windows[i].Handle, false, APPData.Instance.windows[i].Title, mat, NameIndex: i));
                if (!副本满对.ContainsKey(APPData.Instance.windows[i].Handle))
                    副本满对.Add(APPData.Instance.windows[i].Handle, false);

            }

            if (model.duizhang != null)
            {
                var curr = model.角色任务完成状态.FirstOrDefault(W => W.Handle == model.duizhang.Handle);
                if (curr == null)
                {
                    model.duizhang = model.角色任务完成状态[0];
                }
                else
                {
                    curr.Iscaptain = true;
                }
            }
            if (model.duizhang == null && model.角色任务完成状态.Count != 0)
                model.duizhang = model.角色任务完成状态[0];

        }

        private void Set角色任务完成状态(nint Ptr, bool value = true)
        {
            var res = model.角色任务完成状态.FirstOrDefault(W => W.Handle == Ptr);
            if (res == null)
            {
                // 窗体尚未登记到完成状态列表（如列表在任务切换/窗口重建后被重置，
                // 或该窗口句柄此前未纳入统计）。直接补登该窗体并置位，
                // 避免 NullReferenceException 导致“接取失败/完成”后窗体状态始终未更新、任务无法结束。
                addlog($"Set角色任务完成状态：窗体 0x{Ptr:X} 不在完成状态列表中，已补登并置 Status={value}");
                res = new TaskStatusItem(Ptr, value, string.Empty, null, NameIndex: model.角色任务完成状态.Count);
                model.角色任务完成状态.Add(res);
                return;
            }
            res.Status = value;
        }

        private TaskStatusItem Get角色任务完成状态(nint? Ptr)
        {
            TaskStatusItem? res = model.角色任务完成状态.FirstOrDefault(W => W.Handle == Ptr);

            if (res == null)
            {

                model.角色任务完成状态.Clear();
                副本满对.Clear();

                addlog("完成开启");
                重新开始();
            }

            return res;
        }

        private (bool res, string Text) Shibie对比Text(List<string> strings, string sign, int Count = 3)
        {
            for (int i = 0; i < Count; i++)
            {
                var 返回数据 = ShiBieCGPU(strings, false);

                if (返回数据.Item2)
                {
                    for (int j = 0; j < 返回数据.Item1.Count; j++)
                    {
                        var flowControl = Return_Fun();

                        if (flowControl == 0)
                            return (false, "");
                        var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[j]);
                        if (rt.res && rt.text.Contains(sign))
                        {
                            MouseClike.Instance.ClickMouse(返回数据.Item1[j].基本数据, 200);

                            return (true, rt.text);
                        }
                    }

                }

                500.SleepThread();
            }

            return (false, "");
        }

        private (bool res, string Text) TiQuText(string strings, int Count = 3)
        {
            for (int i = 0; i < Count; i++)
            {
                var 返回数据 = ShiBieCGPUT(new List<string> { strings }, false);

                if (返回数据.Item2)
                {
                    for (int j = 0; j < 返回数据.Item1.Count; j++)
                    {
                        var flowControl = Return_Fun();

                        if (flowControl == 0)
                            return (false, "");
                        var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[j]);
                        addlog($"ShibieText:{rt.res},{rt.text}");
                        if (rt.res)
                        {
                            return (true, rt.text);
                        }
                    }

                }

                500.SleepThread();
            }

            return (false, "");
        }

        private (bool res, decimal Nums) TiQu数字(List<string> strings, int Count = 3)
        {
            for (int i = 0; i < Count; i++)
            {
                var flowControl = Return_Fun();

                if (flowControl == 0)
                    return (false, -1);

                var 返回数据 = ShiBieCGPUT(strings, false);
                if (返回数据.Item2)
                {
                    var rt = YoloShiBie.Instance.ShieBieNum(返回数据.Item1[0]);
                    addlog($"TiQu数字:{rt.res},{rt.Nums},{rt.text}");

                    if (rt.res)
                    {
                        return (true, rt.Nums);
                    }
                }
            }

            return (false, -1);
        }

        private (bool res, decimal[] Nums) TiQu数字Arr(List<string> strings, int Count = 3)
        {
            for (int i = 0; i < Count; i++)
            {
                //var flowControl = Return_Fun();

                //if (flowControl == 0)
                //    return (false, null);
                var 返回数据 = ShiBieCGPU(strings, false);

                if (返回数据.Item2)
                {
                    var rt = YoloShiBie.Instance.ShieBieNums(返回数据.Item1[0]);
                    addlog($"TiQu数字Arr:{rt.res},{string.Join(" ", rt.Nums)},{rt.text}");
                    if (rt.res)
                    {
                        return (true, rt.Nums);
                    }
                }
            }

            return (false, null);
        }

        private void Denglu()
        {
            if (YoloShiBie.Instance.Shibie点击("登陆界面", 1, false) || YoloShiBie.Instance.Shibie点击("梦幻手游", 1, false))
                SingleLogin();
        }



        /// <summary>
        /// 确认识别
        /// </summary>
        /// <param name="strings">识别标签</param>
        /// <param name="stringsQR">确认标签</param>
        /// <param name="Count"></param>
        /// <param name="CanClick"></param>
        /// <returns></returns>
        private bool ShibieQR(string strings, string stringsQR, int Count = 3, bool CanClick = true)
        {
            for (int i = 0; i < Count; i++)
            {
                var 返回数据QR = ShiBieCGPUT(new List<string> { stringsQR }, 置信度: 0.3f, 不启用精准比对: false);

                if (返回数据QR.Item2)
                {
                    return true;
                }

                var 返回数据 = ShiBieCGPUT(new List<string> { strings }, 置信度: 0.3f, 不启用精准比对: false);

                if (返回数据.Item2)
                {
                    if (CanClick)
                        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                    for (int i2 = 0; i2 < Count; i2++)
                    {
                        var flowControl = Return_Fun();

                        if (flowControl == 0)
                            return false;

                        返回数据QR = ShiBieCGPUT(new List<string> { stringsQR }, 置信度: 0.3f, 不启用精准比对: false);

                        if (返回数据QR.Item2)
                        {
                            return true;
                        }
                    }

                }

                200.SleepThread();
            }

            return false;
        }

        private void 关闭活动提示(bool perform = false)
        {
            var 返回数据 = ShiBieCGPUT(new List<string> { "活动提示" }, false);
            if (返回数据.Item2)
            {
                var guanbi = ShiBieCGPUT(new List<string> { "按钮关闭" }, false);
                if (guanbi.Item2)
                {
                    System.Drawing.Rectangle 矩形1 = new System.Drawing.Rectangle(
                        (int)返回数据.Item1[0].基本数据[0], (int)返回数据.Item1[0].基本数据[1],
                        (int)返回数据.Item1[0].基本数据[2], (int)返回数据.Item1[0].基本数据[3]);

                    for (int i2 = 0; i2 < guanbi.Item1.Count; i2++)
                    {
                        var flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;
                        System.Drawing.Rectangle 矩形2 = new System.Drawing.Rectangle(
                            (int)guanbi.Item1[i2].基本数据[0], (int)guanbi.Item1[i2].基本数据[1],
                            (int)guanbi.Item1[i2].基本数据[2], (int)guanbi.Item1[i2].基本数据[3]);

                        if (矩形1.IntersectsWith(矩形2))
                        {
                            MouseClike.Instance.ClickMouse(guanbi.Item1[i2].基本数据, 200);
                            return;
                        }
                    }


                }
            }
        }

        private void Main解散队伍(bool CanBackMain = true)
        {
            // TODO 副本完成 开启下一副本
            返回数据 = ShiBieCGPU(new List<string> { "功能活动" });
            if (返回数据.Item2)
            {
                返回数据 = ShiBieCGPU(new List<string> { "队伍列表" });
                /// 进入队伍
                if (返回数据.Item2)
                {

                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 200);
                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 200);

                    解散队伍(CanBackMain);

                }
            }
        }

        private void 解散队伍(bool CanBackMain = true)
        {
            for (int i = 0; i < 3; i++)
            {
                var flowControl = Return_Fun();

                if (flowControl == 0)
                    return;
                返回数据 = ShiBieCGPU(new List<string> { "队伍状态" });
                if (返回数据.Item2)
                {
                    var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[0]);

                    if (rt.res && rt.text.Contains("退出"))
                    {
                        this.addlog($"解散队伍");

                        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 200);
                        100.SleepThread();
                    }
                    else
                        break;
                }
            }

            if (CanBackMain)
                BackMain();
        }

        /// <summary>
        /// 校验指定窗口的角色任务是否已完成。
        /// 若已完成则不执行 action，并返回 true；否则执行 action，并返回传入的 CanEnd 值。
        /// </summary>
        /// <param name="Ptr">窗口句柄</param>
        /// <param name="CanEnd">未完成时返回的默认值</param>
        /// <param name="action">未完成任务时执行的操作</param>
        /// <returns>该窗口任务是否已完成</returns>
        private bool 校验(nint Ptr, bool CanEnd, Action action)
        {
            SetHeadPic(Ptr);

            if (!Get角色任务完成状态(Ptr).Status)
            {
                action.Invoke();
                return CanEnd;
            }

            return true;
        }

        private bool 任务完成(string msg, int TrueCount = 5, TaskQueue task = null)
        {
            int AddCount = model.角色任务完成状态.Where(W => W.Status).Count();

            if (model.角色任务完成状态.Count < TrueCount)
            {
                TrueCount = model.角色任务完成状态.Count;
            }

            if (AddCount >= TrueCount)
            {
                Reset角色任务完成状态();

                this.addlog(msg + "_完成");

                timeWheel.CancelTask(msg);

                CanOneAll = true;
                if (task != null)
                {
                    model.AddToTop(task);
                }

                if (model.CurrTaskQueueName.Executed)
                {


                    model.CurrTaskQueueName = GetCurrTaskQueueName();
                    try
                    {
                        this.addlog($"--------------获取下一个执行：{model.CurrTaskQueueName?.Name.ToString()}-------------");
                    }
                    catch (Exception)
                    {
                    }
                }
                else
                {
                    this.addlog($"--------------当前执行未执行：{model.CurrTaskQueueName?.Name.ToString()}-------------");
                }

                RestartCount = 0;

                return true;
            }

            return false;
        }

        private bool 任务完成(string msg)
        {
            Reset角色任务完成状态();

            this.addlog(msg + "-完成");

            timeWheel.CancelTask(msg);

            CanOneAll = true;

            if (model.CurrTaskQueueName.Executed)
            {
                if (model.RandomWaitEnabled)
                {
                    Random random = new Random();
                    int waitMinutes = random.Next(3, 11);
                    int waitMilliseconds = waitMinutes * 60 * 1000;
                    this.addlog($"--------------随机等待{waitMinutes}分钟开始-------------");
                    waitMilliseconds.SleepThread();
                    this.addlog($"--------------随机等待{waitMinutes}分钟结束-------------");
                }

                model.CurrTaskQueueName = GetCurrTaskQueueName();

                try
                {
                    this.addlog($"--------------获取下一个执行：{model.CurrTaskQueueName?.Name.ToString()}-------------");
                }
                catch (Exception ex)
                {
                    addlog(ex.ToString(), 1);
                }
            }
            else
            {
                this.addlog($"--------------当前执行未执行：{model.CurrTaskQueueName?.Name.ToString()}-------------");
            }

            RestartCount = 0;

            return true;
        }

        TaskQueue GetCurrTaskQueueName()
        {
            var res = model.GetQueue();

            if (res.Item1)
            {
                return res.Item2;
            }
            else
            {
                this.Dispatcher.Invoke(new Action(() =>
                {
                    if (startbtn.Content.ToString() == "暂停")
                        startbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                }));
                return null;
            }
        }

        /// <summary>
        /// 修改组队目标、匹配等级、自动匹配
        /// </summary>
        private void FormTeam2()
        {
            YoloShiBie.Instance.Dengdai出现按钮标识("便捷组队", count: 15);

            for (int i = 0; i < 3; i++)
            {
                var flowControl = Return_Fun();

                if (flowControl == 0)
                    return;
                返回数据 = ShiBieCGPU(new List<string> { "队伍状态" });
                if (返回数据.Item2)
                {
                    var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[0]);
                    if (rt.res && rt.text == "创建队伍")
                    {
                        MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                    }
                    else
                        break;
                }
            }


            返回数据 = ShiBieCGPU(new List<string> { "修改目标" });
            if (返回数据.Item2)
            {
                MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);

                for (int i = 0; i < 20; i++)
                {
                    var flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;
                    返回数据 = ShiBieCGPU(new List<string> { "匹配等级" });
                    if (返回数据.Item2)
                    {
                        var rt = YoloShiBie.Instance.ShieBieNum(返回数据.Item1[0]);
                        if (rt.res && rt.Nums >= 69)
                        {
                            QueRen();
                            break;
                        }
                        else
                        {
                            区域上划(返回数据.Item1[0]);
                        }
                    }
                }
            }


            返回数据 = ShiBieCGPU(new List<string> { "队伍自动匹配" });
            if (返回数据.Item2)
            {
                var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[0]);
                if (rt.res && rt.text.Contains("自动匹配"))
                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
            }
        }

        private void 区域上划(yolo数据 返回数据)
        {
            System.Drawing.Rectangle rectangle = new System.Drawing.Rectangle((int)返回数据.基本数据[0], (int)返回数据.基本数据[1], (int)返回数据.基本数据[2] + 30, (int)返回数据.基本数据[3] + 20);
            System.Drawing.Point topCenter = new System.Drawing.Point(
                                                 rectangle.X + (rectangle.Width / 2), // X坐标：左边界 + 宽度的一半
                                                 rectangle.Y);
            System.Drawing.Point bottomCenter = new System.Drawing.Point(
                                                 rectangle.X + (rectangle.Width / 2), // X坐标：与上边框中心相同
                                                 rectangle.Y + rectangle.Height);
            MouseClike.Instance.ClickMouse(topCenter.X, bottomCenter.Y, 200, 1);
            MouseClike.Instance.ClickMouse(topCenter.X, topCenter.Y, 200, 2);
            100.SleepThread();
        }

        /// <summary>
        /// 流程终止
        /// </summary>
        /// <returns>1 正常 0 终止 -1 跳过本次循环</returns>
        private int Return_Fun()
        {
            if (APPData.Instance.APPStop)
                return 0;
            return 1;
        }

        private bool 自动接取任务(string renWu, bool CanBack = true, bool CanClick = true)
        {
            return 自动接取任务(new List<string> { renWu }, CanBack, CanClick);
        }

        #region MyRegion
        // 日常活动列表
        private List<string> 日常活动列表 = new List<string>
{
    "师门任务", "宝图任务", "内派争霸", "决战华山", "召唤灵乐园",
    "风云竞技场", "三副本", "三副本2", "金蝉心-普通", "金蝉心-侠士",
    "帮派贸易", "守护建设任务", "帮派任务", "经验任务链", "帮派秘境",
    "科举考试", "秘境降妖", "百草谷", "三界奇缘", "趣味鉴赏",
    "运镖", "捉鬼任务", "帮派签到", "帮派分红", "时空游乐场",
    "勇闯迷魂塔", "琉璃碎-普通", "琉璃碎-侠士", "帮派竞赛", "跨服比武"
};

        private Random _random = new Random();

        /// <summary>
        /// 进入活动界面，处理弹窗，并尝试匹配日常活动类型
        /// </summary>
        private bool 进入活动界面()
        {
            // 先清场：关闭可能遮挡"功能活动"按钮的通知弹窗与玲珑面板。
            // 否则弹窗遮挡会导致下方识别不到"功能活动"而直接返回失败、且永远走不到关弹窗逻辑，窗口卡死。
            CloseLingLong();
            var 预清弹窗 = ShiBieCGPU(new List<string> { "提示框" }, false);
            if (预清弹窗.Item2)
                YoloShiBie.Instance.Dengdai出现按钮标识("取消", count: 2);

            if (!ShibieQR("功能活动", "活动类型", 6))
            {
                // 首次识别失败：再强制回主界面重试一次，防止残留界面导致误判
                addlog("进入活动界面：首次识别功能活动失败，回主界面后重试一次");
                BackMain(count: 3);
                CloseLingLong();
                if (!ShibieQR("功能活动", "活动类型", 6))
                {
                    BackMain(count: 3);
                    return false;
                }
            }

            // 进入活动界面后再次清掉可能残留的提示框
            var 返回数据 = ShiBieCGPU(new List<string> { "提示框" }, false);
            if (返回数据.Item2)
                YoloShiBie.Instance.Dengdai出现按钮标识("取消", count: 2);

            // 识别当前活动，与日常活动列表比对
            var 活动 = ShiBieCGPU(new List<string> { "活动" });
            bool 匹配成功 = false;
            if (活动.Item2)
            {
                匹配成功 = 活动.Item1.Any(item =>
                {
                    var rt = YoloShiBie.Instance.ShieBieText(item);
                    return rt.res && 日常活动列表.Any(w => rt.text.Contains(w));
                });
            }

            // 不匹配则直接切换活动类型（不再在这里做滑动检测）
            if (!匹配成功)
            {
                YoloShiBie.Instance.Dengdai出现按钮标识("挑战", count: 1, BiaoQian: new List<string> { "活动类型" });
                YoloShiBie.Instance.Dengdai出现按钮标识("日常", count: 1, BiaoQian: new List<string> { "活动类型" });
            }
            else
            {
                随机切换活动类型(1);
            }

            return true;
        }

        int ClickCount = 0;

        /// <summary>
        /// 翻页后检测：仅用于判定“目标任务自身是否已处于完成状态”，
        /// 不再因同页其它任务的“完成”按钮而切换活动类型（避免把正带着目标的那一页切走，
        /// 导致主扫描永远接取不到——三界奇缘问题根因）。
        /// 返回 true=继续扫描；false=应结束本轮（目标已完成）。
        /// </summary>
        /// <param name="renWu">候选任务</param>
        /// <param name="已完成">引用：若目标自身带“完成”按钮则置 true（任务已完成）</param>
        private bool 检测目标是否已完成(List<string> renWu, ref bool 已完成)
        {
            var 完成检测 = ShiBieCGPU(new List<string> { "完成" });
            if (!完成检测.Item2)
                return true; // 本页无“完成”按钮，继续翻页扫描

            var 活动2 = ShiBieCGPU(new List<string> { "活动" });
            if (!活动2.Item2)
                return true;

            bool 找到目标完成 = 遍历活动页检测(活动2.Item1, renWu, (活动项, 匹配任务) =>
            {
                var rt = YoloShiBie.Instance.ShieBieText(活动项);

                // 【诊断-三界奇缘】完成检测阶段若扫到候选任务，仅记录（主线扫描未在此页命中），
                // 用于确认三界奇缘是否被识别到
                if (rt.res && renWu.Any(w => rt.text.Contains(w)))
                {
                    addlog($"自动接取任务[{renWu[0]}]：完成检测扫描到候选任务【{匹配任务}】，文字=[{rt.text}]（仅诊断：主线扫描未在此页命中）");
                }

                // 仅当“目标自身”条目同时含候选名与“完成”才判定目标已完成；
                // 同页其它任务的“完成”一律忽略，不切换类型。
                if (rt.res && renWu.Any(w => rt.text.Contains(w)) && rt.text.Contains("完成"))
                {
                    addlog($"自动接取任务[{renWu[0]}]：完成检测判定目标任务【{匹配任务}】已完成");
                    return true;
                }
                return false;
            });

            if (找到目标完成)
            {
                已完成 = true;
                return false; // 结束本轮
            }

            return true; // 有“完成”但不是目标，继续扫描，不切换类型
        }

        /// <summary>
        /// 随机选择一种方式切换活动类型：
        /// 方式1：点击"挑战"/"日常"标签切换；
        /// 方式2：鼠标移动到活动列表区域（不点击），滚轮滚动切换。
        /// </summary>
        private void 随机切换活动类型(int style = -1)
        {
            if (style == -1)
            {

                if (_random.Next(2) == 0)
                {
                    addlog("切换方式：点击活动类型标签");
                    YoloShiBie.Instance.Dengdai出现按钮标识("挑战", count: 1, BiaoQian: new List<string> { "活动类型" });
                    YoloShiBie.Instance.Dengdai出现按钮标识("日常", count: 1, BiaoQian: new List<string> { "活动类型" });
                }
                else
                {
                    addlog("切换方式：滚轮滚动活动列表");
                    int x = 880 + _random.Next(-50, 51);
                    MouseClike.Instance.ClickMouse(x, 560, 200, 1, CanClick: false);

                    MouseClike.Instance.WHEELMouse(true, 20);
                }
            }
            else if (style == 0)
            {
                addlog("切换方式：点击活动类型标签");
                YoloShiBie.Instance.Dengdai出现按钮标识("挑战", count: 1, BiaoQian: new List<string> { "活动类型" });
                YoloShiBie.Instance.Dengdai出现按钮标识("日常", count: 1, BiaoQian: new List<string> { "活动类型" });
            }
            else
            {
                addlog("切换方式：滚轮滚动活动列表");
                int x = 880 + _random.Next(-50, 51);
                MouseClike.Instance.ClickMouse(x, 560, 200, 1, CanClick: false);

                MouseClike.Instance.WHEELMouse(true, 20);
            }
        }

        /// <summary>
        /// 收集当前页所有活动文字
        /// </summary>
        private List<string> 获取当前页活动列表(List<yolo数据> 活动列表)
        {
            return 活动列表
                .Select(item => YoloShiBie.Instance.ShieBieText(item))
                .Where(rt => rt.res)
                .Select(rt => rt.text)
                .ToList();
        }

        /// <summary>
        /// 判断是否翻到底（重复度>=80%）
        /// </summary>
        private bool 是否翻到底(List<string> 上一页, List<string> 当前页)
        {
            if (上一页.Count == 0 || 当前页.Count == 0) return false;

            int 重复数量 = 当前页.Intersect(上一页).Count();
            double 重复度 = (double)重复数量 / 当前页.Count;
            if (重复度 >= 0.8)
            {
                addlog("活动列表翻到底了，重复度：" + 重复度.ToString("P"));
                return true;
            }
            return false;
        }

        /// <summary>
        /// 遍历活动页，检测并执行回调，返回是否找到匹配项
        /// </summary>
        private bool 遍历活动页检测(List<yolo数据> 活动列表, List<string> renWu, Func<yolo数据, string, bool> 匹配检测回调)
        {
            foreach (var 活动项 in 活动列表)
            {
                if (Return_Fun() == 0) return false;

                var rt = YoloShiBie.Instance.ShieBieText(活动项);
                addlog(rt.text);

                if (!rt.res) continue;

                var 匹配任务 = renWu.FirstOrDefault(w => rt.text.Contains(w));
                if (匹配任务 != null && 匹配任务 != string.Empty)
                {
                    if (匹配检测回调(活动项, 匹配任务))
                    {
                        return true; // 检测到需要返回true的情况
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// 遍历活动页，执行匹配逻辑
        /// </summary>
        private void 遍历活动页(List<yolo数据> 活动列表, List<string> renWu, Action<yolo数据, string> 匹配成功回调)
        {
            foreach (var 活动项 in 活动列表)
            {
                if (Return_Fun() == 0) return;

                var rt = YoloShiBie.Instance.ShieBieText(活动项);
                addlog(rt.text);

                if (!rt.res) continue;

                var 匹配任务 = renWu.FirstOrDefault(w => rt.text.Contains(w));
                if (匹配任务 != null && 匹配任务 != string.Empty)
                {
                    匹配成功回调(活动项, 匹配任务);
                    break;
                }
            }
        }

        /// <summary>
        /// 翻页操作（带随机偏移）
        /// </summary>
        private bool 翻页()
        {
            var 活动类型 = ShiBieCGPU(new List<string> { "活动类型" });
            if (!活动类型.Item2) return false;

            addlog("活动类型点击");

            int x = 880 + _random.Next(-50, 51);
            MouseClike.Instance.ClickMouse(x, 560, 200, 1);

            x = 880 + _random.Next(-50, 51);
            MouseClike.Instance.ClickMouse(x, 380, 200, 2);

            return true;
        }

        /// <summary>
        /// 自动接取任务
        /// </summary>
        /// <param name="renWu">任务名称列表</param>
        /// <param name="CanBack">失败后是否返回主界面</param>
        /// <param name="CanClick">是否允许点击参加按钮</param>
        /// <returns>true=成功接取任务，false=任务不存在或已完成</returns>
        private bool 自动接取任务(List<string> renWu, bool CanBack = true, bool CanClick = true)
        {
            if (renWu == null || renWu.Count == 0)
            {
                addlog("自动接取任务：任务列表为空");
                return false;
            }

            this.addlog($"------------自动接取任务:{renWu[0]}------------");

            if (!进入活动界面())
            {
                if (CanBack) BackMain(count: 3);
                CloseLingLong();
                addlog($"自动接取任务[{renWu[0]}]：进入活动界面失败（功能活动/活动类型识别不到或弹窗未关闭），判定任务不存在");
                return false;
            }

            const int 最大尝试轮数 = 2;
            const int 最大翻页数 = 6;

            addlog($"自动接取任务[{renWu[0]}]：已进入活动界面，开始扫描。配置：{最大尝试轮数}轮×{最大翻页数}页，CanBack={CanBack}，CanClick={CanClick}，候选任务=[{string.Join(",", renWu)}]");

            for (int 轮数 = 0; 轮数 < 最大尝试轮数; 轮数++)
            {
                addlog($"自动接取任务[{renWu[0]}]：===== 第{轮数 + 1}/{最大尝试轮数}轮扫描开始 =====");

                // 多类型覆盖：除首轮外，每轮开始切换一次活动类型，扫描不同分类
                // （原“翻页后见完成按钮就切类型”已移除，避免切走目标所在页）
                if (轮数 > 0)
                {
                    addlog($"自动接取任务[{renWu[0]}]：本轮切换活动类型以覆盖其它分类");
                    随机切换活动类型();
                }

                List<string> 上一页活动列表 = new List<string>();

                for (int 页数 = 0; 页数 < 最大翻页数; 页数++)
                {
                    var 活动2 = ShiBieCGPU(new List<string> { "活动" });
                    if (!活动2.Item2)
                    {
                        addlog($"自动接取任务[{renWu[0]}]：第{轮数 + 1}轮第{页数 + 1}页识别\"活动\"失败，退出本轮回翻");
                        BackMain();
                        break;
                    }
                    addlog($"自动接取任务[{renWu[0]}]：第{轮数 + 1}轮第{页数 + 1}页识别到{活动2.Item1.Count}个活动项");

                    var 当前页列表 = 获取当前页活动列表(活动2.Item1);
                    if (是否翻到底(上一页活动列表, 当前页列表))
                    {
                        addlog($"自动接取任务[{renWu[0]}]：第{轮数 + 1}轮第{页数 + 1}页判定已翻到底（与上一页重复：[{string.Join(",", 上一页活动列表)}]），停止翻页");
                        break;
                    }
                    addlog($"自动接取任务[{renWu[0]}]：第{轮数 + 1}轮第{页数 + 1}页活动列表=[{string.Join(",", 当前页列表)}]");
                    上一页活动列表 = 当前页列表;

                    // 【诊断-三界奇缘】候选命中预检 + 活动类型标签：确认主线扫描是否落到三界奇缘所在页/分类
                    bool 本页含候选 = 当前页列表.Any(t => renWu.Any(w => t.Contains(w)));
                    addlog($"自动接取任务[{renWu[0]}]：第{轮数 + 1}轮第{页数 + 1}页 候选命中预检={本页含候选}");
                    var 标签组 = new List<string> { "日常", "挑战", "限时", "特殊", "休闲", "竞技" };
                    var 标签命中 = ShiBieCGPU(标签组, false);
                    if (标签命中.Item2)
                    {
                        var 命中标签 = string.Join(",", 标签命中.Item1
                            .Select(i => YoloShiBie.Instance.ShieBieText(i).text)
                            .Where(t => !string.IsNullOrEmpty(t)));
                        addlog($"自动接取任务[{renWu[0]}]：第{轮数 + 1}轮第{页数 + 1}页 活动类型标签=[{命中标签}]");
                    }

                    bool 已处理 = false;
                    bool 已完成 = false;
                    遍历活动页(活动2.Item1, renWu, (活动项, 匹配任务) =>
                    {
                        if (已处理) return;

                        var rt = YoloShiBie.Instance.ShieBieText(活动项);
                        if (!rt.res)
                        {
                            addlog($"自动接取任务[{renWu[0]}]：活动项OCR文字识别失败（rt.res=false），跳过该活动项");
                            return;
                        }
                        addlog($"自动接取任务[{renWu[0]}]：遍历活动项，文字=[{rt.text}]，匹配任务=[{匹配任务}]");

                        // 在任务区域内检测实际按钮：存在"参加"则点击接取，存在"完成"则判定完成。
                        // 不再依赖 OCR 文字里的"完成"（相邻已完成任务的文字易混入导致误判）。
                        // 注意：活动项矩形可能向下溢出覆盖到相邻任务（如三界奇缘下方紧邻的"已完成"任务），
                        // 因此取离本活动项垂直中心线最近的按钮，避免误点相邻任务的按钮。
                        返回数据 = ShiBieCGPU(new List<string> { "参加" }, IsDraw: false, 区域识别: 活动项.基本数据);
                        var 完成数据 = ShiBieCGPU(new List<string> { "完成" }, IsDraw: false, 区域识别: 活动项.基本数据);

                        double 项中心Y = 活动项.基本数据[1] + 活动项.基本数据[3] / 2.0;

                        yolo数据? 最近参加 = null;
                        yolo数据? 最近完成 = null;
                        double 最近参加距离 = double.MaxValue;
                        double 最近完成距离 = double.MaxValue;

                        if (返回数据.Item2)
                        {
                            foreach (var item in 返回数据.Item1)
                            {
                                double d = Math.Abs(item.基本数据[1] - 项中心Y);
                                if (d < 最近参加距离) { 最近参加距离 = d; 最近参加 = item; }
                            }
                        }

                        if (完成数据.Item2)
                        {
                            foreach (var item in 完成数据.Item1)
                            {
                                double d = Math.Abs(item.基本数据[1] - 项中心Y);
                                if (d < 最近完成距离) { 最近完成距离 = d; 最近完成 = item; }
                            }
                        }

                        // 任务区域内存在"参加"按钮（且比"完成"更贴近本活动项）→ 点击接取
                        if (最近参加 != null && (最近完成 == null || 最近参加距离 <= 最近完成距离))
                        {
                            if (CanClick)
                                MouseClike.Instance.ClickMouse(最近参加.基本数据, 500);
                            addlog($"自动接取任务[{renWu[0]}]：任务区域内检测到\"参加\"按钮，准备接取任务【{匹配任务}】，CanClick={CanClick}");
                            addlog("------任务参加------");
                            addlog(YoloShiBie.Instance.ShieBieText(活动项).text);
                            addlog("------任务参加------");
                            已处理 = true;
                            return;   // 结束本页 → 外部 return !已完成 = true
                        }

                        // 任务区域内存在"完成"按钮 → 判定该任务已完成
                        if (最近完成 != null)
                        {
                            addlog($"自动接取任务[{renWu[0]}]：任务区域内检测到\"完成\"按钮，判定任务【{匹配任务}】已完成");
                            已处理 = true;
                            已完成 = true;
                            return;   // 结束本页 → 外部 return !已完成 = false
                        }

                        // 两者都检测不到：有任务但任务区域内无"参加"也无"完成" → 不收尾，继续翻页
                        addlog($"自动接取任务[{renWu[0]}]：活动项【{rt.text}】匹配任务【{匹配任务}】但任务区域内既无\"参加\"也无\"完成\"按钮（可能已在进行中/未到开放时间/区域识别偏差），继续翻页");
                    });

                    if (已处理) return !已完成;

                    addlog($"自动接取任务[{renWu[0]}]：第{轮数 + 1}轮第{页数 + 1}页未匹配到目标，当前页活动=[{string.Join(",", 当前页列表)}]");

                    if (!翻页())
                    {
                        addlog($"自动接取任务[{renWu[0]}]：第{轮数 + 1}轮第{页数 + 1}页翻页失败");
                        break;
                    }
                    addlog($"自动接取任务[{renWu[0]}]：第{轮数 + 1}轮第{页数 + 1}页翻页成功，进入下一页");

                    if (!检测目标是否已完成(renWu, ref 已完成))
                    {
                        addlog($"自动接取任务[{renWu[0]}]：目标已判定为完成，结束本轮（已完成={已完成}）");
                        // 注意：目标已完成应返回 false（契约：true=接取成功，false=不存在/已完成），
                        // 与页内命中分支的 return !已完成 保持一致，否则调用方会误判为“接取成功”而进入答题等后续流程。
                        return !已完成;
                    }
                }
                addlog($"自动接取任务[{renWu[0]}]：----- 第{轮数 + 1}轮扫描结束 -----");
            }

            if (CanBack) BackMain(count: 3);
            CloseLingLong();
            addlog($"自动接取任务[{renWu[0]}]：{最大尝试轮数}轮翻页扫描完毕仍未找到可接取的\"参加\"按钮，判定任务不存在（可能界面未加载/被遮挡/识别抖动/活动类型未切换）");
            return false;
        }

        /// <summary>
        /// 扫描活动界面，收集 renWu 中所有存在"参加"按钮（可接取）的任务。
        /// 会扫描两个活动类型（日常/挑战），当页不中断收集全部匹配项并去重。
        /// 返回：可接取任务列表；renWu.Except(返回值) 即为"已完成或未出现"的任务。
        /// </summary>
        private List<string> 自动接取任务List(List<string> renWu, bool CanBack = true)
        {
            List<string> resrenWu = new List<string>();
            this.addlog($"自动接取任务List：扫描 [{string.Join(",", renWu)}]");

            if (进入活动界面())
            {
                // 扫描两个活动类型：当前类型 + 切换后的另一类型
                for (int 类型 = 0; 类型 < 2; 类型++)
                {
                    List<string> 上一页活动列表 = new List<string>();

                    for (int 页数 = 0; 页数 < 6; 页数++)
                    {
                        if (Return_Fun() == 0) break;

                        var 活动2 = ShiBieCGPU(new List<string> { "活动" });
                        if (!活动2.Item2)
                        {
                            BackMain();
                            break;
                        }

                        var 当前页列表 = 获取当前页活动列表(活动2.Item1);
                        if (是否翻到底(上一页活动列表, 当前页列表))
                            break;
                        上一页活动列表 = 当前页列表;

                        // 收集当前页所有匹配任务（不中断遍历），有"参加"按钮才记录
                        foreach (var 活动项 in 活动2.Item1)
                        {
                            if (Return_Fun() == 0) break;

                            var rt = YoloShiBie.Instance.ShieBieText(活动项);
                            if (!rt.res) continue;

                            addlog(rt.text);

                            var 匹配任务 = renWu.FirstOrDefault(w => rt.text.Contains(w));
                            if (string.IsNullOrEmpty(匹配任务) || resrenWu.Contains(匹配任务))
                                continue;

                            // 精准检测"参加"
                            var 参加 = ShiBieCGPU(new List<string> { "参加" }, IsDraw: false, 区域识别: 活动项.基本数据);
                            if (参加.Item2)
                            {
                                resrenWu.Add(匹配任务);
                                addlog($"------可接取任务：{匹配任务}------");
                            }
                        }

                        // 全部任务都已找到，提前结束翻页
                        if (resrenWu.Count >= renWu.Count) break;

                        if (!翻页()) break;
                    }

                    // 全部任务都已找到，无需切换类型
                    if (resrenWu.Count >= renWu.Count) break;

                    // 切换到另一个活动类型继续扫描
                    if (类型 == 0)
                    {
                        addlog("切换活动类型，继续扫描");
                        YoloShiBie.Instance.Dengdai出现按钮标识("挑战", count: 1, BiaoQian: new List<string> { "活动类型" });
                        YoloShiBie.Instance.Dengdai出现按钮标识("日常", count: 1, BiaoQian: new List<string> { "活动类型" });
                    }
                }
            }

            if (CanBack) BackMain();
            CloseLingLong();

            addlog($"扫描结果：可接取 [{string.Join(",", resrenWu)}]，未见参加 [{string.Join(",", renWu.Except(resrenWu))}]");
            return resrenWu;
        }
        #endregion

        /// <summary>
        /// 关闭玲珑宫
        /// </summary>
        private void CloseLingLong()
        {
            if (YoloShiBie.Instance.Shibie点击(new List<string> { "玲珑" }, CanClick: false))
            {
                YoloShiBie.Instance.Shibie点击(new List<string> { "按钮关闭" });

                QueRen();

            }
        }

        private void 请离队伍()
        {
            for (int i1 = 0; i1 < 4; i1++)
            {
                var flowControl = Return_Fun();

                if (flowControl == 0)
                    return;

                返回数据 = ShiBieCGPU(new List<string> { "队伍离线" }, 置信度: 0.3f);
                if (返回数据.Item2)
                {
                    this.addlog($"队伍离线点击");
                    MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                }

                返回数据 = ShiBieCGPU(new List<string> { "队伍请离队伍", "队伍升为队长" }, 置信度: 0.3f);
                if (返回数据.Item2)
                {
                    for (int i = 0; i < 返回数据.Item1.Count; i++)
                    {
                        flowControl = Return_Fun();

                        if (flowControl == 0)
                            return;
                        var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[i]);

                        if (rt.res && rt.text == "请离队伍")
                        {
                            MouseClike.Instance.ClickMouse(返回数据.Item1[i].基本数据, 1000);
                            break;
                        }
                    }
                }
            }

            返回数据 = ShiBieCGPU(new List<string> { "队伍门派" }, 置信度: 0.3f);
            if (返回数据.Item2)
            {
                string[] 助战 = new string[] { "物攻型", "治疗型", "法攻型", "封印型", "辅助型" };

                for (int i = 0; i < 返回数据.Item1.Count; i++)
                {
                    var flowControl = Return_Fun();

                    if (flowControl == 0)
                        return;
                    var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[i]);

                    if (rt.res && 助战.Contains(rt.text))
                    {
                        返回数据 = ShiBieCGPU(new List<string> { "队伍自动匹配" });
                        if (返回数据.Item2)
                        {
                            rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[0]);
                            if (rt.res && rt.text.Contains("自动匹配"))
                                MouseClike.Instance.ClickMouse(返回数据.Item1[0].基本数据, 1000);
                        }
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// 返回主界面
        /// </summary>
        private bool BackMain(bool AddCancel = true, int count = 3, bool addZT = true, bool CanClick使用 = false, bool CanClick任务提示信息 = true, bool OnlyClose = false)
        {
            bool res = false;
            // 副本 ， 秘境 新技能，活动

            if (YoloShiBie.Instance.Shibie点击("任务展开"))
                1000.SleepThread();

            var 福利 = YoloShiBie.Instance.Shibie点击("福利", 3, CanClick: false);
            var 包裹 = YoloShiBie.Instance.Shibie点击("包裹", CanClick: false);

            if (福利 && 包裹)
            {
                return true;
            }

            100.SleepThread();

            for (int i = 0; i < count; i++)
            {
                var flowControl = Return_Fun();

                if (flowControl == 0)
                    return false;

                if (!OnlyClose)
                {
                    var falg = new List<string> { "按钮关闭", "按钮取消" };

                    if (addZT)
                    {
                        falg.Add("折叠");
                    }

                    返回数据 = ShiBieCGPUT(falg, false);

                    if (返回数据.Item2)
                    {
                        this.addlog($"按钮关闭点击");
                        for (int i2 = 0; i2 < 返回数据.Item1.Count; i2++)
                        {
                            flowControl = Return_Fun();

                            if (flowControl == 0)
                                return false;
                            MouseClike.Instance.ClickMouse(返回数据.Item1[i2].基本数据, 1000);

                            CloseLingLong();

                        }
                        res = true;
                    }

                    福利 = YoloShiBie.Instance.Shibie点击("福利", 3, CanClick: false);
                    包裹 = YoloShiBie.Instance.Shibie点击("包裹", CanClick: false);

                    if (福利 && 包裹)
                    {
                        return true;
                    }

                    if (YoloShiBie.Instance.Shibie点击(new List<string>() { "意外" }, 1, CanClick: false))
                    {
                        QueRen();
                        res = true;
                    }

                    if (YoloShiBie.Instance.Shibie点击(new List<string> { "任务提示信息" }, 1, CanClick任务提示信息))
                    {
                        return true;
                    }
                }

                CloseLingLong();


                返回数据 = ShiBieCGPUT(new List<string> { "提示框" }, false);

                if (返回数据.Item2)
                {
                    QueRen();
                }

                YoloShiBie.Instance.Shibie点击("空白区域");

                if (YoloShiBie.Instance.Shibie点击("任务展开"))
                    1000.SleepThread();

                100.SleepThread();
            }

            return res;
        }

        private bool BackMain()
        {
            var falg = new List<string> { "按钮关闭" };

            var 返回数据 = ShiBieCGPUT(falg, false);

            if (返回数据.Item2)
            {
                this.addlog($"按钮关闭点击");
                for (int i2 = 0; i2 < 返回数据.Item1.Count; i2++)
                {
                    var flowControl = Return_Fun();

                    if (flowControl == 0)
                        return false;
                    MouseClike.Instance.ClickMouse(返回数据.Item1[i2].基本数据, 100);
                }


                return true;
            }

            return false;
        }

        private void addlog(string text, int Color = 0, bool CanSend = false, bool IsOK = false, [CallerLineNumber] int lineNumber = 0)
        {

            this.LiangLog.RecordLog(text);

            System.Windows.Application.Current.Dispatcher.Invoke(async () =>
            {
                string err = string.Empty;

                if (Color != 0)
                    err = "------[err]------";

                text = $"[{DateTime.Now.ToString("HH:mm:ss:ffff")}]行号：{lineNumber}|{err}" + text;

                if (Color != 0)
                {
                    APPData.Instance.Status = 3;
                    string json = GetAllTaskQueueJson();
                    clientStatus = new ClientStatus()
                    {
                        Id = clientStatus.Id,
                        ClientId = clientStatus.ClientId,
                        GameRegion = model.Region,
                        IsLuxuryClothing = model.IsQXF,
                        CurrentTask = model?.CurrTaskQueueName?.Name.ToString(),
                        Status = APPData.Instance.Status,
                        Screenshot = json,
                        UploadedAt = DateTime.Now,
                        CreatedAt = DateTime.Now
                    };

                    await _signalRHelper.SendMessageToGroupAsync(APPData.Instance.hubsModel.UserName, APPData.Instance.hubsModel.GroupName, clientStatus);
                    APPData.Instance.Status = APPData.Instance.APPStop ? 1 : 2;
                }

                aiAgentWindow.AddMessage("日志", text, Color != 0 ? System.Windows.Media.Brushes.Red : System.Windows.Media.Brushes.Gray);
            });
            if (CanSend)
            {
                Task.Run(() =>
                {
                    string Subject = IsOK ? "正常停止" : "异常停止";

                    //qQMail.SendMail(SendEmail, new System.Net.Mail.MailMessage { Subject = Subject, Body = text });
                });
            }

        }

        public bool IsContained(float[] data1, float[] data2)
        {
            System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle(
                (int)data1[0],
                (int)data1[1],
                (int)data1[2],
                (int)data1[3]);

            System.Drawing.Rectangle 矩形1 = new System.Drawing.Rectangle(
                (int)data2[0],
                (int)data2[1],
                (int)data2[2],
                (int)data2[3]);

            if (矩形.IntersectsWith(矩形1))
            {
                return true;
            }

            return false;
        }

        private void SetClipboardWithRetry(string text, int maxRetries = 50)
        {
            this.Dispatcher.Invoke(() =>
            {
                var simulator = new InputSimulator();

                foreach (char c in text)
                {
                    // 模拟输入每个字符
                    simulator.Keyboard.TextEntry(c.ToString());
                    10.SleepThread();  // 控制输入速度，可调整
                }
            });
        }


        /// <summary>
        /// 获取金币银币
        /// </summary>
        /// <param name="返回数据"></param>
        /// <param name="T角色任务完成状态"></param>
        private void GetGoldCoinAmount((List<yolo数据>, bool, List<string> labs, Closelabs Closelabs) 返回数据, TaskStatusItem? T角色任务完成状态)
        {
            TimeSpan timeDiff = DateTime.Now - executiontime_金银币;
            if (返回数据.Closelabs.GoldSilverCoins && timeDiff.TotalSeconds > 20)
            {
                executiontime_金银币 = DateTime.Now;
                var rest = TiQu数字(new List<string> { "金币" }, 1);
                if (rest.res && T角色任务完成状态 != null)
                    T角色任务完成状态.GoldCoin = rest.Nums / 10000;

                rest = TiQu数字(new List<string> { "银币" }, 1);
                if (rest.res && T角色任务完成状态 != null)
                    T角色任务完成状态.SilverCoin = rest.Nums / 10000;

            }
        }

        /// <summary>
        /// 获取活跃值
        /// </summary>
        /// <param name="返回数据"></param>
        /// <param name="T角色任务完成状态"></param>
        private void GetActivityValue((List<yolo数据>, bool, List<string> labs, Closelabs Closelabs) 返回数据, TaskStatusItem? T角色任务完成状态)
        {
            TimeSpan timeDiff = DateTime.Now - executiontime_活跃值;

            if (返回数据.Closelabs.HYZ && timeDiff.TotalSeconds > 20)
            {
                executiontime_活跃值 = DateTime.Now;
                var rest = TiQu数字(new List<string> { "活跃值" }, 1);
                if (rest.res && T角色任务完成状态 != null)
                {
                    T角色任务完成状态.HYZ = rest.Nums;
                }
            }
        }

        private void 隐藏任务分类()
        {
            var 任务分类 = ShiBieCGPUT(new List<string> { "任务分类" });
            if (任务分类.Item2)
            {
                var 任务列表 = ShiBieCGPUT(new List<string> { "任务列表" });

                if (任务列表.Item2 && 任务列表.Item1.Count > 0)
                {
                    MouseClike.Instance.ClickMouse(任务列表.Item1[0].基本数据, 200);
                    MouseClike.Instance.ClickMouse(任务列表.Item1[0].基本数据, 200);
                }
            }

            500.SleepThread();

            var 任务类型 = ShiBieCGPUT(new List<string> { "任务类型" });
            if (任务类型.Item2 && 任务类型.Item1.Count > 0)
            {
                int 任务类型index = 任务类型.Item1.Count - 1;
                MouseClike.Instance.ClickMouse(任务类型.Item1[任务类型index].基本数据, 200);
                500.SleepThread();
                var 任务名 = ShiBieCGPUT(new List<string> { "任务名" });
                if (任务名.Item2)
                {
                    for (int i = 0; i < 任务名.Item1.Count; i++)
                    {
                        MouseClike.Instance.ClickMouse(任务名.Item1[i].基本数据, 200);
                        500.SleepThread();

                        var 可操作项 = ShiBieCGPUT(new List<string> { "可操作项" });

                        if (可操作项.Item2 && 可操作项.Item1.Count >= 2)
                        {
                            var rt = YoloShiBie.Instance.ShieBieText(可操作项.Item1[1]);
                            addlog($"ShibieText:{rt.res},{rt.text}");
                            if (rt.res && rt.text.Contains("隐藏"))
                            {
                                MouseClike.Instance.ClickMouse(可操作项.Item1[1].基本数据, 200, RightClick: true);

                                var 可操作项1 = ShiBieCGPUT(new List<string> { "可操作项" });
                                if (可操作项1.Item2)
                                {
                                    addlog($"点击弹窗可操作项");
                                    MouseClike.Instance.ClickMouse(可操作项1.Item1[0].基本数据, 200, LeftClick: true);
                                    addlog($"点击弹窗QueRen");
                                    QueRen();
                                    addlog($"结束");

                                    break;
                                }
                                else
                                    addlog("无任务弹窗");
                            }
                            else
                                addlog("无任务隐藏");
                        }
                        else
                            addlog("可操作项失败");

                    }
                }
                else
                    addlog("任务名失败");
            }
            else
                addlog("任务类型检索失败");
            BackMain(count: 3);
        }

        #endregion

        #region 事件

        private void MenuItem_Click_1(object sender, RoutedEventArgs e)
        {
            // 获取触发事件的MenuItem
            MenuItem menuItem = sender as MenuItem;

            if (menuItem != null)
            {
                // 获取MenuItem的父级（ContextMenu）
                ContextMenu contextMenu = menuItem.Parent as ContextMenu;

                if (contextMenu != null)
                {
                    // 获取ContextMenu的拥有者（即CheckBox）
                    System.Windows.Controls.CheckBox checkBox = contextMenu.PlacementTarget as System.Windows.Controls.CheckBox;

                    if (checkBox != null)
                    {
                        // 获取CheckBox的Tag值
                        int tagValue = (int)checkBox.Tag.ToString().Todecimal();
                        model.角色任务完成状态[tagValue].Iscaptain = true;
                        model.角色任务完成状态[tagValue].Title = "队长";

                    }
                }
            }
        }

        private void MenuItem_Click_2(object sender, RoutedEventArgs e)
        {
            // 获取触发事件的MenuItem
            MenuItem menuItem = sender as MenuItem;

            if (menuItem != null)
            {
                // 获取MenuItem的父级（ContextMenu）
                ContextMenu contextMenu = menuItem.Parent as ContextMenu;

                if (contextMenu != null)
                {
                    // 获取ContextMenu的拥有者（即CheckBox）
                    System.Windows.Controls.CheckBox checkBox = contextMenu.PlacementTarget as System.Windows.Controls.CheckBox;

                    if (checkBox != null)
                    {
                        // 获取CheckBox的Tag值
                        int tagValue = (int)checkBox.Tag.ToString().Todecimal();

                        ProcessWindowActivator.ActivateFirstWindow(title => title == model.角色任务完成状态[tagValue].Handle);
                    }
                }
            }
        }

        private void Button_Click_3(object sender, RoutedEventArgs e)
        {
            model.SaveCurrSetting();
        }

        private async void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // 先置退出标志：后台任务线程在程序关闭过程中不得再发出关机等操作
            _正在退出 = true;
            暂停();

            try
            {
                await _signalRHelper.LeaveGroupAsync(APPData.Instance.hubsModel.UserName, APPData.Instance.hubsModel.GroupName);
            }
            catch (Exception ex)
            {
            }

            try
            {
                await _signalRHelper.DisconnectAsync();
            }
            catch (Exception ex)
            {
            }


            this.liangConfigIni.Save(IniType.SysParam, EmSysParam.LastTime.ToString(), DateTime.Now.ToString());
            // 创建序列化设置
            var settings = new JsonSerializerSettings
            {
                // 指定日期格式，避免解析问题
                DateFormatString = "yyyy-MM-ddTHH:mm:ss.fff",
                Formatting = Formatting.None, // 美化格式，方便调试
                NullValueHandling = NullValueHandling.Ignore,

                // 如果 TaskQueue 有循环引用，需要处理
                ReferenceLoopHandling = ReferenceLoopHandling.Ignore
            };

            string json = JsonConvert.SerializeObject(model.AllTaskQueue, settings);
            this.liangConfigIni.Save(IniType.SysParam, EmSysParam.TempAllTaskQueue.ToString(), json);

            _signalRHelper.Dispose();


            System.Windows.Application.Current.Shutdown();
        }

        private void Button_Click_4(object sender, RoutedEventArgs e)
        {
            Loadetask();
        }


        private void Button_Click_5(object sender, RoutedEventArgs e)
        {

            timeWheel.AddTask("定时关机", model.Timing, () =>
            {
                if (ShutdownHelper.Shutdown())
                    System.Windows.MessageBox.Show("关机命令已执行");
            });
        }

        private void MenuItem_Click_3(object sender, RoutedEventArgs e)
        {
            if (model.SelectAddTaskQueueName == 0)
                return;

            string Name = model.AllTaskQueueName[model.SelectAddTaskQueueName];

            model.AddToTop(new TaskQueue() { Name = model.StringToEmTaskQueue(Name) });
        }

        private void MenuItem_Click_4(object sender, RoutedEventArgs e)
        {
            if (model.SelectAddTaskQueueName == 0)
                return;

            string Name = model.AllTaskQueueName[model.SelectAddTaskQueueName];
            model.AddQueue(new TaskQueue() { Name = model.StringToEmTaskQueue(Name) });
        }

        private void MenuItem_Click_5(object sender, RoutedEventArgs e)
        {
            int index = QueueDataGrid.SelectedIndex;
            if (index >= 0)
            {
                string Name = model.AllTaskQueueName[model.SelectAddTaskQueueName];

                model.AddToQueueAt(index, new TaskQueue() { Name = model.StringToEmTaskQueue(Name) });
            }
        }

        private void MenuItem_Click_6(object sender, RoutedEventArgs e)
        {
            List<Guid> Removeindex = new List<Guid>();
            foreach (var item in QueueDataGrid.SelectedItems)
            {
                if (item is TaskQueue taskQueue)
                {
                    Removeindex.Add(taskQueue.Id);
                }
            }


            foreach (var item in Removeindex)
            {
                var res = model.ContainsTask(item);
                if (res.exist)
                    model.RemoveToQueueAt(res.index);

            }

        }


        private void TimeWheel_AddChanged()
        {
            model.AllTasks = new System.Collections.ObjectModel.ObservableCollection<OneTimeActionInfo>(timeWheel.GetTasks());
        }

        private void ScreenButton_Click(object sender, RoutedEventArgs e)
        {
            string Path = AppDomain.CurrentDomain.BaseDirectory + "pic";

            if (!Directory.Exists(Path))
                Directory.CreateDirectory(Path);

            this.addlog($"图像保存在{Path}");

            YoloShiBie.Instance.CaptureScreenToMat(APPData.Instance.MainRectangle, $"{Path}\\{DateTime.Now.ToYYYYMMddHHmmss()}.png");

            zidong标注json(Canzidong: true);
        }

        private void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            APPWinData.Instance.Canvas?.Children.Clear();

        }

        private void Button_Click1(object sender, RoutedEventArgs e)
        {
            Task.Run(() =>
            {
                //var 价格 = ShiBieCGPU(new List<string> { "价格" }, false);
                //if (价格.Item2)
                //{
                //    var rt = YoloShiBie.Instance.ShieBieNums(价格.Item1[0]);

                //}

                //返回数据 = ShiBieCGPU(new List<string> { "售价" });
                //if (返回数据.Item2)
                //{
                //    var rt = YoloShiBie.Instance.ShieBieNums(返回数据.Item1[0]);
                //}

                返回数据 = ShiBieCGPUT(置信度: 0.1f, IsDraw: true);
                var rt = YoloShiBie.Instance.ShieBieText(返回数据.Item1[0]);
                //var resArr = TiQu数字Arr(new List<string> { "制作炼金符活力信息" });

            });
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            model.startbtnIsEnabled = false;

            LoadInit(this.LiangSQLiteHelper);

            System.Drawing.Rectangle windowRegion = new System.Drawing.Rectangle
            {
                X = (int)this.Left,
                Y = (int)this.Top,
                Width = (int)this.Width,
                Height = (int)this.Height
            };

            APPData.Instance.MainRectangle = windowRegion;

            if (model.GetIS时空)
                this.addlog($"检测到时空界面");
            else
                ProcessWindowActivator.Bounds = new Rectangle { X = 160, Y = 52, Width = 1608, Height = 940 };


            DSbtn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));

            if (File.Exists(SysSeting.Instance.SVNPath))
            {
                SVN.Visibility = Visibility.Visible;
            }

            aiAgentWindow.Show();
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            MainUniGrid.Visibility = MainUniGrid.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

            aiAgentWindow.WindowState = aiAgentWindow.WindowState == WindowState.Minimized ? WindowState.Normal : WindowState.Minimized;
        }

        private void MenuItem_Click(object sender, RoutedEventArgs e)
        {
            model.AllTasks = new System.Collections.ObjectModel.ObservableCollection<OneTimeActionInfo>(timeWheel.GetTasks());
        }

        private void Button_Click_1(object sender, RoutedEventArgs e)
        {
            ProcessWindowActivator.RestoreWindow();
        }

        private void Button_Click_6(object sender, RoutedEventArgs e)
        {
            MainUniGrid.Visibility = MainUniGrid.Visibility = Visibility.Collapsed;

            ProcessWindowActivator.PaiWindow();

            aiAgentWindow.WindowState = WindowState.Minimized;
        }

        private void AgentButton_Click(object sender, RoutedEventArgs e)
        {
            AiAgentWindow aiAgentWindow = new AiAgentWindow();
            aiAgentWindow.Show();
        }

        private void Button_Click_2(object sender, RoutedEventArgs e)
        {
            zidong标注();
        }

        private void CheckBox_Checked_2(object sender, RoutedEventArgs e)
        {
            SysSeting.Instance.启用gpu = (sender as System.Windows.Controls.CheckBox).IsChecked.Value;
            if (yolo != null)
                yolo.释放资源();

        }

        private void Button_Click_7(object sender, RoutedEventArgs e)
        {
            model.AddToTop(new TaskQueue() { Name = EmTaskQueue.登陆 });
            model.AddToTop(new TaskQueue() { Name = EmTaskQueue.选区 });
            model.AddToTop(new TaskQueue() { Name = EmTaskQueue.开启 });
        }

        private void Button_Click_8(object sender, RoutedEventArgs e)
        {
            model.AddToTop(new TaskQueue() { Name = EmTaskQueue.退出队伍 });
            model.AddToTop(new TaskQueue() { Name = EmTaskQueue.捉鬼 });
            model.AddToTop(new TaskQueue() { Name = EmTaskQueue.邀请入队 });
        }

        private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (startbtn.Content.ToString() == "开始")
            {
                APPData.Instance.windows.Clear();
                APPData.Instance.windows = ProcessWindowActivator.GetWindows();
                startbtn.Content = "暂停";
                if (APPData.Instance.windows != null && APPData.Instance.windows.Count > 0)
                    ProcessWindowActivator.CurrPtr = APPData.Instance.windows[0].Handle;
                APPData.Instance.APPStop = false;
                APPData.Instance.ISUserClick = false;

                Task.Run(() =>
                {
                    DateTime LastTime = DateTime.Now;

                    this.addlog($"3S后开始识别");
                    Reset角色任务完成状态();

                    if (model.GetIS时空)
                    {
                        this.addlog($"检测到时空界面");
                    }

                    ProcessWindowActivator.RestoreWindow((Prt) =>
                    {
                        SetHeadPic(Prt);
                    });
                    CanGo = true;
                    IsOneFB = true;
                    CanNextFB = true;
                    CanOneAll = true;
                    model.CurrTaskQueueName = GetCurrTaskQueueName();
                    500.SleepThread();
                    GetALL.Start();
                });

            }
            else
            {
                APPData.Instance.ISUserClick = true;
                暂停();
            }

            SignalRMessageTimer_Tick(null, EventArgs.Empty);
        }

        private void Button_Click_9(object sender, RoutedEventArgs e)
        {
            SetStackPanel.Visibility = SetStackPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Button_Click_10(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(AddName.Text) && !string.IsNullOrWhiteSpace(AddPassword.Text))
            {
                model.ALLUsers.Add(new MyUsers { Name = AddName.Text, Password = AddPassword.Text });

                string json = JsonConvert.SerializeObject(model.ALLUsers);

                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.ALLUsers.ToString(), json);
            }
        }

        private void Button_Click_11(object sender, RoutedEventArgs e)
        {
            List<MyUsers> Removeindex = new List<MyUsers>();
            foreach (var item in userData.SelectedItems)
            {
                if (item is MyUsers taskQueue)
                {
                    Removeindex.Add(taskQueue);
                }
            }

            foreach (var item in Removeindex)
            {
                model.ALLUsers.Remove(item);
            }

            string json = JsonConvert.SerializeObject(model.ALLUsers);

            this.liangConfigIni.Save(IniType.SysParam, EmSysParam.ALLUsers.ToString(), json);
        }

        private void userData_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var userDataSelect = userData.SelectedItem as MyUsers;

            if (userDataSelect != null)
            {
                AddName.Text = userDataSelect.Name;
                AddPassword.Text = userDataSelect.Password;
            }

        }


        private void MouseSyncBtn_Click(object sender, RoutedEventArgs e)
        {
            if (!APPData.Instance.APPStop)
            {
                System.Windows.MessageBox.Show("鼠标同步只能在程序停止时启用，请先点击暂停。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            model.MouseSync = !model.MouseSync;
            addlog(model.MouseSync ? "鼠标同步已开启" : "鼠标同步已关闭");
        }

        private void UpdateMouseSyncUI()
        {
            if (_isMouseSyncEnabled)
            {
                if (!APPData.Instance.APPStop)
                {
                    _isMouseSyncEnabled = false;
                    model.MouseSync = false;
                    addlog("鼠标同步只能在程序停止时启用");
                    UpdateMouseSyncButtonState();
                    return;
                }

                RefreshSyncedWindows();

                if (_syncedWindows.Count > 0)
                {
                    if (_showSyncOverlay)
                    {
                        // 遮罩层贴在绿色主窗口（第一个窗口）上，与同步触发源保持一致
                        var overlayMaster = _syncedWindows.FirstOrDefault(w => w.Handle == _masterWindowHandle);
                        var bounds = overlayMaster.Handle != IntPtr.Zero
                            ? overlayMaster.Rect
                            : ProcessWindowActivator.ListBounds[0];

                        mouseSyncOverlay.SetWindowPosition(bounds.X, bounds.Y);
                        mouseSyncOverlay.SetWindowSize(bounds.Width, bounds.Height);
                        mouseSyncOverlay.Show();
                        mouseSyncOverlay.ShowIndicator(0, 0, bounds.Width, bounds.Height);

                        addlog($"鼠标同步已启用，共 {_syncedWindows.Count} 个窗口，主窗口=0x{_masterWindowHandle.ToInt64():X} 遮罩位置({bounds.X}, {bounds.Y}), 尺寸({bounds.Width}, {bounds.Height})");
                    }
                    else
                    {
                        addlog($"鼠标同步已启用，共 {_syncedWindows.Count} 个窗口（遮罩层已关闭）");
                    }

                    // 重新刷新窗口位置，确保与排列同步
                    RefreshSyncedWindows();

                    GlobalMouseHook.SetHook();
                    GlobalMouseHook.MouseButtonDown += OnGlobalMouseButtonDown;
                    GlobalMouseHook.MouseButtonUp += OnGlobalMouseButtonUp;
                    GlobalMouseHook.MouseButtonDoubleClick += OnGlobalMouseButtonDoubleClick;
                    GlobalMouseHook.MouseMove += OnGlobalMouseMove;
                    GlobalMouseHook.MouseWheel += OnGlobalMouseWheel;
                    GlobalMouseHook.MouseHWheel += OnGlobalMouseHWheel;
                }
            }
            else
            {
                GlobalMouseHook.MouseButtonDown -= OnGlobalMouseButtonDown;
                GlobalMouseHook.MouseButtonUp -= OnGlobalMouseButtonUp;
                GlobalMouseHook.MouseButtonDoubleClick -= OnGlobalMouseButtonDoubleClick;
                GlobalMouseHook.MouseMove -= OnGlobalMouseMove;
                GlobalMouseHook.MouseWheel -= OnGlobalMouseWheel;
                GlobalMouseHook.MouseHWheel -= OnGlobalMouseHWheel;
                GlobalMouseHook.Unhook();

                mouseSyncOverlay.HideIndicator();
                mouseSyncOverlay.Hide();
                _syncedWindows.Clear();
                _isDragSyncing = false;
                _dragTriggerHandle = IntPtr.Zero;

                addlog("鼠标同步已禁用");
            }
            UpdateMouseSyncButtonState();
        }

        private void UpdateMouseSyncButtonState()
        {
            if (MouseSyncBtn != null)
            {
                MouseSyncBtn.Content = model.MouseSync ? "同步中" : "同步";
            }
        }

        private void CleanupMouseSync()
        {
            GlobalMouseHook.MouseButtonDown -= OnGlobalMouseButtonDown;
            GlobalMouseHook.MouseButtonUp -= OnGlobalMouseButtonUp;
            GlobalMouseHook.MouseButtonDoubleClick -= OnGlobalMouseButtonDoubleClick;
            GlobalMouseHook.MouseMove -= OnGlobalMouseMove;
            GlobalMouseHook.MouseWheel -= OnGlobalMouseWheel;
            GlobalMouseHook.MouseHWheel -= OnGlobalMouseHWheel;
            GlobalMouseHook.Unhook();

            _isDragSyncing = false;
            _dragTriggerHandle = IntPtr.Zero;

            if (mouseSyncOverlay != null)
            {
                mouseSyncOverlay.HideIndicator();
                mouseSyncOverlay.Hide();
                mouseSyncOverlay.Close();
            }
            _syncedWindows.Clear();
        }

        private void RefreshSyncedWindows(bool force = false)
        {
            // 鼠标移动等高频事件会反复触发，节流避免频繁枚举窗口和刷日志
            if (!force && (DateTime.Now - _lastSyncedWindowsRefresh).TotalMilliseconds < 500)
                return;
            _lastSyncedWindowsRefresh = DateTime.Now;

            var windows = ProcessWindowActivator.GetWindows();
            _syncedWindows.Clear();

            foreach (var window in windows)
            {
                if (ProcessWindowActivator.IsGameWindow(window.Handle))
                {
                    var rect = ProcessWindowActivator.GetWindowBounds(window.Handle);
                    // 过滤隐藏/移出屏幕的窗口（时空客户端会把自己藏到 -32000,-32000,160×28），
                    // 避免把同步点击投递到无效坐标导致"遗漏窗口"
                    if (rect.IsEmpty || rect.Width < 100 || rect.Height < 100 ||
                        rect.Left < -1000 || rect.Top < -1000)
                        continue;

                    _syncedWindows.Add((window.Handle, rect));
                }
            }

            if (_syncedWindows.Count > 0)
            {
                var firstBounds = ProcessWindowActivator.ListBounds[0];
                _firstWindowStartPoint = new System.Drawing.Point(firstBounds.X, firstBounds.Y);

                var masterWindow = _syncedWindows.FirstOrDefault(w =>
                    Math.Abs(w.Rect.Left - firstBounds.X) < 10 &&
                    Math.Abs(w.Rect.Top - firstBounds.Y) < 10);

                if (masterWindow.Handle != IntPtr.Zero)
                {
                    _masterWindowHandle = masterWindow.Handle;
                }
                else
                {
                    _masterWindowHandle = _syncedWindows[0].Handle;
                }
            }
            else
            {
                _masterWindowHandle = IntPtr.Zero;
            }

            // 诊断日志：仅当窗口数量或主窗口变化时输出一次，避免刷屏
            if (_syncedWindows.Count != _lastSyncLogCount || _masterWindowHandle != _lastSyncLogMaster)
            {
                _lastSyncLogCount = _syncedWindows.Count;
                _lastSyncLogMaster = _masterWindowHandle;
                string list = string.Join(", ",
                    _syncedWindows.Select(w => $"0x{w.Handle.ToInt64():X}({w.Rect.Left},{w.Rect.Top},{w.Rect.Width}x{w.Rect.Height})"));
                addlog($"[同步] 窗口收集: {_syncedWindows.Count}个 主窗口=0x{_masterWindowHandle.ToInt64():X} [{list}]");
            }
        }

        /// <summary>
        /// 公共同步上下文：校验同步状态、刷新窗口，仅以绿色遮罩层下的主窗口（第一个窗口）作为触发源。
        /// 鼠标点击必须落在主窗口矩形内才同步——优先用 WindowFromPoint 确认实际命中的顶层窗口即为主窗口，
        /// 窗口重叠（还原状态）时 WindowFromPoint 可能返回被遮挡的顶层窗口，此时只要坐标在主窗口矩形内
        /// 仍认定为主窗口触发，保证遮罩窗口可控、其余窗口跟随。点其他（无遮罩）窗口不触发同步，
        /// 点击仅在该窗口本地生效。
        /// </summary>
        private bool TryPrepareSync(System.Drawing.Point screenPoint,
            out int offsetX, out int offsetY,
            out List<(IntPtr Handle, System.Drawing.Rectangle Rect)> slaveWindows,
            out IntPtr triggerHandle)
        {
            offsetX = 0;
            offsetY = 0;
            slaveWindows = null;
            triggerHandle = IntPtr.Zero;

            if (!_isMouseSyncEnabled || _syncedWindows.Count < 2)
                return false;

            RefreshSyncedWindows();

            if (_syncedWindows.Count < 2)
                return false;

            var master = _syncedWindows.FirstOrDefault(w => w.Handle == _masterWindowHandle);
            if (master.Handle == IntPtr.Zero)
                return false;

            // 仅同步绿色遮罩层下的主窗口：点击必须落在主窗口矩形内。
            // 优先用 WindowFromPoint 确认实际命中的顶层窗口即为主窗口（避免点到无遮罩窗口误触发）；
            // 重叠时 WindowFromPoint 可能返回被遮挡窗口，此时退回坐标匹配——只要坐标在主力矩形内即认定触发。
            bool hitMaster = false;
            IntPtr hitWindow = WindowFromPoint(new POINT { X = screenPoint.X, Y = screenPoint.Y });
            if (hitWindow == master.Handle)
            {
                hitMaster = true;
            }
            else if (screenPoint.X >= master.Rect.Left && screenPoint.X < master.Rect.Left + master.Rect.Width &&
                     screenPoint.Y >= master.Rect.Top && screenPoint.Y < master.Rect.Top + master.Rect.Height)
            {
                hitMaster = true;
            }

            if (!hitMaster)
                return false;

            triggerHandle = master.Handle;
            offsetX = screenPoint.X - master.Rect.Left;
            offsetY = screenPoint.Y - master.Rect.Top;

            slaveWindows = _syncedWindows
                .Where(w => w.Handle != master.Handle)
                .ToList();

            return slaveWindows.Count > 0;
        }

        /// <summary>
        /// 统一按钮按下同步（左/右/中/侧键）。任意窗口触发，进入拖动态供后续移动/抬起成对转发。
        /// </summary>
        private void OnGlobalMouseButtonDown(System.Drawing.Point screenPoint, System.Windows.Forms.MouseButtons button)
        {
            if (!TryPrepareSync(screenPoint, out int offsetX, out int offsetY, out var windows, out IntPtr triggerHandle))
            {
                // 点到无遮罩窗口属正常行为，不刷屏；仅当点落在主窗口矩形内却未触发时才记录，便于排查异常
                var masterChk = _syncedWindows.FirstOrDefault(w => w.Handle == _masterWindowHandle);
                if (masterChk.Handle != IntPtr.Zero &&
                    screenPoint.X >= masterChk.Rect.Left && screenPoint.X < masterChk.Rect.Left + masterChk.Rect.Width &&
                    screenPoint.Y >= masterChk.Rect.Top && screenPoint.Y < masterChk.Rect.Top + masterChk.Rect.Height)
                {
                    addlog($"[同步] 主窗口内点击未触发: 点=({screenPoint.X},{screenPoint.Y}) 按钮={button} 主窗口=0x{masterChk.Handle.ToInt64():X}");
                }
                return;
            }

            _isDragSyncing = true;
            _dragButton = button;
            _dragOffsetX = offsetX;
            _dragOffsetY = offsetY;
            _dragTriggerHandle = triggerHandle;

            addlog($"[同步] 点击: 触发窗口=0x{triggerHandle.ToInt64():X} 偏移=({offsetX},{offsetY}) 转发{windows.Count}个窗口");
            foreach (var window in windows)
            {
                if (!model.MouseSync) break;

                int targetScreenX = window.Rect.Left + offsetX;
                int targetScreenY = window.Rect.Top + offsetY;

                bool ok = MouseClike.Instance.PostMouseDown(window.Handle, button, targetScreenX, targetScreenY, out _, out _);
                addlog($"[同步]   转发 0x{window.Handle.ToInt64():X} Rect=({window.Rect.Left},{window.Rect.Top},{window.Rect.Width},{window.Rect.Height}) 目标=({targetScreenX},{targetScreenY}) 投递={(ok ? "成功" : "失败")}");
            }
        }

        /// <summary>
        /// 统一按钮抬起同步（左/右/中/侧键）。若处于拖动态则结束拖动并成对转发抬起。
        /// </summary>
        private void OnGlobalMouseButtonUp(System.Drawing.Point screenPoint, System.Windows.Forms.MouseButtons button)
        {
            if (!_isDragSyncing || button != _dragButton)
                return;

            _isDragSyncing = false;

            // 抬起时鼠标可能已移出触发窗口，直接使用按下/移动时记录的偏移
            if (_syncedWindows.Count < 2 || _dragTriggerHandle == IntPtr.Zero)
                return;

            int upCount = 0;
            foreach (var window in _syncedWindows)
            {
                if (window.Handle == _dragTriggerHandle) continue;
                if (!model.MouseSync) break;

                int targetScreenX = window.Rect.Left + _dragOffsetX;
                int targetScreenY = window.Rect.Top + _dragOffsetY;

                bool ok = MouseClike.Instance.PostMouseUp(window.Handle, button, targetScreenX, targetScreenY, out _, out _);
                if (ok) upCount++;
            }
            addlog($"[同步] 抬起: 触发窗口=0x{_dragTriggerHandle.ToInt64():X} 偏移=({_dragOffsetX},{_dragOffsetY}) 投递成功{upCount}个窗口");
        }

        /// <summary>
        /// 统一双击同步（左/右/中/侧键；DBLCLK 与前面的 down/up 组合成完整两次点击）
        /// </summary>
        private void OnGlobalMouseButtonDoubleClick(System.Drawing.Point screenPoint, System.Windows.Forms.MouseButtons button)
        {
            if (!TryPrepareSync(screenPoint, out int offsetX, out int offsetY, out var windows, out _))
                return;

            foreach (var window in windows)
            {
                if (!model.MouseSync) break;

                int targetScreenX = window.Rect.Left + offsetX;
                int targetScreenY = window.Rect.Top + offsetY;

                MouseClike.Instance.PostDoubleClick(window.Handle, button, targetScreenX, targetScreenY, out _, out _);
            }
        }

        /// <summary>
        /// 水平滚轮同步（正右负左）
        /// </summary>
        private void OnGlobalMouseHWheel(System.Drawing.Point screenPoint, int delta)
        {
            if (!TryPrepareSync(screenPoint, out int offsetX, out int offsetY, out var windows, out _))
                return;

            foreach (var window in windows)
            {
                if (!model.MouseSync) break;

                int targetScreenX = window.Rect.Left + offsetX;
                int targetScreenY = window.Rect.Top + offsetY;

                MouseClike.Instance.PostMouseHwheel(window.Handle, targetScreenX, targetScreenY, delta, out _, out _);
            }
        }

        private void OnGlobalMouseMove(System.Drawing.Point screenPoint)
        {
            if (!_isMouseSyncEnabled || _syncedWindows.Count < 2)
                return;

            // 拖动态：将移动投递到其他窗口（PostMessage），并记录最新偏移供抬起使用。
            // 任意窗口触发（PostMessage 不进低级钩子，无循环）；以触发窗口为基准计算偏移。
            if (_isDragSyncing)
            {
                RefreshSyncedWindows();

                var trigger = _syncedWindows.FirstOrDefault(w => w.Handle == _dragTriggerHandle);
                if (trigger.Handle == IntPtr.Zero)
                    return;

                int offsetX = screenPoint.X - trigger.Rect.Left;
                int offsetY = screenPoint.Y - trigger.Rect.Top;
                _dragOffsetX = offsetX;
                _dragOffsetY = offsetY;

                foreach (var window in _syncedWindows)
                {
                    if (window.Handle == _dragTriggerHandle) continue;

                    if (!model.MouseSync) break;

                    int targetScreenX = window.Rect.Left + offsetX;
                    int targetScreenY = window.Rect.Top + offsetY;

                    MouseClike.Instance.PostMouseMove(window.Handle, targetScreenX, targetScreenY, out _, out _);
                }
                return;
            }

            // 非拖动态：仅响应主窗口内的移动，同步光标到其他窗口。
            // Cursor.Position 是真实输入会再次触发钩子，若任意窗口都响应会造成循环，故只认主窗口。
            RefreshSyncedWindows();

            var master = _syncedWindows.FirstOrDefault(w => w.Handle == _masterWindowHandle);
            if (master.Handle == IntPtr.Zero)
                return;

            bool inMaster = screenPoint.X >= master.Rect.Left && screenPoint.X < master.Rect.Left + master.Rect.Width &&
                            screenPoint.Y >= master.Rect.Top && screenPoint.Y < master.Rect.Top + master.Rect.Height;
            if (!inMaster)
                return;

            int mOffX = screenPoint.X - master.Rect.Left;
            int mOffY = screenPoint.Y - master.Rect.Top;

            foreach (var window in _syncedWindows)
            {
                if (window.Handle == _masterWindowHandle) continue;

                if (!model.MouseSync) break;

                int targetScreenX = window.Rect.Left + mOffX;
                int targetScreenY = window.Rect.Top + mOffY;

                System.Windows.Forms.Cursor.Position = new System.Drawing.Point(targetScreenX, targetScreenY);
            }
        }

        private void OnGlobalMouseWheel(System.Drawing.Point screenPoint, int delta)
        {
            if (!TryPrepareSync(screenPoint, out int offsetX, out int offsetY, out var windows, out _))
                return;

            foreach (var window in windows)
            {
                if (!model.MouseSync) break;

                int targetScreenX = window.Rect.Left + offsetX;
                int targetScreenY = window.Rect.Top + offsetY;

                int clientX, clientY;
                MouseClike.Instance.PostMouseWheel(window.Handle, targetScreenX, targetScreenY, delta, out clientX, out clientY);
            }
        }

        #region 拓印轨迹小游戏

        /// <summary>
        /// 步骤1：检测"拓印轨迹"区域。
        /// 在已截取的主窗口图像（mat）上做针对性识别，返回图像坐标（主窗口相对坐标）下的 ROI 矩形。
        /// 坐标空间与截图 Mat 一致，供步骤2（纯 C# 轨道提取）直接使用。
        /// </summary>
        private bool 检测拓印轨迹(Mat 截图, out System.Drawing.Rectangle roi)
        {
            roi = System.Drawing.Rectangle.Empty;

            if (截图 == null)
                return false;

            var 检测 = ShiBieCGPUT(new List<string> { "拓印轨迹" }, 不启用精准比对: false, 图片: 截图.ToBitmap());
            if (!检测.Item2)
                return false;

            var det = 检测.Item1?.FirstOrDefault();
            if (det == null)
                return false;

            // 基本数据 = [Left, Top, Width, Height]（主窗口截图相对坐标）
            var b = det.基本数据;
            roi = new System.Drawing.Rectangle(
                (int)Math.Round(b[0]), (int)Math.Round(b[1]),
                (int)Math.Max(1, Math.Round(b[2])), (int)Math.Max(1, Math.Round(b[3])));

            addlog($"[拓印] 检测到区域 ROI=({roi.Left},{roi.Top},{roi.Width}x{roi.Height})");
            return true;
        }

        /// <summary>
        /// 步骤2：提取轨迹（纯 C# / OpenCvSharp 实现，不调用 Python）。
        /// 在已截取的主窗口图像（Mat）上，于 ROI 区域内做颜色分割 + 连通域分析，
        /// 对每个连通域优先用"内外轮廓中点法"提取闭合中心线（适用于圆/三角等环形），
        /// 无孔洞的实心图形回退到"形态学骨架细化 + 路径跟踪"，最后均匀采样为轨迹点。
        /// 返回图像坐标（主窗口相对坐标）下的轨迹点列表，优先取闭合环。
        /// debugDir 非空时输出调试图（mask / 骨架 / 可视化），用于对照原 py 脚本结果。
        /// </summary>
        private List<System.Drawing.Point> 提取轨迹点(
            System.Drawing.Rectangle roi,
            OpenCvSharp.Mat 截图,
            string debugDir = null)
        {
            var points = new List<System.Drawing.Point>();

            if (截图 == null || roi.Width <= 0 || roi.Height <= 0)
                return points;

            // ROI 裁剪（主窗口相对坐标 -> 截图同坐标系），并做边界保护
            int rx = Math.Max(0, roi.X);
            int ry = Math.Max(0, roi.Y);
            int rw = Math.Min(截图.Width - rx, roi.Width);
            int rh = Math.Min(截图.Height - ry, roi.Height);
            if (rw <= 0 || rh <= 0)
            {
                addlog("[拓印] ROI 越界，跳过提取");
                return points;
            }

            int x1 = rx, y1 = ry; // ROI 左上在主窗口相对坐标中的偏移

            using var roiImg = new OpenCvSharp.Mat(截图, new OpenCvSharp.Rect(rx, ry, rw, rh));

            // 1. 颜色分割（gray 模式：圆环比背景暗，低于阈值视为轨迹）
            using var gray = new OpenCvSharp.Mat();
            Cv2.CvtColor(roiImg, gray, OpenCvSharp.ColorConversionCodes.BGR2GRAY);
            using var blurred = new OpenCvSharp.Mat();
            Cv2.GaussianBlur(gray, blurred, new OpenCvSharp.Size(5, 5), 0);
            using var mask = new OpenCvSharp.Mat();
            Cv2.Threshold(blurred, mask, 202, 255, OpenCvSharp.ThresholdTypes.BinaryInv);
            using var kernel = Cv2.GetStructuringElement(OpenCvSharp.MorphShapes.Rect, new OpenCvSharp.Size(5, 5));
            using var tmpMorph = new OpenCvSharp.Mat();
            Cv2.MorphologyEx(mask, tmpMorph, OpenCvSharp.MorphTypes.Close, kernel);
            Cv2.MorphologyEx(tmpMorph, mask, OpenCvSharp.MorphTypes.Open, kernel);

            if (debugDir != null && System.IO.Directory.Exists(debugDir))
                Cv2.ImWrite(System.IO.Path.Combine(debugDir, "debug_mask.png"), mask);

            // 2. 连通域分析
            using var labels = new OpenCvSharp.Mat();
            using var stats = new OpenCvSharp.Mat();
            using var centroids = new OpenCvSharp.Mat();
            int numLabels = Cv2.ConnectedComponentsWithStats(mask, labels, stats, centroids, OpenCvSharp.PixelConnectivity.Connectivity8);

            var valid = new List<int>();
            for (int i = 1; i < numLabels; i++)
            {
                int area = stats.Get<int>(i, 4); // CC_STAT_AREA
                if (area >= 1000) valid.Add(i);
            }

            if (valid.Count == 0)
            {
                addlog("[拓印] 未分割出有效轨迹区域（连通域面积均过小）");
                return points;
            }

            // 3. 每个连通域提取中心线
            var allLoops = new List<List<OpenCvSharp.Point>>();
            var allOpen = new List<List<OpenCvSharp.Point>>();
            string 最终方法 = "none";

            foreach (int compId in valid)
            {
                using var compMask = new OpenCvSharp.Mat(mask.Size(), OpenCvSharp.MatType.CV_8UC1, OpenCvSharp.Scalar.All(0));
                var lIdx = labels.GetGenericIndexer<int>();
                var cIdx = compMask.GetGenericIndexer<byte>();
                for (int yy = 0; yy < compMask.Height; yy++)
                    for (int xx = 0; xx < compMask.Width; xx++)
                        if (lIdx[yy, xx] == compId) cIdx[yy, xx] = 255;

                // 方法1：内外轮廓中点法（优先，连续无碎片）
                var loops = 提取闭合中心线_轮廓法(compMask);
                if (loops.Count > 0)
                {
                    最终方法 = "contour";
                    allLoops.AddRange(loops);
                }
                else
                {
                    // 方法2：骨架法（后备）
                    最终方法 = "skeleton";
                    using var skel = 骨架细化(compMask);
                    修剪骨架(skel);
                    var (cls, op) = 提取全部路径(skel);
                    allLoops.AddRange(cls.Where(l => l.Count >= 20));
                    allOpen.AddRange(op.Where(l => l.Count >= 20));

                    if (debugDir != null && System.IO.Directory.Exists(debugDir))
                    {
                        using var skelVis = new OpenCvSharp.Mat(skel.Size(), OpenCvSharp.MatType.CV_8UC1, OpenCvSharp.Scalar.All(0));
                        var sidx = skel.GetGenericIndexer<byte>();
                        var vidx = skelVis.GetGenericIndexer<byte>();
                        for (int yy = 0; yy < skel.Height; yy++)
                            for (int xx = 0; xx < skel.Width; xx++)
                                if (sidx[yy, xx] > 0) vidx[yy, xx] = 255;
                        Cv2.ImWrite(System.IO.Path.Combine(debugDir, "debug_skeleton.png"), skelVis);
                    }
                }
            }

            // 4. 优先取闭合环，均匀采样
            var chosen = allLoops.FirstOrDefault();
            if (chosen == null) chosen = allOpen.FirstOrDefault();
            if (chosen == null)
            {
                addlog("[拓印] 未提取到有效轨迹路径");
                return points;
            }

            var sampled = 均匀采样(chosen, 120);
            foreach (var p in sampled)
            {
                points.Add(new System.Drawing.Point(
                    (int)Math.Round(p.X + x1),
                    (int)Math.Round(p.Y + y1)));
            }

            if (debugDir != null && System.IO.Directory.Exists(debugDir))
            {
                using var vis = roiImg.Clone();
                foreach (var p in sampled)
                    Cv2.Circle(vis, new OpenCvSharp.Point((int)Math.Round(p.X), (int)Math.Round(p.Y)), 2, new OpenCvSharp.Scalar(0, 255, 0), -1);
                Cv2.ImWrite(System.IO.Path.Combine(debugDir, "trajectory_visualization.png"), vis);
            }

            addlog($"[拓印] 提取到 {points.Count} 个轨迹点（方法={最终方法}，闭合环={allLoops.Count}，开放路径={allOpen.Count}）");
            return points;
        }

        /// <summary>
        /// 方法1：内外轮廓中点法提取闭合中心线（连续、无碎片）。
        /// 对每个外轮廓，找其子轮廓（内轮廓/孔洞），取内外轮廓最近点的中点作为中心线。
        /// 适用于有宽度的闭合环形（同心圆、三角形、矩形）。返回 (x,y) 列表。
        /// </summary>
        private List<List<OpenCvSharp.Point>> 提取闭合中心线_轮廓法(OpenCvSharp.Mat compMask)
        {
            var loops = new List<List<OpenCvSharp.Point>>();
            Cv2.FindContours(compMask, out OpenCvSharp.Point[][] contours, out OpenCvSharp.HierarchyIndex[] hierarchy,
                OpenCvSharp.RetrievalModes.CComp, OpenCvSharp.ContourApproximationModes.ApproxNone);

            if (hierarchy == null || contours.Length == 0)
                return loops;

            for (int i = 0; i < contours.Length; i++)
            {
                if (hierarchy[i].Parent != -1)
                    continue; // 跳过内轮廓

                var outer = contours[i];
                if (outer.Length < 10)
                    continue;

                // 收集子轮廓（内轮廓/孔洞）
                var childIdx = new List<int>();
                for (int j = 0; j < contours.Length; j++)
                    if (hierarchy[j].Parent == i) childIdx.Add(j);

                if (childIdx.Count == 0)
                    continue; // 无孔洞，交给骨架法

                foreach (int ci in childIdx)
                {
                    var inner = contours[ci];
                    if (inner.Length < 10) continue;

                    var centerline = new List<OpenCvSharp.Point>();
                    foreach (var op in outer)
                    {
                        double best = double.MaxValue;
                        OpenCvSharp.Point bestIp = inner[0];
                        foreach (var ip in inner)
                        {
                            double d = (ip.X - op.X) * (ip.X - op.X) + (ip.Y - op.Y) * (ip.Y - op.Y);
                            if (d < best) { best = d; bestIp = ip; }
                        }
                        centerline.Add(new OpenCvSharp.Point((op.X + bestIp.X) / 2.0, (op.Y + bestIp.Y) / 2.0));
                    }
                    if (centerline.Count >= 10)
                        loops.Add(centerline);
                }
            }
            return loops;
        }

        /// <summary>
        /// 形态学骨架细化（将宽线条变为单像素宽中心线）。OpenCvSharp 复刻 cv2 形态学迭代细化。
        /// </summary>
        private OpenCvSharp.Mat 骨架细化(OpenCvSharp.Mat mask)
        {
            using var img = mask.Clone();
            var skel = new OpenCvSharp.Mat(mask.Size(), OpenCvSharp.MatType.CV_8UC1, OpenCvSharp.Scalar.All(0));
            using var kernel = Cv2.GetStructuringElement(OpenCvSharp.MorphShapes.Cross, new OpenCvSharp.Size(3, 3));

            while (true)
            {
                using var eroded = new OpenCvSharp.Mat();
                Cv2.Erode(img, eroded, kernel);
                using var temp = new OpenCvSharp.Mat();
                Cv2.Dilate(eroded, temp, kernel);
                using var sub = new OpenCvSharp.Mat();
                Cv2.Subtract(img, temp, sub);
                Cv2.BitwiseOr(skel, sub, skel);
                eroded.CopyTo(img);
                if (Cv2.CountNonZero(img) == 0)
                    break;
            }
            return skel;
        }

        /// <summary>
        /// 修剪骨架上的短毛刺分支（长度小于 minBranchLength 的端点分支直接删除）。
        /// </summary>
        private void 修剪骨架(OpenCvSharp.Mat skel, int minBranchLength = 5)
        {
            bool changed = true;
            int iterations = 0;
            var idx = skel.GetGenericIndexer<byte>();
            while (changed && iterations < 10)
            {
                changed = false;
                iterations++;
                foreach (var ep in 查找端点(skel))
                {
                    int cy = ep.Y, cx = ep.X;
                    int len = 0;
                    var visitedBranch = new HashSet<(int, int)>();
                    while (len < minBranchLength)
                    {
                        visitedBranch.Add((cy, cx));
                        var unvisited = 获取邻域点(cy, cx, skel).Where(n => !visitedBranch.Contains((n.Y, n.X))).ToList();
                        if (unvisited.Count == 0) break;
                        if (统计邻域数(cy, cx, skel) >= 3) break;
                        var nxt = unvisited[0];
                        cy = nxt.Y; cx = nxt.X; len++;
                    }
                    if (len < minBranchLength)
                    {
                        foreach (var (py, px) in visitedBranch)
                            idx[py, px] = 0;
                        changed = true;
                    }
                }
            }
        }

        /// <summary>
        /// 获取 (y,x) 处 8 邻域内的骨架像素列表（图像坐标 (x,y)）。
        /// </summary>
        private List<OpenCvSharp.Point> 获取邻域点(int y, int x, OpenCvSharp.Mat skel)
        {
            var res = new List<OpenCvSharp.Point>();
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dy == 0 && dx == 0) continue;
                    int ny = y + dy, nx = x + dx;
                    if (ny < 0 || nx < 0 || ny >= skel.Height || nx >= skel.Width) continue;
                    if (skel.At<byte>(ny, nx) > 0)
                        res.Add(new OpenCvSharp.Point(nx, ny));
                }
            }
            return res;
        }

        private int 统计邻域数(int y, int x, OpenCvSharp.Mat skel)
            => 获取邻域点(y, x, skel).Count;

        private List<OpenCvSharp.Point> 查找端点(OpenCvSharp.Mat skel)
        {
            var eps = new List<OpenCvSharp.Point>();
            for (int y = 0; y < skel.Height; y++)
                for (int x = 0; x < skel.Width; x++)
                    if (skel.At<byte>(y, x) > 0 && 统计邻域数(y, x, skel) == 1)
                        eps.Add(new OpenCvSharp.Point(x, y));
            return eps;
        }

        private (List<List<OpenCvSharp.Point>> 闭合环, List<List<OpenCvSharp.Point>> 开放路径) 提取全部路径(OpenCvSharp.Mat skel)
        {
            var visited = new HashSet<(int, int)>();
            var closed = new List<List<OpenCvSharp.Point>>();
            var open = new List<List<OpenCvSharp.Point>>();

            // 交叉点（邻域像素数>=3）
            var junctions = new HashSet<(int, int)>();
            for (int y = 0; y < skel.Height; y++)
                for (int x = 0; x < skel.Width; x++)
                    if (skel.At<byte>(y, x) > 0 && 统计邻域数(y, x, skel) >= 3)
                        junctions.Add((y, x));

            // 1. 从端点跟踪开放路径
            foreach (var ep in 查找端点(skel))
            {
                if (visited.Contains((ep.Y, ep.X))) continue;
                var p = 跟踪路径(skel, ep.Y, ep.X, visited, junctions);
                if (p.Count >= 5) open.Add(p);
            }

            // 2. 剩余像素跟踪闭合环
            for (int y = 0; y < skel.Height; y++)
                for (int x = 0; x < skel.Width; x++)
                    if (skel.At<byte>(y, x) > 0 && !visited.Contains((y, x)))
                    {
                        var p = 跟踪闭合环(skel, y, x, visited);
                        if (p.Count >= 10) closed.Add(p);
                    }

            return (closed, open);
        }

        private List<OpenCvSharp.Point> 跟踪路径(OpenCvSharp.Mat skel, int sy, int sx, HashSet<(int, int)> visited, HashSet<(int, int)> junctions)
        {
            var path = new List<OpenCvSharp.Point> { new OpenCvSharp.Point(sx, sy) };
            visited.Add((sy, sx));
            int cy = sy, cx = sx;

            while (true)
            {
                var nbrs = 获取邻域点(cy, cx, skel);
                var unvisited = nbrs.Where(n => !visited.Contains((n.Y, n.X))).ToList();
                if (unvisited.Count == 0) break;
                if (junctions.Contains((cy, cx)) && path.Count > 1) break;

                var nxt = unvisited[0];
                path.Add(new OpenCvSharp.Point(nxt.X, nxt.Y));
                visited.Add((nxt.Y, nxt.X));
                cy = nxt.Y; cx = nxt.X;

                if (统计邻域数(cy, cx, skel) == 1) break;
            }
            return path;
        }

        private List<OpenCvSharp.Point> 跟踪闭合环(OpenCvSharp.Mat skel, int sy, int sx, HashSet<(int, int)> visited)
        {
            var path = new List<OpenCvSharp.Point> { new OpenCvSharp.Point(sx, sy) };
            visited.Add((sy, sx));
            int cy = sy, cx = sx, py = -1, px = -1;
            int maxSteps = skel.Height * skel.Width;
            int step = 0;

            while (step < maxSteps)
            {
                step++;
                var nbrs = 获取邻域点(cy, cx, skel);
                var unvisited = nbrs.Where(n => !visited.Contains((n.Y, n.X))).ToList();

                if (unvisited.Count == 0)
                {
                    foreach (var n in nbrs)
                        if (Math.Abs(n.Y - sy) <= 1 && Math.Abs(n.X - sx) <= 1 && path.Count > 10)
                        { path.Add(new OpenCvSharp.Point(sx, sy)); return path; }
                    break;
                }

                OpenCvSharp.Point? next = null;
                foreach (var n in unvisited)
                {
                    if (py != -1 && n.Y == py && n.X == px) continue;
                    next = n; break;
                }
                if (next == null) next = unvisited[0];

                py = cy; px = cx;
                cy = next.Value.Y; cx = next.Value.X;
                path.Add(new OpenCvSharp.Point(cx, cy));
                visited.Add((cy, cx));

                if (path.Count > 10 && Math.Abs(cy - sy) <= 1 && Math.Abs(cx - sx) <= 1)
                    break;
            }
            return path;
        }

        /// <summary>
        /// 沿路径等距均匀采样 n 个点（线性插值）。输入/输出均为图像坐标 (x,y)。
        /// </summary>
        private List<OpenCvSharp.Point2f> 均匀采样(List<OpenCvSharp.Point> path, int n)
        {
            if (path.Count < 2)
                return path.Select(p => new OpenCvSharp.Point2f(p.X, p.Y)).ToList();

            var dist = new List<double> { 0.0 };
            for (int i = 1; i < path.Count; i++)
            {
                double d = Math.Sqrt((path[i].X - path[i - 1].X) * (path[i].X - path[i - 1].X)
                                   + (path[i].Y - path[i - 1].Y) * (path[i].Y - path[i - 1].Y));
                dist.Add(dist[^1] + d);
            }
            double total = dist[^1];
            if (total == 0)
                return Enumerable.Repeat(new OpenCvSharp.Point2f(path[0].X, path[0].Y), n).ToList();

            var sampled = new List<OpenCvSharp.Point2f>();
            for (int i = 0; i < n; i++)
            {
                double target = n > 1 ? total * i / (n - 1) : 0;
                int lo = 0, hi = dist.Count - 1;
                while (lo < hi)
                {
                    int mid = (lo + hi) / 2;
                    if (dist[mid] < target) lo = mid + 1; else hi = mid;
                }
                if (lo == 0)
                {
                    sampled.Add(new OpenCvSharp.Point2f(path[0].X, path[0].Y));
                }
                else
                {
                    double d0 = dist[lo - 1], d1 = dist[lo];
                    if (d1 == d0)
                        sampled.Add(new OpenCvSharp.Point2f(path[lo].X, path[lo].Y));
                    else
                    {
                        double t = (target - d0) / (d1 - d0);
                        float y = (float)(path[lo - 1].Y + t * (path[lo].Y - path[lo - 1].Y));
                        float x = (float)(path[lo - 1].X + t * (path[lo].X - path[lo - 1].X));
                        sampled.Add(new OpenCvSharp.Point2f(x, y));
                    }
                }
            }
            return sampled;
        }

        /// <summary>
        /// 步骤3：将提取到的轨迹（图像坐标）转换为全局鼠标连续移动坐标并回放。
        /// 图像坐标 -> 屏幕坐标：screen = 主窗口左上 + 图像坐标（按比例缩放适配各窗口尺寸）。
        /// 同步开启时回放到全部窗口，否则仅主窗口。通过 PostMessage 投递，不触发低级鼠标钩子。
        /// </summary>
        private void 执行轨迹连续移动(List<System.Drawing.Point> imagePoints, System.Drawing.Rectangle mainRect)
        {
            if (imagePoints == null || imagePoints.Count < 2)
                return;

            // 目标窗口：同步开启则全部窗口，否则仅主窗口（游戏前台窗口）
            RefreshSyncedWindows();

            var targets = new List<(IntPtr Handle, System.Drawing.Rectangle Rect)>();
            if (_isMouseSyncEnabled && _syncedWindows.Count >= 2)
            {
                targets = _syncedWindows.ToList();
            }
            else
            {
                var master = _syncedWindows.FirstOrDefault(w => w.Handle == _masterWindowHandle);
                if (master.Handle == IntPtr.Zero)
                    master = _syncedWindows.FirstOrDefault();

                if (master.Handle != IntPtr.Zero)
                {
                    targets.Add(master);
                }
                else
                {
                    // 回退：取第一个游戏窗口（同步未开启时 _syncedWindows 可能为空）
                    var gw = ProcessWindowActivator.GetWindows()
                        .FirstOrDefault(g => ProcessWindowActivator.IsGameWindow(g.Handle));
                    if (gw.Handle != IntPtr.Zero)
                        targets.Add((gw.Handle, ProcessWindowActivator.GetWindowBounds(gw.Handle)));
                }
            }

            if (targets.Count == 0)
            {
                addlog("[拓印] 无可用目标窗口，跳过回放");
                return;
            }

            foreach (var t in targets)
            {
                if (t.Handle == IntPtr.Zero) continue;

                double sx = t.Rect.Width / (double)mainRect.Width;
                double sy = t.Rect.Height / (double)mainRect.Height;

                // 图像坐标 -> 该窗口屏幕坐标
                System.Drawing.Point ToScreen(System.Drawing.Point ip)
                {
                    double rx = ip.X * sx;
                    double ry = ip.Y * sy;
                    return new System.Drawing.Point(
                        t.Rect.Left + (int)Math.Round(rx),
                        t.Rect.Top + (int)Math.Round(ry));
                }

                var start = ToScreen(imagePoints[0]);
                MouseClike.Instance.PostMouseDown(t.Handle, System.Windows.Forms.MouseButtons.Left, start.X, start.Y, out _, out _);

                foreach (var ip in imagePoints)
                {
                    var p = ToScreen(ip);
                    MouseClike.Instance.PostMouseMove(t.Handle, p.X, p.Y, out _, out _);
                }

                MouseClike.Instance.PostMouseUp(t.Handle, System.Windows.Forms.MouseButtons.Left, start.X, start.Y, out _, out _);

                addlog($"[拓印] 已回放 {imagePoints.Count} 个轨迹点到窗口 0x{t.Handle.ToInt64():X}");
            }
        }

        /// <summary>
        /// 拓印小游戏完整流程（步骤1+2+3 的编排入口）：
        /// 截图主窗口 -> 检测"拓印轨迹"ROI -> 纯 C#/OpenCvSharp 提取轨迹 -> 转为全局鼠标连续移动坐标并回放。
        /// 不依赖 Python；outputDir 仅用于输出调试图（mask/骨架/可视化），不传则跳过调试输出。
        /// </summary>
        private void 执行拓印小游戏(string outputDir = null)
        {
            var mainRect = APPData.Instance.MainRectangle;
            if (mainRect.IsEmpty)
            {
                addlog("[拓印] 主窗口矩形为空，跳过");
                return;
            }

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            outputDir = outputDir ?? System.IO.Path.Combine(baseDir, "TuYinOutput");
            System.IO.Directory.CreateDirectory(outputDir);

            // 截图主窗口（图像坐标 = 主窗口相对坐标）
            string pngPath = System.IO.Path.Combine(outputDir, $"tuoyin_{DateTime.Now:yyyyMMddHHmmss}.png");
            var mat = YoloShiBie.Instance.CaptureScreenToMat(mainRect, pngPath);
            if (mat == null)
            {
                addlog("[拓印] 截图失败，跳过");
                return;
            }

            // 步骤1：检测"拓印轨迹"
            if (!检测拓印轨迹(mat, out System.Drawing.Rectangle roi))
            {
                addlog("[拓印] 未检测到[拓印轨迹]区域");
                return;
            }

            // 步骤2：纯 C# / OpenCvSharp 提取轨迹
            var imagePoints = 提取轨迹点(roi, mat, outputDir);
            if (imagePoints.Count < 2)
            {
                addlog("[拓印] 轨迹点不足，跳过");
                return;
            }

            // 步骤3：转换为全局鼠标连续移动坐标并回放
            执行轨迹连续移动(imagePoints, mainRect);

            addlog("[拓印] 拓印小游戏流程执行完成");
        }

        #endregion

        #endregion

    }
}