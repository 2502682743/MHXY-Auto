using Liang.Model;
using System;
using System.Threading;

namespace Liang.Common.Win
{
    /// <summary>
    /// 旧版时空客户端(MyGame_x64r)专用子类。
    /// 封装“一开始没修改的旧版代码”的老方法：
    /// 简单 SW_RESTORE + SetForegroundWindow + SetWindowPos(SWP_FRAMECHANGED)，
    /// 不带新版(MyTabCtrl_x64r)基类里的去 WS_MAXIMIZE / 回读重试 / ForceResize 逻辑。
    /// 因为旧版窗口尺寸由客户端内部控制，新版那套“强制改尺寸”流程反而会把它弄坏，
    /// 所以检测到旧版进程时，还原/排列必须走本子类的方法。
    /// </summary>
    public class LegacyProcessWindowActivator : ProcessWindowActivator
    {
        // 本地常量，避免跨类访问基类成员时产生可访问性歧义
        private const int SW_RESTORE = 9;

        /// <summary>
        /// 旧版时空客户端(MyGame_x64r)专属的排列布局（老版本排列尺寸 651x515）。
        /// 新版基类的 ListBounds 是 647x523，只有新版才需要重新赋值；旧版保留专属的 651x515。
        /// </summary>
        public static List<Rectangle> LegacyListBounds { get; set; } = new List<Rectangle>()
        {
            new Rectangle() { X = 0,    Y = 0,   Width = 651, Height = 515 },
            new Rectangle() { X = 640,  Y = 0,   Width = 651, Height = 515 },
            new Rectangle() { X = 1280, Y = 0,   Width = 651, Height = 515 },
            new Rectangle() { X = 210,  Y = 515, Width = 651, Height = 515 },
            new Rectangle() { X = 960,  Y = 515, Width = 651, Height = 515 }
        };

        /// <summary>
        /// 判断是否为旧版时空客户端进程。
        /// </summary>
        public static bool IsLegacyProcess(string processName)
        {
            return !string.IsNullOrEmpty(processName) &&
                   processName.Equals("MyGame_x64r", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 旧版老方法：还原所有窗口（统一为 Bounds 的位置与大小）。
        /// 旧版还原沿用旧版逻辑——直接读基类 Bounds 属性
        /// （MainWindow.xaml.cs 里会给 Bounds 赋值：非时空界面 1608x940，时空界面用默认值）。
        /// </summary>
        public static void RestoreWindowLegacy(Action<nint>? action = null)
        {
            if (_windowInfos == null || _windowInfos.Count == 0)
            {
                return;
            }

            foreach (var windowInfo in _windowInfos)
            {
                SetWinLegacy(action, Bounds, windowInfo.Handle);
            }
            Console.WriteLine("所有窗口还原操作已完成(旧版老方法)");
        }

        /// <summary>
        /// 旧版老方法：排列所有窗口（按 ListBounds 逐个错开摆放）。
        /// </summary>
        public static void PaiWindowLegacy(Action<nint>? action = null)
        {
            if (_windowInfos == null || _windowInfos.Count == 0)
            {
                Console.WriteLine("Legacy.PaiWindow：_windowInfos 为空，自动调用 GetWindows() 重新获取窗口");
                GetWindows();
            }

            if (_windowInfos == null || _windowInfos.Count == 0)
            {
                Console.WriteLine("Legacy.PaiWindow：仍然未获取到任何窗口，跳过排列");
                return;
            }

            int index = 0;
            foreach (var windowInfo in _windowInfos)
            {
                Rectangle target = (index < LegacyListBounds.Count)
                    ? LegacyListBounds[index]
                    : LegacyListBounds[index % LegacyListBounds.Count];
                Console.WriteLine($"Legacy.PaiWindow：窗口[{index}] 0x{windowInfo.Handle.ToInt64():X} -> X={target.X} Y={target.Y} W={target.Width} H={target.Height}");
                SetWinLegacy(action, target, windowInfo.Handle);
                index++;
            }
        }

        /// <summary>
        /// 旧版老方法：单个窗口设置位置与大小。
        /// 还原自最初未修改的代码——不删样式、不回读重试、不进 ForceResize。
        /// 注意：2026-08-15 修复"个别窗口画面拉伸铺满（未居中）"——
        /// 原顺序为 SW_RESTORE → SetForegroundWindow → SetWindowPos，
        /// 但 Windows 限制 SetForegroundWindow 不能随意抢前台，激活失败的窗口
        /// 在 SetWindowPos 改尺寸时处于后台/不可见，客户端不重算渲染 → 画面保持拉伸。
        /// 现调整为：SW_RESTORE → SetWindowPos(第一次) → SetForegroundWindow → SetWindowPos(第二次)，
        /// 让窗口在"可见且前台"状态下收到尺寸变化，并在激活后补一次同尺寸 SetWindowPos 强制重新布局。
        /// </summary>
        public static void SetWinLegacy(Action<nint>? action, Rectangle ListBounds, IntPtr Handle, string processName = null)
        {
            if (ListBounds == Rectangle.Empty)
            {
                return;
            }

            Log($"[SetWinLegacy] 开始 句柄=0x{Handle.ToInt64():X} 目标=X={ListBounds.X},Y={ListBounds.Y},W={ListBounds.Width},H={ListBounds.Height}");

            // 1) 还原窗口（去掉最小化/最大化状态）
            ShowWindow(Handle, SW_RESTORE);
            Thread.Sleep(150);

            // 2) 先设置位置与大小（此时窗口已恢复可见，客户端能收到 WM_SIZE）
            SetWindowPos(Handle, IntPtr.Zero,
                ListBounds.X, ListBounds.Y, ListBounds.Width, ListBounds.Height,
                SetWindowPosFlags.SWP_NOZORDER | SetWindowPosFlags.SWP_FRAMECHANGED);
            Thread.Sleep(200);

            // 3) 激活窗口，确保客户端以"前台 + 新尺寸"重算渲染布局
            SetForegroundWindow(Handle);
            Thread.Sleep(200);

            // 4) 再次设置同尺寸，强制客户端重新布局渲染（从拉伸铺满切回等比居中+黑边）
            SetWindowPos(Handle, IntPtr.Zero,
                ListBounds.X, ListBounds.Y, ListBounds.Width, ListBounds.Height,
                SetWindowPosFlags.SWP_NOZORDER | SetWindowPosFlags.SWP_FRAMECHANGED);
            Thread.Sleep(150);

            // 5) 回读校验：尺寸未生效则重试一次
            var actual = GetWindowBounds(Handle);
            Log($"[SetWinLegacy] 设置后 实际=X={actual.X},Y={actual.Y},W={actual.Width},H={actual.Height}");
            if (actual.Width != ListBounds.Width || actual.Height != ListBounds.Height)
            {
                SetWindowPos(Handle, IntPtr.Zero,
                    ListBounds.X, ListBounds.Y, ListBounds.Width, ListBounds.Height,
                    SetWindowPosFlags.SWP_NOZORDER | SetWindowPosFlags.SWP_FRAMECHANGED);
                Thread.Sleep(150);
                var retry = GetWindowBounds(Handle);
                Log($"[SetWinLegacy] 重试后 实际=X={retry.X},Y={retry.Y},W={retry.Width},H={retry.Height}");
            }

            action?.Invoke(Handle);
            Log($"[SetWinLegacy] 结束 句柄=0x{Handle.ToInt64():X} -> X={ListBounds.X},Y={ListBounds.Y},W={ListBounds.Width},H={ListBounds.Height}");
        }
    }
}
