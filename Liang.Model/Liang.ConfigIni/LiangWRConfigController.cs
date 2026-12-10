using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Liang.ConfigIni
{
    public class LiangWRConfigController : ILiangWRConfig
    {
        #region DllImport

        /// <summary>
        /// 写操作
        /// </summary>
        /// <param name="section">节</param>
        /// <param name="key">键</param>
        /// <param name="value">值</param>
        /// <param name="filePath">文件路径</param>
        /// <returns></returns>
        [DllImport("kernel32")]
        static extern long WritePrivateProfileString(string section, string key, string value, string filePath);

        /// <summary>
        /// 读操作
        /// </summary>
        /// <param name="section">节</param>
        /// <param name="key">键</param>
        /// <param name="def">未读取到的默认值</param>
        /// <param name="retVal">读取到的值</param>
        /// <param name="size">大小</param>
        /// <param name="filePath">路径</param>
        /// <returns></returns>
        [DllImport("kernel32")]
        static extern int GetPrivateProfileString(string section, string key, string def, StringBuilder retVal, int size, string filePath);

        [DllImport("kernel32")]
        static extern int GetPrivateProfileSectionNames(IntPtr lpszReturnBuffer, int nSize, string filePath);
        [DllImport("KERNEL32.DLL ", EntryPoint = "GetPrivateProfileSection", CharSet = CharSet.Ansi)]
        static extern int GetPrivateProfileSection(string lpAppName, byte[] lpReturnedString, int nSize, string filePath);

        #endregion

        /// <summary>
        /// 读ini文件
        /// </summary>
        /// <param name="section">节</param>
        /// <param name="key">键</param>
        /// <param name="defValue">未读取到值时的默认值</param>
        /// <param name="filePath">文件路径</param>
        /// <returns></returns>
        public string ReadIni(string IniFilePath, string section, string key)
        {
            const int MAX_INI_VALUE_SIZE = 1024 * 1024; // 1MB，对于INI文件足够了
            const int DEFAULT_BUFFER_SIZE = 2048; // 2KB，适合大多数INI值

            try
            {
                // 验证参数
                if (string.IsNullOrEmpty(IniFilePath))
                    throw new ArgumentException("INI文件路径不能为空");

                if (string.IsNullOrEmpty(section))
                    throw new ArgumentException("节点名称不能为空");

                if (string.IsNullOrEmpty(key))
                    throw new ArgumentException("键名不能为空");

                // 检查文件是否存在
                if (!File.Exists(IniFilePath))
                {
                    // 记录日志或返回默认值
                    Console.WriteLine($"INI文件不存在: {IniFilePath}");
                    return string.Empty;
                }

                // 使用动态缓冲区大小
                int bufferSize = DEFAULT_BUFFER_SIZE;
                StringBuilder temp = new StringBuilder(bufferSize);

                int result = GetPrivateProfileString(section, key, "", temp, bufferSize, IniFilePath);

                // 如果返回值等于bufferSize-1，可能值被截断
                if (result == bufferSize - 1)
                {
                    // 值可能很长，使用更大的缓冲区重试
                    bufferSize = MAX_INI_VALUE_SIZE;
                    temp = new StringBuilder(bufferSize);
                    result = GetPrivateProfileString(section, key, "", temp, bufferSize, IniFilePath);

                    if (result == bufferSize - 1)
                    {
                        Console.WriteLine($"警告: INI值可能被截断 (节点={section}, 键={key})");
                    }
                }

                return temp.ToString();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"读取INI文件失败: {ex.Message}");
                return string.Empty;
            }
        }
        public int ReadAllIni(out string[] sections, string path)
        {
            int MAX_BUFFER = 32767;
            IntPtr pReturnedString = Marshal.AllocCoTaskMem(MAX_BUFFER);
            int bytesReturned = GetPrivateProfileSectionNames(pReturnedString, MAX_BUFFER, path);
            if (bytesReturned == 0)
            {
                sections = null;
                return -1;
            }
            string local = Marshal.PtrToStringAnsi(pReturnedString, (int)bytesReturned).ToString();
            Marshal.FreeCoTaskMem(pReturnedString);
            sections = local.Substring(0, local.Length - 1).Split('\0');
            return 0;
        }

        //是否有此section
        public bool IsNotSection(string section, string path)
        {
            string[] sections;
            ReadAllIni(out sections, path);
            if (sections == null)
                return false;
            bool mflag = false;
            for (int i = 0; i < sections.Length; i++)
            {
                if (sections[i] == section)
                {
                    mflag = true;
                    break;
                }
            }
            if (mflag)
                return true;
            else
                return false;
        }


        /// <summary>
        /// 得到某个节点下面所有的key和value组合
        /// </summary>
        /// <param name="section"></param>
        /// <param name="keys"></param>
        /// <param name="values"></param>
        /// <param name="path"></param>
        /// <returns></returns>
        public int GetAllKeyValues(string section, out string[] keys, out string[] values, string path)
        {
            byte[] b = new byte[65535];
            GetPrivateProfileSection(section, b, b.Length, path);
            string s = System.Text.Encoding.Default.GetString(b);
            string[] tmp = s.Split((char)0);
            ArrayList result = new ArrayList();
            foreach (string r in tmp)
            {
                if (r != string.Empty)
                    result.Add(r);
            }
            keys = new string[result.Count];
            values = new string[result.Count];
            for (int i = 0; i < result.Count; i++)
            {
                string[] item = result[i].ToString().Split(new char[] { '=' });
                if (item.Length == 2)
                {
                    keys[i] = item[0].Trim();
                    values[i] = item[1].Trim();
                }
                else if (item.Length == 1)
                {
                    keys[i] = item[0].Trim();
                    values[i] = "";
                }
                else if (item.Length == 0)
                {
                    keys[i] = "";
                    values[i] = "";
                }
            }

            return 0;
        }

        /// <summary>
        /// 写入ini文件
        /// </summary>
        /// <param name="section">节</param>
        /// <param name="key">键</param>
        /// <param name="value">值</param>
        /// <param name="filePath">文件路径</param>
        /// <returns></returns>
        public void WriteIni(string IniFilePath, string section, string key, string value)
        {
            //string IniFilePath = @"F:/Setting.ini";
            WritePrivateProfileString(section, key, value, IniFilePath);
        }
        /// <summary>
        /// 删除节
        /// </summary>
        /// <param name="section">节</param>
        /// <param name="filePath"></param>
        /// <returns></returns>
        public long DeleteSection(string IniFilePath, string section)
        {
            //string IniFilePath = @"F:/Setting.ini";
            return WritePrivateProfileString(section, null, null, IniFilePath);
        }

        /// <summary>
        /// 删除键
        /// </summary>
        /// <param name="section">节</param>
        /// <param name="key">键</param>
        /// <param name="filePath">文件路径</param>
        /// <returns></returns>
        public long DeleteKey(string IniFilePath, string section, string key)
        {
            return WritePrivateProfileString(section, key, null, IniFilePath);
        }
    }
}
