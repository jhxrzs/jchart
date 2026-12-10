#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>
    ///  分割线的基类
    /// </summary>
#if ODIN_INSPECTOR
    [ReadOnly]
#endif
    public abstract class BasicDivisionLine : BasicMono<Vector2>
        , IDivisionLine
    {
        /// <summary>
        ///  分割线的类型
        /// </summary>
#if ODIN_INSPECTOR
        [LabelText("分割线类型")] 
#endif
        public DivisionLineType divisionLineType;

        /// <summary>
        ///  分割线的线条
        /// </summary>
        [SerializeField] protected Image lineImage;

        /// <summary>
        ///  分割线的标签
        /// </summary>
        [SerializeField] protected TextMeshProUGUI label;

        /// <summary>刻度标签显示的小数位数。</summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("标签保留小数位数")]
#endif
        private int format = 2;

        /// <summary>
        ///  当前格式使用的数字模板。
        /// </summary>
        private string _formatString;

        /// <summary>
        ///  当前标签模板使用的小数位数。
        /// </summary>
        private int _lastFormat = -1;

        /// <summary>
        ///  将标签数值转换为对应小数位时使用的倍数。
        /// </summary>
        private double _formatScale;

        /// <summary>
        ///  上次显示的舍入值。
        /// </summary>
        private float _lastLabelValue;

        /// <summary>
        ///  上次格式化标签时使用的区域设置。
        /// </summary>
        private CultureInfo _lastLabelCulture;

        /// <summary>
        ///  当前分割线已经格式化的文本。
        /// </summary>
        private string _lastLabelText;

        /// <summary>
        ///  是否展示分割线
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("展示分割线")]
#endif
        private bool showLine;

        /// <summary>该网格 Image 是否已检查相机抗锯齿旁路。</summary>
        private bool _checkedGridAntialiasing;

        /// <summary>
        ///  是否展示分割线标签
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("展示分割线标签")]
#endif
        private bool showLabel;

        /// <summary>图表当前布局是否允许独立分割线显示。</summary>
        private bool _layoutLine = true;

        /// <summary>图表当前布局是否允许独立刻度标签显示。</summary>
        private bool _layoutLabel = true;

        /// <summary>
        ///  当前刻度使用的绘图区和坐标范围。
        /// </summary>
        private BoundaryHandler _boundaryHandler;

        /// <summary>
        ///  获取图表的边界处理器
        /// </summary>
        public BoundaryHandler BoundaryHandler
        {
            // 运行期间添加的刻度也从所属图表获取绘图区。
            get => _boundaryHandler ? _boundaryHandler : _boundaryHandler = this.FindChartComponent<BoundaryHandler>(true);

            // 轴渲染组件可以直接传入绘图区，省去层级查找。
            set => _boundaryHandler = value;
        }

        /// <summary>此刻度在坐标轴上的数值。</summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("当前分割线对应的值")]
#endif
        private float value;

        /// <summary>
        ///  当前分割线对应的值
        /// </summary>
        public float Value
        {
            get => value;
            set => SetValue(value, null);
        }

        /// <summary>更新刻度位置并可指定类别标签。</summary>
        /// <param name="newValue">轴上的数值位置。</param>
        /// <param name="text">类别标签，为空时按数值格式生成。</param>
        internal void SetValue(float newValue, string text)
        {
            // 更新分割线位置，恢复该分割线已有的可见状态。
            OnSetValue(newValue);
            ApplyVisibility();

            // 相同文本无需重新生成 TextMeshPro 几何。
            if (_layoutLabel && showLabel)
            {
                // 实际文字由已经布置的刻度值或业务类目提供。
                if (text == null) UpdateLabel(newValue);
                else if (label && label.text != text) label.text = text;
            }

            // 保留当前显示的数值位置。
            value = newValue;
        }

        /// <summary>
        ///  更新标签，只在格式或显示值发生改变时重新格式化。
        /// </summary>
        /// <param name="newValue">当前坐标轴刻度值。</param>
        private void UpdateLabel(float newValue)
        {
            // 无标签的轴线仍然具备正常定位行为。
            if (!label) return;

            // 单精度最小非零值在小数点后第 45 位。
            int digits = Mathf.Clamp(format, 0, 45);
            bool formatChanged = digits != _lastFormat;
            if (formatChanged)
            {
                // 数字模板仅在小数位设置变化时重新生成。
                _formatString = digits == 0 ? "0" : "0." + new string('#', digits);
                _formatScale = Math.Pow(10d, digits);
                _lastFormat = digits;
            }

            // 常见刻度保持旧的浮点舍入，大数值使用 double 避免中间结果溢出。
            float scaled = newValue * (float)_formatScale;
            float rounded = float.IsNaN(scaled) || float.IsInfinity(scaled)
                ? (float)(Math.Round(newValue * _formatScale) / _formatScale)
                : Mathf.Round(scaled) / (float)_formatScale;

            // 舍入后的零沿用没有负号的显示格式。
            if (rounded == 0f) rounded = 0f;
            var culture = CultureInfo.CurrentCulture;
            if (formatChanged || !_lastLabelValue.Equals(rounded) || _lastLabelCulture != culture)
            {
                // 相等的显示值共享同一个字符串实例。
                _lastLabelText = rounded.ToString(_formatString, culture);
                _lastLabelValue = rounded;
                _lastLabelCulture = culture;
            }

            // 内容无变化时保持 TextMeshPro 的现有几何状态。
            if (label.text != _lastLabelText)
                label.text = _lastLabelText;
        }

        /// <summary>
        ///  当设置分割线对应的值时调用
        /// </summary>
        /// <param name="newValue">新得分割线对应的值</param>
        protected abstract void OnSetValue(float newValue);

        /// <summary>
        ///  是否展示分割线
        /// </summary>
        public bool ShowLine
        {
            get => showLine && _layoutLine;
            set
            {
                // 作者的显隐开关和图表本轮布局分别生效。
                showLine = value;
                ApplyVisibility();
            }
        }

        /// <summary>
        ///  是否展示分割线标签
        /// </summary>
        public bool ShowLabel
        {
            get => showLabel && _layoutLabel;
            set
            {
                // 原生文本的 enabled 仍由使用者直接控制。
                showLabel = value;
                ApplyVisibility();
            }
        }

        /// <summary>记录这次轴布局允许显示的两个原生组件。</summary>
        /// <param name="lineVisible">当前刻度应否绘制分割线。</param>
        /// <param name="labelVisible">当前刻度应否显示文字。</param>
        internal void SetLayoutVisible(bool lineVisible, bool labelVisible)
        {
            // 图表可以隐藏刻度，但保留对象自己的原生组件状态。
            _layoutLine = lineVisible;
            _layoutLabel = labelVisible;
            ApplyVisibility();
        }

        /// <summary>在实际使用的 Image 和文本上应用布局可见性。</summary>
        private void ApplyVisibility()
        {
            // 分割线透明度不改变 Image 自己的材质、色调或启用状态。
            if (lineImage)
            {
                // CanvasRenderer 的额外色调通道与 Image 自己的顶点色分开。
                float alpha = ShowLine ? 1f : 0f;
                if (!Mathf.Approximately(lineImage.canvasRenderer.GetAlpha(), alpha))
                    lineImage.canvasRenderer.SetAlpha(alpha);
                if (ShowLine && !_checkedGridAntialiasing && Application.isPlaying)
                {
                    // 同一个真正绘制分割线的 Image 按所属相机选择抗锯齿。
                    _checkedGridAntialiasing = true;
                    ChartGridAntialiasing.Attach(lineImage);
                }
            }

            // 文本有自己的内容和样式，退出布局时只清空自动填入的文字。
            if (!ShowLabel && label && label.text.Length != 0) label.text = string.Empty;
        }

        /// <summary>在 Inspector 变更后重新绑定线条和标签，并刷新图表。</summary>
        protected override void OnValidate()
        {
            lineImage = GetComponent<Image>();
            label = GetComponentInChildren<TextMeshProUGUI>(true);
            RefreshChart();
        }
    }
}
