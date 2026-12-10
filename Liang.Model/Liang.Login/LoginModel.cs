using Liang.ConfigIni;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Login
{
    internal class LoginModel : INotifyPropertyChanged
    {
        public ILiangConfigIni LiangConfigIni { get; set; }

        private bool _IsIndeterminate;

        public bool IsIndeterminate
        {
            get { return _IsIndeterminate; }
            set
            {
                _IsIndeterminate = value;
                OnPropertyChanged(nameof(IsIndeterminate));
            }
        }

        private bool myLoginIsEnabled = true;

        public bool LoginIsEnabled
        {
            get { return myLoginIsEnabled; }
            set
            {
                myLoginIsEnabled = value;

                OnPropertyChanged(nameof(LoginIsEnabled));
            }
        }

        private bool _IsAutoLoginEnabled = true;

        public bool IsAutoLoginEnabled
        {
            get { return _IsAutoLoginEnabled; }
            set
            {
                _IsAutoLoginEnabled = value;

                this.LiangConfigIni.Save(IniType.SysParam, EmSysParam.IsAutoLoginEnabled.ToString(), value.ToString());

                OnPropertyChanged(nameof(IsAutoLoginEnabled));
            }
        }
        

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
