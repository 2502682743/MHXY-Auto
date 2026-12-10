using Microsoft.Win32.TaskScheduler;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Common.Win
{
    public class ScheduledHelp
    {
        public static bool CreateDailyShutdownTask()
        {
            try
            {
                // 使用任务计划程序服务
                using (TaskService taskService = new TaskService())
                {
                    // 创建任务定义
                    TaskDefinition taskDefinition = taskService.NewTask();
                    taskDefinition.RegistrationInfo.Description = "每天凌晨自动关机";
                    taskDefinition.Principal.RunLevel = TaskRunLevel.Highest;
                    taskDefinition.Settings.Enabled = true;
                    taskDefinition.Settings.Hidden = false;
                    taskDefinition.Settings.StartWhenAvailable = true;
                    taskDefinition.Settings.ExecutionTimeLimit = TimeSpan.Zero; // 无时间限制
                    taskDefinition.Settings.DisallowStartIfOnBatteries = false;
                    taskDefinition.Settings.StopIfGoingOnBatteries = false;

                    // 设置每天凌晨0:00触发
                    DailyTrigger trigger = new DailyTrigger
                    {
                        StartBoundary = DateTime.Today.AddSeconds(-1), // 从明天开始
                        DaysInterval = 1 // 每天执行
                    };
                    taskDefinition.Triggers.Add(trigger);

                    // 创建关机操作（使用管理员权限）
                    string shutdownCommand = "shutdown.exe";
                    string shutdownArguments = "/s /f /t 0"; // 立即关机，强制关闭程序

                    taskDefinition.Actions.Add(new ExecAction(
                        shutdownCommand,
                        shutdownArguments,
                        null)
                    );

                    // 注册任务（需要管理员权限）
                    taskService.RootFolder.RegisterTaskDefinition(
                        @"DailyMidnightShutdown",
                        taskDefinition,
                        TaskCreation.CreateOrUpdate,
                        "SYSTEM", // 使用系统账户
                        null,
                        TaskLogonType.ServiceAccount
                    );

                    Console.WriteLine("定时关机任务创建成功！");
                    Console.WriteLine($"任务将在每天凌晨0:00自动执行关机操作");
                    return true;
                }
            }
            catch (UnauthorizedAccessException)
            {
                Console.WriteLine("错误：需要管理员权限运行此程序");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"创建任务时出错: {ex.Message}");
            }

            return false;
        }

        /// <summary>
        /// 删除遗留的每日关机系统任务。
        /// </summary>
        /// <returns>true=任务已删除；false=任务不存在或删除失败（如权限不足）</returns>
        public static bool DeleteShutdownTask()
        {
            try
            {
                using (TaskService taskService = new TaskService())
                {
                    Microsoft.Win32.TaskScheduler.Task task = taskService.FindTask("DailyMidnightShutdown");
                    if (task == null)
                        return false; // 本来就不存在，属正常状态，不记日志

                    taskService.RootFolder.DeleteTask("DailyMidnightShutdown", false);
                    Console.WriteLine("定时关机任务已删除");
                    return true;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"删除任务时出错: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 检查关机任务是否存在
        /// </summary>
        /// <returns>任务是否存在</returns>
        public static bool CheckShutdownTaskExists()
        {
            try
            {
                using (TaskService taskService = new TaskService())
                {
                    Microsoft.Win32.TaskScheduler.Task task = taskService.FindTask("DailyMidnightShutdown");
                    return task != null;
                }
            }
            catch
            {
                return false;
            }
        }

    }
}
