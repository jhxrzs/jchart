using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>保存一条折线的轴、描边、面积样式和业务记录。</summary>
    [Serializable]
    public sealed class LineSeriesDefinition : ChartPointSeriesDefinition<LineRecord, LineRecord>,
        ILinePointMapper<LineRecord>
    {
        /// <summary>折线计算横向坐标时使用的轴。</summary>
        public string HorizontalAxis = "x";

        /// <summary>折线计算纵向坐标时使用的轴。</summary>
        public string VerticalAxis = "y";

        /// <summary>描边的默认颜色。</summary>
        public Color32 Color = new Color32(89, 216, 203, 255);

        /// <summary>以 Canvas 单位表示的描边宽度。</summary>
        public float Width = 2f;

        /// <summary>相邻点使用的插值方式。</summary>
        public ChartLineInterpolation Interpolation = ChartLineInterpolation.Straight;

        /// <summary>缺测点两侧的记录是否直接连接。</summary>
        public bool ConnectAcrossMissing = false;

        /// <summary>沿同一时间轴追加数据时，可保留的数据记录数量。</summary>
        [Min(0)] public int Capacity = 0;

        /// <summary>是否绘制曲线与参考值之间的面积。</summary>
        public bool ShowArea = false;

        /// <summary>曲线与参考值之间的填充颜色。</summary>
        public Color32 AreaColor = new Color32(69, 166, 183, 125);

        /// <summary>计算面积时使用的纵轴参考值。</summary>
        public float AreaBaseline = 0f;

        /// <summary>曲线初次显示时使用的有序记录。</summary>
        [SerializeField] private List<LineRecord> records = new List<LineRecord>();

        /// <summary>由 Inspector 保存的折线记录。</summary>
        protected override List<LineRecord> SavedRecords => records;

        /// <summary>创建一个使用现有调度、裁剪及网格绘制的折线系列。</summary>
        /// <param name="context">当前图表允许绑定的轴。</param>
        /// <returns>初始化插值与显示选项后的实际折线系列。</returns>
        protected override PointSeries<LineRecord> CreatePointSeries(ChartSeriesBuildContext context)
        {
            // 滚动图复用已有定长列表，普通图使用系列的默认存储。
            var storage = Capacity > 0 ? new FixedUniqueArray<LineRecord>(Capacity) : null;
            var series = new LineSeries<LineRecord>(Id, Label, context.BindAxes(HorizontalAxis, VerticalAxis),
                this, Color, identify: point => point.Id, storage: storage)
            {
                Width = Width, Interpolation = Interpolation, ConnectAcrossMissing = ConnectAcrossMissing
            };

            // 是否绘制面积由作者明确选择。
            if (ShowArea) series.SetArea(AreaColor, AreaBaseline);
            return series;
        }

        /// <summary>原样保存带显式身份的折线记录。</summary>
        /// <param name="value">需要保存的折线业务数据。</param>
        /// <param name="fallbackId">原始值缺少身份时预留的编号。</param>
        /// <returns>已有稳定身份的业务记录。</returns>
        protected override LineRecord StoreRecord(in LineRecord value, long fallbackId)
        {
            // 折线记录本身可直接作为 Inspector 输入。
            return value;
        }

        /// <summary>读取折线记录的业务标识。</summary>
        /// <param name="record">实际图表中的一条记录。</param>
        /// <returns>这条记录的稳定编号。</returns>
        protected override long ReadId(in LineRecord record)
        {
            // 连续点及其线段共用该标识。
            return record.Id;
        }

        /// <summary>读取这条配置记录对应的实际业务数据。</summary>
        /// <param name="record">已经保存的有类型数据。</param>
        /// <returns>折线系列可以直接接收的记录。</returns>
        protected override LineRecord ReadValue(in LineRecord record)
        {
            // 数据保持在同一类型中，以便交互读取原始值。
            return record;
        }

        /// <summary>取得有效折线点在二维轴上的坐标。</summary>
        /// <param name="point">包含缺测状态的原始记录。</param>
        /// <param name="axisPoint">可供折线显示的轴值。</param>
        /// <returns>实际可以展示这条记录时返回 true。</returns>
        bool ILinePointMapper<LineRecord>.TryMap(in LineRecord point, out Vector2 axisPoint)
        {
            // 缺测记录占用自己的数据身份，但不贡献坐标。
            axisPoint = point.Position;
            return !point.Missing;
        }
    }
}
