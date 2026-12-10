using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Common.Win
{
    public static class DisplayScalingHelper
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

        private const int LOGPIXELSX = 88;
        private const int LOGPIXELSY = 90;

        /// <summary>
        /// 获取系统DPI缩放比例（百分比）
        /// </summary>
        public static int GetSystemScalingPercentage()
        {
            IntPtr hdc = GetDC(IntPtr.Zero);
            try
            {
                int dpiX = GetDeviceCaps(hdc, LOGPIXELSX);
                return (int)(dpiX / 96.0 * 100);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, hdc);
            }
        }
    }
}
