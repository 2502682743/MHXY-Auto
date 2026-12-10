using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.ConfigIni
{
    public class SysSeting
    {
        public static SysSeting Instance = new Lazy<SysSeting>(() => new SysSeting()).Value;

        public string 模型路径 = AppDomain.CurrentDomain.BaseDirectory + "ONNX";

        public bool 启用gpu = true;
        public int 高速模式 = 1;
        public string 模型名 = "best.onnx";
        public int 版本号 = 0;
        public bool 停止 = false;
        public int 显卡索引 = 0;
        public float 置信度 = 0.5f;
        public float iou = 0.3f;
        public bool 全局iou = false;

        public string SysParam = System.Environment.CurrentDirectory + "\\SysParam.ini";
        public string SVNPath = System.Environment.CurrentDirectory + "\\AUTOSVN.exe";

        #region 问道

        // 音乐文件的路径
        public string soundFilePath = "2301442833.mp3";

        /// <summary>
        /// 仙人
        /// </summary>
        public string XR { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XR";
        /// <summary>
        /// 老君查岗
        /// </summary>
        public string LaoJun { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\LaoJun";

        /// <summary>
        /// 老君答案
        /// </summary>
        public string LJDA { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\LJDA";
        /// <summary>
        /// 仙人赐教
        /// </summary>
        public string XRCJ { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XRCJ";

        /// <summary>
        /// 领取仙人任务
        /// </summary>
        public string XRLQ { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XRLQ";

        /// <summary>
        /// 领取仙人任务后  全民传送确认
        /// </summary>
        public string XRQR { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XRQR";

        /// <summary>
        /// 柳如烟处接任务
        /// </summary>
        public string XRJRW { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XRJRW";

        /// <summary>
        /// 角色TAB
        /// </summary>
        public string TAB { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\TAB";

        /// <summary>
        /// 继续
        /// </summary>
        public string JX { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\JX";
        public string JX_QR { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\JX\QR";

        /// <summary>
        /// 自动寻路
        /// </summary>
        public string ZDXL { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\ZDXL";

        /// <summary>
        /// 帮派具体任务
        /// </summary>
        public string BP_RW { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\BP_RW";
        public string XS_RW { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XS_RW";
        /// <summary>
        /// 帮派具体任务确认
        /// </summary>
        public string BP_RW_QR { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\BP_RW_QR";
        public string SD_RW_QR { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\SD_RW_QR";
        public string SD_RWexist { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\SD_RWexist";
        public string XS_RW_QR { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XS_RW_QR";
        /// <summary>
        /// 帮派具体任务存在标志
        /// </summary>
        public string BP_RW_existBZ { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\BP_RW_existBZ";
        /// <summary>
        /// 悬赏具体任务存在标志
        /// </summary>
        public string XS_RW_existBZ { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XS_RW_existBZ";

        public string XS_RW_exist { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XS_RW_existBZ\Exist";
        /// <summary>
        /// 队员怪标志
        /// </summary>
        public string XS_RW_DYGuai { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XS_RW_existBZ\DYGuai";

        /// <summary>
        /// ESC 中的帮派标志
        /// </summary>
        public string BP_InFlag { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\BP_InFlag";
        public string XS_InFlag { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XS_InFlag";

        /// <summary>
        /// 战斗中
        /// </summary>
        public string BP_ing { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\BP_ing";


        public string XS_XSL { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XS_XSL";
        /// <summary>
        /// 强力驱魔香
        /// </summary>
        public string XS_QLQMX { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XS_QLQMX";

        public string XS_WC { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XS_WC";
        /// <summary>
        /// 悬赏奖励
        /// </summary>
        public string XS_JL { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XS_JL";

        /// <summary>
        /// 悬赏领主界面标识
        /// </summary>
        public string XS_XSLe { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\XS_XSLe";

        /// <summary>
        /// 聊天记录查询
        /// </summary>
        public string LTCX { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\LTCX";

        /// <summary>
        /// 聊天记录查询--当前
        /// </summary>
        public string LTCX_DQ { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\LTCX\DQ";

        /// <summary>
        /// 聊天中的悬赏令
        /// </summary>
        public string LTCX_XSL { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\LTCX\XSL";

        /// <summary>
        /// 助人为乐
        /// </summary>
        public string ZRWL_ESC { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\ZRWL\ESC";

        public string ZRWL_QR { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\ZRWL\QR";
        /// <summary>
        /// 五雷
        /// </summary>
        public string ZRWL_WL { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\ZRWL\WL";

        public string ZRWL_JL_JX { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\ZRWL\JL_JX";
        public string ZRWL_JL_DH { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\ZRWL\JL_DH";
        public string ZRWL_JL_QN { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\ZRWL\JL_QN";
        public string ZRWL_YYJL { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\ZRWL\YYJL";

        /// <summary>
        /// 初始化
        /// </summary>
        public string CSH_exist { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\CSH\exist";
        public string CSH_YJLQ { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\CSH\YJLQ";
        public string CSH_DW { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\CSH\DW";
        public string CSH_YJDW { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\CSH\YJDW";

        /// <summary>
        /// 浮生录
        /// </summary>
        public string FSL_exist { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\FSL\exist";
        public string FSL_HSJ { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\FSL\HSJ";
        public string FSL_ZNCZ { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\FSL\ZNCZ";
        public string FSL_ZX { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\FSL\ZX";
        public string FSL_flag { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\FSL\flag";
        /// <summary>
        /// 师门
        /// </summary>
        public string SM { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\SM";

        /// <summary>
        /// 兑兑乐
        /// </summary>
        public string DDL { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\DDL";
        public string DDL_QR { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\DDL_QR";

        /// <summary>
        /// 指引
        /// </summary>
        public string ZY { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\ZY";

        /// <summary>
        /// 情人节-折花赠佳人
        /// </summary>
        public string QRJ { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QRJ";
        /// <summary>
        /// 情人节-折花赠佳人-奖励
        /// </summary>
        public string QRJ_JL { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QRJ\JL";

        /// <summary>
        /// 通天塔，ECS任务列表
        /// </summary>
        public string TTT_exist_esc { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\TTT\exist_esc";
        public string ESC { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\ESC";
        /// <summary>
        /// 通天塔，主界面任务列表
        /// </summary>
        public string TTT_exist_RW { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\TTT\exist_RW";
        /// <summary>
        /// 通天塔，对话确认
        /// </summary>
        public string TTT_QR { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\TTT\QR";
        /// <summary>
        /// 通天塔，挑战星君
        /// </summary>
        public string TTT_XJ { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\TTT\XJ";


        /// <summary>
        /// 是否已经在封印之地
        /// </summary>
        public string QDB_exist { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\exist";
        public string QDB_地煞选中 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\地煞选中";
        public string QDB_地煞 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\地煞";
        public string QDB_天罡选中 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\天罡选中";
        public string QDB_天罡 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\天罡";
        public string QDB_设置 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\设置";
        public string QDB_终止 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\终止";
        public string QDB_QR { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\QR";
        public string QDB_IN { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\IN";
        public string QDB_YW { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\YW";
        public string QDB_Exit { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\Exit";
        public string QDB_Exit_Quit { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\Exit\Quit";
        public string QDB_YW_QR { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\YW\QR";
        public string QDB_妖王来袭 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QDB\妖王来袭";
        /// <summary>
        /// 五脉争锋组队列表
        /// </summary>
        public string wumai_ZDQQ { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\wumai\ZDQQ";
        /// <summary>
        /// 五脉争锋允许组队
        /// </summary>
        public string wumai_ZDQQ_XXJD { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\wumai\ZDQQ\XXJD";
        /// <summary>
        /// 玩家已在队伍中
        /// </summary>
        public string wumai_ZDQQ_WJYZDWZ { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\wumai\ZDQQ\WJYZDWZ";
        /// <summary>
        /// 拒绝进队
        /// </summary>
        public string wumai_ZDQQ_JJ { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\wumai\ZDQQ\JJ";
        /// <summary>
        /// 队伍界面组队列表亮起
        /// </summary>
        public string wumai_ZDQQ_LB { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\wumai\ZDQQ\LB";
        /// <summary>
        /// 存在申请信息
        /// </summary>
        public string wumai_ZDQQ_XXJD_LB { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\wumai\ZDQQ\XXJD\LB";
        public string wumai_返回主界面 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\wumai\FHZJM";
        /// <summary>
        /// 五脉怪
        /// </summary>
        public string wumai_Guai { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\wumai\Guai";
        /// <summary>
        /// 五脉二次确认
        /// </summary>
        public string wumai_ECQR { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\wumai\JL";

        /// <summary>
        /// 五脉灯泡
        /// </summary>
        public string wumai_DP { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\wumai\DP";
        /// <summary>
        /// 确认按钮
        /// </summary>
        public string QRAN { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\QRAN";
        /// <summary>
        /// 如意
        /// </summary>
        public string RYTS_RY { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\RYTS\RY";
        public string RYTS_RY_RY { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\RYTS\RY\RY";

        public string RYTS_SB { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\RYTS\SB";
        /// <summary>
        /// 宠物天书
        /// </summary>
        public string RYTS_TS { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\RYTS\TS";
        public string RYTS_TS_CW { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\RYTS\TS\CW";
        public string RYTS_TS_JN { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\RYTS\TS\JN";
        public string RYTS_TS_TS { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\RYTS\TS\TS";
        public string RYTS_TS_驯养 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\RYTS\TS\驯养";
        /// <summary>
        /// 返回主界面
        /// </summary>
        public string RYTS_ESC { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\RYTS\ESC";

        public string 自动_ESC { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\自动\ESC";
        public string 自动_开始 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\自动\开始";
        public string 自动_END { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\自动\END";
        public string 自动模式_齿轮 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\自动模式\齿轮";
        public string 自动模式_模式一 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\自动模式\模式一";
        public string 自动模式_模式二 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\自动模式\模式二";
        public string 自动模式_确认 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\自动模式\确认";
        public string 修行_柳如尘 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\修行\柳如尘";
        public string 修行_全民传送 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\修行\全民传送";
        public string 古城任务_奖励 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\古城任务\奖励";
        public string 古城任务_提交任务 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\古城任务\提交任务";
        public string 古城任务_领取任务 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\古城任务\领取任务";
        public string 古城任务_任务确认 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\古城任务\任务确认";
        public string 古城任务_是否存在古城任务 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\古城任务\是否存在古城任务";

        public string 出生地 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\出生地\出生地";
        public string 一键组队 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\出生地\一键组队";
        public string 角色 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\出生地\角色";

        public string 探索世界_是否存在任务 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\探索世界\是否存在任务";
        public string 探索世界_任务 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\探索世界\任务";
        public string 探索世界_任务_咒语 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\探索世界\任务\咒语";

        public string 探索世界_领取任务 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\探索世界\领取任务";
        public string 探索世界_对话框 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\探索世界\对话框";

        public string 探索世界_任务确认 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\探索世界\任务确认";


        public string 域外逐鹿_是否存在任务 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\域外逐鹿\是否存在任务";
        public string 域外逐鹿_ESC任务 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\域外逐鹿\ESC任务";
        public string 域外逐鹿_领取任务 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\域外逐鹿\领取任务";
        public string 域外逐鹿_领取任务_确认 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\域外逐鹿\领取任务\确认";
        public string 域外逐鹿_领取任务_刷新 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\域外逐鹿\领取任务\刷新";
        public string 域外逐鹿_奖励 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\域外逐鹿\奖励";
        public string 域外逐鹿_任务标志 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\域外逐鹿\任务标志";
        public string 域外逐鹿_进入任务 { get; set; } = $@"{AppDomain.CurrentDomain.BaseDirectory}Image\域外逐鹿\进入任务";
        #endregion

    }

}
