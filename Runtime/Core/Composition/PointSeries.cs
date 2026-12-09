using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace JH
{
    /// <summary>
    ///  按原始记录类型写入数据的图表系列。
    /// </summary>
    /// <typeparam name="TPoint">系列保存的原始值类型。</typeparam>
    public abstract class PointSeries<TPoint> : ChartSeries where TPoint : struct
    {
        /// <summary>由此系列管理的可写存储策略。</summary>
        private readonly IList<TPoint> _data;

        /// <summary>当前原始记录的只读视图。</summary>
        private readonly ReadOnlyCollection<TPoint> _dataView;

        /// <summary>读取批量输入时复用的暂存区。</summary>
        private readonly List<TPoint> _pending = new List<TPoint>();

        /// <summary>当前是否正在读取或执行一次批量写入。</summary>
        private bool _applyingBatch;

        /// <summary>按存储自身顺序访问原始记录。</summary>
        public IReadOnlyList<TPoint> Data => _dataView;

        /// <summary>创建拥有独立数据的系列。</summary>
        /// <param name="id">图表内唯一的系列标识。</param>
        /// <param name="name">供图例显示的名称。</param>
        /// <param name="storage">可写的存储策略，提供后由系列管理写入。</param>
        protected PointSeries(string id, string name, IList<TPoint> storage = null) : base(id, name)
        {
            // 默认使用允许重复记录的列表，也能注入定长或自定义存储。
            _data = storage ?? new List<TPoint>();
            if (_data.IsReadOnly) throw new ArgumentException("系列需要可写的存储。", nameof(storage));
            _dataView = new ReadOnlyCollection<TPoint>(_data);
        }

        /// <summary>写入一条原始数据。</summary>
        /// <param name="point">要保存的完整原始记录。</param>
        public void AddPoint(TPoint point)
        {
            // 是否覆盖既有点由系列选择的存储策略决定。
            EnsureDataWritable();
            _data.Add(point);
            InvalidateData();
        }

        /// <summary>批量追加记录并合并成一次准备通知。</summary>
        /// <param name="points">要追加的原始记录。</param>
        public void AddPoints(IEnumerable<TPoint> points)
        {
            // 先完整读取输入，保证读取自身数据或枚举失败时行为一致。
            ApplyBatch(points, false);
        }

        /// <summary>替换系列的原始数据内容。</summary>
        /// <param name="points">要保留的新记录。</param>
        public void SetPoints(IEnumerable<TPoint> points)
        {
            // 共享批量写入路径，先读取再变更存储。
            ApplyBatch(points, true);
        }

        /// <summary>映射依赖的业务设置改变后重新准备已保存的数据。</summary>
        public void RefreshData()
        {
            // 调整业务规则时可沿用当前原始记录。
            InvalidateData();
        }

        /// <summary>清空原始记录及下一次显示结果。</summary>
        public void Clear()
        {
            // 空缓冲仍可复用其容量。
            EnsureDataWritable();
            _data.Clear();
            InvalidateData();
        }

        /// <summary>读取并执行一次原始数据批量变更。</summary>
        /// <param name="points">输入序列。</param>
        /// <param name="replace">是否替换现有原始数据。</param>
        private void ApplyBatch(IEnumerable<TPoint> points, bool replace)
        {
            // 完整读取输入之前，保留当前显示与原始数据。
            if (points == null) throw new ArgumentNullException(nameof(points));
            EnsureDataWritable();
            _applyingBatch = true;
            bool changed = false;
            try
            {
                // 读取完整批次后才允许修改当前系列。
                foreach (var point in points) _pending.Add(point);
                changed = replace || _pending.Count != 0;
                if (replace) _data.Clear();
                foreach (var point in _pending) _data.Add(point);
            }
            finally
            {
                // 外部存储策略报告错误时也会提交实际写入的状态。
                _pending.Clear();
                _applyingBatch = false;
                if (changed) InvalidateData();
            }
        }

        /// <summary>防止输入枚举在读取期间反向修改它自己的目标系列。</summary>
        private void EnsureDataWritable()
        {
            // 批次结束前暂存区由一项写入独占。
            if (_applyingBatch) throw new InvalidOperationException("当前系列正在执行批量写入。");
        }
    }

    /// <summary>系列所使用的横轴 ID 和纵轴 ID。</summary>
    public readonly struct ChartAxisBinding
    {
        /// <summary>横轴的稳定标识。</summary>
        public string Horizontal { get; }

        /// <summary>纵轴的稳定标识。</summary>
        public string Vertical { get; }

        /// <summary>为系列指定两个轴的绑定。</summary>
        /// <param name="horizontal">横轴标识。</param>
        /// <param name="vertical">纵轴标识。</param>
        public ChartAxisBinding(string horizontal, string vertical)
        {
            // 绑定使用轴身份，轴的注册顺序可独立变化。
            if (string.IsNullOrWhiteSpace(horizontal)) throw new ArgumentException("缺少横轴标识。", nameof(horizontal));
            if (string.IsNullOrWhiteSpace(vertical)) throw new ArgumentException("缺少纵轴标识。", nameof(vertical));
            Horizontal = horizontal;
            Vertical = vertical;
        }
    }
}
