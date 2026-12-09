using System;
using System.Collections.Generic;
using System.Linq;
#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using UnityEngine;
using UnityEngine.Profiling;

namespace JH
{
    /// <summary>
    ///  图表的基本实现类
    /// </summary>
    /// <typeparam name="TPoint">数据点类型</typeparam>
    public abstract class BasicChart<TPoint> : BasicMono<TPoint>, IChart<TPoint>, IChartChildComponentChanges
        where TPoint : struct
    {
        /// <summary>
        ///  编辑器下的数据点列表
        /// </summary>
#if ODIN_INSPECTOR
        [LabelText("编辑器数据")]
#endif
        [SerializeField]
        protected List<TPoint> editorPoint;

        /// <summary>
        ///  图表的渲染器列表
        /// </summary>
        private IChartRender[] _cachedRenderers;

        /// <summary>接收子组件查找失效通知的回调。</summary>
        private event Action _childComponentsInvalidated;

        /// <summary>图表清除子组件查找结果后触发。</summary>
        event Action IChartChildComponentChanges.ChildComponentsInvalidated
        {
            // 维护当前订阅子组件查找通知的回调。
            add => _childComponentsInvalidated += value;
            remove => _childComponentsInvalidated -= value;
        }

        /// <summary>
        ///  图表的渲染器列表
        /// </summary>
        public IChartRender[] Renders
        {
            get
            {
                // 如果渲染器列表已经被缓存，则直接返回
                if (_cachedRenderers != null) return _cachedRenderers;

                // 按当前图表的组件归属建立一次渲染列表。
                _cachedRenderers = this.FindOwnedChartComponents<IChartRender>();

                //按照优先级排序
                if (_cachedRenderers.Length > 1)
                    Array.Sort(_cachedRenderers, CompareRenderPriority);

                return _cachedRenderers;
            }
        }

        /// <summary>
        ///  按照优先级对处理器进行排序后的集合
        /// </summary>
        private IProcessor<TPoint>[] _processorsByPriority;

        /// <summary>
        ///  数据处理器列表
        /// </summary>
        public IProcessor<TPoint>[] Processors =>
            _processorsByPriority ?? (_processorsByPriority = this.FindOwnedChartComponents<IProcessor<TPoint>>()
                .OrderBy(processor => processor.Priority).ToArray());

        /// <summary>
        ///  重新发现运行时添加、移动或移除的图表组件，并按当前数据刷新。
        /// </summary>
        public void RefreshComponents()
        {
            // 让新的组件绑定先于本轮数据处理和重绘生效。
            InvalidateComponents();
            Refresh();
        }

        /// <summary>
        ///  释放根据层级发现的组件缓存。
        /// </summary>
        protected virtual void InvalidateComponents()
        {
            // 渲染器和处理器都在下次访问时重新解析。
            _cachedRenderers = null;
            _processorsByPriority = null;

            // 通知依赖组件列表的子组件按需重新查找。
            _childComponentsInvalidated?.Invoke();
        }

        /// <summary>
        ///  图表根的直接子节点移动后更新组件归属。
        /// </summary>
        protected virtual void OnTransformChildrenChanged()
        {
            // 在运行时合并为一次组件重新绑定，编辑器沿用校验入口。
            if (Application.isPlaying && isActiveAndEnabled) RefreshComponents();
        }

        /// <summary>
        ///  全部的数据点集合
        /// </summary>
        protected abstract ICollection<TPoint> DataList { get; }

        /// <summary>
        ///  数据点集合
        /// </summary>
        public IReadOnlyList<TPoint> Data
        {
            get
            {
                if (DataList is IReadOnlyList<TPoint> ret)
                {
                    return ret;
                }

                throw new InvalidOperationException($"无法将类型{typeof(ICollection<TPoint>).Name}" +
                                                    $"转换为{typeof(IReadOnlyList<TPoint>).Name}，请自行实现接口IChartData<TPoint>");
            }
        }

        /// <summary>
        ///  获取指定类型的处理器
        /// </summary>
        /// <typeparam name="TProcessor">指定数据处理器类型。</typeparam>
        /// <returns>第一个符合类型的处理器，未找到时返回 null。</returns>
        public TProcessor GetProcessor<TProcessor>() where TProcessor : class, IProcessor<TPoint>
        {
            // 返回仍存在并符合指定类型的处理器。
            foreach (var processor in Processors)
            {
                // Unity 对已移除脚本的接口引用仍保留托管对象。
                if (processor is UnityEngine.Object component && !component) continue;
                if (processor is TProcessor found) return found;
            }

            // 未安装此类型的处理器时保留空结果。
            return null;
        }

        /// <summary>
        ///  添加一个数据点。
        /// </summary>
        /// <param name="point">要保存的原始数据点。</param>
        /// <param name="refreshAfterChange">添加后是否请求刷新。</param>
        private void AddPoint(TPoint point, bool refreshAfterChange)
        {
            // 数据容器可用时写入数据点。
            if (DataList == null) return;
            DataList.Add(point);

            // 单次写入可以立即请求刷新，批量写入交给调用方统一刷新。
            if (!refreshAfterChange) return;
            Refresh();
        }

        /// <summary>
        ///  添加一个数据点并请求刷新。
        /// </summary>
        /// <param name="point">要保存的原始数据点。</param>
        public void AddPoint(TPoint point)
        {
            AddPoint(point, true);
        }

        /// <summary>
        ///  添加一批数据点并请求一次刷新。
        /// </summary>
        /// <param name="points">按枚举顺序写入的数据点。</param>
        public void AddPoints(IEnumerable<TPoint> points)
        {
            if (points == null) return;

            // 如果是IList<TPoint>，则直接遍历
            if (points is IList<TPoint> list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var point = list[i];
                    AddPoint(point, false);
                }

                Refresh();
                return;
            }

            // 调用迭代器
            foreach (var point in points) AddPoint(point, false);
            Refresh();
        }

        /// <summary>
        ///  按数组顺序添加数据点并请求一次刷新。
        /// </summary>
        /// <param name="points">要写入的数据点数组。</param>
        public void AddPoints(TPoint[] points)
        {
            if (points == null) return;
            for (int i = 0; i < points.Length; i++)
            {
                var point = points[i];
                AddPoint(point, false);
            }

            Refresh();
        }

        /// <summary>
        ///  尝试移除一个数据点。
        /// </summary>
        /// <param name="point">要移除的原始数据点。</param>
        /// <param name="refreshAfterChange">移除成功后是否请求刷新。</param>
        /// <returns>成功移除时返回 true。</returns>
        private bool RemovePoint(TPoint point, bool refreshAfterChange)
        {
            // 找到数据容器后尝试删除数据点。
            if (DataList == null) return false;
            var success = DataList.Remove(point);
            if (!success) return false;

            // 批量删除期间，刷新由调用方在结束时发起。
            if (!refreshAfterChange) return true;
            Refresh();
            return true;
        }

        /// <summary>
        ///  移除一个数据点，成功后请求刷新。
        /// </summary>
        /// <param name="point">要移除的原始数据点。</param>
        public void RemovePoint(TPoint point)
        {
            RemovePoint(point, true);
        }

        /// <summary>
        ///  从图表数据中移除多个数据点
        /// </summary>
        /// <param name="points">需要删除的数据点集合。</param>
        public void RemovePoints(IEnumerable<TPoint> points)
        {
            // 空输入无需修改图表。
            if (points == null) return;

            // 先读取输入，避免删除过程中改变来自图表本身的枚举。
            var snapshot = points as TPoint[] ?? points.ToArray();

            // 逐点删除，并记录是否需要在整批处理后刷新。
            bool anySuccess = false;
            foreach (var point in snapshot)
            {
                if (!RemovePoint(point, false)) continue;
                anySuccess = true;
            }

            // 数据确实改变后通知处理器和渲染器。
            if (anySuccess) Refresh();
        }

        /// <summary>
        ///  根据条件移除数据点
        /// </summary>
        /// <param name="predicate">判断数据点是否需要删除的条件。</param>
        public void RemovePoints(Predicate<TPoint> predicate)
        {
            // 条件匹配在修改数据之前完成。
            var data = DataList;
            if (predicate == null || data == null) return;

            // 自带的环形列表一次压缩并通知图层，外部容器继续使用原有删除入口。
            if (data.GetType() == typeof(FixedUniqueArray<TPoint>))
            {
                // 批次确实改变数据时，处理器和渲染器只收到一次刷新。
                if (((FixedUniqueArray<TPoint>)data).RemoveWhere(predicate) != 0) Refresh();
                return;
            }

            // 先获取匹配快照，允许删除相邻匹配项。
            RemovePoints(data.Where(point => predicate(point)));
        }

        /// <summary>
        ///  清空图表数据
        /// </summary>
        public virtual void Clear()
        {
            if (DataList == null) return;

            // 清空数据列表
            DataList.Clear();

            // 清空数据后，刷新图表
            Refresh();
        }

        /// <summary>
        ///  可以通过此函数刷新图表
        /// </summary>
#if ODIN_INSPECTOR
        [Button("刷新图表")]
#endif
        public void Refresh()
        {
            // 更新处理器的数据状态。
            ProcessData();

            // 为最新的数据请求绘制。
            RefreshRenderers();
        }

        /// <summary>
        ///  按优先级处理当前图表数据。
        /// </summary>
        protected virtual void ProcessData()
        {
            // 同步运行仍属于当前图表的处理器。
            foreach (var processor in Processors)
            {
                // 组件在层级缓存建立后仍可能被移除。
                if (processor is UnityEngine.Object component && !component) continue;
                processor.Process();
            }
        }

        /// <summary>
        ///  按优先级刷新当前图表的渲染器。
        /// </summary>
        protected virtual void RefreshRenderers()
        {
            foreach (var renderer in Renders)
            {
                // 接口引用不会触发 Unity 对已销毁组件的判空。
                if (renderer is UnityEngine.Object component && component == null) continue;
                renderer.Render();
            }
        }

        /// <summary>
        ///  比较两个渲染组件的绘制优先级。
        /// </summary>
        /// <param name="a">第一个渲染组件。</param>
        /// <param name="b">第二个渲染组件。</param>
        /// <returns>第一个优先级数值较小时为负，相等时为零，较大时为正。</returns>
        private static int CompareRenderPriority(IChartRender a, IChartRender b)
        {
            // 数字越小，渲染组件越先收到绘制请求。
            return a.Priority.CompareTo(b.Priority);
        }

        /// <summary>
        ///  重新加载编辑模式的预览数据及图表组件引用。
        /// </summary>
        protected override void OnValidate()
        {
            // 仅在编辑模式装入预览点，避免调整运行时设置时写入预览数据。
            if (!Application.isPlaying && editorPoint != null)
            {
                foreach (var point in editorPoint)
                    AddPoint(point, false);
            }

            // Inspector 配置变化后重新发现子组件。
            InvalidateComponents();

            // 交给基类请求一次刷新。
            base.OnValidate();
        }
    }
}
