using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>一条需要名称、数值和可选元数据的业务记录。</summary>
    public readonly struct ChartValue
    {
        /// <summary>数据项的可读名称。</summary>
        public string Label { get; }

        /// <summary>用于当前图种的数据值。</summary>
        public float Value { get; }

        /// <summary>业务系统提供的可选记录 ID。</summary>
        public long? RecordId { get; }

        /// <summary>业务数据指定的覆盖颜色。</summary>
        public Color? Color { get; }

        /// <summary>将业务数据表达为可绘制值。</summary>
        /// <param name="label">当前记录名称。</param>
        /// <param name="value">当前记录数值。</param>
        /// <param name="recordId">用于悬停查找原始数据的可选记录 ID。</param>
        /// <param name="color">可选的覆盖颜色。</param>
        public ChartValue(string label, float value, long? recordId = null, Color? color = null)
        {
            // 数值以外的业务信息也能延续到可见画面。
            Label = label;
            Value = value;
            RecordId = recordId;
            Color = color;
        }
    }

    /// <summary>把一个业务结构映射成有名称和数值的数据项。</summary>
    /// <typeparam name="TPoint">系列持有的原始数据类型。</typeparam>
    public interface IValuePointMapper<TPoint> where TPoint : struct
    {
        /// <summary>读取业务记录的数值和显示信息。</summary>
        /// <param name="point">源数据。</param>
        /// <param name="result">映射后的显示所需值。</param>
        /// <returns>可以参与当前图表计算时返回 true。</returns>
        bool TryMap(in TPoint point, out ChartValue result);
    }

    /// <summary>数值有效的数据项及其原始记录索引。</summary>
    public readonly struct ChartValuePoint
    {
        /// <summary>在准备图形时该记录的源索引。</summary>
        public int Index { get; }

        /// <summary>数据项的名称、数值和原始记录 ID。</summary>
        public ChartValue Data { get; }

        /// <summary>保持源位置到显示数据的引用。</summary>
        /// <param name="index">该记录的原始位置。</param>
        /// <param name="data">进入布局的数值和名称。</param>
        internal ChartValuePoint(int index, ChartValue data)
        {
            // 显示数据和原始索引共同传递到交互。
            Index = index;
            Data = data;
        }
    }

    /// <summary>共享单数值与名称映射流程的图种基类。</summary>
    /// <typeparam name="TPoint">系列保存的业务结构。</typeparam>
    public abstract class ValueSeries<TPoint> : PointSeries<TPoint> where TPoint : struct
    {
        /// <summary>没有显式颜色时使用的系列色。</summary>
        private static readonly Color32[] DefaultColors =
        {
            new Color32(81, 205, 194, 255), new Color32(252, 175, 101, 255), new Color32(113, 137, 242, 255),
            new Color32(241, 114, 149, 255), new Color32(152, 210, 127, 255), new Color32(111, 182, 248, 255),
            new Color32(201, 148, 231, 255), new Color32(228, 219, 118, 255)
        };

        /// <summary>将原始记录转换为具名数值并复用映射缓存。</summary>
        private readonly ChartValueBuffer<TPoint> _mapped;

        /// <summary>读取准备好的数值和原始位置。</summary>
        protected IReadOnlyList<ChartValuePoint> Values => _mapped.Values;

        /// <summary>创建支持有名称数值数据的图表系列。</summary>
        /// <param name="id">绘图区中的系列标识。</param>
        /// <param name="name">供图例显示的名称。</param>
        /// <param name="mapper">选择业务数值和名称的规则。</param>
        /// <param name="storage">可选的可写数据存储。</param>
        protected ValueSeries(string id, string name, IValuePointMapper<TPoint> mapper, IList<TPoint> storage = null)
            : base(id, name, storage)
        {
            // 各图种可在不改变业务类型的情况下使用同一套有效值处理。
            _mapped = new ChartValueBuffer<TPoint>(mapper);
        }

        /// <summary>按存储顺序转换要参加绘制的数据项。</summary>
        protected override void PrepareData()
        {
            // 静态样式和绘图区变化可以复用准备好的映射结果。
            _mapped.Prepare(Data);
        }

        /// <summary>确定当前数据项的实际显示颜色。</summary>
        /// <param name="point">需要确定颜色的数据项。</param>
        /// <returns>业务覆盖颜色或稳定的默认色。</returns>
        protected static Color32 GetColor(ChartValuePoint point)
        {
            // 二维和空间具名图种使用同一颜色规则。
            return ResolveColor(point);
        }

        /// <summary>从原始记录或稳定调色板取得业务颜色。</summary>
        /// <param name="point">需要着色的已准备具名数值。</param>
        /// <returns>该记录应该采用的基础颜色。</returns>
        internal static Color32 ResolveColor(ChartValuePoint point)
        {
            // 显式样式优先，其他值按源顺序选择确定性颜色。
            return point.Data.Color.HasValue ? (Color32)point.Data.Color.Value : DefaultColors[point.Index % DefaultColors.Length];
        }
    }
}
