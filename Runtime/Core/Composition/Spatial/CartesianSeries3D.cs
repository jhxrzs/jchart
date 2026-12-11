using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace JChart
{
    /// <summary>共享三维笛卡尔范围、业务映射和参考系的空间图基类。</summary>
    /// <typeparam name="TPoint">业务位置所使用的原始值类型。</typeparam>
    public abstract class CartesianSeries3D<TPoint> : SpatialSeries<TPoint> where TPoint : struct
    {
        /// <summary>在缺少业务值时保留可用的三轴边界。</summary>
        private static readonly ChartRange3D DefaultRange = new ChartRange3D(-Vector3.one, Vector3.one);

        /// <summary>显示布局参考和轴顶标注的颜色。</summary>
        private static readonly Color32 Guide = new Color32(141, 177, 204, 193);

        /// <summary>从业务记录读取实际三维坐标的规则。</summary>
        private readonly IChartPoint3DMapper<TPoint> _mapper;

        /// <summary>调用方可放入的固定范围。</summary>
        private ChartRange3D? _fixed;

        /// <summary>根据最后一批有效记录准备的自动范围。</summary>
        private ChartRange3D _automatic = DefaultRange;

        /// <summary>屏幕底部横轴的解释。</summary>
        private string _x = "X";

        /// <summary>屏幕竖轴的业务单位。</summary>
        private string _y = "Y";

        /// <summary>深度方向的业务名称。</summary>
        private string _z = "Z";

        /// <summary>在准备阶段保留源数据和相邻关系的顺序。</summary>
        private protected List<Mapped> MappedPoints { get; } = new List<Mapped>();

        /// <summary>实际的三轴范围，固定值优先于数据推导结果。</summary>
        protected ChartRange3D Range => _fixed ?? _automatic;

        /// <summary>使用已知范围，或者从当前记录推导各轴边界。</summary>
        public ChartRange3D? FixedRange
        {
            // 轴设置不需要重新解析用户的业务记录。
            get => _fixed;
            set
            {
                // 值类型的默认实例没有有效轴端点。
                if (value.HasValue && (value.Value.Minimum.x >= value.Value.Maximum.x ||
                    value.Value.Minimum.y >= value.Value.Maximum.y || value.Value.Minimum.z >= value.Value.Maximum.z))
                    throw new ArgumentOutOfRangeException(nameof(value));
                _fixed = value;
                RequestRefresh();
            }
        }

        /// <summary>创建共享三轴业务映射的空间绘图系列。</summary>
        /// <param name="id">稳定图表系列身份。</param>
        /// <param name="name">图例的可读标题。</param>
        /// <param name="mapper">原始记录到三维轴值的映射。</param>
        /// <param name="storage">可选的原始业务存储。</param>
        protected CartesianSeries3D(string id, string name, IChartPoint3DMapper<TPoint> mapper,
            IList<TPoint> storage = null) : base(id, name, storage)
        {
            // 类型专用坐标转换在数据准备阶段进行。
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        }

        /// <summary>设置三个原始数据方向的名称与单位。</summary>
        /// <param name="x">横向数据轴名称。</param>
        /// <param name="y">竖直数据轴名称。</param>
        /// <param name="z">深度方向数据轴名称。</param>
        public void SetAxisLabels(string x, string y, string z)
        {
            // 名称可独立隐藏，值域仍保持完整。
            _x = x;
            _y = y;
            _z = z;
            RequestRefresh();
        }

        /// <summary>准备业务位置、原始索引和应当保留的路径断点。</summary>
        protected sealed override void PrepareData()
        {
            // 每条无效记录开启下一个独立的有效片段。
            MappedPoints.Clear();
            bool starts = true;
            for (int index = 0; index < Data.Count; index++)
            {
                // 有效坐标保留原始记录位置供几何和命中共同使用。
                var point = Data[index];
                if (!_mapper.TryMap(in point, out var mapped) || !ChartRange3D.Finite(mapped.Position))
                {
                    // 保留无效值两侧的视觉间隔。
                    starts = true;
                    continue;
                }
                MappedPoints.Add(new Mapped(index, mapped, starts));
                starts = false;
            }

            // 派生图种可以合并重复类目或决定布局间距。
            var padding = PrepareLayout();
            if (MappedPoints.Count == 0)
            {
                // 清空时仍保留正常的三轴参考。
                _automatic = DefaultRange;
                return;
            }

            // 各轴独立推导最小和最大值。
            var min = MappedPoints[0].Value.Position;
            var max = min;
            foreach (var record in MappedPoints)
            {
                // 不借用任何一个轴的尺度来解释其他业务方向。
                min = Vector3.Min(min, record.Value.Position);
                max = Vector3.Max(max, record.Value.Position);
            }
            if (IncludeZero)
            {
                // 柱体的原始零基线必须参与自动高度计算。
                min.y = Mathf.Min(0f, min.y);
                max.y = Mathf.Max(0f, max.y);
            }

            // 横向两根轴可以留出实体截面，恒定轴自动扩展为有限范围。
            var a = new Vector3(Extend(min.x, max.x, padding.x, true), Extend(min.y, max.y, 0f, true),
                Extend(min.z, max.z, padding.y, true));
            var b = new Vector3(Extend(min.x, max.x, padding.x, false), Extend(min.y, max.y, 0f, false),
                Extend(min.z, max.z, padding.y, false));
            _automatic = new ChartRange3D(a, b);
        }

        /// <summary>是否让自动 Y 轴范围包含实体的零值基线。</summary>
        protected virtual bool IncludeZero => false;

        /// <summary>由图种准备特定布局并选择两根水平轴的边距比例。</summary>
        /// <returns>相对于数据跨度的 X 和 Z 边距。</returns>
        protected virtual Vector2 PrepareLayout()
        {
            // 只绘制轨迹时不需要为柱体宽度额外预留边距。
            return Vector2.zero;
        }

        /// <summary>在空间底面放置参考网，三轴随观察配置一起旋转。</summary>
        /// <param name="world">正在使用的空间画布构造器。</param>
        protected void DrawAxes(ChartSpatialGeometry world)
        {
            // 网格处于实际绘图区底部，颜色区分主要轴与参考线。
            var grid = new Color32(89, 126, 158, 105);
            for (int step = 0; step <= 4; step++)
            {
                // 纵横两组线分别与各自的空间轴正交。
                float t = step * 0.25f - 0.5f;
                world.AddLine(new Vector3(t, -0.503f, -0.5f), new Vector3(t, -0.503f, 0.5f), 1.4f, grid);
                world.AddLine(new Vector3(-0.5f, -0.503f, t), new Vector3(0.5f, -0.503f, t), 1.4f, grid);
            }

            // 参考框三根长轴和外侧范围文本来自同一个空间位置。
            var origin = new Vector3(-0.5f, -0.5f, -0.5f);
            world.AddLine(origin, new Vector3(0.5f, -0.5f, -0.5f), 1.85f, Guide);
            world.AddLine(origin, new Vector3(-0.5f, 0.5f, -0.5f), 1.85f, Guide);
            world.AddLine(origin, new Vector3(-0.5f, -0.5f, 0.5f), 1.85f, Guide);
            world.AddLabel(Describe(_x, Range.Maximum.x), new Vector3(0.47f, -0.555f, -0.55f), 12f, Guide, 106f);
            world.AddLabel(Describe(_y, Range.Maximum.y), new Vector3(-0.5f, 0.556f, -0.5f), 12f, Guide, 106f);
            world.AddLabel(Describe(_z, Range.Maximum.z), new Vector3(-0.55f, -0.55f, 0.47f), 12f, Guide, 106f);
        }

        /// <summary>恢复当前几何的三个原始数据方向。</summary>
        /// <param name="record">当前可见图元关联的源记录。</param>
        /// <returns>包含原始 X、Y 以及独立深度值的命中。</returns>
        private protected ChartHit Hit(Mapped record)
        {
            // 旧二维图的 X 与 Y 字段保持原义，三维图另外提供源深度。
            var point = record.Value.Position;
            return new ChartHit(Id, record.Index, new Vector2(point.x, point.y), 0f, record.Value.RecordId,
                record.Value.Label, ChartHitSource.Point, point.z);
        }

        /// <summary>为自动轴构造有限且能分辨的显示端点。</summary>
        /// <param name="min">有效最小输入。</param>
        /// <param name="max">有效最大输入。</param>
        /// <param name="ratio">相对于有效跨度的边距。</param>
        /// <param name="lower">是否生成较小端点。</param>
        /// <returns>一根轴的合法范围端点。</returns>
        private static float Extend(float min, float max, float ratio, bool lower)
        {
            // 常量范围需要绝对和相对的两级余量，避免浮点精度吞掉端点。
            double span = (double)max - min;
            double gap = span > 0d ? span * ratio : Math.Max(0.5d, Math.Abs(min) * 0.055d);
            double endpoint = lower ? min - gap : max + gap;
            return (float)ChartRuntimeCompatibility.Clamp(endpoint, -(double)float.MaxValue, float.MaxValue);
        }

        /// <summary>从已经解析的轴范围取得可读端点文字。</summary>
        /// <param name="name">调用方使用的轴名。</param>
        /// <param name="bound">当前轴的最大显示值。</param>
        /// <returns>轴标题为空时隐藏，否则为带单位范围的名称。</returns>
        private static string Describe(string name, float bound)
        {
            // 统一使用有限值简洁格式，便于国际环境安装样例。
            return string.IsNullOrEmpty(name) ? null : name + " · " + bound.ToString("G3", CultureInfo.InvariantCulture);
        }

        /// <summary>准备完毕并能用于布局的业务位置及相邻关系。</summary>
        private protected readonly struct Mapped
        {
            /// <summary>业务数据里的原始索引。</summary>
            internal readonly int Index;

            /// <summary>已解析并验证有限性的图点。</summary>
            internal readonly ChartPoint3D Value;

            /// <summary>该点之前是否存在需要保留的缺口。</summary>
            internal readonly bool StartsRun;

            /// <summary>保留空间图点的原始位置和路径分段信息。</summary>
            /// <param name="index">原始业务索引。</param>
            /// <param name="value">有效位置和业务信息。</param>
            /// <param name="starts">当前记录是否为一段新路径的起点。</param>
            internal Mapped(int index, ChartPoint3D value, bool starts)
            {
                // 几何与交互仅读取最新的已准备记录。
                Index = index;
                Value = value;
                StartsRun = starts;
            }
        }
    }
}
