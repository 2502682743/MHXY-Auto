using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Model
{
    public class yolo数据
    {
        /// <summary>
        /// 用于存放6个基本数据:中心x,中心y,宽,高,置信度,标签索引；如果是obb模型会返回7个数据,最后是旋转角度r；如使用了分类模型,则只会返回2个数据,分别代表置信度和标签索引
        /// </summary>
        public float[] 基本数据 { get; set; }
        /// <summary>
        /// 初期用于存放分割模型的32个mask数据,在后处理中,会对该值重新赋予一个还原后的掩膜数据。它是由0和1组成的矩阵，1代表掩膜部分、掩膜的起始坐标就是对应目标检测框的左上角,你可以理解成,这个掩膜跟检测框一样大,你通过检测框的坐标,就知道掩膜的坐标了
        /// </summary>
        public Mat 掩膜数据 { get; set; }
        /// <summary>
        /// 使用pose模型的关键点信息
        /// </summary>
        public Pose[] 关键点 { get; set; }
        /// <summary>
        /// 小于标准值
        /// </summary>
        public bool Lessthan { get; set; }
    }
    public class Pose
    {
        /// <summary>
        /// pose点的x坐标
        /// </summary>
        public float X { get; set; }
        /// <summary>
        /// post点的y坐标
        /// </summary>
        public float Y { get; set; }
        /// <summary>
        /// pose点的可信度,当该值较低时,实际大概率是在框外面,一般以0.5为阈值
        /// </summary>
        public float V { get; set; }
    }

    public class Shape
    {
        public string label { get; set; }
        public List<List<double>> points { get; set; }
        public object group_id { get; set; }
        public string shape_type { get; set; }
        public object flags { get; set; }
    }

    public class ImageData
    {
        public string version { get; set; }
        public Dictionary<string, object> flags { get; set; }
        public List<Shape> shapes { get; set; }
        public string imagePath { get; set; }
        public string imageData { get; set; }
        public int imageHeight { get; set; }
        public int imageWidth { get; set; }
    }

    // 自定义比较器（处理浮点数精度）
    public class ShapePointsComparer : IEqualityComparer<Shape>
    {
        private const double Tolerance = 0.01;

        public bool Equals(Shape x, Shape y)
        {
            if (ReferenceEquals(x, y)) return true;
            if (x is null || y is null) return false;
            return ArePointsEqual(x.points, y.points);
        }

        public int GetHashCode(Shape obj)
        {
            if (obj?.points == null) return 0;

            unchecked
            {
                int hash = 17;
                foreach (var point in obj.points)
                {
                    if (point.Count < 2) continue;
                    // 归一化处理浮点数
                    long x = (long)Math.Round(point[0] / Tolerance);
                    long y = (long)Math.Round(point[1] / Tolerance);
                    hash = hash * 23 + x.GetHashCode();
                    hash = hash * 23 + y.GetHashCode();
                }
                return hash;
            }
        }

        private bool ArePointsEqual(List<List<double>> a, List<List<double>> b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null) return false;
            if (a.Count != b.Count) return false;

            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].Count != 2 || b[i].Count != 2) return false;

                if (Math.Abs(a[i][0] - b[i][0]) > Tolerance ||
                    Math.Abs(a[i][1] - b[i][1]) > Tolerance)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
