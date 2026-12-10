using Liang.Model;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace Liang.Common.Min
{
    public class OneTimeTaskScheduler
    {

        private readonly ConcurrentDictionary<string, ScheduledTask> _tasks = new ConcurrentDictionary<string, ScheduledTask>();

        public delegate void AddChangedHandler();

        public event AddChangedHandler? AddChanged;

        /// <summary>
        /// 添加一次性定时任务（到点自动执行并移除）。
        /// </summary>
        public bool AddTask(string name, DateTime executeTime, Action action)
        {
            if (string.IsNullOrWhiteSpace(name) || action == null)
                throw new ArgumentException("任务名或执行方法不能为空。");

            if (_tasks.ContainsKey(name))
                if (_tasks.TryRemove(name, out var tasks))
                {
                    tasks.Timer?.Dispose();
                }

            var delay = executeTime - DateTime.Now;
            if (delay.TotalMilliseconds <= 0)
                executeTime = DateTime.Now.AddSeconds(10);

            var task = new ScheduledTask(name, executeTime, action);

            // 创建 Timer
            Timer timer = new Timer(_ =>
            {
                try
                {
                    task.Action?.Invoke();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"任务 {name} 执行异常: {ex}");
                }
                finally
                {
                    CancelTask(name); // 自动移除任务
                }
            }, null, delay, Timeout.InfiniteTimeSpan);

            task.Timer = timer;
            bool res = _tasks.TryAdd(name, task);

            AddChanged?.Invoke();

            return res;
        }

        /// <summary>
        /// 获取所有任务名称和执行时间。
        /// </summary>
        public List<OneTimeActionInfo> GetTasks()
        {
            var list = new List<OneTimeActionInfo>();
            foreach (var t in _tasks.Values)
            {
                list.Add(new OneTimeActionInfo() { Name = t.Name, ExecuteTime = t.ExecuteTime });
            }
            return list;
        }



        /// <summary>
        /// 移除任务（并停止定时器）。
        /// </summary>
        public bool CancelTask(string name)
        {
            if (_tasks.TryRemove(name, out var task))
            {
                task.Timer?.Dispose();
                AddChanged?.Invoke();

                return true;
            }
            return false;
        }

        public void CancelTimeoutTask()
        {
            foreach (var item in _tasks)
            {
                if (item.Key.Contains("Timeout"))
                {
                    if (_tasks.TryRemove(item.Key, out var task))
                    {
                        task.Timer?.Dispose();
                    }
                }
            }

            AddChanged?.Invoke();
        }
    }
}
