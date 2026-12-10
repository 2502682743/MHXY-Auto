using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Model
{
    public delegate void TaskQueueEventHandler();

    public delegate void StrChangeEventHandler(string str);


    public class TaskQueue
    {
        [JsonProperty("Id")]
        public Guid Id { get; set; } = Guid.NewGuid();

        [JsonProperty("Name")]  // 明确指定要序列化的属性
        public EmTaskQueue Name { get; set; }

        [JsonProperty("Executed")]
        public bool Executed { get; set; } = false;

        [JsonIgnore]  // 忽略TaskQueueAction属性，不进行序列化
        public TaskQueueEventHandler TaskQueueAction { get; set; }
    }

    public class MyUsers
    {
        [JsonProperty("Id")]
        public Guid Id { get; set; } = Guid.NewGuid();

        [JsonProperty("Name")]  // 明确指定要序列化的属性
        public string Name { get; set; }

        [JsonProperty("Password")]  // 明确指定要序列化的属性
        public string Password { get; set; }
    }
}
