using Liang.ConfigIni;
using Liang.Model;
using Liang.Model;
using Newtonsoft.Json;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Linq;
using System.Media;
using System.Numerics;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Liang.Common.Min
{
    public static class CommonExtensions
    {
        public static Process Runexe(this string targetAppPath, string arguments, string WorkingDirectory, bool CreateNoWindow = true)
        {
            //// 定义多个参数
            //string arg1 = "HelloWorld";
            //string arg2 = "123";
            //string arg3 = "AnotherArgument";

            //// 将多个参数传递给目标程序
            //string arguments = $"\"{arg1}\" \"{arg2}\" \"{arg3}\"";  // 使用引号来保护带空格的参数

            // 创建一个新的 ProcessStartInfo 对象
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = targetAppPath,  // 要启动的程序
                Arguments = arguments,     // 传递的多个参数
                UseShellExecute = false,   // 不使用操作系统外壳来启动
                RedirectStandardOutput = true,  // 将标准输出重定向到进程
                WorkingDirectory = WorkingDirectory,
                CreateNoWindow = CreateNoWindow      // 不显示目标程序的窗口
            };

            // 启动目标程序
            Process process = Process.Start(startInfo);

            return process;
            // 读取并输出目标程序的输出
            //string output = process.StandardOutput.ReadToEnd();
            //process.WaitForExit();  // 等待目标程序完成
        }

        public static void KillProcess(this string processName)
        {
            // 获取所有正在运行的进程
            Process[] processes = Process.GetProcesses();

            foreach (var process in processes)
            {
                if (process.ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        // 尝试结束进程
                        process.Kill();
                        Console.WriteLine($"Process {processName} (ID: {process.Id}) has been terminated.");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error terminating process {processName}: {ex.Message}");
                    }
                }
            }
        }

        public static bool IsProcessRunning(this string processName)
        {
            // 获取所有正在运行的进程
            Process[] processes = Process.GetProcesses();

            // 检查是否有任何进程名称匹配指定的名称
            return processes.Any(p => p.ProcessName.Equals(processName, StringComparison.OrdinalIgnoreCase));
        }

        public static void SleepThread(this int time)
        {
            int interval = 100;
            int elapsed = 0;

            while (elapsed < time)
            {
                if (APPData.Instance.APPStop)
                    break;

                int sleepTime = Math.Min(interval, time - elapsed);
                Thread.Sleep(sleepTime);
                elapsed += sleepTime;
            }
        }


        /// <summary>
        /// MP3文件路径
        /// </summary>
        /// <param name="audioFilePath"></param>
        public static Process MP3Audio(this string audioFilePath)
        {

            string Path = $"{AppDomain.CurrentDomain.BaseDirectory}YY\\{SysSeting.Instance.soundFilePath}";

            // 启动 Windows Media Player 播放 MP3 文件
            Process mediaPlayerProcess = Process.Start("wmplayer.exe", $"\"{Path}\"");

            return mediaPlayerProcess;
        }

        public static string ToYYYYMMddHHmmss(this DateTime Time)
        {
            return Time.ToString("yyyyMMddHHmmss");
        }

        public static DateTime ToDateTime(this string Time)
        {
            DateTime dateTime = DateTime.Now;
            DateTime.TryParse(Time, out dateTime);
            return dateTime;
        }

        /// <summary>
        /// 文字提取数字
        /// </summary>
        /// <param name="input"></param>
        /// <returns></returns>
        public static decimal ExtractNumbers(this string input)
        {
            // 使用正则匹配所有数字
            string numbersOnly = Regex.Replace(input, @"[^\d]", "");

            // 转换为long类型（避免溢出）
            if (long.TryParse(numbersOnly, out long result))
            {
                return result;
            }
            return 0; // 如果转换失败（如空字符串），返回0
        }


        /// <summary>
        /// 提取字符串中的所有数字序列，并返回 decimal 数组
        /// </summary>
        /// <param name="input">输入字符串</param>
        /// <returns>提取的数字数组（如果没有数字则返回空数组）</returns>
        public static decimal[] ExtractNumberArr(this string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return Array.Empty<decimal>();
            }

            // 匹配所有连续的数字序列
            MatchCollection matches = Regex.Matches(input, @"\d+");

            // 转换为 decimal 数组
            return matches
                .Select(m => decimal.TryParse(m.Value, out decimal num) ? num : 0)
                //.Where(num => num != 0) // 可选：过滤掉无效的 0
                .ToArray();
        }

        public static string ToJsonText<T>(this T input)
        {
            return JsonConvert.SerializeObject(input);
        }

        public static T JsonToT<T>(this string input)
        {
            T result = Newtonsoft.Json.JsonConvert.DeserializeObject<T>(input);
            return result;
        }

        public static decimal Todecimal(this string input)
        {
            decimal result = 0;

            decimal.TryParse(input, out result);

            return result;
        }

        /// <summary>
        /// 压缩字符串（返回Base64）
        /// </summary>
        /// <param name="text"></param>
        /// <returns></returns>
        public static string CompressToBase64(this string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            byte[] buffer = Encoding.UTF8.GetBytes(text);
            using (var memoryStream = new MemoryStream())
            {
                using (var gzipStream = new GZipStream(memoryStream, CompressionLevel.Optimal, true))
                {
                    gzipStream.Write(buffer, 0, buffer.Length);
                }
                return Convert.ToBase64String(memoryStream.ToArray());
            }
        }

        // 解压缩Base64字符串
        public static string DecompressFromBase64(this string compressedBase64)
        {
            if (string.IsNullOrEmpty(compressedBase64)) return compressedBase64;

            byte[] compressedData = Convert.FromBase64String(compressedBase64);
            using (var compressedStream = new MemoryStream(compressedData))
            using (var gzipStream = new GZipStream(compressedStream, CompressionMode.Decompress))
            using (var resultStream = new MemoryStream())
            {
                gzipStream.CopyTo(resultStream);
                return Encoding.UTF8.GetString(resultStream.ToArray());
            }
        }

        public static System.Drawing.Rectangle YOLOTORectangle(this yolo数据 返回数据)
        {
            System.Drawing.Rectangle 矩形 = new System.Drawing.Rectangle((int)返回数据.基本数据[0], (int)返回数据.基本数据[1], (int)返回数据.基本数据[2], (int)返回数据.基本数据[3]);
            return 矩形;
        }

        public static (bool res, DateTime Restime) TODateTime(this string timeString, string dateTimeFormat = "HH:mm")
        {
            DateTime dateTime;
            if (DateTime.TryParseExact(
                timeString,
                dateTimeFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out dateTime))
            {
                return (true, dateTime);
            }
            else
            {
                return (false, dateTime);
            }
        }

       

    }


}
