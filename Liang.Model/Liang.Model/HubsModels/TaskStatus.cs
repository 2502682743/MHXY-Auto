using System.ComponentModel;
using System.Text.Json.Serialization;

namespace Liang.Model
{
    public class TaskStatus : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public int Id { get; set; }
        [JsonIgnore]
        public IntPtr Handle { get; set; } = -1; // 角色下标
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public long HandleValue 
        { 
            get { return Handle.ToInt64(); } 
            set { Handle = new IntPtr(value); } 
        } // 用于JSON序列化的Handle值
        public int ClientId { get; set; } // 外键，关联到 Client 表
        public bool? Status { get; set; } // 单个角色执行完成状态
        public bool? Repair { get; set; } // 装备修理状态
        public string? Name { get; set; } // 角色名称
        public string? Title { get; set; } // 窗体名称
        public bool? Iscaptain { get; set; } // 队长
        public bool? IssetheadPic { get; set; } // 是否设置头像
        public decimal? HYZ { get; set; } // 活跃值
        public decimal? GoldCoin { get; set; } // 金币
        public decimal? SilverCoin { get; set; } // 银币

        private byte[] _headPic;
        public byte[] HeadPic
        {
            get { return _headPic; }
            set
            {
                if (_headPic != value)
                {
                    _headPic = value;
                    OnPropertyChanged(nameof(HeadPic));
                }
            }
        } // 头像（存储为字节数组）

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        [JsonIgnore]
        public Client Client { get; set; } // 导航属性
        [JsonIgnore]
        public TaskStatusHeadPic TaskStatusHeadPic { get; set; } // 导航属性

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}