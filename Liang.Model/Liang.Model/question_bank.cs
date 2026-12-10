using OpenCvSharp;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Liang.Model
{
    public class question_bank
    {
        public int Id { get; set; }
        public string Topic { get; set; }
        public string Answer { get; set; }
    }

    public class Setting
    {
        public string Name { get; set; }
        public string Value { get; set; }
        public string Note { get; set; }
    }

    public class TaskStatusItem : INotifyPropertyChanged
    {
        public IntPtr Handle { get; }

        private bool _status;
        /// <summary>
        /// 单个角色执行完成状态
        /// </summary>
        public bool Status
        {
            get => _status;
            set
            {
                if (_status != value)
                {
                    _status = value;
                    OnPropertyChanged();
                }
            }
        }

        private int _NameIndex;
        /// <summary>
        /// 数据下标
        /// </summary>
        public int NameIndex
        {
            get { return _NameIndex; }
            set
            {
                _NameIndex = value;
                OnPropertyChanged();
            }
        }

        private bool _repair;
        /// <summary>
        /// 装备修理状态
        /// </summary>
        public bool Repair
        {
            get { return _repair; }
            set
            {
                _repair = value;
                OnPropertyChanged();
            }
        }


        private string _Name;
        /// <summary>
        /// 角色名称
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set
            {
                _Name = value;
                OnPropertyChanged();
            }
        }


        private string _Title;
        /// <summary>
        /// 窗体名称
        /// </summary>
        public string Title
        {
            get { return $"{_Title}\r\n{Handle}\r\n{Name}"; }
            set
            {
                _Title = value;
                OnPropertyChanged();
            }
        }

        private bool _captain;
        /// <summary>
        /// 队长
        /// </summary>
        public bool Iscaptain
        {
            get => _captain;
            set
            {
                _captain = value;
                OnPropertyChanged();
            }
        }


        private bool _setheadPic;
        /// <summary>
        /// 是否设置头像
        /// </summary>
        public bool IssetheadPic
        {
            get => _setheadPic;
            set
            {
                _setheadPic = value;
                OnPropertyChanged();
            }
        }

        private decimal _HYZ;
        /// <summary>
        /// 活跃值
        /// </summary>
        public decimal HYZ
        {
            get => _HYZ;

            set
            {
                _HYZ = value;
                OnPropertyChanged();
            }
        }


        private decimal _GoldCoin;
        /// <summary>
        /// 金币
        /// </summary>
        public decimal GoldCoin
        {
            get => _GoldCoin;

            set
            {
                _GoldCoin = value;
                OnPropertyChanged();
            }
        }

        private decimal _SilverCoin;
        /// <summary>
        /// 银币
        /// </summary>
        public decimal SilverCoin
        {
            get => _SilverCoin;

            set
            {
                _SilverCoin = value;
                OnPropertyChanged();
            }
        }


        private Mat _headPic;
        /// <summary>
        /// 头像
        /// </summary>
        public Mat HeadPic
        {
            get => _headPic;
            set
            {
                _headPic = value;
                OnPropertyChanged();
            }
        }

        public TaskStatusItem(IntPtr handle, bool status, string _title, Mat HeadPic, bool _captain = false, int NameIndex = -1)
        {
            Handle = handle;
            _status = status;
            _Title = _title;
            this.HeadPic = HeadPic;
            this._captain = _captain;
            this.HYZ = 0;
            this.NameIndex = NameIndex;
        }


        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}