using System.Collections.Generic;
#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>
    ///  分割线渲染器基类
    /// </summary>
    [ExecuteAlways]
    public class BasicDividingLineRender : BasicMonoRender<Vector2>
    {
        /// <summary>
        /// 需要隐藏的分割线索引
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("需要隐藏的分割线索引")]
#endif
        private int[] hideDividingLines;

        /// <summary>
        /// 需要隐藏的标签索引
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("需要隐藏的标签索引")]
#endif
        private int[] hideDividingLabels;

        /// <summary>
        ///  左（或下）分割线预制体
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("左（或下）分割线预制体")]
#endif
        private BasicDivisionLine leftOrBottomLinePrefab;

        /// <summary>
        ///  中间分割线预制体
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("中间分割线预制体")]
#endif
        private BasicDivisionLine middleDividingLinePrefab;

        /// <summary>
        ///  右（或上）分割线预制体
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("右（或上）分割线预制体")]
#endif
        private BasicDivisionLine rightOrTopLinePrefab;

        /// <summary>
        ///  分割线的数量
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("分割线数量")]
#endif
        private int splitCount = 3;

        /// <summary>
        ///  当前分割线索引对应的实例和预制体。
        /// </summary>
        private readonly List<(BasicDivisionLine Prefab, BasicDivisionLine Line)> _dividingLines = new List<(BasicDivisionLine Prefab, BasicDivisionLine Line)>();

        /// <summary>
        ///  已回收的实例按来源预制体存放。
        /// </summary>
        private readonly Dictionary<BasicDivisionLine, Stack<BasicDivisionLine>> _pool = new Dictionary<BasicDivisionLine, Stack<BasicDivisionLine>>();

        /// <summary>
        ///  是否已收集预制体或场景中预先放置的实例。
        /// </summary>
        private bool _childrenCollected;

        /// <summary>
        ///  图表的边界处理器。
        /// </summary>
        [SerializeField] [HideInInspector] private BoundaryHandler boundaryHandler;

        /// <summary>下一次 Canvas 重建前是否需要更新刻度对象。</summary>
        private bool _pending;

        /// <summary>
        ///  是否是水平分割线。
        /// </summary>
        protected virtual bool IsHorizontal => true;

        /// <summary>
        ///  更新当前分割线的布局和标签。
        /// </summary>
        public override void Render()
        {
            // 等图表完成数据和边界准备，再和其他图元一起提交给 Canvas。
            _pending = true;
        }

        /// <summary>开始监视所属绘图区的实际布局刷新。</summary>
        private void OnEnable()
        {
            // 场景和运行态都通过下一次 Canvas 收集更新本组轴对象。
            Canvas.preWillRenderCanvases += FlushLayout;
            _pending = true;
        }

        /// <summary>停止更新已经从画面撤下的轴。</summary>
        private void OnDisable()
        {
            // 保留指定给各自原生组件的材质和启用状态。
            Canvas.preWillRenderCanvases -= FlushLayout;
            foreach (var slot in _dividingLines)
                if (slot.Line) slot.Line.SetLayoutVisible(false, false);
        }

        /// <summary>在 Canvas 读取顶点以前放置独立的线条和标签。</summary>
        private void FlushLayout()
        {
            // 编辑模式要在已加载的场景或预制体舞台内创建实际 UI 对象。
            if (!_pending || !isActiveAndEnabled || CanvasUpdateRegistry.IsRebuildingGraphics() ||
                CanvasUpdateRegistry.IsRebuildingLayout()) return;
#if UNITY_EDITOR
            if (!gameObject.scene.IsValid() || UnityEditor.EditorUtility.IsPersistent(this)) return;
#endif

            // 接下来可能触发新的布局请求，保留下一次需要重建的标记。
            _pending = false;

            // 动态安装到泛型图表上的组件也能解析绘图区。
            boundaryHandler = this.FindOwningChart().ResolveChildComponent(boundaryHandler);
            if (!boundaryHandler) return;

            // 场景中已有的分割线也可以继续使用。
            CollectExistingLines();

            // 类别刻度只选取可见范围内的柱槽中心，数值轴继续使用等间距刻度。
            var projection = boundaryHandler.CaptureProjection();
            var range = IsHorizontal ? projection.YRange : projection.XRange;
            var categories = boundaryHandler.GetCategoryTicks(IsHorizontal);
            int firstCategory = 0;
            int available = categories?.Count ?? 0;
            if (categories != null)
            {
                // 跳过固定轴范围以外的类别，避免边缘标签折叠重叠。
                float minimum = Mathf.Min(range.x, range.y);
                float maximum = Mathf.Max(range.x, range.y);
                while (firstCategory < available && categories[firstCategory] < minimum) firstCategory++;
                while (available > firstCategory && categories[available - 1] > maximum) available--;
                available -= firstCategory;
            }

            // 优先回收位置或预制体发生变更的分割线。
            int count = categories == null ? Mathf.Max(0, splitCount) : Mathf.Clamp(splitCount, 0, available);
            for (int index = 0; index < _dividingLines.Count; index++)
            {
                // 预制体一致时让已有实例留在原来的位置。
                var slot = _dividingLines[index];
                if (index < count && slot.Prefab == GetPrefab(index, count) && slot.Line) continue;

                // 本轮稍后可以立刻复用回收的实例。
                ReturnLine(slot.Prefab, slot.Line);
                _dividingLines[index] = default;
            }

            // 移除超出当前显示数量的索引。
            if (_dividingLines.Count > count)
                _dividingLines.RemoveRange(count, _dividingLines.Count - count);
            if (count == 0) return;

            // 刻度值与图形共用本次投影的轴范围。
            float interval = count > 1 ? (range.y - range.x) / (count - 1) : 0f;
            bool wideRange = float.IsInfinity(interval);
            int displayIndex = 0;

            // 按逻辑位置更新刻度，缺少实例时先尝试从对象池获取。
            for (int index = 0; index < count; index++)
            {
                // 为空的预制体配置保留槽位，但没有可见分割线。
                if (index == _dividingLines.Count) _dividingLines.Add(default);
                var prefab = GetPrefab(index, count);
                if (!prefab) continue;

                // 尺寸不变时通常可以直接更新上次的实例。
                var line = _dividingLines[index].Line;
                if (!line)
                {
                    // 优先借用同一预制体对应的实例。
                    line = GetLine(prefab);
                    _dividingLines[index] = (prefab, line);
                }

                // 类别轴保留文本，数值轴按绘图区规则选择显示分割线。
                bool allowLabel = hideDividingLabels == null || System.Array.IndexOf(hideDividingLabels, displayIndex) < 0;
                bool allowLine = categories == null &&
                    (hideDividingLines == null || System.Array.IndexOf(hideDividingLines, displayIndex) < 0);
                line.SetLayoutVisible(allowLine, allowLabel);

                // 数值未变时也应用坐标，过密的类别标签均匀选取。
                if (categories == null)
                {
                    // 极宽范围以双精度生成仍然有限的中间刻度。
                    line.Value = wideRange
                        ? (float)(range.x + ((double)range.y - range.x) * index / (count - 1))
                        : range.x + interval * index;
                }
                else
                {
                    // 类别轴的标签落在实际柱槽中心。
                    int offset = count == 1 ? 0 : Mathf.RoundToInt(index * (available - 1f) / (count - 1f));
                    float category = categories[firstCategory + offset];
                    line.SetValue(category, boundaryHandler.GetCategoryLabel(category));
                }

                // 当前对象已经同步了文字与自己的绘制状态。
                displayIndex++;
            }
        }

        /// <summary>
        ///  查找指定位置使用的分割线预制体。
        /// </summary>
        /// <param name="index">当前分割线的索引。</param>
        /// <param name="count">当前分割线的数量。</param>
        /// <returns>该位置所配置的预制体。</returns>
        private BasicDivisionLine GetPrefab(int index, int count)
        {
            // 单条分割线沿用起点样式。
            if (index == 0) return leftOrBottomLinePrefab;
            return index == count - 1 ? rightOrTopLinePrefab : middleDividingLinePrefab;
        }

        /// <summary>
        ///  首次渲染时收集场景中原有的分割线。
        /// </summary>
        private void CollectExistingLines()
        {
            // 之后只通过实例槽位和对象池跟踪，不再扫描层级。
            if (_childrenCollected) return;
            _childrenCollected = true;

            // 以预放置分割线的类型匹配预制体，再纳入对应对象池。
            foreach (var line in GetComponentsInChildren<BasicDivisionLine>(true))
            {
                var prefab = middleDividingLinePrefab;
                switch (line.divisionLineType)
                {
                    // 使用对应边界上的实线或标签模板。
                    case DivisionLineType.BottomOrLeft:
                        prefab = leftOrBottomLinePrefab;
                        break;
                    case DivisionLineType.TopOrRight:
                        prefab = rightOrTopLinePrefab;
                        break;
                }
                ReturnLine(prefab, line);
            }
        }

        /// <summary>
        ///  回收一个分割线实例。
        /// </summary>
        /// <param name="prefab">实例对应的预制体。</param>
        /// <param name="line">待回收的实例。</param>
        private void ReturnLine(BasicDivisionLine prefab, BasicDivisionLine line)
        {
            // 被销毁的组件无需放回池中。
            if (!line) return;

            // 回收的实例保留其 Transform，隐藏绘制组件。
            line.SetLayoutVisible(false, false);
            if (!prefab) return;

            // 预制体不同的分割线保留各自的样式。
            if (!_pool.TryGetValue(prefab, out var lines))
                _pool[prefab] = lines = new Stack<BasicDivisionLine>();
            lines.Push(line);
        }

        /// <summary>
        ///  获取一个可写入新位置的分割线。
        /// </summary>
        /// <param name="prefab">实例对应的预制体。</param>
        /// <returns>来自对象池或刚创建的实例。</returns>
        private BasicDivisionLine GetLine(BasicDivisionLine prefab)
        {
            // 跳过在回收后被外部销毁的实例。
            BasicDivisionLine line = null;
            if (_pool.TryGetValue(prefab, out var lines))
            {
                while (!line && lines.Count > 0)
                    line = lines.Pop();
            }

            // 对象池没有可用组件时才实例化。
            if (!line) line = Instantiate(prefab, transform);
            line.BoundaryHandler = boundaryHandler;
            return line;
        }

        /// <summary>
        ///  校验轴组件的渲染顺序、刻度数量和绘图区引用。
        /// </summary>
        protected override void OnValidate()
        {
            // 在触发图表刷新前完成轴组件的绑定。
            Priority = 1;
            splitCount = Mathf.Max(0, splitCount);
            boundaryHandler = this.FindOwningChart().ResolveChildComponent(boundaryHandler);
            base.OnValidate();
        }
    }
}
