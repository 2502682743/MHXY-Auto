using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Liang.Model.Win
{
    public class APPWinData
    {
        //单例
        public static APPWinData Instance = new Lazy<APPWinData>(() => new APPWinData()).Value;

        public System.Windows.Controls.Canvas Canvas { get; set; }

        /// <summary>
        /// 获取 Canvas 中心区域的矩形（默认占 Canvas 的 50% 大小）
        /// </summary>
        /// <param name="canvas">目标 Canvas</param>
        /// <param name="sizeRatio">中心矩形占 Canvas 的比例（默认 0.5，即 50%）</param>
        /// <returns>中心区域的矩形</returns>
        public System.Drawing.Rectangle GetCenterRect(double sizeRatio = 0.5)
        {
            if (Canvas == null)
                throw new ArgumentNullException(nameof(Canvas));

            double canvasWidth = Canvas.ActualWidth;
            double canvasHeight = Canvas.ActualHeight;

            // 计算中心矩形的宽度和高度
            double centerWidth = canvasWidth * sizeRatio;
            double centerHeight = canvasHeight * sizeRatio;

            // 计算左上角坐标（使矩形居中）
            double left = (canvasWidth - centerWidth) / 2;
            double top = (canvasHeight - centerHeight) / 2;

            return new System.Drawing.Rectangle((int)left, (int)top, (int)centerWidth, (int)centerHeight);
        }
    }
}
