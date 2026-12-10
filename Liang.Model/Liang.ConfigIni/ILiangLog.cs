using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.ConfigIni
{
    public interface ILiangLog
    {
        /// <summary>
        /// error日志地址
        /// </summary>
        string error_log_dir { get; set; }

        /// <summary>
        /// error日志地址
        /// </summary>
        string map_log_dir { get; set; }

        void RecordLog(string m_Log);
    }
}
