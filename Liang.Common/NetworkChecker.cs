using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Common
{
    public class NetworkChecker
    {
        private static string WifiAdapterName = "WLAN"; // 根据实际情况修改名称

        public static void CheckAndRestartWifiDevice(string WifiAdapterNames)
        {
            WifiAdapterName = WifiAdapterNames;

            if (IsConnectedViaWifi())
            {
                Console.WriteLine("检测到WiFi连接，尝试重启无线网卡...");
                RestartWifiAdapter();
                System.Threading.Thread.Sleep(20000); // 等待10秒确保禁用完成
            }
            else
            {
                Console.WriteLine("当前未使用WiFi，无需操作。");
            }
        }

        private static bool IsConnectedViaWifi()
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 &&
                    nic.OperationalStatus == OperationalStatus.Up)
                {
                    return true;
                }
            }
            return false;
        }

        private static void RestartWifiAdapter()
        {
            try
            {
                // 禁用网卡
                ExecuteCommand($"interface set interface \"{WifiAdapterName}\" admin=disable");
                System.Threading.Thread.Sleep(2000); // 等待10秒确保禁用完成

                // 启用网卡
                ExecuteCommand($"interface set interface \"{WifiAdapterName}\" admin=enable");
                Console.WriteLine("无线网卡已重启！");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"操作失败: {ex.Message}");
            }
        }

        private static void ExecuteCommand(string arguments)
        {
            using (var process = new Process())
            {
                process.StartInfo = new ProcessStartInfo
                {
                    FileName = "netsh",
                    Arguments = arguments,
                    Verb = "runas", // 管理员权限
                    CreateNoWindow = true,
                    UseShellExecute = true // 必须为true才能使用Verb
                };
                process.Start();
                process.WaitForExit(5000); // 最多等待5秒
            }
        }
    }
}
