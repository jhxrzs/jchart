using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>按图元身份显示属于当前图层的真实文字组件。</summary>
    public sealed class ChartLabels
    {
        /// <summary>给文字布局提供坐标原点的图层。</summary>
        private readonly RectTransform _parent;

        /// <summary>提供默认字体、轴外观和编辑对象的图表。</summary>
        private readonly PlotChart _chart;

        /// <summary>标签所属的数据系列，坐标轴文字没有数据系列。</summary>
        private readonly ChartSeries _series;

        /// <summary>每个稳定身份对应的原生文本。</summary>
        private readonly Dictionary<ChartElementKey, Entry> _labels = new Dictionary<ChartElementKey, Entry>();

        /// <summary>可以在本次提交以后销毁的动态标签。</summary>
        private readonly List<ChartElementKey> _retired = new List<ChartElementKey>();

        /// <summary>当前提交的序号。</summary>
        private int _frame;

        /// <summary>图种未提供业务身份时使用的布局次序。</summary>
        private int _ordinal;

        /// <summary>在指定的图层建立可独立显示的文字集合。</summary>
        /// <param name="parent">文字坐标依附的实际图层。</param>
        /// <param name="chart">能够访问编辑源和默认排版的图表。</param>
        /// <param name="series">可以提供业务标注外观的可选系列。</param>
        internal ChartLabels(Transform parent, PlotChart chart, ChartSeries series = null)
        {
            // 坐标轴和各图种使用同一种文本布局规则。
            _parent = (RectTransform)parent;
            _chart = chart;
            _series = series;
        }

        /// <summary>开始发布此图层的新一轮文本布局。</summary>
        public void Begin()
        {
            // 本轮没有再次出现的标签在提交时清空文字。
            _frame++;
            _ordinal = 0;
        }

        /// <summary>放置由一个真实 TextMeshProUGUI 绘制的业务标注。</summary>
        /// <param name="value">数据或坐标轴生成的可见内容。</param>
        /// <param name="center">文字在当前图层中的布局中心。</param>
        /// <param name="size">当前默认字号。</param>
        /// <param name="color">数据提供的默认颜色。</param>
        /// <param name="width">该文字的排版宽度。</param>
        /// <param name="recordId">可用于重排和筛选后仍保留外观的业务身份。</param>
        /// <param name="ordinal">同一记录需要多个文本时的区分序号。</param>
        public void Add(string value, Vector2 center, float size, Color32 color, float width = 96f,
            long? recordId = null, int ordinal = 0)
        {
            // 无文本无需分配对象，布局标签和业务标签使用不同的身份区间。
            if (string.IsNullOrEmpty(value)) return;
            var key = new ChartElementKey(_series?.Id ?? string.Empty, recordId ?? -++_ordinal,
                ChartElementRole.Label, ordinal);
            Add(key, value, center, new Vector2(width, size * 1.45f), Vector2.one * 0.5f,
                TextAlignmentOptions.Center, size, color);
        }

        /// <summary>按指定的锚点、排版方向和范围显示原生文字。</summary>
        /// <param name="key">当前文字的业务或轴身份。</param>
        /// <param name="value">由图表提供的当前文本内容。</param>
        /// <param name="position">文字在图层左下为原点的布局位置。</param>
        /// <param name="dimensions">文字的局部尺寸。</param>
        /// <param name="pivot">文字矩形的布局轴心。</param>
        /// <param name="alignment">当前布局建议的对齐。</param>
        /// <param name="size">当前布局建议的字号。</param>
        /// <param name="color">当前布局建议的颜色。</param>
        internal void Add(ChartElementKey key, string value, Vector2 position, Vector2 dimensions, Vector2 pivot,
            TextAlignmentOptions alignment, float size, Color32 color)
        {
            // 到这一轮仍表示同一记录的标签继续使用自己的实际组件。
            if (!_labels.TryGetValue(key, out var entry) || !entry.Label)
            {
                // 获取作者实际操作的文本或创建新的原生绘制对象。
                entry = Create(key, value, size, alignment, color);
                _labels[key] = entry;
            }
            entry.Frame = _frame;
            var label = entry.Label;

            // 每项文字从数据读取内容，组件本身拥有字体、颜色、材质及可见性。
            if (label.text != value) label.text = value;
            var rect = label.rectTransform;
            rect.pivot = pivot;
            rect.sizeDelta = dimensions;
            rect.position = _parent.TransformPoint(_parent.rect.min + position);

#if UNITY_EDITOR
            // 编辑对象单独保存默认设置，以便在窗口重开后仍能识别用户的修改。
            if (entry.Authored && label.TryGetComponent<ChartElementAuthoring>(out var authoring))
            {
                // 编辑器直接使用这个作者对象来绘制同样的文字。
                authoring.ApplyLabelDefaults(label, _chart.LabelFont, size, alignment, color);
                var corner = position - Vector2.Scale(dimensions, pivot);
                if (_chart.HasElementObserver) _chart.ReportElement(key, new Rect(corner, dimensions));
                return;
            }
#endif

            // 运行时响应画面变化，同时保留直接在 TMP 上修改的样式。
            entry.ApplyDefaults(_chart.LabelFont, size, alignment, color);
        }

        /// <summary>取得当前真实显示某个数据标签的原生文本。</summary>
        /// <param name="key">业务记录或轴刻度的文字图元身份。</param>
        /// <returns>可由调用方直接编辑的原生文本。</returns>
        internal Graphic Find(ChartElementKey key)
        {
            // 退出布局的标签留在编辑源中，但当前没有显示文字。
            return _labels.TryGetValue(key, out var entry) && entry.Frame == _frame && entry.Label ? entry.Label : null;
        }

        /// <summary>发布文字结果并清除这一轮未需要的标签。</summary>
        public void Commit()
        {
            // 不影响标签自己的材质、字体和组件启用状态。
            foreach (var pair in _labels)
            {
                // 离开窗口的标签不再显示文字，也不影响输入。
                var entry = pair.Value;
                if (entry.Frame == _frame) continue;
                if (entry.Label && entry.Label.text.Length != 0) entry.Label.text = string.Empty;
                if (!entry.Authored && !entry.WasEdited) _retired.Add(pair.Key);
            }

            // 编辑源由场景持有，只有不用的自动创建标签在此删除。
            foreach (var key in _retired)
            {
                // 这些对象已经从当前提交的内容中移除。
                var label = _labels[key].Label;
                if (label) PlotChart.ReleaseLayer(label.gameObject);
                _labels.Remove(key);
            }
            _retired.Clear();
        }

        /// <summary>撤下这个图层当前显示的全部文字。</summary>
        internal void Clear()
        {
            // 所有此前显示的标签都视为离开本轮布局。
            Begin();
            Commit();
        }

        /// <summary>将一个标签绑定到真正负责它绘制的 TextMeshProUGUI。</summary>
        /// <param name="key">需要创建或绑定的标签身份。</param>
        /// <param name="value">这个标签初次使用的文字。</param>
        /// <param name="size">图表提供的默认字号。</param>
        /// <param name="alignment">图表布局使用的对齐方式。</param>
        /// <param name="color">该图元的默认数据色。</param>
        /// <returns>能够在之后各次布局中复用的原生组件。</returns>
        private Entry Create(ChartElementKey key, string value, float size, TextAlignmentOptions alignment, Color32 color)
        {
#if UNITY_EDITOR
            // 编辑态的真实标签保存在它所属的轴或系列下面。
            if (_chart && _chart.ResolveAuthoringGraphic(key, ChartElementRendererKind.Text, color) is TextMeshProUGUI source)
                return new Entry(source, null, true);
#endif

            // 运行态也建立真正的文字对象，由 Unity 自己负责字形网格和遮罩。
            var host = new GameObject($"文字 {value}", typeof(RectTransform), typeof(TextMeshProUGUI));
            host.hideFlags = _parent.gameObject.hideFlags;
            host.transform.SetParent(_parent, false);
            var label = host.GetComponent<TextMeshProUGUI>();

            // 从轴或系列读取保存时的原生排版，并保持每个文字组件自己的材质。
            var appearance = _series != null ? _series.ReadElementAppearance(key) : _chart.ReadAxisElementAppearance(key);
            appearance.LabelSettings.Apply(label, _chart.LabelFont, size, alignment);
            if (appearance.Material) label.fontSharedMaterial = appearance.Material;
            label.color = appearance.Color ?? color;
            label.maskable = appearance.Maskable;
            label.raycastTarget = appearance.RaycastTarget;
            label.enabled = !appearance.Hidden;

            // 文字对象与图表记录之间可以由运行时代码直接查询。
            var view = host.AddComponent<ChartElementView>();
            view.Bind(key, label, false, null, !appearance.Color.HasValue);
            return new Entry(label, view, false, appearance.LabelSettings, appearance.Material);
        }

        /// <summary>用一个真实文本对象关联图元并记录其显示帧。</summary>
        private sealed class Entry
        {
            /// <summary>直接交给 Canvas 绘制的原生文字组件。</summary>
            internal readonly TextMeshProUGUI Label;

            /// <summary>自动创建时负责向运行时代码公开身份的组件。</summary>
            internal readonly ChartElementView View;

            /// <summary>是否由可编辑场景或预制体保存该标签。</summary>
            internal readonly bool Authored;

            /// <summary>图元从已保存的图表配置载入的排版。</summary>
            private readonly ChartLabelAppearance _appearance;

            /// <summary>图元是否使用会绑定字体图集的独立材质。</summary>
            private readonly bool _hasFontMaterial;

            /// <summary>图元绑定时和最近一次默认更新后的字体。</summary>
            private TMP_FontAsset _appliedFont;

            /// <summary>随默认字体一同应用的字体材质。</summary>
            private Material _appliedMaterial;

            /// <summary>图元最近一次从布局取得的字号。</summary>
            private float _appliedSize;

            /// <summary>图元最近一次从布局取得的对齐方式。</summary>
            private TextAlignmentOptions _appliedAlignment;

            /// <summary>从图表配置载入的字形样式。</summary>
            private readonly FontStyles _initialFontStyle;

            /// <summary>这个文字上次出现的提交序号。</summary>
            internal int Frame;

            /// <summary>是否有需要在标签暂时退出画面时保留的原生设置。</summary>
            internal bool WasEdited => Label && ((View && View.WasEdited) || Label.font != _appliedFont ||
                Label.fontSharedMaterial != _appliedMaterial || !Mathf.Approximately(Label.fontSize, _appliedSize) ||
                Label.alignment != _appliedAlignment || Label.fontStyle != _initialFontStyle);

            /// <summary>记录一个已绑定文字对象的实际来源。</summary>
            /// <param name="label">负责绘制当前项目标签的组件。</param>
            /// <param name="view">自动创建的文字对象的原生组件标识。</param>
            /// <param name="authored">此对象是否保存在编辑源层级内。</param>
            /// <param name="appearance">描述这个字体、字号和对齐方式的独立设置。</param>
            /// <param name="material">必须与当前字体图集一起使用的可选材质。</param>
            internal Entry(TextMeshProUGUI label, ChartElementView view, bool authored,
                ChartLabelAppearance appearance = default, Material material = null)
            {
                // 保存原生对象和配置提供的独立设置。
                Label = label;
                View = view;
                Authored = authored;
                _appearance = appearance;
                _hasFontMaterial = material;

                // 记录组件实际显示的值，之后可以发现用户在组件上的手动修改。
                _appliedFont = label.font;
                _appliedMaterial = label.fontSharedMaterial;
                _appliedSize = label.fontSize;
                _appliedAlignment = label.alignment;
                _initialFontStyle = label.fontStyle;
            }

            /// <summary>让仍使用默认设置的文字跟随当前排版。</summary>
            /// <param name="font">图表当前的字体资产。</param>
            /// <param name="size">实际绘制范围使用的字号。</param>
            /// <param name="alignment">当前标签锚点使用的对齐方式。</param>
            /// <param name="color">数据或轴为本轮提供的默认色。</param>
            internal void ApplyDefaults(TMP_FontAsset font, float size, TextAlignmentOptions alignment, Color32 color)
            {
                // 字体和所属图集需要一同更新，留住直接在 TMP 上换过的材质。
                if (!_appearance.Font && !_hasFontMaterial && font && font != _appliedFont &&
                    Label.font == _appliedFont && Label.fontSharedMaterial == _appliedMaterial)
                {
                    // TextMeshPro 分配与新字体匹配的默认材质。
                    Label.font = font;
                    _appliedFont = Label.font;
                    _appliedMaterial = Label.fontSharedMaterial;
                }

                // 字号和对齐各自跟随布局，用户可以单独更改其中一项。
                if (_appearance.UsesDefaultSize && !Mathf.Approximately(_appliedSize, size) &&
                    Mathf.Approximately(Label.fontSize, _appliedSize))
                {
                    // 更新适配当前绘图区的字号。
                    Label.fontSize = size;
                    _appliedSize = size;
                }
                if (_appearance.UsesDefaultAlignment && _appliedAlignment != alignment && Label.alignment == _appliedAlignment)
                {
                    // 更新随刻度方向变化的对齐方式。
                    Label.alignment = alignment;
                    _appliedAlignment = alignment;
                }

                // 默认数据色使用和矩形图元相同的独立设置规则。
                View?.UseDefaultColor(color);
            }
        }
    }
}
