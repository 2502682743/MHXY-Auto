using System;
using System.Text;
using System.Threading;

namespace Liang.Common
{
    /// <summary>
    /// 防抖助手类，用于处理频繁触发的事件，确保在指定时间内只执行一次
    /// </summary>
    public class DebounceHelper : IDisposable
    {
        private Timer _debounceTimer;
        private readonly int _debounceMilliseconds;
        private readonly Action _action;
        private readonly object _lockObject = new object();
        private bool _disposed = false;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="action">要执行的操作</param>
        /// <param name="debounceMilliseconds">防抖时间（毫秒）</param>
        public DebounceHelper(Action action, int debounceMilliseconds = 1000)
        {
            _action = action ?? throw new ArgumentNullException(nameof(action));
            _debounceMilliseconds = debounceMilliseconds;
        }

        /// <summary>
        /// 触发防抖操作
        /// </summary>
        public void Trigger()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DebounceHelper));

            lock (_lockObject)
            {
                // 取消之前的定时器
                _debounceTimer?.Dispose();

                // 设置新的定时器
                _debounceTimer = new Timer(_ =>
                {
                    try
                    {
                        _action();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Debounce action execution error: {ex.Message}");
                    }
                }, null, _debounceMilliseconds, Timeout.Infinite);
            }
        }

        /// <summary>
        /// 立即执行操作并取消防抖
        /// </summary>
        public void ExecuteNow()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DebounceHelper));

            lock (_lockObject)
            {
                // 取消之前的定时器
                _debounceTimer?.Dispose();
                _debounceTimer = null;

                // 立即执行操作
                try
                {
                    _action();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Debounce action execution error: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 取消防抖操作
        /// </summary>
        public void Cancel()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DebounceHelper));

            lock (_lockObject)
            {
                _debounceTimer?.Dispose();
                _debounceTimer = null;
            }
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        /// <param name="disposing">是否正在释放托管资源</param>
        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _debounceTimer?.Dispose();
                }

                _disposed = true;
            }
        }

        /// <summary>
        /// 析构函数
        /// </summary>
        ~DebounceHelper()
        {
            Dispose(false);
        }
    }

    /// <summary>
    /// 防抖助手类的泛型版本
    /// </summary>
    /// <typeparam name="T">参数类型</typeparam>
    public class DebounceHelper<T> : IDisposable
    {
        private Timer _debounceTimer;
        private readonly int _debounceMilliseconds;
        private readonly Action<T> _action;
        private readonly object _lockObject = new object();
        private T _lastParameter;
        private bool _disposed = false;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="action">要执行的操作</param>
        /// <param name="debounceMilliseconds">防抖时间（毫秒）</param>
        public DebounceHelper(Action<T> action, int debounceMilliseconds = 1000)
        {
            _action = action ?? throw new ArgumentNullException(nameof(action));
            _debounceMilliseconds = debounceMilliseconds;
        }

        /// <summary>
        /// 触发防抖操作
        /// </summary>
        /// <param name="parameter">操作参数</param>
        public void Trigger(T parameter)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DebounceHelper<T>));

            lock (_lockObject)
            {
                // 保存最后一次的参数
                _lastParameter = parameter;

                // 取消之前的定时器
                _debounceTimer?.Dispose();

                // 设置新的定时器
                _debounceTimer = new Timer(_ =>
                {
                    try
                    {
                        _action(_lastParameter);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Debounce action execution error: {ex.Message}");
                    }
                }, null, _debounceMilliseconds, Timeout.Infinite);
            }
        }

        /// <summary>
        /// 立即执行操作并取消防抖
        /// </summary>
        /// <param name="parameter">操作参数</param>
        public void ExecuteNow(T parameter)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DebounceHelper<T>));

            lock (_lockObject)
            {
                // 取消之前的定时器
                _debounceTimer?.Dispose();
                _debounceTimer = null;

                // 立即执行操作
                try
                {
                    _action(parameter);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Debounce action execution error: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 取消防抖操作
        /// </summary>
        public void Cancel()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DebounceHelper<T>));

            lock (_lockObject)
            {
                _debounceTimer?.Dispose();
                _debounceTimer = null;
            }
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        /// <param name="disposing">是否正在释放托管资源</param>
        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _debounceTimer?.Dispose();
                }

                _disposed = true;
            }
        }

        /// <summary>
        /// 析构函数
        /// </summary>
        ~DebounceHelper()
        {
            Dispose(false);
        }
    }

    /// <summary>
    /// 消息防抖助手类，用于处理消息发送的防抖
    /// </summary>
    public class MessageDebounceHelper : IDisposable
    {
        private readonly StringBuilder _messageBuilder = new StringBuilder();
        private readonly DebounceHelper _debounceHelper;
        private readonly Action<string> _sendAction;
        private readonly object _lockObject = new object();
        private bool _disposed = false;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="sendAction">发送消息的操作</param>
        /// <param name="debounceMilliseconds">防抖时间（毫秒）</param>
        public MessageDebounceHelper(Action<string> sendAction, int debounceMilliseconds = 500)
        {
            _sendAction = sendAction ?? throw new ArgumentNullException(nameof(sendAction));
            _debounceHelper = new DebounceHelper(() =>
            {
                string message;
                lock (_lockObject)
                {
                    message = _messageBuilder.ToString();
                    _messageBuilder.Clear();
                }
                
                if (!string.IsNullOrWhiteSpace(message))
                {
                    try
                    {
                        _sendAction(message);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Message send error: {ex.Message}");
                    }
                }
            }, debounceMilliseconds);
        }

        /// <summary>
        /// 添加消息
        /// </summary>
        /// <param name="message">消息内容</param>
        public void AddMessage(string message)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(MessageDebounceHelper));

            if (string.IsNullOrWhiteSpace(message))
                return;

            lock (_lockObject)
            {
                if (_messageBuilder.Length > 0)
                {
                    _messageBuilder.AppendLine();
                }
                _messageBuilder.Append(message);
            }

            _debounceHelper.Trigger();
        }

        /// <summary>
        /// 立即发送消息
        /// </summary>
        public void SendNow()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(MessageDebounceHelper));

            _debounceHelper.ExecuteNow();
        }

        /// <summary>
        /// 清空消息
        /// </summary>
        public void Clear()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(MessageDebounceHelper));

            lock (_lockObject)
            {
                _messageBuilder.Clear();
            }
            _debounceHelper.Cancel();
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        /// <param name="disposing">是否正在释放托管资源</param>
        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _debounceHelper.Dispose();
                }

                _disposed = true;
            }
        }

        /// <summary>
        /// 析构函数
        /// </summary>
        ~MessageDebounceHelper()
        {
            Dispose(false);
        }
    }
}