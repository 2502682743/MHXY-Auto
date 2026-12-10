using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.ConfigIni
{
    public interface ILiangWRConfig
    {
        string ReadIni(string IniFilePath, string section, string key);

        int ReadAllIni(out string[] sections, string path);

        bool IsNotSection(string section, string path);

        int GetAllKeyValues(string section, out string[] keys, out string[] values, string path);

        void WriteIni(string IniFilePath, string section, string key, string value);

        long DeleteSection(string IniFilePath, string section);

        long DeleteKey(string IniFilePath, string section, string key);
    }
}
