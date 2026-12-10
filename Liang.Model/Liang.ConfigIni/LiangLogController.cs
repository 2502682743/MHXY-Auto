using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.ConfigIni
{
    public class LiangLogController : ILiangLog
    {
        /// <summary>
        /// Log日志句柄
        /// </summary>
        StreamWriter sw_Log;
        /// <summary>
        /// Log日志路径
        /// </summary>
        string LogDir = System.Environment.CurrentDirectory + "\\Log\\";

        Queue<string> LogQueue = new Queue<string>();

        /// <summary>
        /// error日志地址
        /// </summary>
        public string error_log_dir { get; set; } = System.Environment.CurrentDirectory + "\\";
        /// <summary>
        /// error日志地址
        /// </summary>
        public string map_log_dir { get; set; } = System.Environment.CurrentDirectory + "\\";

        public LiangLogController()
        {
        }

        /// <summary>
        /// 日志记录
        /// </summary>
        /// <param name="m_Log"></param>
        public void RecordLog(string m_Log)
        {
            LogQueue.Enqueue(m_Log);

            // 获取队列头部元素
            string frontElement = LogQueue.Peek();

            string LogName = DateTime.Now.ToString("yyyy-MM-dd");

            if (!Directory.Exists(LogDir))
                Directory.CreateDirectory(LogDir);

            string dir = LogDir + LogName;

            frontElement = "【" + DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss:fff") + "】" + frontElement;

            int retryCount = 0;
            bool success = false;

            while (!success && retryCount < 5)  // 最多重试5次
            {
                try
                {
                    using (var sw_Log = new StreamWriter(dir + ".txt", true))
                    {
                        sw_Log.WriteLine(frontElement);
                    }
                    success = true;
                }
                catch (IOException)  // 文件被占用时重试
                {
                    retryCount++;
                    if (retryCount >= 5) throw;  // 重试5次后仍然失败则抛出异常
                    Thread.Sleep(50 * retryCount);  // 重试间隔逐渐增加
                }
            }

            LogQueue.Dequeue();
        }

    }
}
