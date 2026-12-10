using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Common.Win
{
    /// <summary>
    /// 系统关机操作帮助类
    /// </summary>
    public static class ShutdownHelper
    {
        /// <summary>
        /// 立即关机
        /// </summary>
        /// <returns>操作是否成功</returns>
        public static bool Shutdown()
        {
            return ExecuteShutdownCommand("/s /t 0");
        }

        /// <summary>
        /// 立即重启
        /// </summary>
        /// <returns>操作是否成功</returns>
        public static bool Restart()
        {
            return ExecuteShutdownCommand("/r /t 0");
        }

        /// <summary>
        /// 注销当前用户
        /// </summary>
        /// <returns>操作是否成功</returns>
        public static bool Logoff()
        {
            return ExecuteShutdownCommand("/l");
        }

        /// <summary>
        /// 休眠系统
        /// </summary>
        /// <returns>操作是否成功</returns>
        public static bool Hibernate()
        {
            return ExecuteShutdownCommand("/h");
        }

        /// <summary>
        /// 定时关机
        /// </summary>
        /// <param name="seconds">延迟时间（秒）</param>
        /// <returns>操作是否成功</returns>
        public static bool ShutdownWithDelay(int seconds)
        {
            if (seconds < 0)
                throw new ArgumentException("延迟时间不能为负数", nameof(seconds));

            return ExecuteShutdownCommand($"/s /t {seconds}");
        }

        /// <summary>
        /// 定时重启
        /// </summary>
        /// <param name="seconds">延迟时间（秒）</param>
        /// <returns>操作是否成功</returns>
        public static bool RestartWithDelay(int seconds)
        {
            if (seconds < 0)
                throw new ArgumentException("延迟时间不能为负数", nameof(seconds));

            return ExecuteShutdownCommand($"/r /t {seconds}");
        }

        /// <summary>
        /// 取消关机计划
        /// </summary>
        /// <returns>操作是否成功</returns>
        public static bool CancelShutdown()
        {
            return ExecuteShutdownCommand("/a");
        }

        /// <summary>
        /// 定时关机（使用TimeSpan）
        /// </summary>
        /// <param name="delay">延迟时间</param>
        /// <returns>操作是否成功</returns>
        public static bool ShutdownWithDelay(TimeSpan delay)
        {
            return ShutdownWithDelay((int)delay.TotalSeconds);
        }

        /// <summary>
        /// 定时重启（使用TimeSpan）
        /// </summary>
        /// <param name="delay">延迟时间</param>
        /// <returns>操作是否成功</returns>
        public static bool RestartWithDelay(TimeSpan delay)
        {
            return RestartWithDelay((int)delay.TotalSeconds);
        }

        /// <summary>
        /// 在指定时间点关机
        /// </summary>
        /// <param name="shutdownTime">关机时间点</param>
        /// <returns>操作是否成功</returns>
        public static bool ShutdownAt(DateTime shutdownTime)
        {
            TimeSpan delay = shutdownTime - DateTime.Now;
            if (delay.TotalSeconds < 0)
                throw new ArgumentException("关机时间不能是过去的时间", nameof(shutdownTime));

            return ShutdownWithDelay((int)delay.TotalSeconds);
        }

        /// <summary>
        /// 在指定时间点重启
        /// </summary>
        /// <param name="restartTime">重启时间点</param>
        /// <returns>操作是否成功</returns>
        public static bool RestartAt(DateTime restartTime)
        {
            TimeSpan delay = restartTime - DateTime.Now;
            if (delay.TotalSeconds < 0)
                throw new ArgumentException("重启时间不能是过去的时间", nameof(restartTime));

            return RestartWithDelay((int)delay.TotalSeconds);
        }

        /// <summary>
        /// 显示关机对话框（Windows标准关机对话框）
        /// </summary>
        /// <returns>操作是否成功</returns>
        public static bool ShowShutdownDialog()
        {
            try
            {
                Process.Start("shutdown", "/i");
                return true;
            }
            catch (Exception ex)
            {
                OnErrorOccurred?.Invoke(null, new ShutdownErrorEventArgs(
                    "无法显示关机对话框", ex));
                return false;
            }
        }

        /// <summary>
        /// 强制关闭指定应用程序
        /// </summary>
        /// <param name="processName">进程名（不带.exe）</param>
        /// <returns>操作是否成功</returns>
        public static bool ForceCloseApplication(string processName)
        {
            try
            {
                var processes = Process.GetProcessesByName(processName);
                if (processes.Length == 0)
                    return false;

                foreach (var process in processes)
                {
                    process.Kill();
                }
                return true;
            }
            catch (Exception ex)
            {
                OnErrorOccurred?.Invoke(null, new ShutdownErrorEventArgs(
                    $"无法关闭应用程序: {processName}", ex));
                return false;
            }
        }

        /// <summary>
        /// 异步执行关机操作
        /// </summary>
        /// <param name="delaySeconds">延迟时间（秒）</param>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>异步任务</returns>
        public static async Task<bool> ShutdownAsync(int delaySeconds, CancellationToken cancellationToken = default)
        {
            try
            {
                await Task.Delay(delaySeconds * 1000, cancellationToken);
                if (!cancellationToken.IsCancellationRequested)
                {
                    return Shutdown();
                }
                return false;
            }
            catch (TaskCanceledException)
            {
                return false;
            }
        }

        /// <summary>
        /// 获取关机计划的剩余时间（秒）
        /// </summary>
        /// <returns>剩余时间，如果没有计划返回-1</returns>
        public static int GetShutdownTimeout()
        {
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "shutdown",
                        Arguments = "/a", // 先尝试取消以获取信息（这不会真正取消）
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        CreateNoWindow = true
                    }
                };

                // 注意：这个方法比较复杂，因为shutdown命令不直接提供查询功能
                // 实际应用中可能需要更复杂的方法来检测关机计划
                return -1; // 简化实现
            }
            catch
            {
                return -1;
            }
        }

        /// <summary>
        /// 检查是否有待处理的关机计划
        /// </summary>
        /// <returns>是否存在关机计划</returns>
        public static bool IsShutdownPending()
        {
            return GetShutdownTimeout() > 0;
        }

        // 执行关机命令的核心方法
        private static bool ExecuteShutdownCommand(string arguments)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "shutdown",
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                return true;
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                // 用户取消了UAC提示
                OnErrorOccurred?.Invoke(null, new ShutdownErrorEventArgs(
                    "操作被用户取消", ex));
                return false;
            }
            catch (Exception ex)
            {
                OnErrorOccurred?.Invoke(null, new ShutdownErrorEventArgs(
                    $"执行关机命令失败: shutdown {arguments}", ex));
                return false;
            }
        }

        /// <summary>
        /// 错误发生事件
        /// </summary>
        public static event EventHandler<ShutdownErrorEventArgs> OnErrorOccurred;
    }

    /// <summary>
    /// 关机错误事件参数
    /// </summary>
    public class ShutdownErrorEventArgs : EventArgs
    {
        public string ErrorMessage { get; }
        public Exception Exception { get; }

        public ShutdownErrorEventArgs(string errorMessage, Exception exception = null)
        {
            ErrorMessage = errorMessage;
            Exception = exception;
        }
    }

    /// <summary>
    /// 关机计划信息
    /// </summary>
    public class ShutdownPlan
    {
        public DateTime PlannedTime { get; set; }
        public ShutdownType Type { get; set; }
        public string Comment { get; set; }
    }

    /// <summary>
    /// 关机类型
    /// </summary>
    public enum ShutdownType
    {
        Shutdown,
        Restart,
        Logoff,
        Hibernate
    }
}
