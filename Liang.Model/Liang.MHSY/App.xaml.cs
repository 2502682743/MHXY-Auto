using Liang.ConfigIni;
using Liang.Controller;
using Liang.IAbstraction;
using Liang.Login;
using Liang.NotificationLib;
using Liang.Common.Win.Helpers;
using Liang.Common.Win;
using Liang.Common.Win.Esp32;
using Liang.Esp32.Ble;
using Microsoft.Extensions.DependencyInjection;
using System.Configuration;
using System.Data;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Liang.Model.AiAgent;

namespace Liang.MHSY
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        /// <summary>
        /// 获取存放应用服务的容器
        /// </summary>
        public IServiceProvider ServiceProvider { get; private set; }

        private static Mutex _mutex = new Mutex(true, "Liang.MHSY");
        private static bool _isDisposed;

        ILiangLog liangLog = new LiangLogController();
        private static Esp32BleMouseDriver? _esp32Driver;

        public App()
        {
            // ESP32 硬件鼠标驱动按需连接，不在启动时枚举蓝牙设备
            _esp32Driver = new Esp32BleMouseDriver();
            Esp32MouseDriverProvider.Driver = _esp32Driver;
            Esp32MouseDriverProvider.Mover = new Esp32MouseMover();
            Esp32MouseDriverProvider.Keyboard = _esp32Driver;

            // 1. 检测并设置屏幕分辨率为1920*1080
            ScreenHelper.DetectAndSetScreenResolution();

            // 2. 检测屏幕是否为从不熄灭
            ScreenHelper.DetectScreenPowerSettings();

            ServiceProvider = ConfigureServices();

            // 捕获 UI 线程未处理的异常
            DispatcherUnhandledException += App_DispatcherUnhandledException;

            // 捕获非 UI 线程未处理的异常
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

            // 捕获 Task 异步任务的未处理异常
            TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;
        }

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true; // 标记为已处理，防止应用崩溃
            HandleException(e.Exception);
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
            {
                HandleException(ex);
            }
        }

        private void TaskScheduler_UnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            // 检查异常是否是网络相关的，如果是则不显示MessageBox
            var exceptionMessage = e.Exception?.ToString() ?? string.Empty;
            
            // 只记录日志，不显示MessageBox，避免可能的死锁
            // 同时标记为已观察，防止应用崩溃
            e.SetObserved();
            
            // 如果是网络连接中断相关的异常，只记录日志不显示
            if (exceptionMessage.Contains("transport connection") || 
                exceptionMessage.Contains("I/O 操作") ||
                exceptionMessage.Contains("SocketException"))
            {
                this.liangLog.RecordLog($"[UnobservedTaskException-Network] {exceptionMessage}");
            }
            else
            {
                // 其他异常，显示错误提示
                this.liangLog.RecordLog($"[UnobservedTaskException] {exceptionMessage}");
            }
        }

        private void HandleException(Exception ex)
        {
            // 只记录日志，不显示MessageBox，避免可能的死锁
            this.liangLog.RecordLog($"[Exception] {ex}");
        }


        /// <summary>
        /// 配置应用的服务
        /// </summary>
        private static IServiceProvider ConfigureServices()
        {
            var serviceCollection = new ServiceCollection()
                .AddSingleton<ILiangWRConfig, LiangWRConfigController>()
                .AddSingleton<ILiangLog, LiangLogController>()
                .AddSingleton<ILiangConfigIni, LiangConfigIniController>()
                .AddSingleton<ILiangMySQLHelper, LiangMySQLHelper>()
                .AddSingleton<ILogin, LoginController>()
                .AddSingleton<INotificationService, NotificationService>()
                .AddSingleton<IAiAgentService, AiAgentService>()
                .AddSingleton<MainWindow>(); 
            //serviceCollection.Replace(ServiceDescriptor.Singleton<IDatabase, RealDatabaseNull>());

            return serviceCollection.BuildServiceProvider();
        }



        protected override void OnStartup(StartupEventArgs e)
        {
            //try
            //{
                if (SystemParameters.PrimaryScreenWidth == 0 ||
        System.Windows.Forms.Screen.AllScreens.Length == 0)
                {
                    // 强制使用软件渲染
                    RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
                }


                // 尝试获取Mutex
                if (!_mutex.WaitOne(0))
                {
                    // 已有实例在运行，显示提示并退出
                    MessageBox.Show("程序已经在运行。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    Shutdown();
                    return;
                }
                // 一次性清理历史遗留的每日关机系统任务（DailyMidnightShutdown）。
                // 该任务注册在 Windows 任务计划程序中、与软件进程无关，关机软件后仍会到点执行。
                // 当前版本已不再提供该功能，只在启动时检测并删除，避免遗留任务继续强制关机。
                try
                {
                    if (ScheduledHelp.CheckShutdownTaskExists())
                    {
                        if (ScheduledHelp.DeleteShutdownTask())
                            liangLog.RecordLog("[定时关机清理] 已删除遗留的每日关机系统任务 DailyMidnightShutdown");
                        else
                            liangLog.RecordLog("[Exception][定时关机清理] 检测到遗留关机任务但删除失败（可能权限不足，需以管理员身份运行）");
                    }
                }
                catch (Exception ex)
                {
                    liangLog.RecordLog($"[Exception][定时关机清理] {ex.Message}");
                }

                // 启动主窗口
                var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();

                mainWindow.Show();
            //}
            //catch (Exception ex)
            //{
            //    // 处理异常
            //    MessageBox.Show("程序启动时发生错误：" + ex.ToString(), "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            //    Shutdown();
            //}
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _esp32Driver?.Dispose();
            Esp32MouseDriverProvider.Driver = null;
            Esp32MouseDriverProvider.Mover = null;
            Esp32MouseDriverProvider.Keyboard = null;
            _mutex.ReleaseMutex();
            base.OnExit(e);
        }

    }

}
