using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Common.Win
{
    /// <summary>
    /// 开机自启
    /// </summary>
    public class AutoStartManager
    {
        public static bool IsAutoStartEnabled(string appName)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", false))
            {
                return key?.GetValue(appName) != null;
            }
        }

        public static void SetAutoStart(string appName, string appPath)
        {
            // 先检查是否已设置
            if (IsAutoStartEnabled(appName))
            {
                Console.WriteLine("已设置开机自启，无需重复设置");
                return;
            }

            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
            {
                key?.SetValue(appName, $"\"{appPath}\"");
            }
        }

        public static void RemoveAutoStart(string appName)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (key?.GetValue(appName) != null)
                {
                    key.DeleteValue(appName);
                }
            }
        }

    }
}
