using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Liang.Common.Min
{
    public class WeekTimeWheel
    {
        // 时间轮层级结构
        private readonly TimeWheel _secondWheel;  // 秒级(60格)
        private readonly TimeWheel _minuteWheel; // 分钟级(60格)
        private readonly TimeWheel _hourWheel;   // 小时级(24格)
        private readonly TimeWheel _dayWheel;    // 天级(7格，代表一周7天)

        // 当前时间和同步锁
        private DateTime _currentTime;
        private readonly object _lock = new object();

        // 工作线程控制
        private Thread _workerThread;
        private volatile bool _isRunning;

        // 任务注册表（名称字典）
        private readonly Dictionary<string, ScheduledTask> _taskRegistry = new Dictionary<string, ScheduledTask>();
        private readonly object _registryLock = new object();

        public WeekTimeWheel()
        {
            // 初始化时间轮层级
            _secondWheel = new TimeWheel(60, null);
            _minuteWheel = new TimeWheel(60, _secondWheel);
            _hourWheel = new TimeWheel(24, _minuteWheel);
            _dayWheel = new TimeWheel(7, _hourWheel);

            _currentTime = DateTime.Now;
            _isRunning = true;
            _workerThread = new Thread(WorkerLoop) { IsBackground = true };
            _workerThread.Start();
        }

        #region 公共接口

        /// <summary>
        /// 添加延迟任务
        /// </summary>
        /// <param name="taskName">任务唯一名称</param>
        /// <param name="delay">延迟时间</param>
        /// <param name="task">要执行的任务</param>
        /// <param name="replaceExisting">是否替换已存在的同名任务</param>
        public void ScheduleTask(string taskName, TimeSpan delay, Action task, bool replaceExisting = true)
        {
            ScheduleTask(taskName, DateTime.Now.Add(delay), task, replaceExisting);
        }

        /// <summary>
        /// 添加定时任务
        /// </summary>
        /// <param name="taskName">任务唯一名称</param>
        /// <param name="executeTime">执行时间</param>
        /// <param name="task">要执行的任务</param>
        /// <param name="replaceExisting">是否替换已存在的同名任务</param>
        public void ScheduleTask(string taskName, DateTime executeTime, Action task, bool replaceExisting = true)
        {
            if (string.IsNullOrWhiteSpace(taskName))
                throw new ArgumentException("Task name cannot be null or empty", nameof(taskName));

            if (task == null)
                throw new ArgumentNullException(nameof(task));

            var scheduledTask = new ScheduledTask(taskName, task, executeTime);

            lock (_registryLock)
            {
                if (_taskRegistry.ContainsKey(taskName))
                {
                    if (!replaceExisting)
                        return;

                    // 移除旧任务
                    //_taskRegistry[taskName] = scheduledTask;
                }
                else
                {
                    _taskRegistry.Add(taskName, scheduledTask);
                }
            }

            lock (_lock)
            {
                // 计算时间差(秒)
                var timeDiff = (executeTime - _currentTime).TotalSeconds;

                // 如果时间已过，立即执行
                if (timeDiff <= 0)
                {
                    ExecuteTask(scheduledTask);
                    return;
                }

                // 添加到时间轮
                AddToTimeWheel(scheduledTask, timeDiff);
            }
        }

        /// <summary>
        /// 添加每周定时任务
        /// </summary>
        /// <param name="taskName">任务唯一名称</param>
        /// <param name="dayOfWeek">周几执行</param>
        /// <param name="hour">执行小时</param>
        /// <param name="minute">执行分钟</param>
        /// <param name="second">执行秒数</param>
        /// <param name="task">要执行的任务</param>
        /// <param name="replaceExisting">是否替换已存在的同名任务</param>
        public void ScheduleWeeklyTask(string taskName, DayOfWeek dayOfWeek, int hour, int minute, int second, Action task, bool replaceExisting = true)
        {
            if (string.IsNullOrWhiteSpace(taskName))
                throw new ArgumentException("Task name cannot be null or empty", nameof(taskName));

            if (task == null)
                throw new ArgumentNullException(nameof(task));

            // 获取下一个执行时间
            DateTime nextRunTime = GetNextWeekdayTime(DateTime.Now, dayOfWeek, hour, minute, second);

            // 使用ScheduleTask方法添加任务
            ScheduleTask(taskName, nextRunTime, () =>
            {
                // 执行任务
                task();

                // 重新调度下一次执行
                ScheduleWeeklyTask(taskName, dayOfWeek, hour, minute, second, task, false);
            }, replaceExisting);
        }

        /// <summary>
        /// 取消已注册的任务
        /// </summary>
        /// <param name="taskName">要取消的任务名称</param>
        /// <returns>是否成功取消</returns>
        public bool CancelTask(string taskName)
        {
            lock (_registryLock)
            {
                return _taskRegistry.Remove(taskName);
            }
        }

        public void CancelTimeoutTask()
        {
            lock (_registryLock)
            {
                foreach (var task in _taskRegistry)
                {
                    if (task.Key.Contains("Timeout"))
                    {
                        _taskRegistry.Remove(task.Key);
                    }
                }
            }
        }
        /// <summary>
        /// 停止时间轮
        /// </summary>
        public void Stop()
        {
            _isRunning = false;
            _workerThread?.Join();
        }

        #endregion

        #region 私有方法

        private void WorkerLoop()
        {
            while (_isRunning)
            {
                List<ScheduledTask> tasksToExecute = new List<ScheduledTask>();

                lock (_lock)
                {
                    // 推进时间轮
                    _currentTime = _currentTime.AddSeconds(1);

                    // 执行当前秒的任务
                    tasksToExecute = _secondWheel.Tick();
                }

                // 执行任务（在锁外执行，避免长时间阻塞）
                foreach (var task in tasksToExecute)
                {
                    if (task.Name == "任务捉鬼") 
                    {

                    }
                    ExecuteTask(task);
                }

                // 等待1秒
                Thread.Sleep(1000);
            }
        }

        private void ExecuteTask(ScheduledTask scheduledTask)
        {
            try
            {
                // 检查任务是否还在注册表中（可能被取消了）
                bool shouldExecute = false;
                lock (_registryLock)
                {
                    if (_taskRegistry.TryGetValue(scheduledTask.Name, out var registeredTask))
                    {
                        if (registeredTask == scheduledTask)
                        {
                            shouldExecute = true;
                            _taskRegistry.Remove(scheduledTask.Name);
                        }
                    }
                }

                if (shouldExecute)
                {
                    scheduledTask.Action();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Task execution error: {ex.Message}");
            }
        }

        private void AddToTimeWheel(ScheduledTask task, double totalSeconds)
        {
            // 计算各层级的偏移量
            var seconds = (int)(totalSeconds % 60);
            var minutes = (int)((totalSeconds / 60) % 60);
            var hours = (int)((totalSeconds / 3600) % 24);
            var days = (int)(totalSeconds / 86400) % 7;

            // 添加到对应的时间轮
            if (days > 0)
            {
                _dayWheel.AddTask(days, hours, minutes, seconds, task);
            }
            else if (hours > 0)
            {
                _hourWheel.AddTask(hours, minutes, seconds, task);
            }
            else if (minutes > 0)
            {
                _minuteWheel.AddTask(minutes, seconds, task);
            }
            else
            {
                _secondWheel.AddTask(seconds, task);
            }
        }

        private DateTime GetNextWeekdayTime(DateTime from, DayOfWeek dayOfWeek, int hour, int minute, int second)
        {
            // 计算距离下一个指定周几还有多少天
            int daysUntilNext = ((int)dayOfWeek - (int)from.DayOfWeek + 7) % 7;

            // 如果今天就是指定周几，但时间已过，则计算下周的时间
            if (daysUntilNext == 0 && from.TimeOfDay > new TimeSpan(hour, minute, second))
            {
                daysUntilNext = 7;
            }

            // 计算下一个指定周几的日期
            DateTime nextDate = from.Date.AddDays(daysUntilNext);

            // 加上指定的时间
            return nextDate.AddHours(hour).AddMinutes(minute).AddSeconds(second);
        }

        #endregion

        #region 内部类

        /// <summary>
        /// 计划任务对象
        /// </summary>
        private class ScheduledTask
        {
            public string Name { get; }
            public Action Action { get; }
            public DateTime ExecuteTime { get; }

            public ScheduledTask(string name, Action action, DateTime executeTime)
            {
                Name = name ?? throw new ArgumentNullException(nameof(name));
                Action = action ?? throw new ArgumentNullException(nameof(action));
                ExecuteTime = executeTime;
            }

            public override bool Equals(object obj)
            {
                return obj is ScheduledTask other && Name == other.Name;
            }

            public override int GetHashCode()
            {
                return Name.GetHashCode();
            }
        }

        /// <summary>
        /// 时间轮层级
        /// </summary>
        private class TimeWheel
        {
            private readonly int _size;
            private readonly TimeWheel _nextWheel;
            private readonly List<ScheduledTask>[] _buckets;
            private int _currentPosition;

            public TimeWheel(int size, TimeWheel nextWheel)
            {
                _size = size;
                _nextWheel = nextWheel;
                _buckets = new List<ScheduledTask>[size];
                for (int i = 0; i < size; i++)
                {
                    _buckets[i] = new List<ScheduledTask>();
                }
                _currentPosition = 0;
            }

            public void AddTask(int offset, ScheduledTask task)
            {
                var targetPos = (_currentPosition + offset) % _size;
                if (!_buckets[targetPos].Contains(task))
                {
                    _buckets[targetPos].Add(task);
                }
            }

            public void AddTask(int offset1, int offset2, ScheduledTask task)
            {
                if (offset1 > 0)
                {
                    _nextWheel?.AddTask(offset1, offset2, task);
                }
                else
                {
                    AddTask(offset2, task);
                }
            }

            public void AddTask(int offset1, int offset2, int offset3, ScheduledTask task)
            {
                if (offset1 > 0)
                {
                    _nextWheel?.AddTask(offset1, offset2, offset3, task);
                }
                else if (offset2 > 0)
                {
                    _nextWheel?.AddTask(offset2, offset3, task);
                }
                else
                {
                    AddTask(offset3, task);
                }
            }

            public void AddTask(int offset1, int offset2, int offset3, int offset4, ScheduledTask task)
            {
                if (offset1 > 0)
                {
                    _nextWheel?.AddTask(offset1, offset2, offset3, offset4, task);
                }
                else if (offset2 > 0)
                {
                    _nextWheel?.AddTask(offset2, offset3, offset4, task);
                }
                else if (offset3 > 0)
                {
                    _nextWheel?.AddTask(offset3, offset4, task);
                }
                else
                {
                    AddTask(offset4, task);
                }
            }

            public List<ScheduledTask> Tick()
            {
                _currentPosition = (_currentPosition + 1) % _size;

                // 如果转完一圈，推进下一级时间轮
                if (_currentPosition == 0 && _nextWheel != null)
                {
                    var cascadedTasks = _nextWheel.Tick();
                    foreach (var task in cascadedTasks)
                    {
                        // 将上级时间轮的任务重新分配到本级
                        AddTask(_size - 1, task);
                    }
                }

                // 返回当前槽位的任务
                var currentTasks = _buckets[_currentPosition];
                _buckets[_currentPosition] = new List<ScheduledTask>();
                return currentTasks;
            }
        }

        #endregion
    }
}