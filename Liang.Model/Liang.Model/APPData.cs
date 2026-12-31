using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Collections.ObjectModel;
using static OpenCvSharp.Stitcher;
using Liang.Model;

namespace Liang.Model
{
    public class APPData
    {
        //单例
        public static APPData Instance = new Lazy<APPData>(() => new APPData()).Value;

        /// <summary>
        /// 主机标识
        /// </summary>
        public string HostIdentity { get; set; }

        /// <summary>
        /// 软件是否到期
        /// </summary>
        public bool ISExpirationTime = false;

        public Random random { get; set; } = new Random();

        public string SendEmail = "1669948604@qq.com";  // 替换为你的QQ邮箱

        /// <summary>
        /// 鼠标移动中...
        /// </summary>
        public bool MouseMoveing = false;

        public bool UseSendInputForMovement { get; set; }


        private bool _APPStop = true;
        /// <summary>
        /// 暂停
        /// </summary>
        public bool APPStop
        {
            get { return _APPStop; }
            set
            {
                _APPStop = value;
                Status = value ? 1 : 2;
            }
        }

        private bool _ISUserClick = false;
        /// <summary>
        /// 暂停
        /// </summary>
        public bool ISUserClick
        {
            get { return _ISUserClick; }
            set
            {
                _ISUserClick = value;
            }
        }

        public int Status { get; set; } = 0; // 0:暂停,1:运行,2:关闭,3:未知 

        /// <summary>
        /// 第一次打开
        /// </summary>
        public bool FirstTimeOpen = false;

        public List<System.Drawing.Point> SX_WCmaxLoc = new List<System.Drawing.Point>();

        public System.Drawing.Rectangle MainRectangle { get; set; }

        /// <summary>
        /// 界面卡顿
        /// </summary>
        public bool MainKartun = false;

        public string SQLLitedb = "\\\\192.168.1.3\\Photos\\Liang\\SQLLitedb.db";

        public List<Setting> AllSetting { get; set; }
        //public string SQLLitedb = System.Environment.CurrentDirectory + "\\SQLLitedb.db";

        public HubsModel hubsModel { get; set; } = new HubsModel();


        public bool IsOpen { get; set; } = false;
        public string fromEmail { get; set; } = string.Empty;
        public string ToEmail { get; set; } = string.Empty;
        public bool IsQXF { get; set; } = true;
        public ObservableCollection<MyUsers> ALLUsers { get; set; } = new ObservableCollection<MyUsers>();
        public bool OpenGPU { get; set; } = true;
        public bool OpenAUTOSVN { get; set; } = true;
        public DateTime Timing { get; set; } = DateTime.Now.Date.AddDays(1).AddMinutes(-1);
        public string Region { get; set; } = string.Empty;
        public bool GetIS时空 { get; set; } = true;
        public bool BP分红 { get; set; }
        public bool GJ押镖 { get; set; }
        public ObservableCollection<TaskStatusItem> 角色任务完成状态 { get; set; } = new ObservableCollection<TaskStatusItem>();
        public TaskStatusItem duizhang { get; set; } = null;
        public bool startbtnIsEnabled { get; set; } = true;
        public ObservableCollection<OneTimeActionInfo> AllTasks { get; set; }
        public TaskQueue CurrTaskQueueName { get; set; } = new TaskQueue();
        public int SelectAddTaskQueueName { get; set; } = 0;
        public ObservableCollection<string> AllTaskQueueName { get; set; } = new ObservableCollection<string>();
        public ObservableCollection<TaskQueue> AllTaskQueue { get; set; } = new ObservableCollection<TaskQueue>();

        public List<(IntPtr Handle, string Title)> windows { get; set; }

        public string DeepSeekApiKey { get; set; } = string.Empty;
        public string DeepSeekBaseUrl { get; set; } = "https://api.deepseek.com";
        public string TwoBoxPath { get; set; }
        public bool AutoRepair { get; set; }
        public bool IsAccountLogin { get; set; } = false;
        public bool RandomWaitEnabled { get; set; } = false;
        public int MouseSyncDelay { get; set; } = 5;

        /// <summary>
        /// 后台点击：开启后自动化点击改用 PostMessage 投递到目标窗口，不占用真实鼠标（默认关闭，灰度验证）
        /// </summary>
        public bool BackstageClick { get; set; } = false;

        /// <summary>
        /// 点击方式：0=真实鼠标，1=后台 PostMessage，2=ESP32 硬件鼠标（BLE HID）
        /// </summary>
        public int ClickMode { get; set; } = 0;
        public DateTime NewbieTrialStartDate { get; set; } = DateTime.Now.Date;
        public DateTime NewbieTrialLastSendDate { get; set; } = DateTime.MinValue;

        /// <summary>
        /// 完成检测后所有窗口活跃值满 100 时是否自动关机
        /// </summary>
        public bool AutoShutdownWhenAllActive { get; set; } = false;

        /// <summary>
        /// 完成检测是否启用活跃值复核
        /// </summary>
        public bool 复核活跃值 { get; set; } = true;
    }
}
