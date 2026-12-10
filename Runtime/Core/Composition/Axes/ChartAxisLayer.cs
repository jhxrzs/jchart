using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace JH
{
    /// <summary>使用当前绘图区范围绘制坐标轴、刻度和文字。</summary>
    internal sealed class ChartAxisLayer
    {
        /// <summary>轴线和刻度使用的低对比度颜色。</summary>
        private static readonly Color32 AxisColor = new Color32(111, 141, 166, 255);

        /// <summary>参考网格线使用的颜色。</summary>
        private static readonly Color32 GridColor = new Color32(82, 113, 142, 73);

        /// <summary>刻度文字使用的颜色。</summary>
        private static readonly Color32 LabelColor = new Color32(171, 192, 211, 255);

        /// <summary>提供此轴图层实际使用的文字配置。</summary>
        private readonly PlotChart _chart;

        /// <summary>上一次提交刻度使用的字体。</summary>
        private TMP_FontAsset _font;

        /// <summary>轴线与网格使用的几何图层。</summary>
        private readonly ChartGeometryGraphic _graphic;

        /// <summary>按可见刻度复用的文本组件。</summary>
        private readonly List<TickLabel> _labels = new List<TickLabel>();

        /// <summary>最近一次已提交的轴和样式数值。</summary>
        private readonly List<AxisStamp> _lastAxes = new List<AxisStamp>();

        /// <summary>已经提交网格的绘图区。</summary>
        private Rect _lastPlot;

        /// <summary>当前提交采用的文本数量。</summary>
        private int _labelCount;

        /// <summary>在绘图区创建共享的轴与刻度图层。</summary>
        /// <param name="chart">管理布局的图表。</param>
        internal ChartAxisLayer(PlotChart chart)
        {
            // 轴网格在系列下方，文字和外部 UI 可以各自继续叠放。
            _chart = chart;
            var layer = chart.CreateLayer("坐标轴");
            layer.transform.SetAsFirstSibling();
            _graphic = layer.AddComponent<ChartGeometryGraphic>();
            _graphic.raycastTarget = false;
            _graphic.EnableElementViews(chart);
        }

        /// <summary>查找轴线、网格或刻度当前使用的原生绘制组件。</summary>
        /// <param name="key">坐标轴上的实际绘制图元。</param>
        /// <returns>可在原生 UI 层级中操作的组件。</returns>
        internal UnityEngine.UI.Graphic FindElementGraphic(ChartElementKey key) => _graphic.FindElementGraphic(key);

        /// <summary>清空轴图元的编辑器网格，使下次启用重新提交。</summary>
        internal void ClearElementViews()
        {
            // 清除绘制结果后必须重新比较轴和大小，避免相同布局一直为空。
            _graphic.ReleaseElementViews();
            _lastAxes.Clear();
        }

        /// <summary>释放当前绘图区创建的轴与标签。</summary>
        internal void Release()
        {
            // 由图表生命周期释放同一轴图层下的全部池化组件。
            if (!_graphic) return;
            _graphic.ReleaseElementViews();
            PlotChart.ReleaseLayer(_graphic.gameObject);
        }

        /// <summary>按当前绘图区和范围绘制所有已注册的轴。</summary>
        /// <param name="axes">已经完成范围解析的轴。</param>
        /// <param name="plot">实际图形所在的局部矩形。</param>
        internal void Submit(Dictionary<string, ChartAxis> axes, Rect plot)
        {
            // 高速序列更新而刻度不变时保留完整的轴网格和文字。
            var font = _chart.LabelFont;
            if (_font == font && !NeedsUpdate(axes, plot)) return;
            _font = font;

            // 坐标轴和系列使用完全相同的绘图区。
            _labelCount = 0;
            var geometry = _graphic.BeginFrame();
            if (plot.width > 0f && plot.height > 0f)
            {
                // 顶轴和右轴显示自己的刻度，参考网格由底轴和左轴绘制。
                foreach (var axis in axes.Values) DrawAxis(geometry, axis, plot);
            }

            // 超出本轮数量的文字返回池中，等待以后复用。
            for (int index = _labelCount; index < _labels.Count; index++)
                _labels[index].Text.gameObject.SetActive(false);
            _graphic.CommitFrame();

            // 保存实际提交的轴状态，供下一帧比较。
            _lastPlot = plot;
            _lastAxes.Clear();
            foreach (var axis in axes.Values) _lastAxes.Add(new AxisStamp(axis));
        }

        /// <summary>检查需要重新绘制的轴状态。</summary>
        /// <param name="axes">当前注册的轴集合。</param>
        /// <param name="plot">本轮绘图区。</param>
        /// <returns>轴范围、格式、刻度或布局改变时返回 true。</returns>
        private bool NeedsUpdate(Dictionary<string, ChartAxis> axes, Rect plot)
        {
            // 尺寸或轴数量变化会调整标签的实际位置。
            if (!_lastPlot.Equals(plot) || _lastAxes.Count != axes.Count) return true;

            // 按提交顺序逐一核对轴配置。
            int index = 0;
            foreach (var axis in axes.Values)
            {
                // 同一根轴的类型与方向不变，只需检查可变值。
                if (!_lastAxes[index++].Matches(axis)) return true;
            }

            // 相同的轴配置对应同一个已经显示的网格。
            return false;
        }

        /// <summary>绘制一根轴与它的有效刻度。</summary>
        /// <param name="geometry">轴线网格缓冲。</param>
        /// <param name="axis">有完整范围的坐标轴。</param>
        /// <param name="plot">实际绘图区。</param>
        private void DrawAxis(ChartGeometry geometry, ChartAxis axis, Rect plot)
        {
            // 轴线从相应边缘起始，绘制到同一边缘的另一端。
            bool horizontal = axis.IsHorizontal;
            bool far = axis.Side == ChartAxisSide.Top || axis.Side == ChartAxisSide.Right;
            float edge = horizontal ? (far ? plot.yMax : plot.yMin) : (far ? plot.xMax : plot.xMin);
            var start = horizontal ? new Vector2(plot.xMin, edge) : new Vector2(edge, plot.yMin);
            var span = horizontal ? new Vector2(plot.width, 0f) : new Vector2(0f, plot.height);
            using (geometry.BeginElement(new ChartElementKey(axis.Id, 0, ChartElementRole.Axis)))
                geometry.AddLine(start, start + span, 1.5f, AxisColor);

            // 刻度模式可以使用配置好的真实类目，或按数值范围等分。
            var range = axis.Range;
            var categories = axis.Categories;
            if (categories.Count != 0)
            {
                // 只访问当前视窗中的类目，并按刻度容量选择间隔。
                float low = Mathf.Clamp(Mathf.Min(range.x, range.y), 0f, categories.Count);
                float high = Mathf.Clamp(Mathf.Max(range.x, range.y), -1f, categories.Count - 1f);
                int first = Mathf.CeilToInt(low);
                int last = Mathf.FloorToInt(high);
                int available = last - first + 1;
                if (available <= 0 || axis.TickCount <= 0) return;

                // 稀疏绘制长类目轴，保持正常的标签间距。
                int step = Mathf.Max(1, Mathf.CeilToInt((float)available / axis.TickCount));
                for (int index = first; index <= last; index += step)
                {
                    // 反向类目轴同样可以转换为端点比例。
                    float fraction = range.x == range.y ? 0.5f :
                        (float)(((double)index - range.x) / ((double)range.y - range.x));
                    DrawTick(geometry, axis, plot, start + span * fraction, index, index, far);
                }
                return;
            }

            // 恒定值的轴在中间绘制单个标签。
            int count = range.x == range.y ? Mathf.Min(axis.TickCount, 1) : axis.TickCount;
            for (int index = 0; index < count; index++)
            {
                // 双精度插值保证极宽的浮点轴范围仍能显示有限刻度。
                float fraction = count > 1 ? (float)index / (count - 1) : 0.5f;
                float value = (float)(range.x + ((double)range.y - range.x) * fraction);
                DrawTick(geometry, axis, plot, start + span * fraction, value, index, far);
            }
        }

        /// <summary>添加一个刻度、网格线和对应标签。</summary>
        /// <param name="geometry">当前轴线的几何缓冲。</param>
        /// <param name="axis">提供样式和格式的坐标轴。</param>
        /// <param name="plot">实际绘图区。</param>
        /// <param name="position">刻度在绘图区边缘的位置。</param>
        /// <param name="value">刻度对应的轴值。</param>
        /// <param name="tickIndex">轴内的刻度位置，类目轴使用原始类目位置。</param>
        /// <param name="far">刻度位于右侧或上侧。</param>
        private void DrawTick(ChartGeometry geometry, ChartAxis axis, Rect plot, Vector2 position, float value,
            int tickIndex, bool far)
        {
            // 小刻度从绘图区边缘指向标签。
            var outward = axis.IsHorizontal ? new Vector2(0f, far ? 1f : -1f) : new Vector2(far ? 1f : -1f, 0f);
            using (geometry.BeginElement(new ChartElementKey(axis.Id, tickIndex + 1, ChartElementRole.Tick)))
                geometry.AddLine(position, position + outward * 4f, 1f, AxisColor);
            if (!far)
            {
                // 参考线贯穿绘图区，避免两侧坐标轴重复画网格。
                float length = axis.IsHorizontal ? plot.height : plot.width;
                using (geometry.BeginElement(new ChartElementKey(axis.Id, tickIndex + 1, ChartElementRole.Grid)))
                    geometry.AddLine(position, position - outward * length, 1f, GridColor);
            }

            // 使用与参考线相同的实际位置摆放刻度文字。
            if (_labelCount == _labels.Count) _labels.Add(new TickLabel(_graphic.transform));
            var label = _labels[_labelCount++].Text;
            label.gameObject.name = $"刻度文字 {axis.Id} · {tickIndex + 1}";
            _labels[_labelCount - 1].Set(axis, position + outward * 6f, value, _font);
        }

        /// <summary>一次网格提交使用的完整轴状态。</summary>
        private readonly struct AxisStamp
        {
            /// <summary>对应的轴对象。</summary>
            private readonly ChartAxis _axis;

            /// <summary>已经使用的刻度范围。</summary>
            private readonly Vector2 _range;

            /// <summary>已经使用的刻度数量。</summary>
            private readonly int _count;

            /// <summary>已经使用的标签格式版本。</summary>
            private readonly int _labelVersion;

            /// <summary>捕获一项轴绘制输入。</summary>
            /// <param name="axis">已用于绘制的坐标轴。</param>
            internal AxisStamp(ChartAxis axis)
            {
                // 保存有效范围和可变显示配置。
                _axis = axis;
                _range = axis.Range;
                _count = axis.TickCount;
                _labelVersion = axis.LabelVersion;
            }

            /// <summary>核对轴是否仍可复用这次画面。</summary>
            /// <param name="axis">当前绘图区中的坐标轴。</param>
            /// <returns>显示相关输入一致时返回 true。</returns>
            internal bool Matches(ChartAxis axis)
            {
                // 直接比较值和身份，检测细微范围调整。
                return ReferenceEquals(_axis, axis) && _range.Equals(axis.Range) &&
                    _count == axis.TickCount && _labelVersion == axis.LabelVersion;
            }
        }

        /// <summary>缓存一条重复绘制的轴标签及其格式输入。</summary>
        private sealed class TickLabel
        {
            /// <summary>该标签对应的实际 TMP 组件。</summary>
            internal readonly TextMeshProUGUI Text;

            /// <summary>上一次使用的轴配置。</summary>
            private ChartAxis _axis;

            /// <summary>上一次显示的刻度值。</summary>
            private float _value;

            /// <summary>上一次显示的格式版本。</summary>
            private int _version;

            /// <summary>在坐标轴的图层中创建可池化的文字节点。</summary>
            /// <param name="parent">轴列表所在的图层。</param>
            internal TickLabel(Transform parent)
            {
                // 文字使用图层左下角作为统一锚点。
                var host = new GameObject("Tick label", typeof(RectTransform));
                var rect = (RectTransform)host.transform;
                rect.SetParent(parent, false);
                rect.anchorMax = rect.anchorMin = Vector2.zero;
                rect.sizeDelta = new Vector2(90f, 18f);

                // 坐标文字不拦截用户对绘图区的交互。
                Text = host.AddComponent<TextMeshProUGUI>();
                Text.fontSize = 12f;
                Text.color = LabelColor;
                Text.raycastTarget = false;
            }

            /// <summary>更新当前文本及其在坐标轴的位置。</summary>
            /// <param name="axis">拥有刻度的坐标轴。</param>
            /// <param name="position">标签应当对齐的坐标。</param>
            /// <param name="value">需要显示的轴值。</param>
            /// <param name="font">图表上配置的字体资源。</param>
            internal void Set(ChartAxis axis, Vector2 position, float value, TMP_FontAsset font)
            {
                // 先配置实际字库，再更新标签内容。
                if (font && Text.font != font) Text.font = font;

                // 只有轴、值或格式变化时才生成新的文本。
                if (!ReferenceEquals(_axis, axis) || _version != axis.LabelVersion || !_value.Equals(value))
                {
                    // 格式结果与最终提交的轴范围匹配。
                    Text.text = axis.Format(value);
                    _axis = axis;
                    _value = value;
                    _version = axis.LabelVersion;
                }

                // 从绘图区一侧向外扩展文字的矩形。
                var rect = Text.rectTransform;
                switch (axis.Side)
                {
                    // 左右轴向两侧展开，文本对齐到最近的刻度。
                    case ChartAxisSide.Left:
                        rect.pivot = new Vector2(1f, 0.5f);
                        Text.alignment = TextAlignmentOptions.Right;
                        break;
                    case ChartAxisSide.Right:
                        rect.pivot = new Vector2(0f, 0.5f);
                        Text.alignment = TextAlignmentOptions.Left;
                        break;
                    // 水平轴在刻度正上方或正下方居中。
                    default:
                        rect.pivot = new Vector2(0.5f, axis.Side == ChartAxisSide.Top ? 0f : 1f);
                        Text.alignment = TextAlignmentOptions.Center;
                        break;
                }

                // 在轴的位置显示已经准备好的刻度文本。
                rect.anchoredPosition = position;

                // 未被这帧使用过的旧标签可以重新启用。
                Text.gameObject.SetActive(true);
            }
        }
    }
}
