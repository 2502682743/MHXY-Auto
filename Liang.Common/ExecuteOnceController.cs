using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Liang.Common
{
    /// <summary>
    /// 一次性执行控制器，每个实例可独立控制一段代码只执行一次
    /// </summary>
    public class ExecuteOnceController
    {
        private int _hasExecuted = 0; // 使用int代替bool保证线程安全

        /// <summary>
        /// 尝试执行动作，如果未执行过则执行并标记为已执行
        /// </summary>
        /// <param name="action">要执行的代码</param>
        /// <returns>是否实际执行了代码</returns>
        public bool TryExecute(Action action)
        {
            // 使用Interlocked保证线程安全
            if (Interlocked.CompareExchange(ref _hasExecuted, 1, 0) == 0)
            {
                action?.Invoke();
                return true;
            }
            return false;
        }

        /// <summary>
        /// 重置状态，允许再次执行
        /// </summary>
        public void Reset()
        {
            Interlocked.Exchange(ref _hasExecuted, 0);
        }

        /// <summary>
        /// 检查是否已经执行过
        /// </summary>
        public bool HasExecuted => _hasExecuted == 1;

    }
}
