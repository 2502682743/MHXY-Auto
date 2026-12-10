using Liang.ConfigIni;
using Liang.Model;
using PaddleOCRSharp;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Common.Win
{
    public class PaddleOCRHlep
    {
        static private PaddleOCREngine engine;          // 快速引擎（PP-OCRv4 移动版）：所有识别都先走它
        static private PaddleOCREngine engine高精度;     // 高精度引擎（PP-OCRv4 服务端）：懒加载，仅在快速结果可疑时启用
        static private PaddleStructureEngine structengine;
        static bool Init = false;

        // ===== 两级识别（速度/质量兼顾）=====
        // 策略：先由快速引擎识别；只有结果「可疑」时，才用高精度引擎复核一次并取更优结果。
        // 高精度引擎按需懒加载（服务端模型约 200MB），未部署服务端模型或初始化失败时自动退化为单级识别。
        private const float 可疑置信度阈值 = 0.85f;   // 任一文本块置信度低于此值即判定可疑
        private static bool 高精度引擎已尝试初始化 = false;
        private static readonly object 高精度引擎锁 = new object();
        // 统计（不写日志，避免污染产线输出）
        public static int 两级识别总次数 = 0;
        public static int 高精度复核次数 = 0;
        public static int 高精度优先次数 = 0;   // 数字类识别（默认直接用高精度引擎）次数

        public static bool IniPaddleOCR()
        {
            try
            {
                // 0. 统一走 CPU 推理：不是所有用户都有（或装了）CUDA/GPU，GPU 缺失时 Paddle 会静默回退 CPU，
                //    反而带来不可预期的耗时。DetectText 固定 CPU，保证所有机器行为一致。
                bool 使用GPU = false;

                // 1. 配置OCR模型参数
                // PP-OCRv4 服务端模型精度更高，但体积约为移动版的 4 倍，CPU 推理过慢，
                // 因此仅在 GPU 可用时启用；CPU 下统一使用轻量移动版。
                OCRModelConfig config = null;
                string 程序目录 = AppDomain.CurrentDomain.BaseDirectory;
                string ocrServerDir = Path.Combine(程序目录, "PP-OCRv4_server");
                string ocrDetServer = Path.Combine(ocrServerDir, "ch_PP-OCRv4_det_server_infer");
                string ocrRecServer = Path.Combine(ocrServerDir, "ch_PP-OCRv4_rec_server_infer");
                string ocrKeys = Path.Combine(ocrServerDir, "ppocr_keys.txt");
                // 方向分类器模型：服务端模型包不含 cls，必须显式指向默认移动版分类器。
                // 若此处留空（null），native 层 Initialize 会解空指针并抛 AccessViolationException（0x80004003）。
                string ocrClsDefault = Path.Combine(程序目录, "inference", "ch_ppocr_mobile_v2.0_cls_infer");
                bool 服务端模型齐全 = Directory.Exists(ocrDetServer) && Directory.Exists(ocrRecServer)
                                     && Directory.Exists(ocrClsDefault) && File.Exists(ocrKeys);
                // CPU 环境下默认不使用服务端模型（太慢）；确需精度可将此开关置 true
                const bool CPU下仍使用服务端模型 = false;
                bool 使用服务端模型 = 服务端模型齐全 && (使用GPU || CPU下仍使用服务端模型);
                if (使用服务端模型)
                {
                    config = new OCRModelConfig
                    {
                        det_infer = ocrDetServer,
                        cls_infer = ocrClsDefault,   // 关键：不能为 null
                        rec_infer = ocrRecServer,
                        keys = ocrKeys
                    };
                    Console.WriteLine("PaddleOCR：已启用 PP-OCRv4 服务端模型（高精度）");
                }
                else
                {
                    Console.WriteLine(服务端模型齐全
                        ? "PaddleOCR：CPU 推理模式，服务端模型过慢，使用默认移动版"
                        : "PaddleOCR：未找到完整服务端模型，使用默认移动版");
                }

                // 2. 配置OCR引擎参数（CPU 推理调优）
                OCRParameter ocrParameter = new OCRParameter
                {
                    use_gpu = 使用GPU,               // DetectText 固定 CPU 推理
                    gpu_id = 0,
                    gpu_mem = 使用服务端模型 ? 4000 : 512,      // GPU显存限制（仅 GPU 模式生效）
                    // CPU 线程数：按本机逻辑处理器数取值，并限制在 4~16，避免线程过多反而变慢
                    cpu_math_library_num_threads = Math.Max(4, Math.Min(Environment.ProcessorCount, 16)),
                    enable_mkldnn = true,            // CPU 下启用 MKLDNN 加速
                    // 检测边长：CPU 下由 960 降到 640，检测耗时随边长平方增长，可显著提速
                    max_side_len = 使用GPU ? 960 : 640
                };

                // 3. 初始化OCR引擎（带GPU配置）；服务端模型初始化失败时自动回退移动版
                try
                {
                    engine = new PaddleOCREngine(config, ocrParameter);
                }
                catch (Exception ex) when (config != null)
                {
                    Console.WriteLine($"PaddleOCR：服务端模型初始化失败（{ex.Message}），回退默认移动版");
                    config = null;
                    engine = new PaddleOCREngine(config, ocrParameter);
                }

                // 4. 配置表格识别参数
                StructureModelConfig structureModelConfig = null; // 保持默认模型路径

                // 5. 配置表格识别的GPU参数
                StructureParameter structureParameter = new StructureParameter
                {
                    use_gpu = 使用GPU,   // 与文字识别保持一致：统一 CPU，避免无 CUDA 机器上回退耗时
                    gpu_id = 0,
                    gpu_mem = 512       // GPU显存限制（仅 GPU 模式生效）
                };

                // 6. 初始化表格识别引擎
                structengine = new PaddleStructureEngine(structureModelConfig, structureParameter);

                Init = true;
                return Init;
            }
            catch (Exception ex)
            {
                // 建议记录具体错误信息
                Console.WriteLine($"PaddleOCR初始化失败: {ex.Message}");
                return false;
            }
        }


        public static (bool res, string Text) DetectText(string FilePath, bool 高精度优先 = false)
        {
            if (!Init)
                return (false, string.Empty);

            var imagebyte = File.ReadAllBytes(FilePath);

            OCRResult ocrResult = 两级识别(imagebyte, 高精度优先);

            return (true, ocrResult.Text);
        }


        public static (bool res, string Text) DetectText(Bitmap bmp, bool 高精度优先 = false)
        {
            if (!Init)
                return (false, string.Empty);

            // 先转字节：两级识别需复用同一份图像数据，且位图可立即释放
            var imagebyte = 位图转字节(bmp);

            bmp.Dispose();

            OCRResult ocrResult = 两级识别(imagebyte, 高精度优先);

            return (true, ocrResult.Text);
        }

        public static (bool res, OCRResult Text) OCRDetectText(Bitmap bmp, bool 高精度优先 = false)
        {
            if (!Init)
                return (false, null);

            var imagebyte = 位图转字节(bmp);

            bmp.Dispose();

            OCRResult ocrResult = 两级识别(imagebyte, 高精度优先);

            return (true, ocrResult);
        }

        #region 两级识别（速度/质量兼顾）

        /// <summary>
        /// 两级识别：先用快速引擎（移动版）识别，结果可疑时才用高精度引擎（服务端）复核并取更优结果。
        /// </summary>
        /// <param name="高精度优先">数字类识别传 true：直接用高精度引擎识别，识别不到再退回快速引擎</param>
        private static OCRResult 两级识别(byte[] imagebyte, bool 高精度优先 = false)
        {
            两级识别总次数++;

            // 数字类识别：数字误识代价高（等级/次数判定直接受其影响），默认直接用高精度引擎
            if (高精度优先)
            {
                高精度优先次数++;

                var 高精度引擎优先 = 获取高精度引擎();
                if (高精度引擎优先 != null)
                {
                    try
                    {
                        var 结果 = 高精度引擎优先.DetectText(imagebyte);
                        if (结果 != null && 结果.TextBlocks != null && 结果.TextBlocks.Count > 0
                            && !结果.TextBlocks.All(b => string.IsNullOrWhiteSpace(b.Text)))
                            return 结果;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"PaddleOCR：高精度引擎识别失败，退回快速引擎：{ex.Message}");
                    }
                }
                // 高精度不可用或没识别出内容 → 继续走下面的快速引擎路径
            }

            OCRResult 快速结果 = null;
            try
            {
                快速结果 = engine.DetectText(imagebyte);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"PaddleOCR：快速引擎识别失败：{ex.Message}");
            }

            // 兜底：快速引擎异常时返回空结果，交由高精度引擎复核（避免调用方拿到 null）
            if (快速结果 == null)
                快速结果 = new OCRResult();

            if (!结果可疑(快速结果))
                return 快速结果;

            var 高精度引擎 = 获取高精度引擎();
            if (高精度引擎 == null)
                return 快速结果;

            try
            {
                var 复核结果 = 高精度引擎.DetectText(imagebyte);

                高精度复核次数++;

                // 仅在高精度结果有效且整体置信度不低于快速结果时才采用，避免"更慢还更差"
                if (复核结果 != null && 复核结果.TextBlocks != null && 复核结果.TextBlocks.Count > 0
                    && 平均置信度(复核结果) >= 平均置信度(快速结果))
                    return 复核结果;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"PaddleOCR：高精度引擎复核失败，沿用快速结果：{ex.Message}");
            }

            return 快速结果;
        }

        /// <summary>
        /// 判定识别结果是否可疑（需要高精度复核）：无结果 / 全空 / 存在低置信度文本块
        /// </summary>
        private static bool 结果可疑(OCRResult result)
        {
            if (result == null || result.TextBlocks == null || result.TextBlocks.Count == 0)
                return true;

            if (result.TextBlocks.All(b => string.IsNullOrWhiteSpace(b.Text)))
                return true;

            foreach (var block in result.TextBlocks)
            {
                if (block.Score < 可疑置信度阈值)
                    return true;
            }

            return false;
        }

        private static float 平均置信度(OCRResult result)
        {
            if (result == null || result.TextBlocks == null || result.TextBlocks.Count == 0)
                return 0f;

            return result.TextBlocks.Average(b => b.Score);
        }

        /// <summary>
        /// 懒加载高精度引擎：仅在首次遇到可疑结果时初始化；服务端模型缺失或初始化失败则永久退化为单级识别。
        /// </summary>
        private static PaddleOCREngine 获取高精度引擎()
        {
            if (engine高精度 != null)
                return engine高精度;

            lock (高精度引擎锁)
            {
                if (engine高精度 != null)
                    return engine高精度;

                if (高精度引擎已尝试初始化)
                    return null;

                高精度引擎已尝试初始化 = true;

                try
                {
                    var config = 构造服务端模型配置();
                    if (config == null)
                        return null;

                    var parameter = new OCRParameter
                    {
                        use_gpu = false,                 // 与快速引擎一致：统一 CPU 推理
                        cpu_math_library_num_threads = Math.Max(4, Math.Min(Environment.ProcessorCount, 16)),
                        enable_mkldnn = true,
                        max_side_len = 640               // CPU 下控制检测边长，兼顾耗时
                    };

                    engine高精度 = new PaddleOCREngine(config, parameter);
                    Console.WriteLine("PaddleOCR：高精度引擎（PP-OCRv4 服务端）已就绪，仅在快速识别结果可疑时启用");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"PaddleOCR：高精度引擎初始化失败，仅使用快速引擎：{ex.Message}");
                    engine高精度 = null;
                }

                return engine高精度;
            }
        }

        /// <summary>
        /// 构造服务端模型配置；模型文件不完整时返回 null。
        /// 注意 cls_infer 必须显式赋值，为 null 会导致 native 层解空指针（AccessViolationException）。
        /// </summary>
        private static OCRModelConfig 构造服务端模型配置()
        {
            string 程序目录 = AppDomain.CurrentDomain.BaseDirectory;
            string ocrServerDir = Path.Combine(程序目录, "PP-OCRv4_server");
            string ocrDetServer = Path.Combine(ocrServerDir, "ch_PP-OCRv4_det_server_infer");
            string ocrRecServer = Path.Combine(ocrServerDir, "ch_PP-OCRv4_rec_server_infer");
            string ocrKeys = Path.Combine(ocrServerDir, "ppocr_keys.txt");
            string ocrClsDefault = Path.Combine(程序目录, "inference", "ch_ppocr_mobile_v2.0_cls_infer");

            if (!Directory.Exists(ocrDetServer) || !Directory.Exists(ocrRecServer)
                || !Directory.Exists(ocrClsDefault) || !File.Exists(ocrKeys))
                return null;

            return new OCRModelConfig
            {
                det_infer = ocrDetServer,
                cls_infer = ocrClsDefault,
                rec_infer = ocrRecServer,
                keys = ocrKeys
            };
        }

        /// <summary>
        /// 位图转 PNG 字节，便于两级识别复用同一份数据
        /// </summary>
        private static byte[] 位图转字节(Bitmap bmp)
        {
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                return ms.ToArray();
            }
        }

        #endregion
    }
}
