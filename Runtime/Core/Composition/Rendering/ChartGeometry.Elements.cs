using System;

namespace JH
{
    /// <summary>在几何写入期间指定具有共同身份的逻辑图元。</summary>
    public sealed partial class ChartGeometry
    {
        /// <summary>当前业务图元的配置外观。</summary>
        private ChartElementAppearance _elementAppearance;

        /// <summary>当前几何所属的图元身份。</summary>
        private ChartElementKey? _elementKey;

        /// <summary>来源为当前图元指定的可读名称。</summary>
        private string _elementName;

        /// <summary>为没有指定记录身份的实时图元递增的临时编号。</summary>
        private int _anonymousElement;

        /// <summary>开始写入属于同一业务图元的顶点。</summary>
        /// <param name="series">提供数据和默认外观的系列。</param>
        /// <param name="recordId">业务记录的稳定标识。</param>
        /// <param name="role">图元在该图表中的可见作用。</param>
        /// <param name="ordinal">同一记录及用途下的重复序号。</param>
        /// <param name="otherRecordId">线段等图元关联的第二个业务记录。</param>
        /// <returns>结束时恢复上一绘图身份的作用域。</returns>
        internal ElementScope BeginElement(ChartSeries series, long? recordId, ChartElementRole role, int ordinal = 0,
            long otherRecordId = 0)
        {
            // 保存记录的稳定身份，无身份的实时输入使用本轮的临时编号。
            var key = new ChartElementKey(series.Id, recordId.GetValueOrDefault(), role, ordinal, otherRecordId);
            if (!recordId.HasValue) key = key.WithPart(--_anonymousElement);

            // 系列只对具有明确身份的记录设置形状和默认顶点色。
            var appearance = recordId.HasValue ? series.ReadElementAppearance(key) : default;
            return new ElementScope(this, key, appearance, null);
        }

        /// <summary>开始写入应由同一个实际 UI 对象绘制的图形。</summary>
        /// <param name="key">图元稳定的业务身份。</param>
        /// <param name="name">可选的层级名称，缺省时由图元身份生成名称。</param>
        /// <returns>退出后恢复上一个绘图对象的作用域。</returns>
        public ElementScope BeginElement(ChartElementKey key, string name = null) =>
            new ElementScope(this, key, default, name);

        /// <summary>在绘制同一图元期间保存其身份、名称及外观。</summary>
        public readonly struct ElementScope : IDisposable
        {
            /// <summary>本作用域正在修改的几何。</summary>
            private readonly ChartGeometry _geometry;

            /// <summary>进入此作用域前使用的外观。</summary>
            private readonly ChartElementAppearance _previous;

            /// <summary>进入此作用域前使用的图元身份。</summary>
            private readonly ChartElementKey? _previousElement;

            /// <summary>进入此作用域前提供的层级名称。</summary>
            private readonly string _previousName;

            /// <summary>当前图种为这一个图元设置的轮廓样式。</summary>
            internal int? Shape => _geometry?._elementAppearance.Shape;

            /// <summary>为后续写入设置独立绘制图元的信息。</summary>
            /// <param name="geometry">当前图层的写入缓冲。</param>
            /// <param name="key">正在写入的实际绘制图元。</param>
            /// <param name="appearance">当前记录使用的可选外观。</param>
            /// <param name="name">该对象在层级中的可选可读名字。</param>
            internal ElementScope(ChartGeometry geometry, ChartElementKey key, ChartElementAppearance appearance, string name)
            {
                // 保存进入之前的状态，让嵌套绘图可以独立绑定数据。
                _geometry = geometry;
                _previous = geometry._elementAppearance;
                _previousElement = geometry._elementKey;
                _previousName = geometry._elementName;

                // 此后的顶点由同一个实际组件绘制。
                geometry._elementAppearance = appearance;
                geometry._elementKey = key;
                geometry._elementName = name;
            }

            /// <summary>结束当前图元的写入并恢复调用前的状态。</summary>
            public void Dispose()
            {
                // 默认作用域没有对任何几何进行操作。
                if (_geometry == null) return;
                _geometry._elementAppearance = _previous;
                _geometry._elementKey = _previousElement;
                _geometry._elementName = _previousName;
            }
        }
    }
}
