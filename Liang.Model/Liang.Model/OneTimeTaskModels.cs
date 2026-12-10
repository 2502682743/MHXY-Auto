using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Model
{
    public class ScheduledTask
    {
        public string Name { get; set; }
        public DateTime ExecuteTime { get; set; }
        public Action Action { get; set; }
        public Timer Timer { get; set; }

        public ScheduledTask(string name, DateTime executeTime, Action action)
        {
            Name = name;
            ExecuteTime = executeTime;
            Action = action;
        }
    }


    public class OneTimeActionInfo
    {
        public string Name { get; set; }

        public DateTime ExecuteTime { get; set; }
    }
}
