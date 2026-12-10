using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.ConfigIni
{
    public class LiangConfigIniController : ILiangConfigIni
    {
        ILiangWRConfig LiangWRConfig { get; set; }
        ILiangLog LiangLog { get; set; }

        public LiangConfigIniController(ILiangWRConfig liangWRConfig, ILiangLog liangLog)
        {
            this.LiangWRConfig = liangWRConfig;
            this.LiangLog = liangLog;
        }

        public bool Delete(IniType type, string key, int index, string Tkey = "")
        {
            string Dir = string.Empty;
            string section = string.Empty;

            var parameter = parameterCalibration(out Dir, out section, index, type, key, Tkey);

            if (!parameter.success)
            {
                this.LiangLog.RecordLog($"{Dir}\r\n{section}\r\n{type}\r\n{key}\r\n-------Save----------------");
                return false;
            }

            if (key.Length > 0 && key[0] == '_')
                key = key.Remove(0, 1);

            this.LiangWRConfig.DeleteKey(Dir, section, key);

            return true;
        }

        public string ReadIni(string IniFilePath, string section, string key)
        {
            return this.LiangWRConfig.ReadIni(IniFilePath, section, key);
        }

        public (bool success, string value, string mgs) ReadSingle(IniType type, string key, int index, string defaultVal = "", string Tkey = "")
        {
            string Dir = string.Empty;
            string section = string.Empty;

            var parameter = parameterCalibration(out Dir, out section, index, type, key, Tkey);


            if (key.Length > 0 && key[0] == '_')
                key = key.Remove(0, 1);

            string value = this.LiangWRConfig.ReadIni(Dir, section, key);

            if (string.IsNullOrEmpty(value) && !string.IsNullOrEmpty(defaultVal))
                value = defaultVal;
            return (true, value, "");
        }
        public (bool success, bool value, string mgs) ReadSingleToBool(IniType type, string key, int index, string Tkey = "")
        {
            string Dir = string.Empty;
            string section = string.Empty;

            var parameter = parameterCalibration(out Dir, out section, index, type, key, Tkey);

            if (!parameter.success)
            {
                this.LiangLog.RecordLog($"{Dir}\r\n{section}\r\n{type}\r\n{key}");
                return (parameter.success, false, parameter.mgs);
            }

            if (key.Length > 0 && key[0] == '_')
                key = key.Remove(0, 1);

            bool value = false;

            string ReadInivalue = this.LiangWRConfig.ReadIni(Dir, section, key);

            if (ReadInivalue == "1")
                ReadInivalue = "True";
            else if (ReadInivalue == "0")
                ReadInivalue = "False";

            if (!bool.TryParse(ReadInivalue, out value))
            {
                this.LiangLog.RecordLog($"{Dir}, {section}, {key}。转换错误，但值为空");

                if (!string.IsNullOrEmpty(ReadInivalue))
                {
                    throw new Exception($"{Dir}, {section}, {key}。转换错误");
                }
            }

            return (true, value, "");
        }
        public (bool success, decimal value, string mgs) ReadSingleToDecimal(IniType type, string key, int index, decimal defaultVal = 0, string Tkey = "")
        {
            string Dir = string.Empty;
            string section = string.Empty;

            var parameter = parameterCalibration(out Dir, out section, index, type, key, Tkey);

            if (!parameter.success)
            {
                this.LiangLog.RecordLog($"{Dir}\r\n{section}\r\n{type}\r\n{key}");
                return (parameter.success, defaultVal, parameter.mgs);
            }
            if (key.Length > 0 && key[0] == '_')
                key = key.Remove(0, 1);

            decimal value = defaultVal;

            string mgs = this.LiangWRConfig.ReadIni(Dir, section, key);

            if (!decimal.TryParse(mgs, out value))
            {
                value = defaultVal;
                this.LiangLog.RecordLog($"{Dir}, {section}, {key}。转换错误");
                if (!string.IsNullOrEmpty(mgs))
                {
                    throw new Exception($"{Dir}, {section}, {key}。转换错误");
                }
            }

            return (true, value, "");
        }
        public (bool success, decimal value, string mgs) ReadSingleToDecimal(string Dir, string section, string key, int index, decimal defaultVal = 0)
        {
            if (key.Length > 0 && key[0] == '_')
                key = key.Remove(0, 1);

            decimal value = defaultVal;

            string mgs = this.LiangWRConfig.ReadIni(Dir, section, key);

            if (!decimal.TryParse(mgs, out value))
            {
                value = defaultVal;
                this.LiangLog.RecordLog($"{Dir}, {section}, {key}。转换错误");
                if (!string.IsNullOrEmpty(mgs))
                {
                    throw new Exception($"{Dir}, {section}, {key}。转换错误");
                }
            }

            return (true, value, "");
        }


        public (bool success, string value, string mgs) ReadSingle(IniType type, string key, string defaultVal = "", string Tkey = "")
        {
            string Dir = string.Empty;
            string section = string.Empty;

            var parameter = parameterCalibration(out Dir, out section, 0, type, key, Tkey);


            if (key.Length > 0 && key[0] == '_')
                key = key.Remove(0, 1);

            string value = this.LiangWRConfig.ReadIni(Dir, section, key);

            if (string.IsNullOrEmpty(value) && !string.IsNullOrEmpty(defaultVal))
                value = defaultVal;
            return (true, value, "");
        }
        public (bool success, bool value, string mgs) ReadSingleToBool(IniType type, string key, string Tkey = "")
        {
            string Dir = string.Empty;
            string section = string.Empty;

            var parameter = parameterCalibration(out Dir, out section, 0, type, key, Tkey);

            if (!parameter.success)
            {
                this.LiangLog.RecordLog($"{Dir}\r\n{section}\r\n{type}\r\n{key}");
                return (parameter.success, false, parameter.mgs);
            }

            if (key.Length > 0 && key[0] == '_')
                key = key.Remove(0, 1);

            bool value = false;

            string ReadInivalue = this.LiangWRConfig.ReadIni(Dir, section, key);

            if (ReadInivalue == "1")
                ReadInivalue = "True";
            else if (ReadInivalue == "0")
                ReadInivalue = "False";

            if (!bool.TryParse(ReadInivalue, out value))
            {
                this.LiangLog.RecordLog($"{Dir}, {section}, {key}。转换错误，但值为空");

                if (!string.IsNullOrEmpty(ReadInivalue))
                {
                    throw new Exception($"{Dir}, {section}, {key}。转换错误");
                }
            }

            return (true, value, "");
        }
        public (bool success, decimal value, string mgs) ReadSingleToDecimal(IniType type, string key, decimal defaultVal = 0, string Tkey = "")
        {
            string Dir = string.Empty;
            string section = string.Empty;

            var parameter = parameterCalibration(out Dir, out section, 0, type, key, Tkey);

            if (!parameter.success)
            {
                this.LiangLog.RecordLog($"{Dir}\r\n{section}\r\n{type}\r\n{key}");
                return (parameter.success, defaultVal, parameter.mgs);
            }
            if (key.Length > 0 && key[0] == '_')
                key = key.Remove(0, 1);

            decimal value = defaultVal;

            string mgs = this.LiangWRConfig.ReadIni(Dir, section, key);

            if (!decimal.TryParse(mgs, out value))
            {
                value = defaultVal;
                this.LiangLog.RecordLog($"{Dir}, {section}, {key}。转换错误");
                if (!string.IsNullOrEmpty(mgs))
                {
                    throw new Exception($"{Dir}, {section}, {key}。转换错误");
                }
            }

            return (true, value, "");
        }
        public (bool success, decimal value, string mgs) ReadSingleToDecimal(string Dir, string section, string key, decimal defaultVal = 0)
        {
            if (key.Length > 0 && key[0] == '_')
                key = key.Remove(0, 1);

            decimal value = defaultVal;

            string mgs = this.LiangWRConfig.ReadIni(Dir, section, key);

            if (!decimal.TryParse(mgs, out value))
            {
                value = defaultVal;
                this.LiangLog.RecordLog($"{Dir}, {section}, {key}。转换错误");
                if (!string.IsNullOrEmpty(mgs))
                {
                    throw new Exception($"{Dir}, {section}, {key}。转换错误");
                }
            }

            return (true, value, "");
        }



        public (bool success, string mgs) Save(IniType type, string key, int index, string value, string Tkey = "")
        {
            string Dir = string.Empty;
            string section = string.Empty;

            var parameter = parameterCalibration(out Dir, out section, index, type, key, Tkey);

            if (!parameter.success)
            {
                this.LiangLog.RecordLog($"{Dir}\r\n{section}\r\n{type}\r\n{key}\r\n-------Save----------------");
                return parameter;
            }

            if (key.Length > 0 && key[0] == '_')
                key = key.Remove(0, 1);

            this.LiangWRConfig.WriteIni(Dir, section, key, value);

            return (true, "");
        }

        public (bool success, string mgs) Save(IniType type, string key, string value, string Tkey = "")
        {
            string Dir = string.Empty;
            string section = string.Empty;

            var parameter = parameterCalibration(out Dir, out section, 0, type, key, Tkey);

            if (!parameter.success)
            {
                this.LiangLog.RecordLog($"{Dir}\r\n{section}\r\n{type}\r\n{key}\r\n-------Save----------------");
                return parameter;
            }

            if (key.Length > 0 && key[0] == '_')
                key = key.Remove(0, 1);

            this.LiangWRConfig.WriteIni(Dir, section, key, value);

            return (true, "");
        }
        public Task<(bool success, string mgs)> SaveAsync(IniType type, string key, int index, string value, string Tkey = "")
        {
            return Task.Run(() =>
            {
                return this.Save(type, key, index, value, Tkey);
            });
        }

        private (bool success, string mgs) parameterCalibration(out string Dir, out string section, int index, IniType type, string key, string Tkey = "")
        {
            if (!string.IsNullOrEmpty(Tkey))
            {
                key = Tkey;
            }

            switch (type)
            {
                case IniType.SysParam:
                    Dir = SysSeting.Instance.SysParam;
                    section = $"sys{index}";
                    EmSysParam SysParam;

                    if (!Enum.TryParse(key, out SysParam))
                        throw new Exception($"{key}字符串不在枚举中");

                    break;

                default:
                    Dir = "";
                    section = "";
                    throw new Exception($"{key}字符串不在枚举中");
            }

            return (true, "");
        }

    }
}
