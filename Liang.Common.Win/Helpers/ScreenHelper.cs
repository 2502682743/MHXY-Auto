using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Liang.Common.Win.Helpers
{
    /// <summary>
    /// 屏幕帮助类，用于检测和设置屏幕分辨率及电源设置
    /// </summary>
    public static class ScreenHelper
    {
        // P/Invoke 方法用于设置屏幕分辨率
        [DllImport("user32.dll")]
        private static extern int ChangeDisplaySettings(ref DEVMODE lpDevMode, int dwFlags);

        [DllImport("user32.dll")]
        private static extern int EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

        // P/Invoke 方法用于获取电源计划设置
        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr UserPowerKey, out IntPtr ActivePolicyGuid);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadACValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroupOfPowerSettingsGuid, ref Guid PowerSettingGuid, out uint AcValueIndex);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadDCValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroupOfPowerSettingsGuid, ref Guid PowerSettingGuid, out uint DcValueIndex);

        [DllImport("powrprof.dll")]
        private static extern uint PowerClosePowerKey(IntPtr PowerKey);

        // 常量
        private const int ENUM_CURRENT_SETTINGS = -1;
        private const int CDS_UPDATEREGISTRY = 0x01;
        private const int CDS_TEST = 0x02;
        private const int DISP_CHANGE_SUCCESSFUL = 0;
        private const int DISP_CHANGE_RESTART = 1;
        private const int DISP_CHANGE_FAILED = -1;

        // 电源设置GUID
        private static readonly Guid GUID_VIDEO_SUBGROUP = new Guid("7516b95f-f776-4464-8c53-06167f40cc99");
        private static readonly Guid GUID_POWERSCHEME_PERSONALITY = new Guid("245d8541-3943-4422-b025-13A784F679B7");
        private static readonly Guid GUID_DISPLAY_POWERDOWN_TIMEOUT = new Guid("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e");

        // 定义 DEVMODE 结构
        [StructLayout(LayoutKind.Sequential)]
        public struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }

        /// <summary>
        /// 检测并设置屏幕分辨率为1920*1080
        /// </summary>
        /// <param name="showMessage">是否显示提示信息</param>
        /// <returns>是否设置成功</returns>
        public static bool DetectAndSetScreenResolution(bool showMessage = false)
        {
            try
            {
                // 获取主屏幕
                var primaryScreen = Screen.PrimaryScreen;
                if (primaryScreen == null)
                {
                    return false;
                }
                int currentWidth = primaryScreen.Bounds.Width;
                int currentHeight = primaryScreen.Bounds.Height;

                // 检查是否已经是1920*1080
                if (currentWidth != 1920 || currentHeight != 1080)
                {
                    // 尝试设置为1920*1080
                    bool success = SetScreenResolution(1920, 1080, 60);
                    // 暂时不显示消息框，避免在WPF初始化前出现问题
                    return success;
                }
                return true;
            }
            catch
            {
                // 暂时不显示消息框，避免在WPF初始化前出现问题
                return false;
            }
        }

        /// <summary>
        /// 设置屏幕分辨率
        /// </summary>
        /// <param name="width">宽度</param>
        /// <param name="height">高度</param>
        /// <param name="refreshRate">刷新率</param>
        /// <returns>是否设置成功</returns>
        public static bool SetScreenResolution(int width, int height, int refreshRate)
        {
            try
            {
                DEVMODE dm = new DEVMODE();
                dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));

                // 获取当前显示设置
                if (EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm) == 0)
                {
                    return false;
                }

                // 修改分辨率设置
                dm.dmPelsWidth = width;
                dm.dmPelsHeight = height;
                dm.dmDisplayFrequency = refreshRate;
                dm.dmFields = 0x00080000 | 0x00100000 | 0x00400000; // 设置宽度、高度和刷新率

                // 尝试设置分辨率
                int result = ChangeDisplaySettings(ref dm, CDS_UPDATEREGISTRY);
                return result == DISP_CHANGE_SUCCESSFUL;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 检测屏幕是否为从不熄灭
        /// </summary>
        /// <param name="showMessage">是否显示提示信息</param>
        /// <returns>屏幕是否设置为从不熄灭</returns>
        public static bool DetectScreenPowerSettings(bool showMessage = false)
        {
            try
            {
                // 检查屏幕保护程序设置
                int screenSaverTimeout = GetScreenSaverTimeout();
                bool screenSaverEnabled = GetScreenSaverEnabled();

                // 检查电源计划设置
                bool isNeverTurnOffDisplay = IsDisplayNeverTurnOff();

                if (!isNeverTurnOffDisplay || screenSaverEnabled || screenSaverTimeout < 3600) // 3600秒 = 1小时
                {
                    // 暂时不显示消息框，避免在WPF初始化前出现问题
                    return false;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 获取屏幕保护程序超时时间（秒）
        /// </summary>
        /// <returns>屏幕保护程序超时时间</returns>
        public static int GetScreenSaverTimeout()
        {
            try
            {
                return (int)Microsoft.Win32.Registry.GetValue("HKEY_CURRENT_USER\\Control Panel\\Desktop", "ScreenSaveTimeOut", 600);
            }
            catch
            {
                return 600; // 默认10分钟
            }
        }

        /// <summary>
        /// 获取屏幕保护程序是否启用
        /// </summary>
        /// <returns>屏幕保护程序是否启用</returns>
        public static bool GetScreenSaverEnabled()
        {
            try
            {
                string value = Microsoft.Win32.Registry.GetValue("HKEY_CURRENT_USER\\Control Panel\\Desktop", "ScreenSaveActive", "0").ToString();
                return value == "1";
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 检查显示器是否设置为从不关闭
        /// </summary>
        /// <returns>显示器是否设置为从不关闭</returns>
        public static bool IsDisplayNeverTurnOff()
        {
            try
            {
                IntPtr activeSchemePtr = IntPtr.Zero;
                uint result = PowerGetActiveScheme(IntPtr.Zero, out activeSchemePtr);
                
                if (result == 0 && activeSchemePtr != IntPtr.Zero)
                {
                    try
                    {
                        // 转换指针为Guid
                        Guid activeSchemeGuid = Marshal.PtrToStructure<Guid>(activeSchemePtr);
                        
                        // 创建局部变量来避免静态只读字段作为ref参数
                        var videoSubgroup = GUID_VIDEO_SUBGROUP;
                        var displayPowerdownTimeout = GUID_DISPLAY_POWERDOWN_TIMEOUT;
                        
                        // 读取交流电源下的显示器超时设置
                        uint acValueIndex;
                        result = PowerReadACValueIndex(IntPtr.Zero, ref activeSchemeGuid, ref videoSubgroup, ref displayPowerdownTimeout, out acValueIndex);
                        
                        // 读取电池电源下的显示器超时设置
                        uint dcValueIndex;
                        result |= PowerReadDCValueIndex(IntPtr.Zero, ref activeSchemeGuid, ref videoSubgroup, ref displayPowerdownTimeout, out dcValueIndex);
                        
                        // 如果任一项设置为0（从不），则返回true
                        return acValueIndex == 0 || dcValueIndex == 0;
                    }
                    finally
                    {
                        // 关闭电源键
                        if (activeSchemePtr != IntPtr.Zero)
                        {
                            PowerClosePowerKey(activeSchemePtr);
                        }
                    }
                }
                
                return false;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 获取当前屏幕分辨率
        /// </summary>
        /// <returns>屏幕分辨率宽度和高度</returns>
        public static (int Width, int Height) GetCurrentScreenResolution()
        {
            try
            {
                var primaryScreen = Screen.PrimaryScreen;
                return (primaryScreen.Bounds.Width, primaryScreen.Bounds.Height);
            }
            catch
            {
                return (0, 0);
            }
        }
    }
}