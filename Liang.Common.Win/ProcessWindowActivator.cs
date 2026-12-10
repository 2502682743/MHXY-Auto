using Liang.Model;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Windows.Media.Media3D;

namespace Liang.Common.Win
{
    public class ProcessWindowActivator
    {
        public static nint? CurrPtr { get; set; }

        // 导入Windows API
        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd); // 判断窗口是否最小化
        // 需要增加的 API
        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        public static Rectangle Bounds { get; set; } = new Rectangle() { X = 480, Y = 50, Width = 1296, Height = 999 };

        // 窗口状态常量
        private const int SW_RESTORE = 9;

        private const int SW_MINIMIZE = 6;
        private const int SW_SHOW = 5;


        // SetWindowPos 标志
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_FRAMECHANGED = 0x0020;

        // 窗口信息存储结构
        protected static List<WindowInfo> _windowInfos;

        // GetWindows 诊断日志节流（鼠标同步等场景会高频调用 GetWindows，避免日志刷屏）
        private static DateTime _lastGetWindowsLog = DateTime.MinValue;

        public delegate void ActivateTaskDelegate();

        public static event ActivateTaskDelegate MyActivateTaskEvent;

        // Win32 API声明
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll", SetLastError = true)]
        protected static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
                                                int X, int Y, int cx, int cy,
                                                SetWindowPosFlags uFlags);

        // 方案B：强制改尺寸所需 API
        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SetWindowLongPtr")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", SetLastError = true, EntryPoint = "SetWindowLong")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }
        [Flags]
        protected enum SetWindowPosFlags : uint
        {
            SWP_NOSIZE = 0x0001,
            SWP_NOMOVE = 0x0002,
            SWP_NOZORDER = 0x0004,
            SWP_NOREDRAW = 0x0008,
            SWP_NOACTIVATE = 0x0010,
            SWP_FRAMECHANGED = 0x0020,
            SWP_SHOWWINDOW = 0x0040,
            SWP_HIDEWINDOW = 0x0080,
            SWP_NOCOPYBITS = 0x0100,
            SWP_NOOWNERZORDER = 0x0200,
            SWP_NOSENDCHANGING = 0x0400
        }

        // 窗口信息类
        protected class WindowInfo
        {
            public IntPtr Handle { get; set; }
            public string ProcessName { get; set; }
            public string WindowTitle { get; set; }
        }

        /// <summary>
        /// 获取进程窗口
        /// </summary>
        /// <param name="processName">进程名称</param>
        /// <param name="titleFilter">窗口标题过滤条件</param>
        /// <returns>符合条件的窗口句柄列表</returns>
        public static List<(IntPtr Handle, string Title)> GetWindows(string processName = "MuMuPlayer", Func<IntPtr, bool> titleFilter = null)
        {
            // 如果已有缓存且进程名未变，则直接返回
            //if (_windowInfos != null && _windowInfos.Any() &&
            //    _windowInfos[0].ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase))
            //{
            //    return GetFilteredWindowHandles(titleFilter);
            //}

            // 清空之前的缓存
            _windowInfos = new List<WindowInfo>();

            // 获取所有顶层窗口
            var windowHandles = EnumerateTopLevelWindows();

            // 查找匹配的窗口
            // 普通应用按任务栏窗口样式过滤；游戏进程窗口（无边框/全屏）跳过严格样式检查
            var filteredWindows = windowHandles
                .Where(hWnd => IsValidTaskbarWindow(hWnd) || IsGameProcessWindow(hWnd))
                .Select(hWnd =>
                {
                    // 获取窗口位置和大小

                    return new WindowInfo
                    {
                        Handle = hWnd,
                        ProcessName = GetProcessNameFromWindow(hWnd),
                        WindowTitle = GetWindowTitle(hWnd),
                    };
                })
                .Where(info =>
                    info.ProcessName != null &&
                    (info.ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase)) || info.ProcessName.Equals("MyGame_x64r", StringComparison.OrdinalIgnoreCase) || info.ProcessName.Equals("MyTabCtrl_x64r", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (!filteredWindows.Any())
            {
                // 节流：高频调用时避免反复输出“未找到窗口”日志
                if ((DateTime.Now - _lastGetWindowsLog).TotalMilliseconds > 3000)
                {
                    _lastGetWindowsLog = DateTime.Now;
                    Console.WriteLine($"没有找到在任务栏显示的 '{processName}' 应用程序窗口");
                }
                return new List<(IntPtr, string)>();
            }

            _windowInfos = filteredWindows;
            return GetFilteredWindowHandles(titleFilter);
        }

        public static List<(IntPtr Handle, string Title)> GetWindows2Box(string processName = "2Box", Func<IntPtr, bool> titleFilter = null)
        {
            // 获取所有顶层窗口
            var windowHandles = EnumerateTopLevelWindows();

            // 查找匹配的窗口
            var filteredWindows1 = windowHandles
                .Where(IsValidTaskbarWindow)
                .Select(hWnd =>
                {
                    // 获取窗口位置和大小

                    return new WindowInfo
                    {
                        Handle = hWnd,
                        ProcessName = GetProcessNameFromWindow(hWnd),
                        WindowTitle = GetWindowTitle(hWnd),
                    };
                });

            var filteredWindows = filteredWindows1.Where(info =>
                    info.ProcessName != null &&
                    (info.ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            if (!filteredWindows.Any())
            {
                return new List<(IntPtr, string)>();
            }

            return filteredWindows
                .Where(info =>
                    titleFilter == null ||
                    titleFilter(info.Handle))
                .Select(info => (info.Handle, info.WindowTitle))
                .ToList();
        }

        // 新增：判断窗口是否是游戏窗口
        public static bool IsGameWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero)
                return false;

            var processName = GetProcessNameFromWindow(hWnd);
            if (string.IsNullOrEmpty(processName))
                return false;

            return processName.Equals("MuMuPlayer", StringComparison.OrdinalIgnoreCase) ||
                   processName.Equals("MyGame_x64r", StringComparison.OrdinalIgnoreCase) ||
                   processName.Equals("MyTabCtrl_x64r", StringComparison.OrdinalIgnoreCase);
        }

        // 新增：激活指定窗口
        public static void ActivateWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero)
                return;

            // 显示窗口（如果最小化）
            ShowWindow(hWnd, SW_RESTORE);
            // 激活窗口
            SetForegroundWindow(hWnd);
        }

        // 新增：获取窗口位置和大小的辅助方法
        public static Rectangle GetWindowBounds(IntPtr hWnd)
        {
            if (GetWindowRect(hWnd, out RECT rect))
            {
                return new Rectangle(rect.Left, rect.Top,
                                    rect.Right - rect.Left,
                                    rect.Bottom - rect.Top);
            }
            return Rectangle.Empty;
        }

        // 新增：获取第一个窗口的位置信息（与 _windowInfos 顺序一致）
        public static (IntPtr Handle, Rectangle Rect)? GetFirstWindowInfo()
        {
            if (_windowInfos == null || _windowInfos.Count == 0)
                return null;

            var firstWindow = _windowInfos[0];
            var rect = GetWindowBounds(firstWindow.Handle);
            if (rect.IsEmpty)
                return null;

            return (firstWindow.Handle, rect);
        }

        // 新增：单独窗体还原/排列方法
        public static void RestoreWindow(Action<nint>? action = null)
        {
            if (_windowInfos == null || _windowInfos.Count == 0)
            {
                return;
            }

            // 检测到旧版时空客户端(MyGame_x64r)：还原走子类老方法，避免新版“去样式+ForceResize”把旧版弄坏。
            if (LegacyProcessWindowActivator.IsLegacyProcess(_windowInfos[0].ProcessName))
            {
                LegacyProcessWindowActivator.RestoreWindowLegacy(action);
                return;
            }

            Log($"[RestoreWindow] 开始 窗口数={_windowInfos.Count} RestoreBounds=W={RestoreBounds.Width},H={RestoreBounds.Height} 进程列表={string.Join(",", _windowInfos.Select(w => w.ProcessName))}");
            // 还原 = 所有窗口统一成一致的完整大小(1279x997)，并放在相同位置(480,50)
            // 注意：这是“还原”，与“排列(缩小错开)”不同。
            int index = 0;
            foreach (var windowInfo in _windowInfos)
            {
                Rectangle target = RestoreBounds;
                // 先恢复显示（若最小化），再设位置与大小；复用 SetWin（顺序正确：SW_RESTORE -> 前台 -> SetWindowPos(SWP_FRAMECHANGED) + 回读重试）
                SetWin(action, target, windowInfo.Handle, windowInfo.ProcessName);
                index++;
            }

            Console.WriteLine("所有窗口还原操作已完成");
        }

        public static List<Rectangle> ListBounds { get; set; } = new List<Rectangle>() {
        // 尺寸 647x523 为窗口句柄 856096(0xD1020) 实测可缩到的真实大小
        new Rectangle() { X = 0, Y = 0, Width = 647, Height = 523 },
        new Rectangle() { X = 640, Y = 0, Width = 647, Height = 523 },
        new Rectangle() { X = 1280, Y =0 , Width = 647, Height = 523 },
        new Rectangle() { X = 210, Y = 515, Width = 647, Height = 523 },
        new Rectangle() { X = 960, Y = 515, Width = 647, Height = 523 }};

        // 写死的统一窗体尺寸与位置（实测自参考窗体句柄 854124）
        // X=480, Y=50, Width=1279, Height=997
        public static Rectangle FixedWindowBounds { get; set; }
            = new Rectangle(480, 50, 1279, 997);

        // 还原：所有窗口统一恢复成一致的大小与位置（完整大窗口，便于正常操作）
        public static Rectangle RestoreBounds { get; set; } = new Rectangle(480, 50, 1279, 997);

        public static void PaiWindow(Action<nint>? action = null)
        {
            // 若尚未获取过窗口（_windowInfos 为空），先自动获取一次，
            // 避免直接 return 导致排列窗口无效
            if (_windowInfos == null || _windowInfos.Count == 0)
            {
                Console.WriteLine("PaiWindow：_windowInfos 为空，自动调用 GetWindows() 重新获取窗口");
                GetWindows();
            }

            if (_windowInfos == null || _windowInfos.Count == 0)
            {
                // 诊断：枚举所有顶层窗口的进程名，排查为何过滤后为空
                var allWnds = EnumerateTopLevelWindows();
                var procNames = new List<string>();
                foreach (var h in allWnds)
                {
                    var pname = GetProcessNameFromWindow(h);
                    if (!string.IsNullOrEmpty(pname))
                        procNames.Add(pname);
                }
                var groups = procNames.GroupBy(p => p).Select(g => $"{g.Key}:{g.Count()}");
                Console.WriteLine($"PaiWindow：仍然未获取到任何窗口。顶层窗口进程统计 -> {string.Join(", ", groups)}");
                return;
            }

            // 检测到旧版时空客户端(MyGame_x64r)：排列走子类老方法，避免新版“去样式+ForceResize”把旧版弄坏。
            if (LegacyProcessWindowActivator.IsLegacyProcess(_windowInfos[0].ProcessName))
            {
                LegacyProcessWindowActivator.PaiWindowLegacy(action);
                return;
            }

            Log($"[PaiWindow] 开始 窗口数={_windowInfos.Count} 可用布局={ListBounds.Count} 进程列表={string.Join(",", _windowInfos.Select(w => w.ProcessName))}");
            Console.WriteLine($"PaiWindow：开始按 ListBounds 排列 {_windowInfos.Count} 个窗口，可用布局 {ListBounds.Count} 个");

            int index = 0;
            foreach (var windowInfo in _windowInfos)
            {
                Rectangle target = (index < ListBounds.Count)
                    ? ListBounds[index]
                    : ListBounds[index % ListBounds.Count];
                Console.WriteLine($"PaiWindow：窗口[{index}] 0x{windowInfo.Handle.ToInt64():X} -> X={target.X} Y={target.Y} W={target.Width} H={target.Height}");
                SetWin(action, target, windowInfo.Handle, windowInfo.ProcessName);
                index++;
            }
        }

        public static void SetWin(Action<nint>? action, Rectangle ListBounds, IntPtr Handle, string processName = null)
        {
            // 旧版时空客户端(MyGame_x64r)：走子类老方法；新版(MyTabCtrl_x64r)：走基类完整流程。
            if (LegacyProcessWindowActivator.IsLegacyProcess(processName))
            {
                LegacyProcessWindowActivator.SetWinLegacy(action, ListBounds, Handle);
            }
            else
            {
                SetWindowSizeAndPosition(action, ListBounds, Handle, processName);
            }
        }

        public static void SetWin(Rectangle ListBounds, IntPtr Handle, string processName = null)
        {
            if (LegacyProcessWindowActivator.IsLegacyProcess(processName))
            {
                LegacyProcessWindowActivator.SetWinLegacy(null, ListBounds, Handle);
            }
            else
            {
                SetWindowSizeAndPosition(null, ListBounds, Handle, processName);
            }
        }

        private static uint GetWindowStyleFlags(IntPtr hWnd)
        {
            try { return GetWindowLong(hWnd, -16); }
            catch { return 0; }
        }

        /// <summary>
        /// 统一设置窗口位置与大小。
        /// 关键顺序（解决“位置能改、大小改不了”）：
        /// 1) 先还原窗口(去掉最大化/最小化)，否则 SW_RESTORE 会把窗口还原成游戏记忆尺寸覆盖我们的 size；
        /// 2) 再 SetForegroundWindow 让游戏获得焦点并稳定下来；
        /// 3) 最后 SetWindowPos 设置位置+大小，并带上 SWP_FRAMECHANGED 通知 DWM 重建边框，
        ///    使 size 变更对游戏窗口生效。设置后回读校验。
        /// </summary>
        // 诊断日志：同时输出到控制台与工作目录下的 window_resize.log，方便事后分析还原/排列结果
        protected static readonly string LogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "window_resize.log");
        protected static void Log(string msg)
        {
            string line = $"[{DateTime.Now:HH:mm:ss.fff}] {msg}";
            Console.WriteLine(line);
            try { File.AppendAllText(LogPath, line + Environment.NewLine); } catch { /* 日志写入失败不阻塞主流程 */ }
        }

        private static void SetWindowSizeAndPosition(Action<nint>? action, Rectangle ListBounds, IntPtr Handle, string processName = null)
        {
            Log($"[SetWindowSizeAndPosition] 开始 句柄=0x{Handle.ToInt64():X} 进程={processName ?? "<null>"} 目标=X={ListBounds.X},Y={ListBounds.Y},W={ListBounds.Width},H={ListBounds.Height}");

            if (ListBounds == Rectangle.Empty)
            {
                Log($"[SetWindowSizeAndPosition] 句柄=0x{Handle.ToInt64():X} ListBounds 为空，跳过");
                Console.WriteLine($"窗口句柄 {Handle} 没有可用的位置/大小信息");
                return;
            }

            // 0) 若窗口处于最大化，先去掉 WS_MAXIMIZE 样式，否则 ShowWindow(SW_RESTORE)
            //    会把窗口还原成游戏记忆的最大尺寸，表现为“设对了一瞬间又弹回大窗口”。
            {
                const uint WS_MAXIMIZE = 0x01000000;
                uint style0 = GetWindowStyleFlags(Handle);
                Log($"[SetWindowSizeAndPosition] 去最大化前 style=0x{style0:X} 是否最大化={((style0 & WS_MAXIMIZE) != 0)} 当前实际尺寸={GetWindowBounds(Handle)}");
                if ((style0 & WS_MAXIMIZE) != 0)
                {
                    SetWindowLongPtrWin(Handle, -16, new IntPtr((long)(ulong)(style0 & ~WS_MAXIMIZE)));
                    Thread.Sleep(100); // 等样式生效
                }
            }

            // 1) 还原窗口（去掉最大化/最小化状态）
            ShowWindow(Handle, SW_RESTORE);
            Thread.Sleep(150); // 给还原一点时间

            // 2) 先让窗口获得焦点并稳定，避免焦点事件在 SetWindowPos 之后又把 size 改回去
            SetForegroundWindow(Handle);
            Thread.Sleep(150);

            // 3) 设置位置与大小；加 SWP_FRAMECHANGED 让 size 变更对游戏窗口（DWM 合成）生效
            SetWindowPosFlags flags = SetWindowPosFlags.SWP_NOZORDER | SetWindowPosFlags.SWP_FRAMECHANGED;

            bool success = SetWindowPos(Handle, IntPtr.Zero,
                ListBounds.X,
                ListBounds.Y,
                ListBounds.Width,
                ListBounds.Height,
                flags);

            int errorCode = Marshal.GetLastWin32Error();
            if (!success)
            {
                Win32Exception ex = new Win32Exception(errorCode);
                Log($"[SetWindowSizeAndPosition] SetWindowPos 失败! 句柄=0x{Handle.ToInt64():X} 错误码={errorCode} 描述={ex.Message}");
                Console.WriteLine($"SetWindowPos 失败！窗口句柄: 0x{Handle.ToInt64():X}, 错误代码: {errorCode}, 错误描述: {ex.Message}");
            }

            Thread.Sleep(200);
            var actual = GetWindowBounds(Handle);
            Log($"[SetWindowSizeAndPosition] SetWindowPos 后 实际=X={actual.X},Y={actual.Y},W={actual.Width},H={actual.Height} (目标 W={ListBounds.Width},H={ListBounds.Height})");

            // 回读校验：若 size 未生效，先重试一次（游戏偶尔会延迟重绘覆盖）
            if (actual.Width != ListBounds.Width || actual.Height != ListBounds.Height)
            {
                SetWindowPos(Handle, IntPtr.Zero,
                    ListBounds.X, ListBounds.Y, ListBounds.Width, ListBounds.Height, flags);
                Thread.Sleep(200);
                var retry = GetWindowBounds(Handle);
                Log($"[SetWindowSizeAndPosition] 重试后 实际=X={retry.X},Y={retry.Y},W={retry.Width},H={retry.Height}");

                // 方案B：SetWindowPos 仍压不住尺寸，进入强制改尺寸流程。
                // MyGame_x64r / MyTabCtrl_x64r 这类游戏窗口会主动重算渲染尺寸，
                // 普通 SetWindowPos 偶尔压不住，必须走 ForceResize（去 THICKFRAME + NOSENDCHANGING）。
                if (retry.Width != ListBounds.Width || retry.Height != ListBounds.Height)
                {
                    Log($"[SetWindowSizeAndPosition] 进入 ForceResize 强制改尺寸 进程={processName}");
                    ForceResize(Handle, ListBounds);
                }
            }
            else
            {
                Log($"[SetWindowSizeAndPosition] 尺寸一次生效，无需重试");
            }

            action?.Invoke(Handle);
            Log($"[SetWindowSizeAndPosition] 结束 句柄=0x{Handle.ToInt64():X} -> X={ListBounds.X},Y={ListBounds.Y},W={ListBounds.Width},H={ListBounds.Height}");
        }

        /// <summary>
        /// 方案B：强制改尺寸（针对会主动重算渲染尺寸的游戏窗口，如 MyGame_x64r / MyTabCtrl_x64r）。
        /// 当普通 SetWindowPos 无法压住游戏主动重算的渲染尺寸时：
        ///  1) 去掉 WS_THICKFRAME / WS_MAXIMIZE / WS_MINIMIZE 样式，让客户端无法触发 resize 回调；
        ///  2) 用 SWP_NOSENDCHANGING 反复设尺寸，阻止客户端收到 WM_SIZE 把尺寸改回；
        ///  3) 保持去样式状态一小段时间让客户端放弃锁回，最后再用 SWP_NOSENDCHANGING 恢复样式。
        /// </summary>
        private static void ForceResize(IntPtr hWnd, Rectangle target)
        {
            const int GWL_STYLE = -16;
            const uint WS_THICKFRAME = 0x00040000;
            const uint WS_MAXIMIZE = 0x01000000;
            const uint WS_MINIMIZE = 0x20000000;

            // 老客户端(MyGame_x64r)在收到 WM_SIZE 后会把渲染尺寸锁回自己的值，
            // 普通 SetWindowPos / MoveWindow 都会被它覆盖。
            // 关键：去掉 WS_THICKFRAME 让客户端无法触发 resize 回调，并用 SWP_NOSENDCHANGING
            // 阻止 WM_SIZE 下发，反复设尺寸直到生效；保持去样式状态一段时间让客户端放弃锁回，
            // 最后再用 SWP_NOSENDCHANGING 恢复样式（避免重算顶回）。
            uint styleBefore = GetWindowStyleFlags(hWnd);
            uint styleNoFrame = styleBefore & ~(WS_THICKFRAME | WS_MAXIMIZE | WS_MINIMIZE);
            Log($"[ForceResize] 开始 句柄=0x{hWnd.ToInt64():X} 目标=W={target.Width},H={target.Height} styleBefore=0x{styleBefore:X} styleNoFrame=0x{styleNoFrame:X}");

            // 步骤1：去掉可缩放/最大化样式（让客户端收不到 resize 回调）
            SetWindowLongPtrWin(hWnd, GWL_STYLE, new IntPtr((long)(ulong)styleNoFrame));
            Thread.Sleep(150);

            // 步骤2：用 NOSENDCHANGING 反复设尺寸（不给客户端 WM_SIZE 机会），直到生效
            SetWindowPosFlags fNoSize = SetWindowPosFlags.SWP_NOZORDER
                                      | SetWindowPosFlags.SWP_FRAMECHANGED
                                      | SetWindowPosFlags.SWP_NOSENDCHANGING;
            for (int i = 0; i < 3; i++)
            {
                SetWindowPos(hWnd, IntPtr.Zero, target.X, target.Y, target.Width, target.Height, fNoSize);
                Thread.Sleep(150);
                var cur = GetWindowBounds(hWnd);
                Log($"[ForceResize] 第{i + 1}次 SetWindowPos(NOSENDCHANGING) 后 实际=X={cur.X},Y={cur.Y},W={cur.Width},H={cur.Height}");
                if (cur.Width == target.Width && cur.Height == target.Height)
                {
                    Log($"[ForceResize] 第{i + 1}次已生效，提前结束循环");
                    break;
                }
            }

            // 步骤3：保持去样式状态一小段时间，让客户端放弃锁回
            Thread.Sleep(600);

            // 步骤4：恢复原始样式，但用 SWP_NOSENDCHANGING + NOSIZE 只刷新框架，不重设尺寸、不发 WM_SIZE
            SetWindowLongPtrWin(hWnd, GWL_STYLE, new IntPtr((long)(ulong)styleBefore));
            SetWindowPos(hWnd, IntPtr.Zero, 0, 0, 0, 0,
                SetWindowPosFlags.SWP_NOMOVE | SetWindowPosFlags.SWP_NOSIZE
                | SetWindowPosFlags.SWP_FRAMECHANGED | SetWindowPosFlags.SWP_NOSENDCHANGING);
            Thread.Sleep(120);

            // 步骤5：恢复样式后客户端可能立即重算并锁回原尺寸，最后再用 NOSENDCHANGING 把尺寸钉一次
            SetWindowPos(hWnd, IntPtr.Zero, target.X, target.Y, target.Width, target.Height, fNoSize);
            Thread.Sleep(150);

            var final = GetWindowBounds(hWnd);
            Log($"[ForceResize] 结束 句柄=0x{hWnd.ToInt64():X} 最终=W={final.Width},H={final.Height} 是否达成目标={(final.Width == target.Width && final.Height == target.Height)}");
        }

        // SetWindowLongPtr 在 32/64 位下的兼容调用（EntryPoint 已按平台映射）
        private static IntPtr SetWindowLongPtrWin(IntPtr hWnd, int nIndex, IntPtr dwNewLong)
        {
            if (IntPtr.Size == 8)
                return SetWindowLongPtr(hWnd, nIndex, dwNewLong);
            else
                return new IntPtr(SetWindowLong(hWnd, nIndex, dwNewLong.ToInt32()));
        }

        /// <summary>
        /// 激活首个窗口
        /// </summary>
        /// <param name="titleFilter">窗口标题过滤条件</param>
        public static void ActivateFirstWindow(Func<IntPtr, bool> titleFilter = null)
        {
            var windows = GetFilteredWindowHandles(titleFilter);
            if (windows.Count == 0)
            {
                return;
            }

            var hWnd = windows[0];

            // 关键：后台点击(PostMessage)的目标窗口取的是 CurrPtr，
            // 这里既然把该窗口激活到前台，就必须同步写 CurrPtr。
            // 否则 CurrPtr 会停留在上一次 ActivateTaskbarApps 的残留窗口（或启动时的 windows[0]），
            // PostMessage 投给错误窗口时仍返回 true，表现为"点击了但没反应"且不会回退真实鼠标。
            CurrPtr = hWnd.Handle;

            ShowWindow(hWnd.Handle, SW_RESTORE);
            SetForegroundWindow(hWnd.Handle);
            // 诊断：事后可与 backstage_click.log 对照，确认点击时 CurrPtr 指向的是哪个窗口
            Log($"[ActivateFirstWindow] 激活窗口=0x{hWnd.Handle.ToInt64():X} 已同步 CurrPtr");
            if (MyActivateTaskEvent != null)
                MyActivateTaskEvent.Invoke();
            Thread.Sleep(1000);
        }

        /// <summary>
        /// 激活所有匹配的窗口
        /// </summary>
        /// <param name="action">激活过程中执行的动作</param>
        /// <param name="titleFilter">窗口标题过滤条件</param>
        public static void ActivateTaskbarApps(Action<nint> action = null, Func<IntPtr, bool> titleFilter = null)
        {
            var windows = GetFilteredWindowHandles(titleFilter);
            if (!windows.Any())
            {
                Console.WriteLine("没有符合激活条件的窗口");
                return;
            }

            // 激活所有匹配窗口
            foreach (var hWnd in windows)
            {
                CurrPtr = hWnd.Handle;
                if (APPData.Instance.APPStop)
                    return;
                ShowWindow(hWnd.Handle, SW_RESTORE);
                SetForegroundWindow(hWnd.Handle);
                Console.WriteLine($"已激活窗口: 0x{hWnd.Handle.ToInt64():X}");
                Thread.Sleep(1000);
                if (MyActivateTaskEvent != null)
                    MyActivateTaskEvent.Invoke();
                // 执行自定义动作
                action(hWnd.Handle);
                ShowWindow(hWnd.Handle, SW_MINIMIZE);

                // 等待窗口激活（可根据需要调整）
                Thread.Sleep(100);
            }
        }

        public static void ActivateTaskbarAppsHide(Func<IntPtr, bool> titleFilter = null)
        {
            var windows = GetFilteredWindowHandles(titleFilter);
            if (!windows.Any())
            {
                return;
            }

            // 激活所有匹配窗口
            foreach (var hWnd in windows)
            {
                if (APPData.Instance.APPStop)
                    return;
                // 执行自定义动作
                ShowWindow(hWnd.Handle, SW_MINIMIZE);

                // 等待窗口激活（可根据需要调整）
                Thread.Sleep(100);
            }
        }

        public static async Task ActivateTaskbarAppsAsync(Func<Task> asyncAction = null, Func<IntPtr, bool> titleFilter = null)
        {
            var windows = GetFilteredWindowHandles(titleFilter);
            if (!windows.Any())
            {
                return;
            }

            // 激活所有匹配窗口
            foreach (var hWnd in windows)
            {
                if (APPData.Instance.APPStop)
                    return;
                ShowWindow(hWnd.Handle, SW_RESTORE);
                SetForegroundWindow(hWnd.Handle);

                if (asyncAction != null)
                {
                    await asyncAction();
                }

                // 等待窗口激活（可根据需要调整）
                Thread.Sleep(500);
            }
        }
        // 获取过滤后的窗口句柄
        private static List<(IntPtr Handle, string Title)> GetFilteredWindowHandles(Func<IntPtr, bool> titleFilter)
        {
            if (_windowInfos == null || !_windowInfos.Any())
                return new List<(IntPtr Handle, string Title)>();

            return _windowInfos
                .Where(info =>
                    titleFilter == null ||
                    titleFilter(info.Handle))
                .Select(info => (info.Handle, info.WindowTitle))
                .ToList();
        }

        // 枚举所有顶层窗口
        private static IntPtr[] EnumerateTopLevelWindows()
        {
            var windowList = new List<IntPtr>();
            var listHandle = GCHandle.Alloc(windowList);

            try
            {
                EnumWindowsProc callback = EnumWindow;
                EnumWindows(callback, GCHandle.ToIntPtr(listHandle));
            }
            finally
            {
                if (listHandle.IsAllocated)
                    listHandle.Free();
            }

            return windowList.ToArray();
        }

        // 窗口枚举回调
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        private static bool EnumWindow(IntPtr hWnd, IntPtr lParam)
        {
            var gcHandle = GCHandle.FromIntPtr(lParam);
            if (gcHandle.Target is List<IntPtr> list)
            {
                list.Add(hWnd);
            }
            return true;
        }

        // 检查是否为游戏进程窗口（无边框/全屏游戏客户端常缺少 WS_SYSMENU 等样式，
        // 不能用普通任务栏窗口的严格样式过滤，否则会被 IsValidTaskbarWindow 误杀）
        private static bool IsGameProcessWindow(IntPtr hWnd)
        {
            if (!IsWindowVisible(hWnd)) return false;
            if (string.IsNullOrEmpty(GetWindowTitle(hWnd))) return false;

            var pname = GetProcessNameFromWindow(hWnd);
            if (string.IsNullOrEmpty(pname)) return false;

            return pname.Equals("MuMuPlayer", StringComparison.OrdinalIgnoreCase) ||
                   pname.Equals("MyGame_x64r", StringComparison.OrdinalIgnoreCase) ||
                   pname.Equals("MyTabCtrl_x64r", StringComparison.OrdinalIgnoreCase);
        }

        // 检查是否有效任务栏窗口
        private static bool IsValidTaskbarWindow(IntPtr hWnd)
        {
            // 必须是可见窗口
            if (!IsWindowVisible(hWnd)) return false;

            // 检查窗口样式 - 过滤掉工具窗口等
            const int GWL_STYLE = -16;
            const uint WS_CAPTION = 0x00C00000;
            const uint WS_SYSMENU = 0x00080000;
            const uint WS_EX_TOOLWINDOW = 0x00000080;
            const uint WS_EX_APPWINDOW = 0x00040000;

            uint style = GetWindowLong(hWnd, GWL_STYLE);
            uint exStyle = GetWindowLongEx(hWnd);

            // 必须有标题栏和系统菜单
            if ((style & WS_CAPTION) != WS_CAPTION || (style & WS_SYSMENU) != WS_SYSMENU)
                return false;

            // 应用窗口标志检查
            return (exStyle & WS_EX_APPWINDOW) != 0 ||
                   (exStyle & WS_EX_TOOLWINDOW) == 0;
        }

        [DllImport("user32.dll")]
        private static extern uint GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        private static uint GetWindowLongEx(IntPtr hWnd)
        {
            const int GWL_EXSTYLE = -20;
            var result = GetWindowLongPtr(hWnd, GWL_EXSTYLE);
            return (uint)(Environment.Is64BitProcess ? result.ToInt64() : result.ToInt32());
        }

        // 从窗口获取进程名称
        private static string GetProcessNameFromWindow(IntPtr hWnd)
        {
            GetWindowThreadProcessId(hWnd, out var processId);
            if (processId == 0) return null;

            try
            {
                var process = Process.GetProcessById((int)processId);
                return process.ProcessName;
            }
            catch
            {
                return null;
            }
        }

        // 获取窗口标题
        private static string GetWindowTitle(IntPtr hWnd)
        {
            const int maxLength = 256;
            var builder = new StringBuilder(maxLength);

            if (GetWindowText(hWnd, builder, maxLength) > 0)
                return builder.ToString();

            return string.Empty;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    }
}