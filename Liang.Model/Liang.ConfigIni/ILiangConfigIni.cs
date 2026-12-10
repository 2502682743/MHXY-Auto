using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.ConfigIni
{
    public interface ILiangConfigIni
    {
        /// <summary>
        /// 保存配置
        /// </summary>
        /// <param name="type">ini名称</param>
        /// <param name="key"></param>
        /// <param name="value"></param>
        (bool success, string mgs) Save(IniType type, string key, int index, string value, string Tkey = "");
        (bool success, string mgs) Save(IniType type, string key, string value, string Tkey = "");

        Task<(bool success, string mgs)> SaveAsync(IniType type, string key, int index, string value, string Tkey = "");

        bool Delete(IniType type, string key, int index, string Tkey = "");

        string ReadIni(string IniFilePath, string section, string key);

        (bool success, string value, string mgs) ReadSingle(IniType type, string key, int index, string defaultVal = "", string Tkey = "");

        (bool success, decimal value, string mgs) ReadSingleToDecimal(IniType type, string key, int index, decimal defaultVal = 0, string Tkey = "");

        (bool success, decimal value, string mgs) ReadSingleToDecimal(string Dir, string section, string key, int index, decimal defaultVal = 0);

        (bool success, bool value, string mgs) ReadSingleToBool(IniType type, string key, int index, string Tkey = "");


        (bool success, string value, string mgs) ReadSingle(IniType type, string key, string defaultVal = "", string Tkey = "");

        (bool success, decimal value, string mgs) ReadSingleToDecimal(IniType type, string key, decimal defaultVal = 0, string Tkey = "");

        (bool success, decimal value, string mgs) ReadSingleToDecimal(string Dir, string section, string key, decimal defaultVal = 0);

        (bool success, bool value, string mgs) ReadSingleToBool(IniType type, string key, string Tkey = "");
    }
}
