using Liang.Common.Min;
using Liang.Common.Win;
using Liang.Model;
using Newtonsoft.Json;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace Liang.MasterControl
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        private AdvertisingServiceHelper _advertisingService;
        private static string _userEmail = "admin@example.com";

        /// <summary>
        /// 客户端状态上报超过该时间即判定离线（客户端每 60 秒上报一次，3 分钟足以容错）
        /// </summary>
        private static readonly TimeSpan _离线判定阈值 = TimeSpan.FromMinutes(3);

        // 防抖定时器
        private System.Threading.Timer _debounceTimer;
        private System.Threading.Timer _headPicUpdateTimer;

        // 截图操作标志
        private bool _isGettingScreenshot = false;

        public event PropertyChangedEventHandler PropertyChanged;

        private ObservableCollection<DeviceInfo> _devices;
        public ObservableCollection<DeviceInfo> Devices
        {
            get { return _devices; }
            set
            {
                _devices = value;
                OnPropertyChanged("Devices");
            }
        }

        private DeviceInfo _selectedDevice;
        public DeviceInfo SelectedDevice
        {
            get { return _selectedDevice; }
            set
            {
                _selectedDevice = value;
                OnPropertyChanged("SelectedDevice");
            }
        }

        // 聊天消息类
        public class ChatMessage
        {
            public string Sender { get; set; } = "";
            public string Message { get; set; } = "";
            public string Time { get; set; } = "";
            public string FormattedMessage { get; set; } = "";
        }

        private ObservableCollection<ChatMessage> _chatMessages = new ObservableCollection<ChatMessage>();
        public ObservableCollection<ChatMessage> ChatMessages
        {
            get { return _chatMessages; }
            set
            {
                _chatMessages = value;
                OnPropertyChanged("ChatMessages");
            }
        }

        /// <summary>
        /// 格式化JSON字符串
        /// </summary>
        private string FormatJson(string json)
        {
            try
            {
                var jsonElement = System.Text.Json.JsonSerializer.Deserialize<dynamic>(json);
                return System.Text.Json.JsonSerializer.Serialize(jsonElement,
                    new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            }
            catch (Exception)
            {
                return json;
            }

        }


        public MainWindow()
        {
            InitializeComponent();
            InitializeAdvertisingService();
            DataContext = this;
        }

        private async void InitializeAdvertisingService()
        {
            // 鉴权凭据来自同目录的 MasterControl.auth.json（可选）：
            // { "email": "账号邮箱", "password": "登录密码" }
            // 文件不存在时按未配置处理，仅能在服务端未开启鉴权时使用。
            var (认证邮箱, 认证密码) = 读取服务端凭据();
            if (!string.IsNullOrWhiteSpace(认证邮箱))
                _userEmail = 认证邮箱;

            _advertisingService = new AdvertisingServiceHelper(_userEmail, 认证密码);

            // 订阅SignalR事件
            _advertisingService.MessageReceived += OnMessageReceived;
            _advertisingService.SystemMessageReceived += OnSystemMessageReceived;
            _advertisingService.PrivateMessageReceived += OnPrivateMessageReceived;
            _advertisingService.ConnectionClosed += OnConnectionClosed;
            _advertisingService.ConnectionReconnected += OnConnectionReconnected;

            // 连接到SignalR
            await _advertisingService.ConnectAsync();

            // 加入群组
            await _advertisingService.JoinGroupAsync("MasterControl", _userEmail);

            // 加载设备数据
            await LoadDevices();

            // 初始化头像更新定时器
            InitializeHeadPicUpdateTimer();
        }

        /// <summary>
        /// 读取服务端登录凭据。优先使用同目录 MasterControl.auth.json，
        /// 内容形如 { "email": "账号邮箱", "password": "登录密码" }。
        /// 文件不存在或读取失败时返回空，表示不携带令牌。
        /// </summary>
        private static (string? 邮箱, string? 密码) 读取服务端凭据()
        {
            try
            {
                string 路径 = System.IO.Path.Combine(AppContext.BaseDirectory, "MasterControl.auth.json");
                if (!File.Exists(路径))
                    return (null, null);

                var 配置 = JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(路径));
                if (配置 == null)
                    return (null, null);

                配置.TryGetValue("email", out string? 邮箱);
                配置.TryGetValue("password", out string? 密码);
                return (邮箱, 密码);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"读取服务端凭据失败：{ex.Message}");
                return (null, null);
            }
        }

        private async Task LoadDevices()        {
            try
            {
                // 保存现有的截图信息
                var existingScreenshots = new Dictionary<int, string>();
                if (Devices != null)
                {
                    foreach (var device in Devices)
                    {
                        if (device.Client != null && !string.IsNullOrEmpty(device.Screenshot))
                        {
                            existingScreenshots[device.Client.Id] = device.Screenshot;
                        }
                    }
                }

                // 先获取用户信息以获取userId
                var users = await _advertisingService.GetUsersAsync(_userEmail);
                if (users == null || users.Count == 0)
                {
                    return;
                }
                int userId = users[0].Id;

                // 通过API获取指定用户的客户端
                var clients = await _advertisingService.GetClientsAsync(userId);

                // 获取客户端状态
                var clientStatuses = await _advertisingService.GetClientStatusesAsync(userId);

                // 获取任务状态
                var taskStatuses = await _advertisingService.GetTaskStatusesAsync(userId);

                // 将客户端数据转换为DeviceInfo
                var deviceInfos = new List<DeviceInfo>();

                foreach (var client in clients)
                {
                    var deviceInfo = new DeviceInfo
                    {
                        Client = client,
                        DeviceKey = client.ClientId,
                        StatusText = client.IsActive ? "在线" : "离线",
                        StatusColor = client.IsActive ? Brushes.Green : Brushes.Red,
                        DeviceName = client.ClientName,
                        IPAddress = "未知",
                        LastOnline = client.UpdatedAt.ToString("HH:mm:ss")
                    };

                    // 恢复截图信息
                    if (existingScreenshots.ContainsKey(client.Id))
                    {
                        deviceInfo.Screenshot = existingScreenshots[client.Id];
                    }

                    // 查找对应的客户端状态
                    var clientStatus = clientStatuses.FirstOrDefault(cs => cs.ClientId == client.Id);
                    if (clientStatus != null)
                    {
                        deviceInfo.ClientStatus = clientStatus;
                        deviceInfo.GameRegion = clientStatus.GameRegion;
                        deviceInfo.IsLuxuryClothing = clientStatus.IsLuxuryClothing;
                        deviceInfo.CurrentTask = clientStatus.CurrentTask;
                        deviceInfo.Status = clientStatus.Status;
                        deviceInfo.LastOnline = clientStatus.UploadedAt.ToString("HH:mm:ss");

                        // 获取该客户端的任务状态
                        var clientTaskStatuses = taskStatuses.Where(ts => ts.ClientId == client.Id && ts.Handle != null).ToList();
                        deviceInfo.TaskStatusList = new ObservableCollection<Liang.Model.TaskStatus>(clientTaskStatuses);
                        deviceInfo.AllTaskQueue = JsonConvert.DeserializeObject<ObservableCollection<TaskQueue>>(clientStatus.Screenshot);
                    }

                    if (client.IsActive && clientStatus != null)
                    {
                        TimeSpan timeDiff = DateTime.Now - clientStatus.UploadedAt;

                        if (timeDiff > _离线判定阈值)
                        {
                            deviceInfo.StatusText = "离线";
                            deviceInfo.StatusColor = Brushes.Red;
                        }

                    }

                    if (!client.IsActive && clientStatus != null)
                    {
                        deviceInfo.Status = 3;
                    }

                    deviceInfos.Add(deviceInfo);
                }

                // 按DeviceName排序
                deviceInfos = deviceInfos.OrderBy(d => d.DeviceName).ToList();

                // 转换为ObservableCollection
                Devices = new ObservableCollection<DeviceInfo>(deviceInfos);

                // 保持之前选中的设备
                if (Devices.Count > 0)
                {
                    if (SelectedDevice != null && SelectedDevice.Client != null)
                    {
                        // 尝试找到之前选中的设备
                        var previouslySelectedDevice = Devices.FirstOrDefault(d => d.Client.Id == SelectedDevice.Client.Id);
                        if (previouslySelectedDevice != null)
                        {
                            previouslySelectedDevice.IsSelected = true;
                            SelectedDevice = previouslySelectedDevice;
                        }
                        else
                        {
                            // 如果之前选中的设备不存在，默认选中第一个设备
                            Devices[0].IsSelected = true;
                            SelectedDevice = Devices[0];
                        }
                    }
                    else
                    {
                        // 默认选中第一个设备
                        Devices[0].IsSelected = true;
                        SelectedDevice = Devices[0];
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"加载设备数据失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // SignalR事件处理
        private void OnMessageReceived(string user, string message)
        {
            Dispatcher.Invoke(async () =>
            {
                // 处理接收到的消息
                Console.WriteLine($"收到消息来自 {user}: {message}");

                // 格式化消息
                string formattedMessage = FormatJson(message);

                // 创建聊天消息
                var chatMessage = new ChatMessage
                {
                    Sender = user,
                    Message = message,
                    FormattedMessage = formattedMessage,
                    Time = DateTime.Now.ToString("HH:mm:ss")
                };

                // 添加消息到列表
                ChatMessages.Add(chatMessage);

                // 限制消息数量为100条
                if (ChatMessages.Count > 100)
                {
                    ChatMessages.RemoveAt(0);
                }

                // 自动滚动到底部
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    ChatScrollViewer.ScrollToBottom();
                }), System.Windows.Threading.DispatcherPriority.Render);

                // 尝试解析消息为ClientStatus
                try
                {
                    var clientStatus = System.Text.Json.JsonSerializer.Deserialize<ClientStatus>(message);
                    if (clientStatus != null)
                    {
                        // 更新对应的设备信息
                        var device = Devices.FirstOrDefault(d => d.Client?.Id == clientStatus.ClientId);
                        if (device != null)
                        {
                            device.ClientStatus = clientStatus;
                            device.GameRegion = clientStatus.GameRegion;
                            device.IsLuxuryClothing = clientStatus.IsLuxuryClothing;
                            device.CurrentTask = clientStatus.CurrentTask;
                            device.Status = clientStatus.Status;
                            // 只有当clientStatus.Screenshot不为空时才更新，避免清空现有的截图信息
                            if (!string.IsNullOrEmpty(clientStatus.Screenshot))
                            {
                                device.Screenshot = clientStatus.Screenshot;
                            }

                            // 更新设备的任务状态
                            Task.Run(async () =>
                            {
                                UpdateDeviceTaskStatus(clientStatus, device);
                            });
                        }
                    }
                }
                catch
                {
                    // 忽略解析错误，使用防抖函数调用LoadDevices
                    DebounceLoadDevices();
                }
            });
        }

        private async void UpdateDeviceTaskStatus(ClientStatus clientStatus, DeviceInfo device)
        {
            try
            {
                // 先获取用户信息以获取userId
                var users = await _advertisingService.GetUsersAsync(_userEmail);
                if (users == null || users.Count == 0)
                {
                    return;
                }
                int userId = users[0].Id;

                var taskStatuses = await _advertisingService.GetTaskStatusesAsync(userId);
                var clientTaskStatuses = taskStatuses.Where(ts => ts.ClientId == clientStatus.ClientId).ToList();

                await Dispatcher.InvokeAsync(() =>
                {
                    // 保留现有的头像信息
                    if (device.TaskStatusList != null && device.TaskStatusList.Count > 0)
                    {
                        // 创建一个字典，用于快速查找现有的TaskStatus对象
                        var existingTaskStatuses = device.TaskStatusList.ToDictionary(ts => ts.Id);

                        // 更新或添加TaskStatus对象
                        var updatedTaskStatuses = new List<Liang.Model.TaskStatus>();

                        foreach (var newTaskStatus in clientTaskStatuses)
                        {
                            if (existingTaskStatuses.TryGetValue(newTaskStatus.Id, out var existingTaskStatus))
                            {
                                // 保留现有的头像信息
                                newTaskStatus.HeadPic = existingTaskStatus.HeadPic;
                            }
                            updatedTaskStatuses.Add(newTaskStatus);
                        }

                        device.TaskStatusList = new ObservableCollection<Liang.Model.TaskStatus>(updatedTaskStatuses);
                    }
                    else
                    {
                        // 如果TaskStatusList为空，直接创建新的集合
                        device.TaskStatusList = new ObservableCollection<Liang.Model.TaskStatus>(clientTaskStatuses);
                    }

                    OnPropertyChanged("Devices");
                });
            }
            catch (Exception ex)
            {
                // 忽略异常，避免影响主流程
                Console.WriteLine($"更新任务状态失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 初始化头像更新定时器
        /// </summary>
        private async void InitializeHeadPicUpdateTimer()
        {
            // 设置定时器，每分钟执行一次
            _headPicUpdateTimer = new System.Threading.Timer(async (state) =>
            {
                await Dispatcher.InvokeAsync(async () =>
                {
                    await UpdateHeadPics();
                });
            }, null, 60000, 60000); // 60秒后开始，每60秒执行一次
        }

        /// <summary>
        /// 更新头像信息
        /// </summary>
        private async Task UpdateHeadPics()
        {
            try
            {
                // 遍历所有设备
                foreach (var device in Devices)
                {
                    // 检查设备是否在线
                    if (device.Status == 2) // 假设 2 表示在线
                    {
                        // 遍历设备的任务状态列表
                        foreach (var taskStatus in device.TaskStatusList)
                        {
                            // 无论 HeadPic 是否为空，都尝试获取头像
                            try
                            {
                                // 为了性能考虑，我们可以每次只处理一个设备的一个头像
                                // 避免同时处理过多请求
                                string tempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"headpic_{System.Guid.NewGuid()}.jpg");
                                bool success = await _advertisingService.GetHeadPicAsync(device.Client.Id, taskStatus.Handle.ToString(), tempPath);

                                if (success && System.IO.File.Exists(tempPath))
                                {
                                    // 读取头像文件并更新到任务状态
                                    byte[] headPicBytes = System.IO.File.ReadAllBytes(tempPath);

                                    taskStatus.HeadPic = headPicBytes;

                                    // 删除临时文件
                                    System.IO.File.Delete(tempPath);

                                    // 通知UI更新
                                    OnPropertyChanged("Devices");
                                    OnPropertyChanged("SelectedDevice");
                                }

                                await Task.Delay(100); // 短暂延迟，避免请求过于频繁
                            }
                            catch (Exception ex)
                            {
                                // 忽略异常，避免影响主流程
                                Console.WriteLine($"更新头像失败: {ex.Message}");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // 忽略异常，避免影响主流程
                Console.WriteLine($"更新头像定时器执行失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 防抖函数，10秒内只执行一次LoadDevices
        /// </summary>
        private void DebounceLoadDevices()
        {
            // 取消之前的定时器
            _debounceTimer?.Dispose();

            // 设置新的定时器，10秒后执行
            _debounceTimer = new System.Threading.Timer(async (state) =>
            {
                await Dispatcher.InvokeAsync(async () =>
                {
                    await LoadDevices();
                });
            }, null, 1000, System.Threading.Timeout.Infinite);
        }

        /// <summary>
        /// 聊天消息点击事件处理
        /// </summary>
        private void ChatMessage_MouseDown(object sender, MouseButtonEventArgs e)
        {
            var border = sender as Border;
            if (border != null && border.Tag is ChatMessage chatMessage)
            {
                // 创建完整信息窗口
                Window messageWindow = new Window
                {
                    Title = "消息详情",
                    Width = 600,
                    Height = 400,
                    WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    Background = new SolidColorBrush(Color.FromRgb(30, 30, 30))
                };

                // 创建内容
                StackPanel content = new StackPanel
                {
                    Margin = new Thickness(20)
                };

                // 添加发送者信息
                TextBlock senderBlock = new TextBlock
                {
                    Text = "发送者: " + chatMessage.Sender,
                    FontSize = 14,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.Green,
                    Margin = new Thickness(0, 0, 0, 10)
                };
                content.Children.Add(senderBlock);

                // 添加时间信息
                TextBlock timeBlock = new TextBlock
                {
                    Text = "时间: " + chatMessage.Time,
                    FontSize = 12,
                    Foreground = Brushes.Gray,
                    Margin = new Thickness(0, 0, 0, 15)
                };
                content.Children.Add(timeBlock);

                // 添加消息内容
                TextBox messageBlock = new TextBox
                {
                    Text = chatMessage.FormattedMessage,
                    FontSize = 13,
                    Foreground = Brushes.White,
                    Background = Brushes.Transparent,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 10)
                };
                content.Children.Add(messageBlock);



                // 设置窗口内容
                messageWindow.Content = content;
                messageWindow.ShowDialog();
            }
        }

        private void OnSystemMessageReceived(string type, string message)
        {
            Dispatcher.Invoke(() =>
            {
                Console.WriteLine($"系统消息 [{type}]: {message}");
            });
        }

        private void OnPrivateMessageReceived(string user, string message)
        {
            Dispatcher.Invoke(() =>
            {
                Console.WriteLine($"私人消息来自 {user}: {message}");
            });
        }

        private void OnConnectionClosed()
        {
            Dispatcher.Invoke(() =>
            {
                Console.WriteLine("连接已关闭");
            });
        }

        private void OnConnectionReconnected()
        {
            Dispatcher.Invoke(() =>
            {
                Console.WriteLine("连接已重新建立");
                // 重新加入群组
                _advertisingService.JoinGroupAsync("MasterControl", _userEmail);
            });
        }

        private void DeviceCard_MouseDown(object sender, MouseButtonEventArgs e)
        {
            var border = sender as System.Windows.Controls.Border;
            if (border != null)
            {
                DeviceInfo selectedDevice = null;

                // 尝试从Tag获取设备信息
                if (border.Tag is DeviceInfo tagDevice)
                {
                    selectedDevice = tagDevice;
                }
                // 尝试从DataContext获取设备信息
                else if (border.DataContext is DeviceInfo contextDevice)
                {
                    selectedDevice = contextDevice;
                }

                if (selectedDevice != null)
                {
                    // 重置所有设备的选中状态
                    foreach (var d in Devices)
                    {
                        d.IsSelected = false;
                        // 通知每个设备的属性变化
                        OnPropertyChanged("IsSelected");
                    }
                    // 设置当前设备为选中状态
                    selectedDevice.IsSelected = true;
                    // 通知当前设备的属性变化
                    OnPropertyChanged("IsSelected");
                    SelectedDevice = selectedDevice;
                    // 通知UI更新
                    OnPropertyChanged("Devices");
                }
            }
        }

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        /// <summary>
        /// 关机按钮点击事件
        /// </summary>
        private async void ShutdownButton_Click(object sender, RoutedEventArgs e)
        {
            if (SelectedDevice == null)
            {
                MessageBox.Show("请先选择一个设备", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 显示确认弹窗
            var result = MessageBox.Show("确定要执行关机操作吗？", "确认", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                // 向指定客户端发送消息
                await SendMessageToClient(SelectedDevice, "关机");
            }
        }

        /// <summary>
        /// 重启按钮点击事件
        /// </summary>
        private async void RestartButton_Click(object sender, RoutedEventArgs e)
        {
            if (SelectedDevice == null)
            {
                MessageBox.Show("请先选择一个设备", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 显示确认弹窗
            var result = MessageBox.Show("确定要执行重启操作吗？", "确认", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                // 向指定客户端发送消息
                await SendMessageToClient(SelectedDevice, "重启");
            }
        }

        /// <summary>
        /// 暂停/开始按钮点击事件
        /// </summary>
        private async void PauseStartButton_Click(object sender, RoutedEventArgs e)
        {
            if (SelectedDevice == null)
            {
                MessageBox.Show("请先选择一个设备", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 向指定客户端发送消息
            await SendMessageToClient(SelectedDevice, "暂停/开始");
        }

        /// <summary>
        /// 截图按钮点击事件
        /// </summary>
        private async void ScreenshotButton_Click(object sender, RoutedEventArgs e)
        {
            if (SelectedDevice == null)
            {
                MessageBox.Show("请先选择一个设备", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 检查是否正在获取截图
            if (_isGettingScreenshot)
            {
                MessageBox.Show("正在获取截图，请等待完成后再点击", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 保存当前选中的设备
            var targetDevice = SelectedDevice;

            try
            {
                _isGettingScreenshot = true;

                // 向指定客户端发送消息
                await SendMessageToClient(targetDevice, "截图");

                // 30秒后获取截图
                await Task.Delay(30000);
                await GetAndDisplayScreenshot(targetDevice);
            }
            finally
            {
                _isGettingScreenshot = false;
            }
        }

        /// <summary>
        /// 显示按钮点击事件
        /// </summary>
        private async void ShowButton_Click(object sender, RoutedEventArgs e)
        {
            if (SelectedDevice == null)
            {
                MessageBox.Show("请先选择一个设备", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 向指定客户端发送消息
            await SendMessageToClient(SelectedDevice, "显示");
        }

        /// <summary>
        /// 排列按钮点击事件
        /// </summary>
        private async void ArrangeButton_Click(object sender, RoutedEventArgs e)
        {
            if (SelectedDevice == null)
            {
                MessageBox.Show("请先选择一个设备", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 向指定客户端发送消息
            await SendMessageToClient(SelectedDevice, "排列");
        }

        /// <summary>
        /// 获取并显示截图
        /// </summary>
        /// <param name="device">设备信息</param>
        private async Task GetAndDisplayScreenshot(DeviceInfo device)
        {
            try
            {
                // 获取截图
                var screenshot = await _advertisingService.GetClientScreenshotAsync(device.Client.Id);
                if (!string.IsNullOrEmpty(screenshot))
                {
                    // 更新设备的截图信息
                    device.Screenshot = screenshot;
                    OnPropertyChanged("SelectedDevice");
                    OnPropertyChanged("Devices");

                    // 显示成功提示
                    MessageBox.Show($"已获取设备 {device.DeviceName} 的截图", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    // 显示错误提示
                    MessageBox.Show($"获取设备 {device.DeviceName} 的截图失败", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                // 显示错误提示
                MessageBox.Show($"获取截图失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 向指定客户端发送消息
        /// </summary>
        /// <param name="device">设备信息</param>
        /// <param name="message">消息内容</param>
        private async Task SendMessageToClient(DeviceInfo device, string message)
        {
            try
            {
                // 发送消息到指定客户端
                await _advertisingService.SendPrivateMessageAsync(device.DeviceKey, message);

                // 显示成功提示
                MessageBox.Show($"已向设备 {device.DeviceName} 发送消息: {message}", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                // 显示错误提示
                MessageBox.Show($"发送消息失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 截图图片点击事件，用于弹窗显示大图
        /// </summary>
        private void ScreenshotImage_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (SelectedDevice == null || string.IsNullOrEmpty(SelectedDevice.Screenshot))
            {
                return;
            }

            try
            {
                // 创建显示大图的窗口
                Window imageWindow = new Window
                {
                    Title = $"{SelectedDevice.DeviceName} 截图",
                    WindowStartupLocation = WindowStartupLocation.CenterScreen,
                    Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                    WindowState = WindowState.Maximized
                };

                // 创建网格作为容器
                Grid grid = new Grid();

                // 创建Image控件
                Image image = new Image
                {
                    Source = new ScreenshotConverter().Convert(SelectedDevice.Screenshot, typeof(ImageSource), null, null) as ImageSource,
                    Stretch = Stretch.Uniform
                };

                // 将Image添加到网格
                grid.Children.Add(image);

                // 设置窗口内容
                imageWindow.Content = grid;

                // 显示窗口
                imageWindow.ShowDialog();
            }
            catch (Exception ex)
            {
                // 显示错误提示
                MessageBox.Show($"显示截图失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }


    public class DeviceInfo : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        private Client _client;
        public Client Client
        {
            get { return _client; }
            set
            {
                _client = value;
                OnPropertyChanged("Client");
            }
        }

        private ClientStatus _clientStatus;
        public ClientStatus ClientStatus
        {
            get { return _clientStatus; }
            set
            {
                _clientStatus = value;
                OnPropertyChanged("ClientStatus");
            }
        }

        private string _Screenshot;
        public string Screenshot
        {
            get { return _Screenshot; }
            set
            {
                _Screenshot = value;
                OnPropertyChanged("Screenshot");
            }
        }

        private string _deviceName = string.Empty;
        public string DeviceName
        {
            get { return _deviceName; }
            set
            {
                _deviceName = value;
                OnPropertyChanged("DeviceName");
            }
        }

        private string _statusText = string.Empty;
        public string StatusText
        {
            get { return _statusText; }
            set
            {
                _statusText = value;
                OnPropertyChanged("StatusText");
            }
        }

        private Brush _statusColor = Brushes.Gray;
        public Brush StatusColor
        {
            get { return _statusColor; }
            set
            {
                _statusColor = value;
                OnPropertyChanged("StatusColor");
            }
        }

        private Brush _statusclientColor = Brushes.Gray;
        public Brush StatusclientColor
        {
            get { return _statusclientColor; }
            set
            {
                _statusclientColor = value;
                OnPropertyChanged("StatusclientColor");
            }
        }

        private string _deviceKey = string.Empty;
        public string DeviceKey
        {
            get { return _deviceKey; }
            set
            {
                _deviceKey = value;
                OnPropertyChanged("DeviceKey");
            }
        }

        private string _ipAddress = string.Empty;
        public string IPAddress
        {
            get { return _ipAddress; }
            set
            {
                _ipAddress = value;
                OnPropertyChanged("IPAddress");
            }
        }

        private string _lastOnline = string.Empty;
        public string LastOnline
        {
            get { return _lastOnline; }
            set
            {
                _lastOnline = value;
                OnPropertyChanged("LastOnline");
            }
        }

        private bool _isSelected = false;
        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                _isSelected = value;
                OnPropertyChanged("IsSelected");
            }
        }

        private string _gameRegion = string.Empty;
        public string GameRegion
        {
            get { return _gameRegion; }
            set
            {
                _gameRegion = value;
                OnPropertyChanged("GameRegion");
            }
        }

        private bool _isLuxuryClothing;
        public bool IsLuxuryClothing
        {
            get { return _isLuxuryClothing; }
            set
            {
                _isLuxuryClothing = value;
                OnPropertyChanged("IsLuxuryClothing");
            }
        }

        private string _currentTask = string.Empty;
        public string CurrentTask
        {
            get { return _currentTask; }
            set
            {
                _currentTask = value;
                OnPropertyChanged("CurrentTask");
            }
        }

        private int _status = 0;
        public int Status
        {
            get { return _status; }
            set
            {
                _status = value;
                StatusclientColor = value == 2 ? Brushes.Green : Brushes.Red;

                OnPropertyChanged("Status");
            }
        }

        private ObservableCollection<Liang.Model.TaskStatus> _taskStatusList;
        public ObservableCollection<Liang.Model.TaskStatus> TaskStatusList
        {
            get { return _taskStatusList; }
            set
            {
                _taskStatusList = value;
                OnPropertyChanged("TaskStatusList");
            }
        }

        private ObservableCollection<TaskQueue> _AllTaskQueue { get; set; } = new ObservableCollection<TaskQueue>();

        public ObservableCollection<TaskQueue> AllTaskQueue
        {
            get
            {
                return _AllTaskQueue;
            }
            set
            {
                _AllTaskQueue = value;
                APPData.Instance.AllTaskQueue = value;
                OnPropertyChanged(nameof(AllTaskQueue));
            }
        }

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    // 转换器：将布尔值转换为Brush
    public class BooleanToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            bool isSelected = (bool)value;
            return isSelected ? Brushes.DodgerBlue : Brushes.Gray;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    // 转换器：将布尔值转换为Thickness
    public class BooleanToThicknessConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            bool isSelected = (bool)value;
            return isSelected ? new Thickness(2) : new Thickness(1);
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    // 转换器：将布尔值转换为Color
    public class BooleanToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            bool isSelected = (bool)value;
            return isSelected ? Color.FromRgb(45, 45, 60) : Color.FromRgb(45, 45, 45);
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    // 转换器：将状态值转换为状态文本
    public class StatusConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            int status = (int)value;
            switch (status)
            {
                case 1:
                    return "暂停";
                case 2:
                    return "运行";
                case 3:
                    return "关闭";
                default:
                    return "未知";
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    // 转换器：将状态值转换为字体样式
    public class StatusStyleConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            int status = (int)value;
            if (status == 1) // 暂停状态
            {
                return new Style(typeof(TextBlock))
                {
                    Setters = {
                        new Setter(TextBlock.FontSizeProperty, 14.0),
                        new Setter(TextBlock.FontWeightProperty, FontWeights.Bold),
                        new Setter(TextBlock.ForegroundProperty, Brushes.Red)
                    }
                };
            }
            return null; // 使用默认样式
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    // 转换器：将Base64截图字符串转换为ImageSource
    public class ScreenshotConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            // 添加调试信息
            Console.WriteLine($"ScreenshotConverter.Convert called with value: {value}, type: {value?.GetType()}");

            if (value == null)
            {
                return null;
            }

            try
            {
                byte[] imageBytes = null;

                // 处理 string 类型（Base64 字符串）
                if (value is string screenshot)
                {
                    Console.WriteLine($"ScreenshotConverter: value is string, length: {screenshot.Length}");
                    if (string.IsNullOrEmpty(screenshot))
                    {
                        return null;
                    }
                    imageBytes = System.Convert.FromBase64String(screenshot);
                }
                // 处理 byte[] 类型
                else if (value is byte[] bytes)
                {
                    Console.WriteLine($"ScreenshotConverter: value is byte[], length: {bytes.Length}");
                    imageBytes = bytes;
                }

                if (imageBytes != null && imageBytes.Length > 0)
                {
                    Console.WriteLine($"ScreenshotConverter: imageBytes length: {imageBytes.Length}");
                    using (MemoryStream stream = new MemoryStream(imageBytes))
                    {
                        BitmapImage bitmap = new BitmapImage();
                        bitmap.BeginInit();
                        bitmap.StreamSource = stream;
                        bitmap.CacheOption = BitmapCacheOption.OnLoad;
                        bitmap.EndInit();
                        return bitmap;
                    }
                }
                else
                {
                    Console.WriteLine($"ScreenshotConverter: imageBytes is null or empty");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ScreenshotConverter exception: {ex.Message}");
                return null;
            }

            return null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}