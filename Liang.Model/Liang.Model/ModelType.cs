using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Model
{
    public enum ModelType
    {
        JX,
        LaoJun,
        renwu,
        TAB,
        DGZ,
        XRCJ,
        XRLQ,
        XRQR,
        XRJRW,
        ZDXL,

        #region DNF

        /// <summary>
        /// 返回城镇，角色死亡
        /// </summary>
        FHCZ,
        /// <summary>
        /// 确认
        /// </summary>
        QR,
        /// <summary>
        /// 奖励
        /// </summary>
        JL,
        /// <summary>
        /// 图2
        /// </summary>
        T2,
        /// <summary>
        /// 开始战斗
        /// </summary>
        KSZD,
        /// <summary>
        /// 目标图
        /// </summary>
        MBT,
        /// <summary>
        /// 通关标志
        /// </summary>
        TGFH,
        /// <summary>
        /// 断网
        /// </summary>
        DW,

        /// <summary>
        /// 海鸥
        /// </summary>
        HO,

        cailiao,
        guai,
        self
        #endregion
    }
}
