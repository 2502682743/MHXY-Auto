using Liang.Model;
using Liang.Common.Win.Esp32;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Liang.Common.Win
{
    public class MouseClike
    {
        #region Fields

        private const uint MOUSEEVENTF_WHEEL = 0x0800;
        private const uint WHEEL_DELTA = 120;

        uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        uint MOUSEEVENTF_LEFTUP = 0x0004;

        uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        uint MOUSEEVENTF_RIGHTUP = 0x0010;

        public static MouseClike Instance = new Lazy<MouseClike>(() => new MouseClike()).Value;

        #endregion

        #region P/Invoke

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, IntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, int dwExtraInfo);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

        // 后台点击目标校验用：最小化判定（最小化窗口不处理输入消息）
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        #endregion

        #region Public Methods - 基础鼠标操作

        public void DouClickMouse(float[] 基本数据, int SleepTime = 200, bool LeftClick = false, bool RightClick = false)
        {
            ClickMouse(基本数据, SleepTime, LeftClick, RightClick);
            ClickMouse(基本数据, SleepTime, LeftClick, RightClick);
        }

        public void ClickMouse(float[] 基本数据, int SleepTime = 200, bool LeftClick = false, bool RightClick = false)
        {
            if (基本数据.Count() != 6)
                return;

            if (APPData.Instance.APPStop)
                return;

            if (APPData.Instance.MouseMoveing)
                return;

            System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)基本数据[0], (int)基本数据[1], (int)基本数据[2], (int)基本数据[3]);

            int centerX = 矩形.X + (矩形.Width / 2);
            int centerY = 矩形.Y + (矩形.Height / 2);

            if (LeftClick)
            {
                centerX = 矩形.X + 5;
                centerY = 矩形.Y + (矩形.Height / 2);
            }


            if (RightClick)
            {
                centerX = 矩形.X + 矩形.Width - 10;
                centerY = 矩形.Y + (矩形.Height / 2);
            }

            // ESP32 硬件鼠标：识别框坐标统一走 ClickMouse(int,int) 的闭环相对位移分支
            if (APPData.Instance.ClickMode == 2)
            {
                ClickMouse(centerX, centerY, SleepTime);
                return;
            }

            APPData.Instance.MouseMoveing = true;
            System.Drawing.Point 中心点 = new System.Drawing.Point(centerX, centerY);
            记录目标点(centerX, centerY);

            // 后台点击：投递到目标窗口，不移动真实光标；失败则回退真实鼠标
            if (TryGet后台窗口(out IntPtr hWnd) && PostClick(hWnd, centerX, centerY, out _, out _))
            {
                Thread.Sleep(SleepTime);
                APPData.Instance.MouseMoveing = false;
                return;
            }

            System.Windows.Forms.Cursor.Position = 中心点;
            Thread.Sleep(100);
            mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, IntPtr.Zero);
            Random random = new Random();

            int randomNumber = random.Next(30, 51);
            Thread.Sleep(randomNumber);
            mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, IntPtr.Zero);

            Thread.Sleep(SleepTime);
            APPData.Instance.MouseMoveing = false;
        }

        public void DouClickMouse(int x, int y, int SleepTime = 200, int type = 0, bool CanClick = true)
        {
            ClickMouse(x, y, SleepTime, type, CanClick);
            ClickMouse(x, y, SleepTime, type, CanClick);
        }

        public void ClickMouse(int x, int y, int SleepTime = 200, int type = 0, bool CanClick = true)
        {
            if (APPData.Instance.APPStop)
                return;

            if (APPData.Instance.MouseMoveing)
                return;

            APPData.Instance.MouseMoveing = true;

            System.Drawing.Point 中心点 = new System.Drawing.Point(x, y);
            记录目标点(x, y);

            // ESP32 硬件鼠标：完整替代系统鼠标输入，失败不静默回退真实鼠标
            if (APPData.Instance.ClickMode == 2)
            {
                TryEsp32Click(x, y, SleepTime, type, CanClick);
                return;
            }

            // 后台点击：CanClick=false 仅用于给滚轮定位，投递模式下记录坐标即可，无需移动光标
            if (TryGet后台窗口(out IntPtr hWnd))
            {
                if (!CanClick)
                {
                    Thread.Sleep(SleepTime);
                    APPData.Instance.MouseMoveing = false;
                    return;
                }

                bool postOk = false;
                if (type == 0)
                {
                    // 与真实鼠标一致：先投 MOUSEMOVE 让游戏建立位置上下文，再完成点击
                    PostMouseMove(hWnd, x, y, out _, out _);
                    postOk = PostClick(hWnd, x, y, out _, out _);
                }
                else if (type == 1)
                    postOk = Try后台按下(hWnd, x, y);
                else if (type == 2)
                    postOk = Try后台抬起(hWnd, x, y);

                if (postOk)
                {
                    Thread.Sleep(SleepTime);
                    APPData.Instance.MouseMoveing = false;
                    return;
                }
                // 投递失败，回退到真实鼠标：清掉可能残留的按下状态，避免污染下一次抬起
                Clear后台按下状态();
            }

            System.Windows.Forms.Cursor.Position = 中心点;
            Thread.Sleep(200);
            if (CanClick)
            {
                if (type == 0)
                {
                    mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, IntPtr.Zero);
                    mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, IntPtr.Zero);
                }
                else if (type == 1)
                    mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, IntPtr.Zero);
                else if (type == 2)
                    mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, IntPtr.Zero);
            }

            Thread.Sleep(SleepTime);
            APPData.Instance.MouseMoveing = false;
        }

        public void WHEELMouse(bool isUp, int count = 1)
        {
            // ESP32 硬件鼠标滚轮：不回退系统鼠标
            if (APPData.Instance.ClickMode == 2)
            {
                TryEsp32Wheel(isUp, count);
                return;
            }

            // 后台滚轮：投递到目标窗口的最近点击位置；delta 正为上滚、负为下滚
            if (TryGet后台窗口(out IntPtr hWnd) && TryGet滚轮点(hWnd, out int wx, out int wy))
            {
                int delta = isUp ? (int)WHEEL_DELTA : -(int)WHEEL_DELTA;
                for (int i = 0; i < count; i++)
                {
                    PostMouseWheel(hWnd, wx, wy, delta, out _, out _);
                    Thread.Sleep(100);
                }
                return;
            }

            for (int i = 0; i < count; i++)
            {
                if (isUp)
                    mouse_event(MOUSEEVENTF_WHEEL, 0, 0, WHEEL_DELTA, IntPtr.Zero);
                else
                    mouse_event(MOUSEEVENTF_WHEEL, 0, 0, unchecked((uint)-WHEEL_DELTA), IntPtr.Zero);
                Thread.Sleep(100);
            }
        }

        #endregion

        #region Public Methods - 鼠标区域滑动

        public List<Point> GenerateSnakeSlidePath(Rectangle rect, int stepHeight = 10, int stepWidth = 10)
        {
            var path = new List<Point>();

            int currentX = rect.Left;
            int currentY = rect.Top;

            path.Add(new Point(currentX, currentY));

            bool moveRight = true;

            while (currentY < rect.Bottom)
            {
                if (moveRight)
                {
                    while (currentX < rect.Right)
                    {
                        currentX = Math.Min(currentX + stepWidth, rect.Right);
                        path.Add(new Point(currentX, currentY));
                    }
                }
                else
                {
                    while (currentX > rect.Left)
                    {
                        currentX = Math.Max(currentX - stepWidth, rect.Left);
                        path.Add(new Point(currentX, currentY));
                    }
                }

                currentY = Math.Min(currentY + stepHeight, rect.Bottom);
                path.Add(new Point(currentX, currentY));

                moveRight = !moveRight;
            }

            return path;
        }

        public void SimulateMouseSlide(Rectangle slideArea, int stepHeight = 10, int stepWidth = 10, int delayPerPoint = 10)
        {
            List<Point> path = GenerateSnakeSlidePath(slideArea, stepHeight, stepWidth);

            if (path.Count == 0) return;

            if (APPData.Instance.ClickMode == 2)
            {
                TryEsp32Slide(path, () => delayPerPoint);
                return;
            }

            // 后台滑动：全程投递到目标窗口；成功则不移动真实光标
            if (Try后台滑动(path, () => delayPerPoint))
                return;

            SetCursorPos(path[0].X, path[0].Y);
            Thread.Sleep(50);

            MouseEvent(MouseEventFlags.LEFTDOWN, path[0].X, path[0].Y, 0, 0);
            Thread.Sleep(50);

            for (int i = 1; i < path.Count; i++)
            {
                SetCursorPos(path[i].X, path[i].Y);
                Thread.Sleep(delayPerPoint);
            }

            MouseEvent(MouseEventFlags.LEFTUP, path[path.Count - 1].X, path[path.Count - 1].Y, 0, 0);
            Thread.Sleep(50);
        }

        public List<Point> GenerateRandomizedSnakePath(Rectangle rect, int stepHeight = 10, int stepWidth = 10, int randomOffset = 5)
        {
            List<Point> basePath = GenerateSnakeSlidePath(rect, stepHeight, stepWidth);

            var randomizedPath = new List<Point>();
            Random rand = new Random();

            foreach (var point in basePath)
            {
                int offsetX = rand.Next(-randomOffset, randomOffset + 1);
                int offsetY = rand.Next(-randomOffset, randomOffset + 1);

                int newX = Math.Max(rect.Left, Math.Min(rect.Right, point.X + offsetX));
                int newY = Math.Max(rect.Top, Math.Min(rect.Bottom, point.Y + offsetY));

                randomizedPath.Add(new Point(newX, newY));
            }

            return randomizedPath;
        }

        public void SimulateNaturalMouseSlide(Rectangle slideArea, int stepHeight = 10, int stepWidth = 10,
                                              int randomOffset = 5, int minDelay = 5, int maxDelay = 20)
        {
            List<Point> path = GenerateRandomizedSnakePath(slideArea, stepHeight, stepWidth, randomOffset);

            if (path.Count == 0) return;

            // 后台滑动：全程投递到目标窗口；成功则不移动真实光标
            Random rand = new Random();
            if (APPData.Instance.ClickMode == 2)
            {
                TryEsp32Slide(path, () => rand.Next(minDelay, maxDelay + 1));
                return;
            }
            if (Try后台滑动(path, () => rand.Next(minDelay, maxDelay + 1)))
                return;

            SetCursorPos(path[0].X, path[0].Y);
            Thread.Sleep(50);

            MouseEvent(MouseEventFlags.LEFTDOWN, path[0].X, path[0].Y, 0, 0);
            Thread.Sleep(50);

            for (int i = 1; i < path.Count; i++)
            {
                SetCursorPos(path[i].X, path[i].Y);
                Thread.Sleep(rand.Next(minDelay, maxDelay + 1));
            }

            MouseEvent(MouseEventFlags.LEFTUP, path[path.Count - 1].X, path[path.Count - 1].Y, 0, 0);
            Thread.Sleep(50);
        }

        #endregion

        #region Public Methods - 远程控制专用鼠标操作

        public void RemoteClickMouse(int x, int y, int SleepTime = 500, int outindex = 5)
        {
            if (APPData.Instance.MouseMoveing)
                return;

            APPData.Instance.MouseMoveing = true;

            if (APPData.Instance.ClickMode == 2)
            {
                TryEsp32Click(x, y, SleepTime, 0, true);
                return;
            }

            System.Drawing.Point currentPos = System.Windows.Forms.Cursor.Position;

            int index = 0;

            while (true)
            {
                currentPos = System.Windows.Forms.Cursor.Position;
                if (currentPos.X != x || currentPos.Y != y)
                {
                    SetCursorPos(x, y);
                    index = 0;
                }
                else
                {
                    index++;
                }

                if (index >= outindex)
                {
                    break;
                }
                Thread.Sleep(50);
            }

            currentPos = System.Windows.Forms.Cursor.Position;
            if (currentPos.X != x || currentPos.Y != y)
            {
                for (int i = 0; i < 3; i++)
                {
                    SetCursorPos(x, y);
                    Thread.Sleep(50);
                }
            }

            INPUT downInput = new INPUT();
            downInput.type = INPUT_MOUSE;
            downInput.union.mi.dx = 0;
            downInput.union.mi.dy = 0;
            downInput.union.mi.mouseData = 0;
            downInput.union.mi.dwFlags = MOUSEEVENTF_LEFTDOWN_R;
            downInput.union.mi.time = 0;
            downInput.union.mi.dwExtraInfo = IntPtr.Zero;
            SendInput(1, new[] { downInput }, Marshal.SizeOf(typeof(INPUT)));
            Thread.Sleep(100);

            INPUT upInput = new INPUT();
            upInput.type = INPUT_MOUSE;
            upInput.union.mi.dx = 0;
            upInput.union.mi.dy = 0;
            upInput.union.mi.mouseData = 0;
            upInput.union.mi.dwFlags = MOUSEEVENTF_LEFTUP_R;
            upInput.union.mi.time = 0;
            upInput.union.mi.dwExtraInfo = IntPtr.Zero;
            SendInput(1, new[] { upInput }, Marshal.SizeOf(typeof(INPUT)));

            Thread.Sleep(SleepTime);
            APPData.Instance.MouseMoveing = false;
        }

        #endregion

        #region Public Methods - PostMessage 操作

        public bool PostClick(IntPtr hWnd, int screenX, int screenY, out int clientX, out int clientY)
        {
            clientX = 0;
            clientY = 0;

            POINT pt = new POINT { X = screenX, Y = screenY };
            bool converted = ScreenToClient(hWnd, ref pt);
            if (!converted)
                return false;

            clientX = pt.X;
            clientY = pt.Y;

            IntPtr lParam = (IntPtr)((pt.Y << 16) | (pt.X & 0xFFFF));
            bool downResult = PostMessage(hWnd, WM_LBUTTONDOWN, IntPtr.Zero, lParam);
            if (!downResult)
            {
                Log后台点击异常("投递失败",
                    $"WM_LBUTTONDOWN 投递失败 句柄=0x{hWnd.ToInt64():X} 客户区=({pt.X},{pt.Y})，回退真实鼠标");
                return false;
            }

            Thread.Sleep(10);
            bool upResult = PostMessage(hWnd, WM_LBUTTONUP, IntPtr.Zero, lParam);
            if (!upResult)
            {
                // 抬起失败会让客户端残留"按下"状态，污染后续点击；补投一次再判定
                Thread.Sleep(10);
                upResult = PostMessage(hWnd, WM_LBUTTONUP, IntPtr.Zero, lParam);
                Log后台点击异常("抬起失败",
                    $"WM_LBUTTONUP 投递失败 句柄=0x{hWnd.ToInt64():X} 补投结果={upResult}");
            }

            // 只有按下成功、抬起也成功才算完整点击；否则交给上层回退真实鼠标补一次完整序列
            return downResult && upResult;
        }

        public bool PostRightClick(IntPtr hWnd, int screenX, int screenY, out int clientX, out int clientY)
        {
            clientX = 0;
            clientY = 0;

            POINT pt = new POINT { X = screenX, Y = screenY };
            bool converted = ScreenToClient(hWnd, ref pt);
            if (!converted)
                return false;

            clientX = pt.X;
            clientY = pt.Y;

            IntPtr lParam = (IntPtr)((pt.Y << 16) | (pt.X & 0xFFFF));
            bool downResult = PostMessage(hWnd, WM_RBUTTONDOWN, IntPtr.Zero, lParam);
            if (!downResult)
                return false;

            Thread.Sleep(10);
            PostMessage(hWnd, WM_RBUTTONUP, IntPtr.Zero, lParam);
            return downResult;
        }

        public bool PostMouseWheel(IntPtr hWnd, int screenX, int screenY, int delta, out int clientX, out int clientY)
        {
            clientX = 0;
            clientY = 0;

            POINT pt = new POINT { X = screenX, Y = screenY };
            bool converted = ScreenToClient(hWnd, ref pt);
            if (!converted)
                return false;

            clientX = pt.X;
            clientY = pt.Y;

            IntPtr wParam = (IntPtr)((delta << 16) | 0);
            IntPtr lParam = (IntPtr)((pt.Y << 16) | (pt.X & 0xFFFF));
            return PostMessage(hWnd, WM_MOUSEWHEEL, wParam, lParam);
        }

        /// <summary>
        /// 向指定窗口投递鼠标按下消息（与 PostMouseUp 成对使用，用于支持拖动序列）
        /// </summary>
        public bool PostMouseDown(IntPtr hWnd, MouseButtons button, int screenX, int screenY, out int clientX, out int clientY)
        {
            return PostMouseButton(hWnd, button, screenX, screenY, out clientX, out clientY, isDown: true);
        }

        /// <summary>
        /// 向指定窗口投递鼠标抬起消息（与 PostMouseDown 成对使用）
        /// </summary>
        public bool PostMouseUp(IntPtr hWnd, MouseButtons button, int screenX, int screenY, out int clientX, out int clientY)
        {
            return PostMouseButton(hWnd, button, screenX, screenY, out clientX, out clientY, isDown: false);
        }

        /// <summary>
        /// 向指定窗口投递双击消息（WM_xxxDBLCLK；前面的 down/up 由钩子事件单独转发，组合成完整两次点击）
        /// </summary>
        public bool PostDoubleClick(IntPtr hWnd, MouseButtons button, int screenX, int screenY, out int clientX, out int clientY)
        {
            clientX = 0;
            clientY = 0;

            POINT pt = new POINT { X = screenX, Y = screenY };
            bool converted = ScreenToClient(hWnd, ref pt);
            if (!converted)
                return false;

            clientX = pt.X;
            clientY = pt.Y;

            IntPtr lParam = (IntPtr)((pt.Y << 16) | (pt.X & 0xFFFF));

            uint msg;
            switch (button)
            {
                case MouseButtons.Left: msg = WM_LBUTTONDBLCLK; break;
                case MouseButtons.Right: msg = WM_RBUTTONDBLCLK; break;
                case MouseButtons.Middle: msg = WM_MBUTTONDBLCLK; break;
                default: msg = WM_XBUTTONDBLCLK; break;
            }

            return PostMessage(hWnd, msg, GetButtonWParam(button), lParam);
        }

        /// <summary>
        /// 向指定窗口投递鼠标移动消息（拖动态中使用，不移动真实光标）
        /// </summary>
        public bool PostMouseMove(IntPtr hWnd, int screenX, int screenY, out int clientX, out int clientY)
        {
            clientX = 0;
            clientY = 0;

            POINT pt = new POINT { X = screenX, Y = screenY };
            bool converted = ScreenToClient(hWnd, ref pt);
            if (!converted)
                return false;

            clientX = pt.X;
            clientY = pt.Y;

            IntPtr lParam = (IntPtr)((pt.Y << 16) | (pt.X & 0xFFFF));
            return PostMessage(hWnd, WM_MOUSEMOVE, IntPtr.Zero, lParam);
        }

        /// <summary>
        /// 向指定窗口投递水平滚轮消息（WM_MOUSEHWHEEL，正右负左）
        /// </summary>
        public bool PostMouseHwheel(IntPtr hWnd, int screenX, int screenY, int delta, out int clientX, out int clientY)
        {
            clientX = 0;
            clientY = 0;

            POINT pt = new POINT { X = screenX, Y = screenY };
            bool converted = ScreenToClient(hWnd, ref pt);
            if (!converted)
                return false;

            clientX = pt.X;
            clientY = pt.Y;

            IntPtr wParam = (IntPtr)((delta << 16) | 0);
            IntPtr lParam = (IntPtr)((pt.Y << 16) | (pt.X & 0xFFFF));
            return PostMessage(hWnd, WM_MOUSEHWHEEL, wParam, lParam);
        }

        /// <summary>
        /// 统一的按下/抬起投递入口（左/右/中/侧键，侧键 wParam 编码 XBUTTON1=1 / XBUTTON2=2 到高 16 位）
        /// </summary>
        private bool PostMouseButton(IntPtr hWnd, MouseButtons button, int screenX, int screenY, out int clientX, out int clientY, bool isDown)
        {
            clientX = 0;
            clientY = 0;

            POINT pt = new POINT { X = screenX, Y = screenY };
            bool converted = ScreenToClient(hWnd, ref pt);
            if (!converted)
                return false;

            clientX = pt.X;
            clientY = pt.Y;

            IntPtr lParam = (IntPtr)((pt.Y << 16) | (pt.X & 0xFFFF));
            IntPtr wParam = GetButtonWParam(button);
            uint msg = GetButtonMessage(button, isDown);

            bool ok = PostMessage(hWnd, msg, wParam, lParam);
            if (ok)
                Thread.Sleep(10);
            return ok;
        }

        private static IntPtr GetButtonWParam(MouseButtons button)
        {
            switch (button)
            {
                case MouseButtons.XButton1: return (IntPtr)(0x0001 << 16);
                case MouseButtons.XButton2: return (IntPtr)(0x0002 << 16);
                default: return IntPtr.Zero;
            }
        }

        private static uint GetButtonMessage(MouseButtons button, bool isDown)
        {
            switch (button)
            {
                case MouseButtons.Left: return isDown ? WM_LBUTTONDOWN : WM_LBUTTONUP;
                case MouseButtons.Right: return isDown ? WM_RBUTTONDOWN : WM_RBUTTONUP;
                case MouseButtons.Middle: return isDown ? WM_MBUTTONDOWN : WM_MBUTTONUP;
                case MouseButtons.XButton1:
                case MouseButtons.XButton2: return isDown ? WM_XBUTTONDOWN : WM_XBUTTONUP;
                default: return isDown ? WM_LBUTTONDOWN : WM_LBUTTONUP;
            }
        }

        #endregion

        #region Private Methods

        private void MouseEvent(MouseEventFlags flags, int x, int y, uint data, int extraInfo)
        {
            flags |= MouseEventFlags.ABSOLUTE;

            int screenWidth = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width;
            int screenHeight = System.Windows.Forms.Screen.PrimaryScreen.Bounds.Height;

            uint absX = (uint)((x * 65535) / screenWidth);
            uint absY = (uint)((y * 65535) / screenHeight);

            mouse_event((uint)flags, absX, absY, data, extraInfo);
        }

        #endregion

        #region ESP32 硬件鼠标（BLE HID）

        // ESP32 点击/拖拽/滚轮与轨迹规划实现在 Liang.Esp32.Ble 库中，经 IEsp32MouseMover 注入
        private static bool TryEsp32Click(int x, int y, int SleepTime, int type, bool CanClick)
        {
            var mover = Esp32MouseDriverProvider.Mover;
            if (mover is null)
            {
                Log后台点击异常("ESP32未注入", "点击方式=ESP32，但未注册硬件驱动，本次点击已跳过");
                return false;
            }
            try
            {
                mover.Click(x, y, SleepTime, type, CanClick);
                return true;
            }
            finally
            {
                APPData.Instance.MouseMoveing = false;
            }
        }

        private static void TryEsp32Slide(List<Point> path, Func<int> delay)
        {
            var mover = Esp32MouseDriverProvider.Mover;
            if (mover is null)
            {
                Log后台点击异常("ESP32未注入", "点击方式=ESP32，但未注册硬件驱动，本次滑动已跳过");
                return;
            }
            mover.Slide(path, delay);
        }

        private static void TryEsp32Wheel(bool isUp, int count)
        {
            var mover = Esp32MouseDriverProvider.Mover;
            if (mover is null)
            {
                Log后台点击异常("ESP32未注入", "点击方式=ESP32，但未注册硬件驱动，本次滚轮已跳过");
                return;
            }
            mover.Wheel(isUp, count);
        }

        #endregion

        #region 后台点击（PostMessage）

        /// <summary>
        /// 强制使用真实鼠标（不投 PostMessage）。
        /// 开启/选区/登陆 三个启动环节使用：窗口刚打开、登录/选区界面常不响应后台消息，
        /// 这些环节必须移动真实光标点击。由任务调度处按任务名设置，任务结束后复位。
        /// </summary>
        public static bool 强制真实鼠标 = false;

        // 最近一次点击/定位的屏幕坐标，供滚轮等无坐标操作复用
        private static int _lastTargetX = -1;
        private static int _lastTargetY = -1;

        /// <summary>
        /// 后台点击是否可用：开关开启，且当前自动化目标窗口有效。
        /// 关闭或窗口无效时一律回退到真实鼠标事件，避免投错窗口。
        /// </summary>
        private static bool TryGet后台窗口(out IntPtr hWnd)
        {
            hWnd = IntPtr.Zero;
            try
            {
                // 启动环节（开启/选区/登陆）强制真实鼠标，绕过后台 PostMessage
                if (强制真实鼠标)
                    return false;

                if (!APPData.Instance.BackstageClick)
                    return false;

                var ptr = ProcessWindowActivator.CurrPtr;
                if (!ptr.HasValue || ptr.Value == IntPtr.Zero)
                    return false;

                // 校验1：句柄必须仍然有效（游戏重登 / 窗口重建后，旧句柄会失效）
                if (!ProcessWindowActivator.IsWindow(ptr.Value))
                {
                    Log后台点击异常("句柄失效",
                        $"目标窗口句柄已失效：0x{ptr.Value.ToInt64():X}，回退真实鼠标");
                    return false;
                }

                // 校验2：最小化窗口不投递。客户端最小化后常暂停处理输入消息，
                // PostMessage 虽然返回 true，但不会产生任何游戏内反应。
                if (IsIconic(ptr.Value))
                {
                    Log后台点击异常("窗口最小化",
                        $"目标窗口已最小化：0x{ptr.Value.ToInt64():X}，回退真实鼠标");
                    return false;
                }

                // 校验3：CurrPtr 必须仍属于目标游戏进程。
                // 不用"是否前台"做判据：后台点击的价值就是窗口失去焦点时仍可点，
                // 用前台比较会在用户切走窗口时把点击全部打回真实鼠标（抢鼠标），
                // 反而废掉后台点击。"CurrPtr 残留成别的账号窗口"由 ActivateFirstWindow
                // 同步写 CurrPtr 根治，这里只兜底防止投给桌面/其它程序。
                if (!ProcessWindowActivator.IsGameWindow(ptr.Value))
                {
                    Log后台点击异常("进程不符",
                        $"CurrPtr=0x{ptr.Value.ToInt64():X} 不属于目标游戏进程，回退真实鼠标");
                    return false;
                }

                hWnd = ptr.Value;
                return true;
            }
            catch
            {
                return false;
            }
        }

        // 后台点击异常日志：只在失败分支写，与 window_resize.log 同目录
        private static readonly string 后台点击日志路径 = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backstage_click.log");
        private static DateTime _后台点击异常时间 = DateTime.MinValue;
        private static string _后台点击异常原因 = string.Empty;

        /// <summary>
        /// 记录后台点击异常（目标失效 / 最小化 / 状态错位）。
        /// 同一原因 30 秒内只记一条，避免高频点击把日志刷爆。
        /// </summary>
        private static void Log后台点击异常(string 原因, string 消息)
        {
            try
            {
                DateTime now = DateTime.Now;
                if (原因 == _后台点击异常原因 && (now - _后台点击异常时间).TotalSeconds < 30)
                    return;

                _后台点击异常原因 = 原因;
                _后台点击异常时间 = now;
                File.AppendAllText(后台点击日志路径, $"[{now:yyyy-MM-dd HH:mm:ss.fff}] {消息}{Environment.NewLine}");
            }
            catch
            {
                // 日志写入失败不影响主流程
            }
        }

        /// <summary>
        /// 记录最近一次点击/定位坐标
        /// </summary>
        private static void 记录目标点(int x, int y)
        {
            _lastTargetX = x;
            _lastTargetY = y;
        }

        /// <summary>
        /// 取滚轮投递坐标：优先用最近点击点，否则用窗口中心
        /// </summary>
        private static bool TryGet滚轮点(IntPtr hWnd, out int x, out int y)
        {
            x = 0;
            y = 0;
            if (_lastTargetX >= 0 && _lastTargetY >= 0)
            {
                x = _lastTargetX;
                y = _lastTargetY;
                return true;
            }
            if (GetWindowRect(hWnd, out RECT rect))
            {
                x = (rect.Left + rect.Right) / 2;
                y = (rect.Top + rect.Bottom) / 2;
                return true;
            }
            return false;
        }

        // 后台两段式拖拽（type:1 按下 / type:2 抬起）的起点状态：
        // 抬起时需要知道按下坐标，才能补出"按住 → 移动 → 松开"的 MOUSEMOVE 序列。
        private static int _按下起点X = -1;
        private static int _按下起点Y = -1;
        private static IntPtr _按下窗口 = IntPtr.Zero;

        private static void Clear后台按下状态()
        {
            _按下起点X = -1;
            _按下起点Y = -1;
            _按下窗口 = IntPtr.Zero;
        }

        /// <summary>
        /// 后台按下（type:1）：先投 MOUSEMOVE 让游戏建立位置上下文，再投 LEFTDOWN。
        /// 真实鼠标的 Cursor.Position 天生会产生 MOUSEMOVE，PostMessage 必须手动补。
        /// </summary>
        private bool Try后台按下(IntPtr hWnd, int x, int y)
        {
            PostMouseMove(hWnd, x, y, out _, out _);
            if (!PostMouseDown(hWnd, System.Windows.Forms.MouseButtons.Left, x, y, out _, out _))
            {
                Log后台点击异常("按下失败",
                    $"WM_LBUTTONDOWN 投递失败 句柄=0x{hWnd.ToInt64():X} 坐标=({x},{y})，回退真实鼠标");
                Clear后台按下状态();
                return false;
            }

            // 仅记录同窗口、非同点（同点通常是普通按下，不是拖拽起点）
            _按下窗口 = hWnd;
            _按下起点X = x;
            _按下起点Y = y;
            return true;
        }

        /// <summary>
        /// 后台抬起（type:2）：从按下起点分步投 MOUSEMOVE 到终点，再投 LEFTUP。
        /// 补齐"按住 → 移动 → 松开"三段式，避免游戏把按下/抬起误判为两次独立点击（弹任务详情）。
        /// 无配对按下记录时退化为：投一次 MOUSEMOVE 到终点再抬起。
        /// </summary>
        private bool Try后台抬起(IntPtr hWnd, int x, int y)
        {
            bool 有配对按下 = _按下窗口 == hWnd && _按下起点X >= 0 && _按下起点Y >= 0
                              && (_按下起点X != x || _按下起点Y != y);

            if (有配对按下)
            {
                // 分步插值：轨迹更像真实拖动，也让游戏有足够中间 MOUSEMOVE 判定为滑动
                const int 步数 = 8;
                for (int i = 1; i <= 步数; i++)
                {
                    int px = _按下起点X + (x - _按下起点X) * i / 步数;
                    int py = _按下起点Y + (y - _按下起点Y) * i / 步数;
                    PostMouseMove(hWnd, px, py, out _, out _);
                    Thread.Sleep(10);
                }
            }
            else
            {
                PostMouseMove(hWnd, x, y, out _, out _);
            }
            Clear后台按下状态();

            bool upOk = PostMouseUp(hWnd, System.Windows.Forms.MouseButtons.Left, x, y, out _, out _);
            if (!upOk)
            {
                Log后台点击异常("抬起失败",
                    $"WM_LBUTTONUP 投递失败 句柄=0x{hWnd.ToInt64():X} 坐标=({x},{y})，回退真实鼠标");
            }
            return upOk;
        }

        /// <summary>
        /// 后台拖动：按下 → 沿途移动 → 抬起，全部投递到目标窗口，不移动真实光标。
        /// 首按下失败则整体返回 false，由调用方回退真实鼠标（避免半途混用两种事件）。
        /// </summary>
        private bool Try后台滑动(List<Point> path, Func<int> 取延迟)
        {
            if (path == null || path.Count == 0)
                return true;
            if (!TryGet后台窗口(out IntPtr hWnd))
                return false;

            if (!PostMouseDown(hWnd, System.Windows.Forms.MouseButtons.Left, path[0].X, path[0].Y, out _, out _))
            {
                Log后台点击异常("滑动按下失败",
                    $"后台滑动首次按下投递失败 句柄=0x{hWnd.ToInt64():X} 起点=({path[0].X},{path[0].Y})，回退真实鼠标");
                return false;
            }
            Thread.Sleep(50);

            for (int i = 1; i < path.Count; i++)
            {
                PostMouseMove(hWnd, path[i].X, path[i].Y, out _, out _);
                Thread.Sleep(取延迟());
            }

            PostMouseUp(hWnd, System.Windows.Forms.MouseButtons.Left, path[path.Count - 1].X, path[path.Count - 1].Y, out _, out _);
            Thread.Sleep(50);
            return true;
        }

        #endregion

        #region Nested Types

        [Flags]
        private enum MouseEventFlags : uint
        {
            LEFTDOWN = 0x00000002,
            LEFTUP = 0x00000004,
            MIDDLEDOWN = 0x00000020,
            MIDDLEUP = 0x00000040,
            RIGHTDOWN = 0x00000008,
            RIGHTUP = 0x00000010,
            ABSOLUTE = 0x00008000,
            MOVE = 0x00000001
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public INPUTUNION union;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct INPUTUNION
        {
            [FieldOffset(0)]
            public MOUSEINPUT mi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        #endregion

        #region Private Constants

        private const uint INPUT_MOUSE = 0;
        private const uint MOUSEEVENTF_MOVE = 0x0001;
        private const uint MOUSEEVENTF_ABSOLUTE = 0x8000;
        private const uint MOUSEEVENTF_LEFTDOWN_R = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP_R = 0x0004;

        private const uint WM_MOUSEMOVE = 0x0200;
        private const uint WM_LBUTTONDOWN = 0x0201;
        private const uint WM_LBUTTONUP = 0x0202;
        private const uint WM_LBUTTONDBLCLK = 0x0203;
        private const uint WM_RBUTTONDOWN = 0x0204;
        private const uint WM_RBUTTONUP = 0x0205;
        private const uint WM_RBUTTONDBLCLK = 0x0206;
        private const uint WM_MBUTTONDOWN = 0x0207;
        private const uint WM_MBUTTONUP = 0x0208;
        private const uint WM_MBUTTONDBLCLK = 0x0209;
        private const uint WM_MOUSEWHEEL = 0x020A;
        private const uint WM_XBUTTONDOWN = 0x020B;
        private const uint WM_XBUTTONUP = 0x020C;
        private const uint WM_XBUTTONDBLCLK = 0x020D;
        private const uint WM_MOUSEHWHEEL = 0x020E;

        #endregion
    }
}