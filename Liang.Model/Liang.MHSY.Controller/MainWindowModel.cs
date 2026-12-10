using Liang.Common;
using Liang.Common.Min;
using Liang.Common.Win;
using Liang.ConfigIni;
using Liang.Model;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32.TaskScheduler;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OpenCvSharp.Flann;
using OpenCvSharp.XImgProc;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;

namespace Liang.MHSY.Controller
{
    public class MainWindowModel : INotifyPropertyChanged
    {
        ILiangConfigIni liangConfigIni { get; set; }

        public MainWindowModel(ILiangConfigIni tliangConfigIni)
        {
            liangConfigIni = tliangConfigIni;

            ReadSetting();
        }

        #region 事件
        public event StrChangeEventHandler CurrTaskQueueNameChange;

        public event TaskQueueEventHandler 开启;
        public event TaskQueueEventHandler 轻享补全;

        public event TaskQueueEventHandler 选区;
        public event TaskQueueEventHandler 登陆;
        public event TaskQueueEventHandler 福利;
        public event TaskQueueEventHandler 检测提醒;
        public event TaskQueueEventHandler 退出队伍;

        public event TaskQueueEventHandler 邀请入队;
        public event TaskQueueEventHandler 帮派签到;
        public event TaskQueueEventHandler 秘境降妖;
        public event TaskQueueEventHandler 三副本;

        public event TaskQueueEventHandler 三副本2;
        public event TaskQueueEventHandler 出售商品;
        public event TaskQueueEventHandler 回家烹饪;
        public event TaskQueueEventHandler 宠物寿命;
        public event TaskQueueEventHandler 商品摆摊;

        public event TaskQueueEventHandler 师门;
        public event TaskQueueEventHandler 三界奇缘;
        public event TaskQueueEventHandler 趣闻鉴赏;
        public event TaskQueueEventHandler 领取挂机;
        public event TaskQueueEventHandler 捉鬼;

        public event TaskQueueEventHandler 科举考试;
        public event TaskQueueEventHandler 押镖;
        public event TaskQueueEventHandler 宝图任务;
        public event TaskQueueEventHandler 使用宝图;

        public event TaskQueueEventHandler 领取活动;
        public event TaskQueueEventHandler 活动校验;
        public event TaskQueueEventHandler 第二轮;
        public event TaskQueueEventHandler 帮派任务;
        public event TaskQueueEventHandler 补充血蓝;

        public event TaskQueueEventHandler 召唤灵乐园;
        public event TaskQueueEventHandler 勇闯迷魂塔;
        public event TaskQueueEventHandler 风云竞技场;
        public event TaskQueueEventHandler 门派争霸;
        public event TaskQueueEventHandler 决战华山;
        public event TaskQueueEventHandler 百草谷;
        public event TaskQueueEventHandler 完成检测;
        public event TaskQueueEventHandler 环装换装;
        public event TaskQueueEventHandler 新手试炼;

        #endregion

        #region 设置


        bool _IsOpen = false;

        public bool IsOpen
        {
            get { return _IsOpen; }
            set
            {
                _IsOpen = value;
                APPData.Instance.IsOpen = value;
                OnPropertyChanged(nameof(IsOpen));
            }
        }

        bool _AutoRepair = false;

        public bool AutoRepair
        {
            get { return _AutoRepair; }
            set
            {
                _AutoRepair = value;
                APPData.Instance.AutoRepair = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.AutoRepair.ToString(), value.ToString());
                OnPropertyChanged(nameof(AutoRepair));
            }
        }


        string _SendEmail = string.Empty;

        public string fromEmail
        {
            get { return _SendEmail; }
            set
            {
                _SendEmail = value;
                APPData.Instance.fromEmail = value;
                if (!string.IsNullOrWhiteSpace(value))
                    QQMail.Instance.fromEmail = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.SendEmail.ToString(), value.ToString());
                OnPropertyChanged(nameof(fromEmail));
            }
        }

        string _fromEmailKey = string.Empty;

        public string fromEmailKey
        {
            get { return _fromEmailKey; }
            set
            {
                _fromEmailKey = value;
                if (!string.IsNullOrWhiteSpace(value))
                    QQMail.Instance.fromEmailKey = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.SendEmailKey.ToString(), value.ToString());
                OnPropertyChanged(nameof(fromEmailKey));
            }
        }

        string _ReceivingEmail = string.Empty;

        public string ToEmail
        {
            get { return _ReceivingEmail; }
            set
            {
                _ReceivingEmail = value;
                APPData.Instance.ToEmail = value;
                if (!string.IsNullOrWhiteSpace(value))
                    QQMail.Instance.ToEmail = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.ReceivingEmail.ToString(), value.ToString());
                OnPropertyChanged(nameof(ToEmail));
            }
        }

        string _AuthEmail = string.Empty;

        /// <summary>
        /// 服务端登录账号。留空则沿用收件邮箱，即该设备归属的账号。
        /// 服务端开启鉴权后必须配置，否则无法连接。
        /// </summary>
        public string AuthEmail
        {
            get { return string.IsNullOrWhiteSpace(_AuthEmail) ? _ReceivingEmail : _AuthEmail; }
            set
            {
                _AuthEmail = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.AuthEmail.ToString(), value.ToString());
                OnPropertyChanged(nameof(AuthEmail));
            }
        }

        string _AuthPassword = string.Empty;

        /// <summary>
        /// 服务端登录密码。留空则不带令牌，仅在服务端未开启鉴权时可用。
        /// </summary>
        public string AuthPassword
        {
            get { return _AuthPassword; }
            set
            {
                _AuthPassword = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.AuthPassword.ToString(), value.ToString());
                OnPropertyChanged(nameof(AuthPassword));
            }
        }


        public bool IsDay = false;

        bool _IsQXF = true;

        public bool IsQXF
        {
            get { return _IsQXF; }
            set
            {
                _IsQXF = value;
                APPData.Instance.IsQXF = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.IsQXF.ToString(), value.ToString());
                OnPropertyChanged(nameof(IsQXF));
            }
        }
        private ObservableCollection<MyUsers> _ALLUsers = new ObservableCollection<MyUsers>();
        public ObservableCollection<MyUsers> ALLUsers
        {
            get { return _ALLUsers; }
            set
            {
                _ALLUsers = value;
                APPData.Instance.ALLUsers = value;
                OnPropertyChanged(nameof(ALLUsers));
            }
        }
        bool _OpenGPU = true;

        public bool OpenGPU
        {
            get { return _OpenGPU; }
            set
            {
                _OpenGPU = value;
                APPData.Instance.OpenGPU = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.OpenGPU.ToString(), value.ToString());
                OnPropertyChanged(nameof(OpenGPU));
            }
        }

        bool _OpenAUTOSVN = true;

        public bool OpenAUTOSVN
        {
            get { return _OpenAUTOSVN; }
            set
            {
                _OpenAUTOSVN = value;
                APPData.Instance.OpenAUTOSVN = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.OpenAUTOSVN.ToString(), value.ToString());
                if (value)
                {
                    AutoStartManager.SetAutoStart("LiangAUTOSVN", SysSeting.Instance.SVNPath);
                }
                else
                {
                    AutoStartManager.RemoveAutoStart("LiangAUTOSVN");
                }
                OnPropertyChanged(nameof(OpenAUTOSVN));
            }
        }

        bool _IsAccountLogin = false;

        public bool IsAccountLogin
        {
            get { return _IsAccountLogin; }
            set
            {
                _IsAccountLogin = value;
                APPData.Instance.IsAccountLogin = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.IsAccountLogin.ToString(), value.ToString());
                OnPropertyChanged(nameof(IsAccountLogin));
            }
        }

        bool _RandomWaitEnabled = false;

        public bool RandomWaitEnabled
        {
            get { return _RandomWaitEnabled; }
            set
            {
                _RandomWaitEnabled = value;
                APPData.Instance.RandomWaitEnabled = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.RandomWaitEnabled.ToString(), value.ToString());
                OnPropertyChanged(nameof(RandomWaitEnabled));
            }
        }

        bool _复核活跃值 = true;

        /// <summary>
        /// 完成检测是否启用活跃值复核（不足 100 的窗口重新打开任务界面取值，满 100 才关机）
        /// </summary>
        public bool 复核活跃值
        {
            get { return _复核活跃值; }
            set
            {
                _复核活跃值 = value;
                APPData.Instance.复核活跃值 = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.复核活跃值.ToString(), value.ToString());
                OnPropertyChanged(nameof(复核活跃值));
            }
        }

        bool _BackstageClick = false;

        /// <summary>
        /// 后台点击：开启后自动化点击改用 PostMessage 投递到目标窗口，不占用真实鼠标（默认关闭，灰度验证）
        /// </summary>
        public bool BackstageClick
        {
            get { return _BackstageClick; }
            set
            {
                _BackstageClick = value;
                APPData.Instance.BackstageClick = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.BackstageClick.ToString(), value.ToString());
                OnPropertyChanged(nameof(BackstageClick));
            }
        }

        bool _MouseSync = false;

        public bool MouseSync
        {
            get { return _MouseSync; }
            set
            {
                _MouseSync = value;
                OnPropertyChanged(nameof(MouseSync));
            }
        }

        int _MouseSyncDelay = 5;

        public int MouseSyncDelay
        {
            get { return _MouseSyncDelay; }
            set
            {
                _MouseSyncDelay = value;
                APPData.Instance.MouseSyncDelay = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.MouseSyncDelay.ToString(), value.ToString());
                OnPropertyChanged(nameof(MouseSyncDelay));
            }
        }

        private DateTime _NewbieTrialStartDate = DateTime.Now.Date;

        public DateTime NewbieTrialStartDate
        {
            get { return _NewbieTrialStartDate; }
            set
            {
                _NewbieTrialStartDate = value;
                APPData.Instance.NewbieTrialStartDate = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.NewbieTrialStartDate.ToString(), value.ToString("yyyy-MM-dd"));
                OnPropertyChanged(nameof(NewbieTrialStartDate));
            }
        }

        private DateTime _NewbieTrialLastSendDate = DateTime.MinValue;

        public DateTime NewbieTrialLastSendDate
        {
            get { return _NewbieTrialLastSendDate; }
            set
            {
                _NewbieTrialLastSendDate = value;
                APPData.Instance.NewbieTrialLastSendDate = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.NewbieTrialLastSendDate.ToString(), value.ToString("yyyy-MM-dd"));
                OnPropertyChanged(nameof(NewbieTrialLastSendDate));
            }
        }

        private bool _AutoShutdownWhenAllActive = false;

        /// <summary>
        /// 完成检测后所有窗口活跃值满 100 时是否自动关机
        /// </summary>
        public bool AutoShutdownWhenAllActive
        {
            get { return _AutoShutdownWhenAllActive; }
            set
            {
                _AutoShutdownWhenAllActive = value;
                APPData.Instance.AutoShutdownWhenAllActive = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.AutoShutdownWhenAllActive.ToString(), value.ToString());
                OnPropertyChanged(nameof(AutoShutdownWhenAllActive));
            }
        }

        private DateTime timing = DateTime.Now.Date.AddDays(1).AddMinutes(-1);

        public DateTime Timing
        {
            get { return timing; }
            set
            {
                timing = value;
                APPData.Instance.Timing = value;
                OnPropertyChanged(nameof(timing));
            }
        }

        private string _Region = string.Empty;

        public string Region
        {
            get { return _Region; }
            set
            {
                _Region = value;
                APPData.Instance.Region = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.Region.ToString(), value);
                OnPropertyChanged(nameof(_Region));
            }
        }

        bool _GetIS时空 = true;
        public bool GetIS时空
        {
            set
            {
                _GetIS时空 = value;
                APPData.Instance.GetIS时空 = value;
            }
            get
            {
                return _GetIS时空;
            }
        }

        bool _BP分红;
        public bool BP分红
        {
            get
            {
                _BP分红 = DateTime.Today.DayOfWeek == DayOfWeek.Monday;
                return _BP分红;
            }
            set
            {
                _BP分红 = value;
                APPData.Instance.BP分红 = value;
                OnPropertyChanged(nameof(BP分红));
            }
        }

        bool _GJ押镖;
        public bool GJ押镖
        {
            get
            {
                return _GJ押镖;
            }
            set
            {
                _GJ押镖 = value;
                APPData.Instance.GJ押镖 = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.GJ押镖.ToString(), value.ToString());
                OnPropertyChanged(nameof(GJ押镖));
            }
        }

        string _DeepSeekApiKey = string.Empty;
        public string DeepSeekApiKey
        {
            get { return _DeepSeekApiKey; }
            set
            {
                _DeepSeekApiKey = value;
                APPData.Instance.DeepSeekApiKey = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.DeepSeekApiKey.ToString(), value);
                OnPropertyChanged(nameof(DeepSeekApiKey));
            }
        }

        string _DeepSeekBaseUrl = "https://api.deepseek.com";
        public string DeepSeekBaseUrl
        {
            get { return _DeepSeekBaseUrl; }
            set
            {
                _DeepSeekBaseUrl = value;
                APPData.Instance.DeepSeekBaseUrl = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.DeepSeekBaseUrl.ToString(), value);
                OnPropertyChanged(nameof(DeepSeekBaseUrl));
            }
        }

        string _TwoBoxPath = string.Empty;
        public string TwoBoxPath
        {
            get { return _TwoBoxPath; }
            set
            {
                _TwoBoxPath = value;
                APPData.Instance.TwoBoxPath = value;
                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.TwoBoxPath.ToString(), value);
                OnPropertyChanged(nameof(TwoBoxPath));
            }
        }



        #endregion

        ObservableCollection<TaskStatusItem> _角色任务完成状态 = new ObservableCollection<TaskStatusItem>();

        public ObservableCollection<TaskStatusItem> 角色任务完成状态
        {
            get { return _角色任务完成状态; }
            set
            {
                _角色任务完成状态 = value;
                APPData.Instance.角色任务完成状态 = value;
                OnPropertyChanged(nameof(角色任务完成状态));
            }
        }

        TaskStatusItem _duizhang = null;

        public TaskStatusItem duizhang
        {
            get { return _duizhang; }
            set
            {
                _duizhang = value;
                APPData.Instance.duizhang = value;
                OnPropertyChanged(nameof(_duizhang));
            }
        }

        bool _startbtnIsEnabled = true;

        public bool startbtnIsEnabled
        {
            get { return _startbtnIsEnabled; }
            set
            {
                _startbtnIsEnabled = value;
                APPData.Instance.startbtnIsEnabled = value;
                OnPropertyChanged(nameof(startbtnIsEnabled));
            }
        }
        private bool _ThreeReplicaTwoComplete;

        public bool ThreeReplicaTwoComplete
        {
            get { return _ThreeReplicaTwoComplete; }
            set
            {
                _ThreeReplicaTwoComplete = value;

                this.liangConfigIni.Save(IniType.SysParam, EmSysParam.ThreeReplicaTwoComplete.ToString(), value.ToString());

                OnPropertyChanged(nameof(ThreeReplicaTwoComplete));
            }
        }



        #region 定时执行方法



        private ObservableCollection<OneTimeActionInfo> allTasks;
        /// <summary>
        /// 定时执行方法
        /// </summary>
        public ObservableCollection<OneTimeActionInfo> AllTasks
        {
            get { return allTasks; }
            set
            {
                allTasks = value;
                APPData.Instance.AllTasks = value;
                OnPropertyChanged(nameof(AllTasks));
            }
        }

        #endregion

        #region 执行任务
        private TaskQueue _CurrTaskQueueName = new TaskQueue();
        public TaskQueue CurrTaskQueueName
        {
            get
            {
                VerificationTaskQueueAction(_CurrTaskQueueName);
                return _CurrTaskQueueName;
            }
            set
            {
                _CurrTaskQueueName = value;
                APPData.Instance.CurrTaskQueueName = value;
                CurrTaskQueueNameChange?.Invoke(value?.Name.ToString());
                VerificationTaskQueueAction(_CurrTaskQueueName);
                OnPropertyChanged(nameof(CurrTaskQueueName));
            }
        }


        private int _SelectAddTaskQueueName = 0;
        public int SelectAddTaskQueueName
        {
            get { return _SelectAddTaskQueueName; }
            set
            {
                _SelectAddTaskQueueName = value;
                APPData.Instance.SelectAddTaskQueueName = value;
                OnPropertyChanged(nameof(SelectAddTaskQueueName));
            }
        }

        private ObservableCollection<string> _AllTaskQueueName { get; set; } = new ObservableCollection<string>(Enum.GetNames(typeof(EmTaskQueue)).ToList());

        public ObservableCollection<string> AllTaskQueueName
        {
            get
            {
                return _AllTaskQueueName;
            }
            set
            {
                _AllTaskQueueName = value;
                APPData.Instance.AllTaskQueueName = value;
                OnPropertyChanged(nameof(AllTaskQueueName));
            }
        }


        private ObservableCollection<TaskQueue> _AllTaskQueue { get; set; } = new ObservableCollection<TaskQueue>();

        private readonly List<EmTaskQueue> _shuffleTasks = new List<EmTaskQueue>
        {
            EmTaskQueue.帮派签到,
            EmTaskQueue.秘境降妖,
            EmTaskQueue.出售商品,
            EmTaskQueue.回家烹饪,
            EmTaskQueue.宠物寿命,
            EmTaskQueue.商品摆摊,
            EmTaskQueue.师门,
            EmTaskQueue.三界奇缘,
            EmTaskQueue.趣闻鉴赏,
        };

        public ObservableCollection<TaskQueue> AllTaskQueue
        {
            get
            {
                return _AllTaskQueue;
            }
            set
            {
                if (value != null)
                {
                    value = ShuffleTasks(value);
                }
                _AllTaskQueue = value;
                APPData.Instance.AllTaskQueue = value;
                OnPropertyChanged(nameof(AllTaskQueue));
            }
        }

        private ObservableCollection<TaskQueue> ShuffleTasks(ObservableCollection<TaskQueue> tasks)
        {
            if (tasks == null || tasks.Count == 0)
                return tasks;

            // 记录已出现过的任务类型（只保留第一个出现的位置）
            HashSet<EmTaskQueue> seenTasks = new HashSet<EmTaskQueue>();
            List<int> targetIndices = new List<int>();
            List<TaskQueue> targetTasks = new List<TaskQueue>();

            for (int i = 0; i < tasks.Count; i++)
            {
                if (_shuffleTasks.Contains(tasks[i].Name) && !seenTasks.Contains(tasks[i].Name))
                {
                    seenTasks.Add(tasks[i].Name);
                    targetIndices.Add(i);
                    targetTasks.Add(tasks[i]);
                }
            }

            if (targetTasks.Count < 2)
                return tasks;

            Random random = new Random();
            List<TaskQueue> shuffledTasks = new List<TaskQueue>(targetTasks);
            for (int i = shuffledTasks.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                var temp = shuffledTasks[i];
                shuffledTasks[i] = shuffledTasks[j];
                shuffledTasks[j] = temp;
            }

            // 确保"回家烹饪"之后必须是"商品摆摊"
            int 回家烹饪Index = -1;
            int 商品摆摊Index = -1;

            for (int i = 0; i < shuffledTasks.Count; i++)
            {
                if (shuffledTasks[i].Name == EmTaskQueue.回家烹饪)
                    回家烹饪Index = i;
                if (shuffledTasks[i].Name == EmTaskQueue.商品摆摊)
                    商品摆摊Index = i;
            }

            if (回家烹饪Index != -1 && 商品摆摊Index != -1 && 回家烹饪Index > 商品摆摊Index)
            {
                // 交换两者的位置，确保商品摆摊在回家烹饪之后
                var temp = shuffledTasks[回家烹饪Index];
                shuffledTasks[回家烹饪Index] = shuffledTasks[商品摆摊Index];
                shuffledTasks[商品摆摊Index] = temp;
            }

            ObservableCollection<TaskQueue> result = new ObservableCollection<TaskQueue>(tasks);
            for (int i = 0; i < targetIndices.Count; i++)
            {
                result[targetIndices[i]] = shuffledTasks[i];
            }

            return result;
        }

        /// <summary>
        /// 得到第一个执行
        /// </summary>
        /// <returns></returns>
        public (bool, TaskQueue) GetQueue()
        {
            TaskQueue task = null;
            if (AllTaskQueue.Count != 0)
            {
                task = AllTaskQueue[0];
                Application.Current.Dispatcher.Invoke(() =>
                {
                    AllTaskQueue.Remove(task);
                });

                return (true, task);
            }
            else
                return (false, task);
        }
        /// <summary>
        ///  得到第一个执行,且不移除
        /// </summary>
        /// <returns></returns>
        public (bool, TaskQueue) GetQueuePeek()
        {
            TaskQueue task = null;
            if (AllTaskQueue.Count != 0)
            {
                task = AllTaskQueue[0];
                return (true, task);
            }
            else
                return (false, task);
        }

        /// <summary>
        /// 添加在最后
        /// </summary>
        /// <param name="task"></param>
        public void AddQueue(TaskQueue task)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                AllTaskQueue.Add(task);  // 同时更新ObservableCollection
            });
        }
        /// <summary>
        /// 校验是否存在指定执行后添加
        /// </summary>
        /// <param name="task"></param>
        public void AddQueueVerification(TaskQueue task)
        {
            if (!ContainsTask(task.Name.ToString()).exist)
                Application.Current.Dispatcher.Invoke(() =>
                {
                    AllTaskQueue.Add(task);
                });
        }

        public void ClearQueue()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                AllTaskQueue.Clear();  // 同时更新ObservableCollection
            });
        }

        /// <summary>
        /// 1. 置顶添加 - 添加到队列和列表的最前面
        /// </summary>
        /// <param name="task"></param>
        public void AddToTop(TaskQueue task)
        {
            if (task == null) return;

            Application.Current.Dispatcher.Invoke(() =>
            {
                AllTaskQueue.Insert(0, task);
            });
        }
        /// <summary>
        /// 1. 置顶添加 - 添加到队列和列表的最前面
        /// 2.校验是否存在指定执行后添加
        /// </summary>
        /// <param name="task"></param>
        public void AddToTopVerification(TaskQueue task)
        {
            var Taskres = GetQueuePeek();

            if (task == null || task.Name == 0 || !Taskres.Item1) return;
            if (Taskres.Item2.Name != task.Name)
            {
                AddToTop(task);
            }
        }
        /// <summary>
        /// 1.在指定位置插入到队列
        /// </summary>
        /// <param name="index"></param>
        /// <param name="task"></param>
        public void AddToQueueAt(int index, TaskQueue task)
        {
            if (task == null) return;
            Application.Current.Dispatcher.Invoke(() =>
            {
                AllTaskQueue.Insert(index, task);
            });
        }
        /// <summary>
        /// 1.在指定位置插入到队列
        /// 2.校验是否存在指定执行后添加
        /// </summary>
        /// <param name="index"></param>
        /// <param name="task"></param>
        public void AddToQueueAtVerification(int index, TaskQueue task)
        {
            if (task == null) return;

            if (!ContainsTask(task.Name.ToString()).exist)
            {
                if (index <= 0)
                {
                    index = 0;
                    var Taskres = GetQueuePeek();
                    if (Taskres.Item2.Name == task.Name)
                        return;
                }

                Application.Current.Dispatcher.Invoke(() =>
                {
                    AllTaskQueue.Insert(index, task);
                });
            }
        }

        public void RemoveToQueueAt(int index)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                AllTaskQueue.RemoveAt(index);
            });
            // 更新UI列表

        }

        /// <summary>
        /// 是否存在指定 执行
        /// </summary>
        public (bool exist, int index) ContainsTask(string task)
        {
            if (string.IsNullOrEmpty(task) || AllTaskQueue == null)
            {
                return (false, -1);
            }

            // 查找第一个匹配项及其索引
            var match = AllTaskQueue
                .Select((item, index) => new { Item = item, Index = index })
                .FirstOrDefault(x => x.Item != null &&
                                   !string.IsNullOrEmpty(x.Item.Name.ToString()) &&
                                   x.Item.Name.ToString().Contains(task));

            if (match == null)
            {
                return (false, -1);
            }

            return (true, match.Index);
        }

        public (bool exist, int index) ContainsTask(Guid task)
        {
            if (AllTaskQueue == null)
            {
                return (false, -1);
            }

            // 查找第一个匹配项及其索引
            var match = AllTaskQueue
                .Select((item, index) => new { Item = item, Index = index })
                .FirstOrDefault(x => x.Item != null && x.Item.Id == task);

            if (match == null)
            {
                return (false, -1);
            }

            return (true, match.Index);
        }

        public EmTaskQueue StringToEmTaskQueue(string taskName)
        {
            var emTaskQueue = EmTaskQueue.None;

            if (string.IsNullOrWhiteSpace(taskName))
                return emTaskQueue;

            // 首先尝试直接解析
            Enum.TryParse<EmTaskQueue>(taskName, true, out emTaskQueue);

            // 可以添加一些特殊的映射处理
            // 例如，如果字符串是中文，但枚举名是英文的情况
            // switch (taskName)
            // {
            //     case "开启": return EmTaskQueue.Start;
            //     case "选区": return EmTaskQueue.SelectRegion;
            //     // 添加更多映射...
            //     default: return EmTaskQueue.None;
            // }
            if (emTaskQueue == 0)
            {
                throw new Exception($"{taskName}字符串不在枚举中");
            }
            return emTaskQueue;
        }

        public bool VerificationTaskQueueAction(TaskQueue task)
        {
            if (task == null)
            {
                return false;
            }

            task.TaskQueueAction = null;

            task.TaskQueueAction += () =>
            {
                task.Executed = true;
            };

            switch (task.Name)
            {
                case EmTaskQueue.None:
                    break;
                case EmTaskQueue.开启:
                    task.TaskQueueAction += 开启;
                    break;
                case EmTaskQueue.轻享补全:
                    task.TaskQueueAction += 轻享补全; break;
                case EmTaskQueue.选区:
                    task.TaskQueueAction += 选区; break;
                case EmTaskQueue.登陆:
                    task.TaskQueueAction += 登陆; break;
                case EmTaskQueue.福利:
                    task.TaskQueueAction += 福利; break;
                case EmTaskQueue.检测提醒:
                    task.TaskQueueAction += 检测提醒; break;
                case EmTaskQueue.退出队伍:
                    task.TaskQueueAction += 退出队伍; break;
                case EmTaskQueue.邀请入队:
                    task.TaskQueueAction += 邀请入队; break;
                case EmTaskQueue.帮派签到:
                    task.TaskQueueAction += 帮派签到; break;
                case EmTaskQueue.秘境降妖:
                    task.TaskQueueAction += 秘境降妖; break;
                case EmTaskQueue.三副本:
                    task.TaskQueueAction += 三副本; break;
                case EmTaskQueue.三副本2:
                    task.TaskQueueAction += 三副本2; break;
                case EmTaskQueue.出售商品:
                    task.TaskQueueAction += 出售商品; break;
                case EmTaskQueue.回家烹饪:
                    task.TaskQueueAction += 回家烹饪; break;
                case EmTaskQueue.宠物寿命:
                    task.TaskQueueAction += 宠物寿命; break;
                case EmTaskQueue.商品摆摊:
                    task.TaskQueueAction += 商品摆摊; break;
                case EmTaskQueue.师门:
                    task.TaskQueueAction += 师门; break;
                case EmTaskQueue.三界奇缘:
                    task.TaskQueueAction += 三界奇缘; break;
                case EmTaskQueue.领取挂机:
                    task.TaskQueueAction += 领取挂机; break;
                case EmTaskQueue.捉鬼:
                    task.TaskQueueAction += 捉鬼; break;
                case EmTaskQueue.科举考试:
                    task.TaskQueueAction += 科举考试; break;
                case EmTaskQueue.趣闻鉴赏:
                    task.TaskQueueAction += 趣闻鉴赏; break;
                case EmTaskQueue.押镖:
                    task.TaskQueueAction += 押镖; break;
                case EmTaskQueue.宝图任务:
                    task.TaskQueueAction += 宝图任务; break;
                case EmTaskQueue.使用宝图:
                    task.TaskQueueAction += 使用宝图; break;
                case EmTaskQueue.领取活动:
                    task.TaskQueueAction += 领取活动; break;
                case EmTaskQueue.活动校验:
                    task.TaskQueueAction += 活动校验; break;
                case EmTaskQueue.第二轮:
                    task.TaskQueueAction += 第二轮; break;
                case EmTaskQueue.帮派任务:
                    task.TaskQueueAction += 帮派任务; break;
                case EmTaskQueue.补充血蓝:
                    task.TaskQueueAction += 补充血蓝; break;
                case EmTaskQueue.召唤灵乐园:
                    task.TaskQueueAction += 召唤灵乐园; break;
                case EmTaskQueue.勇闯迷魂塔:
                    task.TaskQueueAction += 勇闯迷魂塔; break;
                case EmTaskQueue.风云竞技场:
                    task.TaskQueueAction += 风云竞技场; break;
                case EmTaskQueue.门派争霸:
                    task.TaskQueueAction += 门派争霸; break;
                case EmTaskQueue.决战华山:
                    task.TaskQueueAction += 决战华山; break;
                case EmTaskQueue.百草谷:
                    task.TaskQueueAction += 百草谷; break;
                case EmTaskQueue.完成检测:
                    task.TaskQueueAction += 完成检测; break;
                case EmTaskQueue.环装换装:
                    task.TaskQueueAction += 环装换装; break;
                case EmTaskQueue.新手试炼:
                    task.TaskQueueAction += 新手试炼; break;
                default:
                    break;
            }



            return true;

        }

        #endregion

        public bool LoadCurrSetting()
        {
            var json = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.AllTaskQueue.ToString()).value;
            if (!string.IsNullOrEmpty(json))
            {
                AllTaskQueue = JsonConvert.DeserializeObject<ObservableCollection<TaskQueue>>(json);

                return true;
            }

            return false;
        }

        public void ReadSetting()
        {

            OpenGPU = liangConfigIni.ReadSingleToBool(IniType.SysParam, EmSysParam.OpenGPU.ToString()).value;

            OpenAUTOSVN = liangConfigIni.ReadSingleToBool(IniType.SysParam, EmSysParam.OpenAUTOSVN.ToString()).value;

            IsQXF = liangConfigIni.ReadSingleToBool(IniType.SysParam, EmSysParam.IsQXF.ToString()).value;

            //GetIS时空 = liangConfigIni.ReadSingleToBool(IniType.SysParam, EmSysParam.GetIS时空.ToString()).value;

            Region = liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.Region.ToString()).value;

            GJ押镖 = liangConfigIni.ReadSingleToBool(IniType.SysParam, EmSysParam.GJ押镖.ToString()).value;

            ThreeReplicaTwoComplete = liangConfigIni.ReadSingleToBool(IniType.SysParam, EmSysParam.ThreeReplicaTwoComplete.ToString()).value;

            string json = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.ALLUsers.ToString()).value;

            if (!string.IsNullOrEmpty(json))
                ALLUsers = JsonConvert.DeserializeObject<ObservableCollection<MyUsers>>(json);


            AutoRepair = this.liangConfigIni.ReadSingleToBool(IniType.SysParam, EmSysParam.AutoRepair.ToString()).value;

            IsAccountLogin = this.liangConfigIni.ReadSingleToBool(IniType.SysParam, EmSysParam.IsAccountLogin.ToString()).value;

            RandomWaitEnabled = this.liangConfigIni.ReadSingleToBool(IniType.SysParam, EmSysParam.RandomWaitEnabled.ToString()).value;

            // 后台点击：未配置过时默认关闭（灰度验证）
            var backstageClickVal = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.BackstageClick.ToString()).value;
            if (string.IsNullOrWhiteSpace(backstageClickVal))
                BackstageClick = false;
            else
                BackstageClick = backstageClickVal == "1" || (bool.TryParse(backstageClickVal, out bool 后台开关) && 后台开关);

            // 活跃值复核：未配置过时默认开启
            var 复核活跃值Val = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.复核活跃值.ToString()).value;
            if (string.IsNullOrWhiteSpace(复核活跃值Val))
                复核活跃值 = true;
            else
                复核活跃值 = 复核活跃值Val == "1" || (bool.TryParse(复核活跃值Val, out bool 复核开关) && 复核开关);

            var mouseSyncDelayVal = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.MouseSyncDelay.ToString()).value;
            if (int.TryParse(mouseSyncDelayVal, out int delay))
                MouseSyncDelay = delay;

            var newbieTrialStartDateVal = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.NewbieTrialStartDate.ToString()).value;
            if (DateTime.TryParse(newbieTrialStartDateVal, out DateTime date))
                NewbieTrialStartDate = date;

            var newbieTrialLastSendDateVal = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.NewbieTrialLastSendDate.ToString()).value;
            if (DateTime.TryParse(newbieTrialLastSendDateVal, out DateTime lastDate))
                NewbieTrialLastSendDate = lastDate;

            // 满活跃自动关机：默认关闭（未配置过时不关机），需在设置里手动勾选才启用
            var autoShutdownVal = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.AutoShutdownWhenAllActive.ToString()).value;
            if (string.IsNullOrWhiteSpace(autoShutdownVal))
                AutoShutdownWhenAllActive = false;
            else
                AutoShutdownWhenAllActive = autoShutdownVal == "1" || (bool.TryParse(autoShutdownVal, out bool autoShutdown) && autoShutdown);

            fromEmail = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.SendEmail.ToString()).value;

            ToEmail = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.ReceivingEmail.ToString()).value;

            fromEmailKey = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.SendEmailKey.ToString()).value;

            // 服务端鉴权凭据：账号留空时沿用收件邮箱
            AuthEmail = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.AuthEmail.ToString()).value;
            AuthPassword = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.AuthPassword.ToString()).value;

            DeepSeekApiKey = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.DeepSeekApiKey.ToString()).value;

            DeepSeekBaseUrl = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.DeepSeekBaseUrl.ToString()).value;

            TwoBoxPath = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.TwoBoxPath.ToString()).value;

            bool isMonday = DateTime.Today.DayOfWeek == DayOfWeek.Monday;

            json = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.CurrSetting.ToString()).value;

            DateTime LastTime = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.LastTime.ToString()).value.ToDateTime();

            if (LastTime.Date == DateTime.Now.Date && LastTime.Hour > 1)
            {
                json = this.liangConfigIni.ReadSingle(IniType.SysParam, EmSysParam.TempAllTaskQueue.ToString()).value;
                if (!string.IsNullOrEmpty(json))
                {
                    IsDay = false;
                    AllTaskQueue = JsonConvert.DeserializeObject<ObservableCollection<TaskQueue>>(json);
                }
            }
            else
            {
                IsDay = true;

                // 增加项目后记得改CurrSettingSum
                if (LoadCurrSetting())
                {
                    isMonday = DateTime.Today.DayOfWeek == DayOfWeek.Saturday;
                    VerificationExecution(isMonday, "师门", "三界奇缘");
                    VerificationExecution(isMonday, "补充血蓝");
                    VerificationExecution(true, "押镖", "押镖");
                    VerificationExecution(!isMonday, "三副本", "三副本2");
                    VerificationExecution(!isMonday, "科举考试", "押镖");

                    #region 老的设置

                    ///// 捉鬼0
                    //CurrSetting.Add(true);
                    ///// 三副本1
                    //CurrSetting.Add(DateTime.Now.DayOfWeek != DayOfWeek.Saturday);
                    ///// 师门2
                    //CurrSetting.Add(true);
                    ///// 宝图任务3
                    //CurrSetting.Add(true);
                    ///// 秘境降妖4
                    //CurrSetting.Add(true);
                    ///// 押镖5
                    //CurrSetting.Add(true);
                    ///// 使用宝图6
                    //CurrSetting.Add(true);
                    ///// 帮派任务7
                    //CurrSetting.Add(false);
                    ///// 三界奇缘8
                    //CurrSetting.Add(true);
                    ///// 科举考试9
                    //CurrSetting.Add(true);
                    ///// 趣味鉴赏10
                    //CurrSetting.Add(true);
                    ///// 邀请入队11
                    //CurrSetting.Add(true);
                    ///// 帮派签到12
                    //CurrSetting.Add(true);
                    ///// 领取活动13
                    //CurrSetting.Add(true);
                    ///// 领取挂机14
                    //CurrSetting.Add(true);
                    ///// 出售商品15
                    //CurrSetting.Add(true);
                    ///// 商品摆摊16
                    //CurrSetting.Add(true);
                    ///// 回家烹饪17
                    //CurrSetting.Add(true);
                    ///// 脱离队伍18
                    //CurrSetting.Add(true);

                    ///// 高级押镖19
                    //CurrSetting.Add(true);

                    ///// 帮派分红20
                    //CurrSetting.Add(isMonday);

                    ///// 活动校验 21 
                    //CurrSetting.Add(true);
                    ///// 选区 22
                    //CurrSetting.Add(true);

                    ///// 第二次邀请入队 23
                    //CurrSetting.Add(false);

                    ///// 门派争霸 24
                    //CurrSetting.Add(isMonday);

                    ///// 帮派百草谷 25
                    ////CurrSetting.Add(DateTime.Today.DayOfWeek == DayOfWeek.Tuesday || DateTime.Today.DayOfWeek == DayOfWeek.Thursday);
                    //CurrSetting.Add(false);

                    ///// 召唤灵乐园 26
                    //CurrSetting.Add(DateTime.Today.DayOfWeek == DayOfWeek.Wednesday);

                    ///// 风云竞技场 27
                    //CurrSetting.Add(DateTime.Today.DayOfWeek == (DayOfWeek)1 || DateTime.Today.DayOfWeek == (DayOfWeek)3);
                    ///// 勇闯迷魂塔 28
                    //CurrSetting.Add(DateTime.Today.DayOfWeek == DayOfWeek.Friday);
                    ///// 决战华山 29
                    //CurrSetting.Add(DateTime.Today.DayOfWeek == (DayOfWeek)6);
                    ///// 第二轮 30
                    //CurrSetting.Add(true);
                    ///// 脱离队伍 31
                    //CurrSetting.Add(false);
                    ///// 二次摆摊 32
                    //CurrSetting.Add(true);
                    ///// 登陆 33
                    //CurrSetting.Add(true);
                    ///// 福利 34
                    //CurrSetting.Add(true);
                    ///// 检测提醒 35
                    //CurrSetting.Add(true);
                    ///// 开启全部模拟器 36
                    //CurrSetting.Add(true);
                    ///// 补充血蓝 37
                    //CurrSetting.Add(DateTime.Today.DayOfWeek == (DayOfWeek)6);
                    ///// 邀请入队 38
                    //CurrSetting.Add(true);
                    ///// 三副本2 39
                    //CurrSetting.Add(true);
                    ///// 40 宠物寿命
                    //CurrSetting.Add(true);

                    #endregion

                    string path = AppDomain.CurrentDomain.BaseDirectory + "pic/T1";

                    // 获取所有文件
                    string[] files = Directory.GetFiles(path);

                    foreach (string file in files)
                    {
                        File.Delete(file);
                    }
                }
                /// 三副本1
                //CurrSetting[1] = (DateTime.Now.DayOfWeek != DayOfWeek.Saturday);
                //CurrSetting[2] = (DateTime.Now.DayOfWeek == DayOfWeek.Saturday);
            }

            VerificationExecution(IsQXF, EmTaskQueue.轻享补全.ToString(), EmTaskQueue.福利.ToString());

            var res = ContainsTask(EmTaskQueue.完成检测.ToString());

            if (res.exist)
                RemoveToQueueAt(res.index);

            AddQueueVerification(new TaskQueue() { Name = EmTaskQueue.完成检测 });


            #region 老的设置

            //CurrSetting[20] = isMonday;
            ////CurrSetting[24] = isMonday;
            /////// 召唤灵乐园 26
            ////CurrSetting[26] = (DateTime.Today.DayOfWeek == DayOfWeek.Wednesday);
            /////// 风云竞技场 27
            ////CurrSetting[27] = (DateTime.Today.DayOfWeek == (DayOfWeek)1 || DateTime.Today.DayOfWeek == (DayOfWeek)3);
            /////// 勇闯迷魂塔 28
            ////CurrSetting[28] = (DateTime.Today.DayOfWeek == DayOfWeek.Friday);
            /////// 决战华山 29
            ////CurrSetting[29] = (DateTime.Today.DayOfWeek == (DayOfWeek)6);

            //CurrSetting[24] = false;
            ///// 召唤灵乐园 26
            //CurrSetting[26] = false;
            ///// 风云竞技场 27
            //CurrSetting[27] = false;
            ///// 勇闯迷魂塔 28
            //CurrSetting[28] = false;
            ///// 决战华山 29
            //CurrSetting[29] = false;


            //CurrSetting[37] = (DateTime.Today.DayOfWeek == (DayOfWeek)6);
            #endregion



        }
        /// <summary>
        /// 检查添加执行
        /// </summary>
        /// <param name="canExecution">是否可以添加执行bool</param>
        /// <param name="QueueName">执行名称</param>
        /// <param name="VerificationName">1.默认为空  添加在最后2.不为空要确保执行列表中已存在，否则QueueName添加失败</param>
        private void VerificationExecution(bool canExecution, string QueueName, string VerificationName = "")
        {
            if (canExecution)
            {
                if (!ContainsTask(QueueName).exist)
                {
                    if (string.IsNullOrEmpty(VerificationName))
                    {
                        AddQueueVerification(new TaskQueue { Name = StringToEmTaskQueue(QueueName) });
                    }
                    else
                    {
                        var res = ContainsTask(VerificationName);
                        if (res.exist)
                            AddToQueueAtVerification(res.index, new TaskQueue { Name = StringToEmTaskQueue(QueueName) });
                    }
                }
            }
            else
            {
                var res = ContainsTask(QueueName);
                if (res.exist)
                    RemoveToQueueAt(res.index);
            }
        }
        public void SaveCurrSetting()
        {
            // 创建JSON序列化设置
            var settings = new JsonSerializerSettings
            {
                // 忽略空值
                NullValueHandling = NullValueHandling.Include,
                // 设置ContractResolver，但最简单的方法是使用[JsonIgnore]特性
            };

            string json = JsonConvert.SerializeObject(AllTaskQueue, settings);

            this.liangConfigIni.Save(IniType.SysParam, EmSysParam.AllTaskQueue.ToString(), json);
        }


        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

}
