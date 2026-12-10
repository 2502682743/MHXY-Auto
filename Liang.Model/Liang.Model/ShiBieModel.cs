using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Model
{
    public class ShiBieModel
    {
        public ShiBieModel()
        {
            CentreRect = new System.Drawing.Rectangle();
            BiaoQian = new List<string>();
            不启用精准比对 = true;
            中心区域识别 = false;
            置信度 = 0.3f;
            循环次数 = 1;
        }
        public System.Drawing.Rectangle CentreRect { get; set; }

        public List<string> BiaoQian { get; set; }

        public bool 不启用精准比对 { get; set; } = true;

        public bool 中心区域识别 { get; set; } = false;

        public float 置信度 { get; set; } = 0.5f;

        public int 循环次数 { get; set; } = 1;

        public string 图片 { get; set; }

    }
}
