using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Liang.MHSY
{
    /// <summary>
    /// MouseSyncOverlay.xaml 的交互逻辑
    /// </summary>
    public partial class MouseSyncOverlay : Window
    {
        // Win32 API 常量
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        // 窗口位置/大小/Z序/显隐变化消息：在此强制保留穿透样式
        private const int WM_WINDOWPOSCHANGING = 0x0046;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        private HwndSource _source;

        public MouseSyncOverlay()
        {
            InitializeComponent();

            // 窗口句柄创建后挂 WndProc，窗口每次变化时强制保持鼠标穿透
            SourceInitialized += (s, e) =>
            {
                _source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
                _source?.AddHook(WndProc);
                EnsureClickThrough();
            };
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            EnsureClickThrough();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // WPF AllowsTransparency 窗口在移动/显示/重绘后可能重置扩展样式，导致穿透失效
            // （表现为"第一次点击能穿透，之后被覆盖层拦截"）。每次窗口变化都重新强制设置穿透样式。
            if (msg == WM_WINDOWPOSCHANGING)
            {
                EnsureClickThrough();
            }
            return IntPtr.Zero;
        }

        /// <summary>
        /// 强制设置鼠标穿透样式：不接收点击(TRANSPARENT)、不抢焦点(NOACTIVATE)、
        /// 不显示任务栏(TOOLWINDOW)、支持透明(LAYERED)。
        /// </summary>
        private void EnsureClickThrough()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero)
                    return;

                int extendedStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE,
                    extendedStyle | WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
            }
            catch { }
        }

        public void ShowIndicator(int left, int top, int width, int height)
        {
            FirstWindowIndicator.Visibility = Visibility.Visible;

            // 使用 Margin 来定位 Border
            FirstWindowIndicator.Margin = new Thickness(left, top, 0, 0);
            FirstWindowIndicator.Width = width;
            FirstWindowIndicator.Height = height;

            EnsureClickThrough();
        }

        public void HideIndicator()
        {
            FirstWindowIndicator.Visibility = Visibility.Collapsed;
        }

        public void SetWindowSize(int width, int height)
        {
            this.Width = width;
            this.Height = height;
        }

        public void SetWindowPosition(int left, int top)
        {
            this.Left = left;
            this.Top = top;
        }
    }
}
