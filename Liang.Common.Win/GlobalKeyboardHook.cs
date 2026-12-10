using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;

namespace Liang.Common.Win
{
    public class GlobalKeyboardHook
    {
        // 键盘钩子的类型和键码常量
        private const int WH_KEYBOARD_LL = 13; // 键盘钩子的类型
        private const int WM_KEYDOWN = 0x0100; // 键盘按下事件
        private IntPtr _hookId = IntPtr.Zero; // 钩子的 ID
        private LowLevelKeyboardProc _proc;

        // 定义回调方法的委托
        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        // 构造函数
        public GlobalKeyboardHook()
        {
            _proc = HookCallback;
        }

        // 设置钩子
        public void SetHook()
        {
            _hookId = SetHook(_proc);
        }

        // 释放钩子
        public void ReleaseHook()
        {
            UnhookWindowsHookEx(_hookId);
        }

        // 钩子回调函数
        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam == (IntPtr)WM_KEYDOWN)
            {
                int vkCode = Marshal.ReadInt32(lParam);
                KeyPressed?.Invoke(this, new KeyEventArgs((System.Windows.Input.Key)vkCode)); // 触发事件
            }
            return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
        }

        // 注册键盘钩子
        private IntPtr SetHook(LowLevelKeyboardProc proc)
        {
            using (var curProcess = System.Diagnostics.Process.GetCurrentProcess())
            using (var curModule = curProcess.MainModule)
            {
                return SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(curModule.ModuleName), 0);
            }
        }

        // 调用下一个钩子链
        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        // 设置钩子
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        // 卸载钩子
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        // 获取模块句柄
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        // 事件：当键盘按键被按下时触发
        public event EventHandler<KeyEventArgs> KeyPressed;
    }

    // KeyEventArgs 用于封装键盘事件
    public class KeyEventArgs : EventArgs
    {
        public System.Windows.Input.Key Key { get; private set; }

        public KeyEventArgs(System.Windows.Input.Key key)
        {
            Key = key;
        }
    }
}
