#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using UnityEngine;
using UnityEngine.UI;

namespace JChart
{
    /// <summary>
    ///  按同一份投影绘制数值柱和零基线的 uGUI 渲染组件。
    /// </summary>
    public class Vector2BarRender : BasicGraphicRender<Vector2>
    {
        /// <summary>
        ///  计算柱子和零基线坐标的绘图区。
        /// </summary>
        [SerializeField] [HideInInspector] private BoundaryHandler boundaryHandler;

        /// <summary>
        ///  每根柱子占相邻数据决定的柱槽比例。
        /// </summary>
        [SerializeField] [Range(0.05f, 1f)]
#if ODIN_INSPECTOR
        [LabelText("柱宽占比")]
#endif
        private float barWidthRatio = 0.68f;

        /// <summary>
        ///  数据低于零时使用的柱子颜色。
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("负值颜色")]
#endif
        private Color negativeColor = new Color32(244, 126, 118, 255);

        /// <summary>
        ///  启用时使用设置的颜色绘制 Y 为零的基线。
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("显示零基线")]
#endif
        private bool showZeroLine = true;

        /// <summary>
        ///  零基线的颜色。
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("零基线颜色")]
#endif
        private Color zeroLineColor = new Color32(154, 179, 202, 255);

        /// <summary>
        ///  零基线在图表局部坐标中的宽度。
        /// </summary>
        [SerializeField] [Min(0f)]
#if ODIN_INSPECTOR
        [LabelText("零基线宽度")]
#endif
        private float zeroLineWidth = 2f;

        /// <summary>
        ///  最近一次刷新中供柱子和基线使用的坐标映射。
        /// </summary>
        private BoundaryHandler.Projection _projection;

        /// <summary>柱段投影使用的方向。</summary>
        private bool _horizontal;

        /// <summary>同类别内相邻系列之间保留的子槽比例。</summary>
        [SerializeField] [Range(0f, 0.8f)]
#if ODIN_INSPECTOR
        [LabelText("系列间距占比")]
#endif
        private float seriesGapRatio = 0.15f;

        /// <summary>
        ///  获取或设置柱宽占比，并为新样式请求一次绘制。
        /// </summary>
        public float BarWidthRatio
        {
            get => barWidthRatio;
            set
            {
                // 接受有限的槽宽比例，同一设置可复用已有网格。
                if (!ChartRuntimeCompatibility.IsFinite(value)) return;
                float ratio = Mathf.Clamp(value, 0.05f, 1f);
                if (Mathf.Approximately(barWidthRatio, ratio)) return;
                barWidthRatio = ratio;
                SetVerticesDirty();
            }
        }

        /// <summary>
        ///  保存当前刷新用到的投影，供网格重建时使用。
        /// </summary>
        protected override void OnUpdateRender()
        {
            // 初次安装脚本时允许从当前图表解析绘图区。
            if (!boundaryHandler) boundaryHandler = this.GetChartComp<BoundaryHandler, Vector2>(true);

            // 与坐标轴使用同一批布局和范围。
            _projection = boundaryHandler ? boundaryHandler.CaptureProjection() : default;
            _horizontal = Chart is Vector2BarChart chart && chart.Orientation == BarChartOrientation.Horizontal;
        }

        /// <summary>
        ///  用 uGUI 的顶点辅助器提交零基线和正负柱子。
        /// </summary>
        /// <param name="vertices">接收矩形顶点及三角形的辅助器。</param>
        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            // 每次重建清除旧矩形，等待有效投影和柱子数据。
            vertices.Clear();
            if (!boundaryHandler || !(Chart is Vector2BarChart chart) || chart.CategoryPositions.Count == 0) return;

            // 零基线先绘制，后续柱段可以自然覆盖基线。
            DrawZeroLine(vertices);

            // 主系列使用 Graphic 的颜色，负值颜色可独立配置。
            Color32 positive = color;
            Color32 negative = negativeColor;
            var segments = chart.Segments;
            for (int index = 0; index < segments.Count; index++)
            {
                // 柱槽居中覆盖类别，分组在各自的子槽内再留出间距。
                var segment = segments[index];
                double fullWidth = segment.Width * barWidthRatio;
                double slotWidth = fullWidth / segment.SlotCount;
                double gap = segment.SlotCount > 1 ? slotWidth * seriesGapRatio * 0.5d : 0d;
                double start = segment.Category - fullWidth * 0.5d + segment.Slot * slotWidth;
                float near = Vector2BarChart.ClampCoordinate(start + gap);
                float far = Vector2BarChart.ClampCoordinate(start + slotWidth - gap);

                // 先投影两个端点，再整理成相同绕序的局部矩形。
                var a = Project(near, segment.Start);
                var b = Project(far, segment.End);
                Color32 fill = segment.Fill.HasValue ? (Color32)segment.Fill.Value : segment.End < 0f ? negative : positive;
                AddRectangle(vertices, Vector2.Min(a, b), Vector2.Max(a, b), fill);
            }
        }

        /// <summary>绘制位于有效数值区间内的零基线。</summary>
        /// <param name="vertices">接收基线矩形的辅助器。</param>
        private void DrawZeroLine(VertexHelper vertices)
        {
            // 数值轴完全在零的一侧时不绘制零基线。
            var valueRange = _horizontal ? _projection.XRange : _projection.YRange;
            if (!showZeroLine || !(zeroLineWidth > 0f) ||
                Mathf.Min(valueRange.x, valueRange.y) > 0f || Mathf.Max(valueRange.x, valueRange.y) < 0f) return;

            // 在数值方向为基线留出厚度，并把两端限制在有效绘图区。
            var categoryRange = _horizontal ? _projection.YRange : _projection.XRange;
            var a = Project(categoryRange.x, valueRange.x);
            var b = Project(categoryRange.y, valueRange.y);
            var lower = Vector2.Min(a, b);
            var upper = Vector2.Max(a, b);
            var zero = Project(categoryRange.x, 0f);
            float halfWidth = zeroLineWidth * 0.5f;
            int valueAxis = _horizontal ? 0 : 1;
            lower[valueAxis] = Mathf.Max(lower[valueAxis], zero[valueAxis] - halfWidth);
            upper[valueAxis] = Mathf.Min(upper[valueAxis], zero[valueAxis] + halfWidth);
            AddRectangle(vertices, lower, upper, zeroLineColor);
        }

        /// <summary>按当前方向投影类别位置和数值。</summary>
        /// <param name="category">类别轴上的数值位置。</param>
        /// <param name="value">柱段在数值轴上的端点。</param>
        /// <returns>图表局部坐标。</returns>
        private Vector2 Project(float category, float value)
        {
            // 横向柱与竖向柱使用同一套数值映射，只交换坐标顺序。
            var point = _horizontal ? new Vector2(value, category) : new Vector2(category, value);
            return _projection.GetOsPositionByOriginPoint(point);
        }
        /// <summary>
        ///  增加一个四顶点矩形，并跳过不可见的退化图形。
        /// </summary>
        /// <param name="vertices">接收顶点和三角形的辅助器。</param>
        /// <param name="lower">矩形左下角。</param>
        /// <param name="upper">矩形右上角。</param>
        /// <param name="fill">四个顶点共享的颜色。</param>
        private static void AddRectangle(VertexHelper vertices, Vector2 lower, Vector2 upper, Color32 fill)
        {
            // 清空或裁切到同一条边时无需占用网格顶点。
            if (!(upper.x > lower.x && upper.y > lower.y)) return;

            // 顶点按左下、左上、右上、右下写入。
            int start = vertices.currentVertCount;
            vertices.AddVert(lower, fill, Vector2.zero);
            vertices.AddVert(new Vector2(lower.x, upper.y), fill, Vector2.up);
            vertices.AddVert(upper, fill, Vector2.one);
            vertices.AddVert(new Vector2(upper.x, lower.y), fill, Vector2.right);

            // 使用两个同绕序三角形提交矩形。
            vertices.AddTriangle(start, start + 1, start + 2);
            vertices.AddTriangle(start + 2, start + 3, start);
        }

        /// <summary>
        ///  绘图区尺寸变化时请求更新柱子的坐标映射。
        /// </summary>
        protected override void OnRectTransformDimensionsChange()
        {
            // 保留 uGUI 的几何失效处理。
            base.OnRectTransformDimensionsChange();

            // 运行时无需等待下一批点即可按新尺寸刷新。
            if (Application.isPlaying && isActiveAndEnabled) Chart?.Refresh();
        }

#if UNITY_EDITOR
        /// <summary>
        ///  校验柱宽和基线设置，并建立编辑器预览使用的绘图区引用。
        /// </summary>
        protected override void OnValidate()
        {
            // 柱子和基线的局部宽度保持在序列化字段的有效范围内。
            barWidthRatio = Mathf.Clamp(barWidthRatio, 0.05f, 1f);
            zeroLineWidth = Mathf.Max(0f, zeroLineWidth);

            // 从所属图表查找布局并更新预览。
            boundaryHandler = this.GetChartComp<BoundaryHandler, Vector2>(true);
            base.OnValidate();
        }
#endif
    }
}
