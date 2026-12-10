using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Security.Cryptography;
using System.Text;

namespace Liang.Common
{
    public class SystemIdentifier
    { 
        // 获取综合硬件信息（推荐使用）
        public static string GetSystemFingerprint()
        {
            List<string> components = new List<string>
            {
                GetCpuId(),
                GetBaseboardId(),
                GetMainHardDiskId(),
                GetMacAddress()
            };

            // 过滤掉为空的部分并生成哈希
            string combinedComponents = string.Join("$", components.Where(s => !string.IsNullOrEmpty(s)));

            // 原始硬件指纹
            return combinedComponents;
        }

        // 获取CPU ID
        public static string GetCpuId()
        {
            try
            {
                ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT ProcessorId FROM Win32_Processor");
                ManagementObjectCollection queryCollection = searcher.Get();
                foreach (ManagementObject obj in queryCollection)
                {
                    var cpuId = obj["ProcessorId"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(cpuId))
                        return cpuId.Trim();
                }
            }
            catch (Exception)
            {
                // 权限不足或WMI服务异常
            }
            return string.Empty;
        }

        // 获取主板序列号
        public static string GetBaseboardId()
        {
            try
            {
                ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT SerialNumber FROM Win32_BaseBoard");
                ManagementObjectCollection queryCollection = searcher.Get();
                foreach (ManagementObject obj in queryCollection)
                {
                    var boardId = obj["SerialNumber"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(boardId))
                        return boardId.Trim();
                }
            }
            catch (Exception)
            {
                // 权限不足或WMI服务异常
            }
            return string.Empty;
        }

        // 获取主硬盘序列号
        public static string GetMainHardDiskId()
        {
            try
            {
                ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT SerialNumber FROM Win32_DiskDrive WHERE Index=0");
                ManagementObjectCollection queryCollection = searcher.Get();
                foreach (ManagementObject obj in queryCollection)
                {
                    var diskId = obj["SerialNumber"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(diskId))
                        return diskId.Trim().Replace(" ", "");
                }
            }
            catch (Exception)
            {
                // 需要管理员权限
            }
            return string.Empty;
        }

        // 获取活动MAC地址
        public static string GetMacAddress()
        {
            try
            {
                ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT MACAddress FROM Win32_NetworkAdapter " +
                    "WHERE NetConnectionStatus=2 AND PhysicalAdapter=true");

                ManagementObjectCollection queryCollection = searcher.Get();
                foreach (ManagementObject obj in queryCollection)
                {
                    var mac = obj["MACAddress"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(mac))
                        return mac.Replace(":", "");
                }
            }
            catch (Exception)
            {
                // 网络适配器信息获取失败
            }
            return string.Empty;
        }

     
    }

}

