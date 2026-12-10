using Liang.Common.Win;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace Liang.Common
{
    public class StartAllSimulators
    {
        public static StartAllSimulators Instance = new Lazy<StartAllSimulators>(() => new StartAllSimulators()).Value;
        // Windows API声明
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetCursorPos(int X, int Y);

        private const int SW_RESTORE = 9;
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const string DefaultMumuMultiPath = @"C:\Program Files\Netease\MuMu Player 12\shell\MuMuMultiPlayer.exe";

        private const string DefaultMyPCLauncher_x64rPath = @"D:\Program Files\MHSK\梦幻西游时空\MyPCLauncher_x64r.exe";
        string MumuMultiWindowTitle = "MuMu多开器12"; // 根据实际窗口标题调整
        string ProcessesByName = "MuMuMultiPlayer";
        List<string> Logs = new List<string>();


        public (bool, List<string> Logs) StartAll(bool isSK = false)
        {
            List<string> Logs = new List<string>(); // 确保初始化
            try
            {
                Logs.Clear();

                if (isSK)
                {
                    string mumuPath = FindMyPCLauncher_x64r();
                    MumuMultiWindowTitle = "梦幻西游：时空";
                    ProcessesByName = "MyPCLauncher_x64r";

                    // =============== 这里加入进程检测 + 强制结束 ===============
                    if (!KillProcessIfExist(ProcessesByName, 10, Logs))
                    {
                        Logs.Add("旧进程无法结束，启动终止");
                        return (false, Logs);
                    }

                    // 启动多开器
                    Process _mumuProcess = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = mumuPath,
                            UseShellExecute = true,
                            WindowStyle = ProcessWindowStyle.Normal
                        }
                    };

                    _mumuProcess.Start();
                    var hwnd = _mumuProcess.MainWindowHandle;
                    ShowWindow(hwnd, SW_RESTORE);
                    SetForegroundWindow(hwnd);
                    Thread.Sleep(2000);

                    Logs.Add("SK模式启动成功");
                    return (true, Logs);
                }
                else
                {
                    string mumuPath = FindMumuMultiPlayer();

                    if (string.IsNullOrEmpty(mumuPath))
                    {
                        Logs.Add("未找到MuMu多开器安装路径");
                        return (false, Logs);
                    }

                    // =============== 这里加入进程检测 + 强制结束 ===============
                    if (!KillProcessIfExist(ProcessesByName, 10, Logs))
                    {
                        Logs.Add("关闭现有多开器失败");
                        return (false, Logs);
                    }

                    // 启动
                    Process _mumuProcess = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = mumuPath,
                            UseShellExecute = true,
                            WindowStyle = ProcessWindowStyle.Normal
                        }
                    };

                    _mumuProcess.Start();
                    Thread.Sleep(2000);

                    bool activateOk = ActivateMumuWindow(_mumuProcess, isSK);
                    Logs.Add(activateOk ? "窗口激活成功" : "窗口激活失败");

                    return (activateOk, Logs);
                }
            }
            catch (Exception ex)
            {
                Logs.Add($"启动失败: {ex.Message}");
                Console.WriteLine($"启动失败: {ex.Message}");
                return (false, Logs);
            }
        }

        /// <summary>
        /// 检测进程是否存在 → 等待10次 → 仍存在则强制杀死
        /// </summary>
        private bool KillProcessIfExist(string processName, int waitTimes, List<string> logs)
        {
            try
            {
                Process[] processes = Process.GetProcessesByName(processName);
                if (processes.Length == 0)
                    return true;

                logs.Add($"检测到 {processName} 正在运行，等待 {waitTimes} 秒...");

                int count = 0;
                while (count < waitTimes)
                {
                    Thread.Sleep(1000);
                    count++;
                    processes = Process.GetProcessesByName(processName);

                    if (processes.Length == 0)
                    {
                        logs.Add($"进程已自动退出");
                        return true;
                    }
                    logs.Add($"第 {count} 次检测：进程仍在运行");
                }

                // 超时 → 强制杀死
                logs.Add($"等待超时，开始强制结束 {processName}");
                foreach (var p in processes)
                {
                    try
                    {
                        if (!p.HasExited)
                        {
                            p.Kill();
                            p.WaitForExit(1000);
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }

                // 最后检查一次
                Thread.Sleep(500);
                return Process.GetProcessesByName(processName).Length == 0;
            }
            catch
            {
                return false;
            }
        }

        private string FindMumuMultiPlayer()
        {
            // 尝试多个可能的安装路径
            string[] possiblePaths = {
            DefaultMumuMultiPath,
            @"C:\Program Files\Netease\MuMu Player 12\shell\MuMuMultiPlayer.exe",
            @"D:\Program Files\Netease\MuMu Player 12\shell\MuMuMultiPlayer.exe",
            @"E:\Program Files\Netease\MuMu Player 12\shell\MuMuMultiPlayer.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                        @"MuMu\emulator\nemu9\EmulatorShell\MuMuMultiPlayer.exe")
        };

            return possiblePaths.FirstOrDefault(File.Exists);
        }

        private string FindMyPCLauncher_x64r()
        {
            // 尝试多个可能的安装路径
            string[] possiblePaths = {
            DefaultMyPCLauncher_x64rPath,
            @"C:\Program Files\MHSK\梦幻西游时空\MyPCLauncher_x64r.exe",
            @"D:\Program Files\MHSK\梦幻西游时空\MyPCLauncher_x64r.exe",
            @"E:\Program Files\MHSK\梦幻西游时空\MyPCLauncher_x64r.exe",
            @"C:\Program Files\梦幻西游时空\MyPCLauncher_x64r.exe",
            @"D:\Program Files\梦幻西游时空\MyPCLauncher_x64r.exe",
            @"E:\Program Files\梦幻西游时空\MyPCLauncher_x64r.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                        @"梦幻西游时空\MyPCLauncher_x64r.exe")
        };

            return possiblePaths.FirstOrDefault(File.Exists);
        }


        private bool IsMumuMultiPlayerRunning(string ProcessesByName = "MuMuMultiPlayer")
        {
            try
            {
                // 查找所有名为 NemuMultiPlayer 的进程
                Process[] processes = Process.GetProcessesByName(ProcessesByName);
                foreach (Process process in processes)
                {
                    try
                    {
                        // 尝试优雅关闭
                        process.CloseMainWindow();

                        // 等待进程退出
                        if (!process.WaitForExit(5000))
                        {
                            Console.WriteLine("进程未响应关闭请求，强制终止...");
                            process.Kill();
                            process.WaitForExit(3000);
                        }

                        Console.WriteLine("MuMu多开器进程已关闭");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"关闭进程失败: {ex.Message}");
                    }
                }

                return processes.Length > 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"检查进程运行状态失败: {ex.Message}");
                return false;
            }
        }

        private bool ActivateMumuWindow(Process _mumuProcess, bool isSK = false)
        {
            try
            {
                IntPtr hwnd = IntPtr.Zero;

                // 优先使用进程的主窗口句柄
                if (_mumuProcess != null && _mumuProcess.MainWindowHandle != IntPtr.Zero)
                {
                    hwnd = _mumuProcess.MainWindowHandle;
                }
                else
                {
                    // 通过窗口标题查找
                    hwnd = FindWindow(null, MumuMultiWindowTitle);
                }

                if (hwnd != IntPtr.Zero)
                {
                    ShowWindow(hwnd, SW_RESTORE); // 还原窗口
                    SetForegroundWindow(hwnd);    // 置顶窗口
                    Thread.Sleep(1000);           // 等待窗口完全激活
                    Logs.Add("窗口激活成功");

                    RECT windowRect;
                    if (GetWindowRect(hwnd, out windowRect))
                    {
                        int centerX = (windowRect.Left + windowRect.Right) / 2;
                        int centerY = (windowRect.Top + windowRect.Bottom) / 2;

                        // 移动鼠标到窗口中心
                        SetCursorPos(centerX, centerY);
                        Thread.Sleep(200);

                        // 模拟鼠标点击
                        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
                        Thread.Sleep(100);
                        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                        Thread.Sleep(500);

                        Logs.Add("已在窗口中心位置模拟鼠标点击");
                    }
                    else
                    {
                        Logs.Add("获取窗口位置失败");
                    }

                    bool res = false;

                    if (isSK)
                    {
                        // TODO 新的识别逻辑  控件检索的方式失效了

                    }
                    else
                        res = FindSelectAllCheckboxByUIAutomation(_mumuProcess);

                    return res;

                }
            }
            catch (Exception ex)
            {
                Logs.Add($"窗口激活失败: {ex.Message}");
            }

            return false;
        }

        private bool FindSelectAllCheckboxByUIAutomation(Process _mumuProcess)
        {
            try
            {
                AutomationElement _mumuWindow;
                _mumuWindow = GetMumuWindowByUIAutomation(_mumuProcess.Id);

                string checkboxText = "全选";
                // 查找复选框控件
                var checkbox = _mumuWindow.FindFirst(TreeScope.Descendants,
                    new AndCondition(
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.CheckBox),
                        new PropertyCondition(AutomationElement.NameProperty, checkboxText)));

                if (checkbox != null)
                {
                    TogglePattern togglePattern = checkbox.GetCurrentPattern(TogglePattern.Pattern) as TogglePattern;
                    if (togglePattern != null)
                    {
                        // 检查当前状态，如果不是选中状态就切换
                        if (togglePattern.Current.ToggleState != ToggleState.On)
                        {
                            togglePattern.Toggle();
                            Logs.Add("复选框已勾选");
                            Thread.Sleep(300); // 等待状态更新
                            FindAndClickButtonWithTooltip(_mumuProcess);
                        }
                        else
                        {
                            Logs.Add("复选框已经是选中状态");
                        }
                    }
                    Logs.Add($"找到复选框: {checkboxText}");
                    return true;
                }

                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"UI Automation查找复选框异常: {ex.Message}");
                return false;
            }
        }


        private AutomationElement GetMumuWindowByUIAutomation(int Id)
        {
            try
            {
                AutomationElement desktop = AutomationElement.RootElement;
                Condition condition = new PropertyCondition(AutomationElement.ProcessIdProperty, Id);
                return desktop.FindFirst(TreeScope.Children, condition);
            }
            catch
            {
                return null;
            }
        }

        private bool FindAndClickButtonWithTooltip(Process _mumuProcess)
        {
            try
            {
                Logs.Add("正在查找带有工具提示的按钮...");

                var _mumuWindow = GetMumuWindowByUIAutomation(_mumuProcess.Id);


                // 查找所有按钮
                var buttons = _mumuWindow.FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));

                Logs.Add($"找到 {buttons.Count} 个按钮");

                // 遍历所有按钮，查找带有特定工具提示的按钮
                foreach (AutomationElement button in buttons)
                {
                    System.Windows.Rect Rectangle = button.Current.BoundingRectangle;

                    if (Rectangle == new System.Windows.Rect(604, 824, 16, 16))
                    {
                        // 点击按钮
                        if (ClickAutomationElement(button))
                        {
                            Logs.Add("成功点击带有间隔启动功能的按钮");
                            return true;
                        }
                    }
                }

                Logs.Add("未找到带有特定工具提示的按钮");
                return false;
            }
            catch (Exception ex)
            {
                Logs.Add($"查找工具提示按钮异常: {ex.Message}");
                return false;
            }
        }

        private bool ClickAutomationElement(AutomationElement element)
        {
            try
            {
                // 尝试使用InvokePattern
                if (element.TryGetCurrentPattern(InvokePattern.Pattern, out object patternObj))
                {
                    InvokePattern invokePattern = (InvokePattern)patternObj;
                    invokePattern.Invoke();
                    Logs.Add("使用InvokePattern点击按钮");
                    return true;
                }

                // 如果无法使用InvokePattern，使用鼠标模拟点击
                System.Windows.Rect bounds = element.Current.BoundingRectangle;
                Point centerPoint = new Point(
                    (int)(bounds.Left + bounds.Width / 2),
                    (int)(bounds.Top + bounds.Height / 2));

                // 保存原始鼠标位置
                Point originalPos = System.Windows.Forms.Cursor.Position;

                // 移动并点击
                SetCursorPos(centerPoint.X, centerPoint.Y);
                Thread.Sleep(200);

                mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
                Thread.Sleep(100);
                mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                Thread.Sleep(500);

                // 恢复鼠标位置
                SetCursorPos(originalPos.X, originalPos.Y);

                Logs.Add("使用鼠标模拟点击按钮");
                return true;
            }
            catch (Exception ex)
            {
                Logs.Add($"点击元素失败: {ex.Message}");
                return false;
            }
        }
    }
}
