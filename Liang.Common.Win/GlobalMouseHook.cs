using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Liang.Common.Win
{
    /// <summary>
    /// 全局鼠标钩子（监听左键、右键、中键、侧键、双击、移动、垂直/水平滚轮事件）
    /// </summary>
    public static class GlobalMouseHook
    {
        /// <summary>统一按钮按下事件（左/右/中/侧键）</summary>
        public static event Action<Point, MouseButtons> MouseButtonDown;

        /// <summary>统一按钮抬起事件（左/右/中/侧键）</summary>
        public static event Action<Point, MouseButtons> MouseButtonUp;

        /// <summary>统一按钮双击事件（左/右/中/侧键）</summary>
        public static event Action<Point, MouseButtons> MouseButtonDoubleClick;

        // 兼容旧事件
        public static event Action<Point> MouseLeftButtonDown;
        public static event Action<Point> MouseRightButtonDown;
        public static event Action<Point> MouseMove;
        public static event Action<Point, int> MouseWheel;

        /// <summary>水平滚轮事件（delta，正右负左）</summary>
        public static event Action<Point, int> MouseHWheel;

        private const int WH_MOUSE_LL = 14;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_LBUTTONDBLCLK = 0x0203;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_RBUTTONDBLCLK = 0x0206;
        private const int WM_MBUTTONDOWN = 0x0207;
        private const int WM_MBUTTONUP = 0x0208;
        private const int WM_MBUTTONDBLCLK = 0x0209;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_XBUTTONDOWN = 0x020B;
        private const int WM_XBUTTONUP = 0x020C;
        private const int WM_XBUTTONDBLCLK = 0x020D;
        private const int WM_MOUSEHWHEEL = 0x020E;

        private delegate IntPtr LowLevelHookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelHookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        private static IntPtr _hookId = IntPtr.Zero;
        private static LowLevelHookProc _proc = HookCallback;

        public static void SetHook()
        {
            if (_hookId != IntPtr.Zero) return;

            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                IntPtr hModule = GetModuleHandle(curModule.ModuleName);
                _hookId = SetWindowsHookEx(WH_MOUSE_LL, _proc, hModule, 0);
                if (_hookId == IntPtr.Zero)
                {
                    int error = Marshal.GetLastWin32Error();
                    throw new Exception($"SetWindowsHookEx 失败，错误码：{error}");
                }
            }
        }

        public static void Unhook()
        {
            if (_hookId == IntPtr.Zero) return;
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                MSLLHOOKSTRUCT hookStruct = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                Point point = new Point(hookStruct.pt.x, hookStruct.pt.y);

                switch (wParam.ToInt32())
                {
                    case WM_LBUTTONDOWN:
                        MouseLeftButtonDown?.Invoke(point);
                        MouseButtonDown?.Invoke(point, MouseButtons.Left);
                        break;
                    case WM_LBUTTONUP:
                        MouseButtonUp?.Invoke(point, MouseButtons.Left);
                        break;
                    case WM_LBUTTONDBLCLK:
                        MouseButtonDoubleClick?.Invoke(point, MouseButtons.Left);
                        break;
                    case WM_RBUTTONDOWN:
                        MouseRightButtonDown?.Invoke(point);
                        MouseButtonDown?.Invoke(point, MouseButtons.Right);
                        break;
                    case WM_RBUTTONUP:
                        MouseButtonUp?.Invoke(point, MouseButtons.Right);
                        break;
                    case WM_RBUTTONDBLCLK:
                        MouseButtonDoubleClick?.Invoke(point, MouseButtons.Right);
                        break;
                    case WM_MBUTTONDOWN:
                        MouseButtonDown?.Invoke(point, MouseButtons.Middle);
                        break;
                    case WM_MBUTTONUP:
                        MouseButtonUp?.Invoke(point, MouseButtons.Middle);
                        break;
                    case WM_MBUTTONDBLCLK:
                        MouseButtonDoubleClick?.Invoke(point, MouseButtons.Middle);
                        break;
                    case WM_XBUTTONDOWN:
                        MouseButtonDown?.Invoke(point, GetXButton(hookStruct));
                        break;
                    case WM_XBUTTONUP:
                        MouseButtonUp?.Invoke(point, GetXButton(hookStruct));
                        break;
                    case WM_XBUTTONDBLCLK:
                        MouseButtonDoubleClick?.Invoke(point, GetXButton(hookStruct));
                        break;
                    case WM_MOUSEMOVE:
                        MouseMove?.Invoke(point);
                        break;
                    case WM_MOUSEWHEEL:
                        int delta = (short)(hookStruct.mouseData >> 16);
                        MouseWheel?.Invoke(point, delta);
                        break;
                    case WM_MOUSEHWHEEL:
                        int hdelta = (short)(hookStruct.mouseData >> 16);
                        MouseHWheel?.Invoke(point, hdelta);
                        break;
                }
            }
            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        /// <summary>
        /// 从 mouseData 高 16 位解析侧键类型（XBUTTON1=1 后退，XBUTTON2=2 前进）
        /// </summary>
        private static MouseButtons GetXButton(MSLLHOOKSTRUCT hookStruct)
        {
            int xbutton = (short)(hookStruct.mouseData >> 16);
            return xbutton == 1 ? MouseButtons.XButton1 : MouseButtons.XButton2;
        }
    }
}
