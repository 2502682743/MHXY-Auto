using Liang.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Liang.Common
{
    public class KeyboardSimulator
    {
        // 导入 user32.dll 中的 keybd_event 函数
        [DllImport("user32.dll", SetLastError = true)]
        public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, uint dwExtraInfo);

        // 定义一些常用的虚拟键码
        public const byte VK_CONTROL = 0x11;
        public const byte VK_SHIFT = 0x10;
        public const byte VK_A = 0x41;
        public const byte VK_F4 = 0x73;
        public const byte VK_ALT = 0x12;
        public const byte VK_ESC = 0x1B;
        public const byte VK_Q = 0x51;
        public const byte VK_1 = 0x31;
        public const byte VK_F5 = 0x74;

        public const byte VK_W = 0x57;
        public const byte VK_V = 0x56;
        public const byte VK_T = 0x54;

        public const byte VK_F1 = 0x70;
        public const byte VK_Z = 0x5A;
        public const byte VK_E = 0x45;
        public const byte VK_Enter = 0x0D;

        public const byte VK_TAB = 0x09;

        public static int AltF4Count = 0;

        public static void SimulateAltF1()
        {
            if (APPData.Instance.APPStop)
                return;
            AltF4Count++;

            // 模拟按下 Ctrl + Shift 键
            //keybd_event(VK_CONTROL, 0, 0, 0);
            //keybd_event(VK_SHIFT, 0, 0, 0);
            //keybd_event(VK_CONTROL, 0, 2, 0);
            //keybd_event(VK_SHIFT, 0, 2, 0);

            // 模拟按下 Alt + F4 键
            keybd_event(VK_ALT, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_F1, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_F1, 0, 2, 0);
            Thread.Sleep(200);
            keybd_event(VK_ALT, 0, 2, 0);

        }

        public static void SimulateAltZ()
        {
            if (APPData.Instance.APPStop)
                return;
            // 模拟按下 Alt + F4 键
            keybd_event(VK_ALT, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_Z, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_Z, 0, 2, 0);
            Thread.Sleep(200);
            keybd_event(VK_ALT, 0, 2, 0);

        }

        public static void SimulateAltE()
        {
            if (APPData.Instance.APPStop)
                return;
            // 模拟按下 Alt + F4 键
            keybd_event(VK_ALT, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_E, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_E, 0, 2, 0);
            Thread.Sleep(200);
            keybd_event(VK_ALT, 0, 2, 0);

        }

        public static void SimulateESC()
        {
            if (APPData.Instance.APPStop)
                return;
            Thread.Sleep(200);
            keybd_event(VK_ESC, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_ESC, 0, 2, 0);

        }

        public static void SimulateCtrlQ()
        {
            if (APPData.Instance.APPStop)
                return;
            // 模拟按下 Ctrl + Shift 键
            //keybd_event(VK_CONTROL, 0, 0, 0);
            //keybd_event(VK_SHIFT, 0, 0, 0);
            //keybd_event(VK_CONTROL, 0, 2, 0);
            //keybd_event(VK_SHIFT, 0, 2, 0);

            // 模拟按下 Alt + F4 键
            keybd_event(VK_ALT, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_Q, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_Q, 0, 2, 0);
            Thread.Sleep(200);
            keybd_event(VK_ALT, 0, 2, 0);

        }


        public static void SimulateShiftD()
        {
            keybd_event(VK_SHIFT, 0, 0, 0);
        }

        public static void SimulateShiftU()
        {
            keybd_event(VK_SHIFT, 0, 2, 0);
        }

        public static void SimulateEnter()
        {
            if (APPData.Instance.APPStop)
                return;
            keybd_event(VK_Enter, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_Enter, 0, 2, 0);
        }

        public static void SimulateF1()
        {
            if (APPData.Instance.APPStop)
                return;
            keybd_event(VK_F1, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_F1, 0, 2, 0);
        }

        public static void SimulateCtrl1()
        {
            if (APPData.Instance.APPStop)
                return;
            keybd_event(VK_CONTROL, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_1, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_1, 0, 2, 0);
            Thread.Sleep(200);
            keybd_event(VK_CONTROL, 0, 2, 0);

        }

        public static void SimulateCtrlTAB()
        {
            if (APPData.Instance.APPStop)
                return;
            keybd_event(VK_CONTROL, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_TAB, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_TAB, 0, 2, 0);
            Thread.Sleep(200);
            keybd_event(VK_CONTROL, 0, 2, 0);

        }


        public static void SimulateALTW()
        {
            if (APPData.Instance.APPStop)
                return;
            keybd_event(VK_ALT, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_W, 0, 0, 0);
            Thread.Sleep(200);
            Thread.Sleep(VK_W);
            keybd_event(VK_ALT, 0, 2, 0);

        }

        public static void SimulateALTV()
        {
            if (APPData.Instance.APPStop)
                return;
            keybd_event(VK_CONTROL, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_V, 0, 0, 0);
            Thread.Sleep(200);
            Thread.Sleep(VK_V);
            keybd_event(VK_CONTROL, 0, 2, 0);

        }

        public static void SimulateALTT()
        {
            if (APPData.Instance.APPStop)
                return;
            keybd_event(VK_ALT, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_T, 0, 0, 0);
            Thread.Sleep(200);
            Thread.Sleep(VK_T);
            keybd_event(VK_ALT, 0, 2, 0);
        }

        public static void SimulateALTCtrlShift()
        {
            if (APPData.Instance.APPStop)
                return;
            keybd_event(VK_CONTROL, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_ALT, 0, 0, 0);
         
            Thread.Sleep(200);
            keybd_event(VK_SHIFT, 0, 0, 0);

        }

        public static void SimulateCtrlUP()
        {
            keybd_event(VK_CONTROL, 0, 2, 0);
            Thread.Sleep(200);
            keybd_event(VK_SHIFT, 0, 2, 0);
            Thread.Sleep(200);
            keybd_event(VK_ALT, 0, 2, 0);
        }

        public static void SimulateVK_F5()
        {
            keybd_event(VK_F5, 0, 0, 0);
            Thread.Sleep(200);
            keybd_event(VK_F5, 0, 2, 0);
        }
        
    }
}

