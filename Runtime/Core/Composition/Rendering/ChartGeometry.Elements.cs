using System;
using UnityEngine;

namespace JH
{
    /// <summary>将同一逻辑图元的顶点关联到其独立外观。</summary>
    public sealed partial class ChartGeometry
    {
        /// <summary>接下来写入的图元或特效批次使用的外观。</summary>
        private ChartElementAppearance _elementAppearance;

        /// <summary>当前画面是否至少有一批使用了独立材质。</summary>
        internal bool HasBatchMaterials { get; private set; }

        /// <summary>开始写入同一个数据图元的全部顶点。</summary>
        /// <param name="series">绘制当前图元的系列。</param>
        /// <param name="recordId">对应原始业务记录的稳定身份。</param>
        /// <param name="role">记录当前承担的绘图用途。</param>
        /// <param name="ordinal">相同记录和用途下的重复序号。</param>
        /// <param name="otherRecordId">线段等图元使用的另一条记录身份。</param>
        /// <returns>写完图元后恢复默认外观的作用域。</returns>
        internal ElementScope BeginElement(ChartSeries series, long? recordId, ChartElementRole role, int ordinal = 0,
            long otherRecordId = 0)
        {
            // 常规系列无需创建身份索引或记录任何编辑期几何。
            if (!recordId.HasValue || !series.UsesElementScopes) return default;

            // 即使单个图元跨越网格批次，也只开一次外观作用域。
            var key = new ChartElementKey(series.Id, recordId.Value, role, ordinal, otherRecordId);
            var appearance = series.ReadElementAppearance(key);
            return new ElementScope(this, series, key, appearance);
        }

        /// <summary>读取实际写入该几何批次的材质。</summary>
        /// <param name="index">该次提交中的批次编号。</param>
        /// <returns>图元材质，空值由图层使用自己的默认材质。</returns>
        internal Material GetBatchMaterial(int index)
        {
            // 避免从上一次使用过的空批次读取旧材质。
            return index >= 0 && index < BatchCount ? _batches[index].Material : null;
        }

        /// <summary>为接下来追加的 uGUI 特效顶点保留原始批次的材质。</summary>
        /// <param name="material">特效输入原来使用的材质。</param>
        internal void SetEffectMaterial(Material material)
        {
            // 特效输入已经包含实际颜色，因此只影响输出批次的材质。
            _elementAppearance = new ChartElementAppearance(material: material);
        }

        /// <summary>在顶点顺序不变的情况下为当前图元限定一次外观写入。</summary>
        internal readonly struct ElementScope : IDisposable
        {
            /// <summary>写入时实际修改的几何缓冲。</summary>
            private readonly ChartGeometry _geometry;

            /// <summary>在写入图元前正在使用的外观。</summary>
            private readonly ChartElementAppearance _previous;

#if UNITY_EDITOR
            /// <summary>需要收到此次几何范围的图表。</summary>
            private readonly PlotChart _observer;

            /// <summary>当前图元对应的业务身份。</summary>
            private readonly ChartElementKey _key;

            /// <summary>写入开始时的末尾批次。</summary>
            private readonly int _firstBatch;

            /// <summary>写入开始时末尾批次的顶点数。</summary>
            private readonly int _firstVertex;
#endif

            /// <summary>当前已设置的图种专用形状。</summary>
            internal int? Shape => _geometry == null ? (int?)null : _geometry._elementAppearance.Shape;

            /// <summary>按业务身份开始一组图元写入。</summary>
            /// <param name="geometry">当前系列的工作几何缓冲。</param>
            /// <param name="series">绘制图元的系列。</param>
            /// <param name="key">正在写入的图元身份。</param>
            /// <param name="appearance">该图元的覆盖设置。</param>
            internal ElementScope(ChartGeometry geometry, ChartSeries series, ChartElementKey key,
                ChartElementAppearance appearance)
            {
                // 同一图元的全部顶点读取该覆盖，结束时恢复上一层。
                _geometry = geometry;
                _previous = geometry._elementAppearance;
                geometry._elementAppearance = appearance;
#if UNITY_EDITOR
                // 编辑时只扫描这个图元实际贡献给预览的顶点。
                _observer = series.Chart;
                _key = key;
                _firstBatch = Mathf.Max(0, geometry.BatchCount - 1);
                _firstVertex = geometry.BatchCount == 0 ? 0 : geometry._batches[_firstBatch].Vertices.Count;
#endif
            }

            /// <summary>结束这个图元的顶点写入并恢复此前的外观。</summary>
            public void Dispose()
            {
                // 快速路径直接跳过，其他图元恢复此前的材质和颜色。
                if (_geometry == null) return;
                _geometry._elementAppearance = _previous;
#if UNITY_EDITOR
                // 从同一份投影几何读出范围，供 Hierarchy 中的选中框使用。
                if (!_observer || !_observer.HasElementObserver) return;
                var minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                var maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                for (int batch = _firstBatch; batch < _geometry.BatchCount; batch++)
                {
                    // 首批可能同时存有前一个图元，其余批次都是当前图元新增。
                    var vertices = _geometry._batches[batch].Vertices;
                    for (int index = batch == _firstBatch ? _firstVertex : 0; index < vertices.Count; index++)
                    {
                        // 跨批次计算同一图元的可见范围。
                        var position = vertices[index].Position;
                        minimum = Vector2.Min(minimum, position);
                        maximum = Vector2.Max(maximum, position);
                    }
                }

                // 完全裁掉的图形没有可供选中的绘制区域。
                if (minimum.x <= maximum.x)
                    _observer.ReportElement(_key, Rect.MinMaxRect(minimum.x, minimum.y, maximum.x, maximum.y));
#endif
            }
        }
    }
}
