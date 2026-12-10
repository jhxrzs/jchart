using System.Collections.Generic;
#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  使用定长容器保存数据点的图表。
    /// </summary>
    /// <typeparam name="TPoint">图表保存的原始数据点类型。</typeparam>
    public abstract class FixedBasicChart<TPoint> : BasicChart<TPoint>
        where TPoint : struct
    {
        /// <summary>
        ///  最大容量
        /// </summary>
        [SerializeField] [Min(1)]
#if ODIN_INSPECTOR
        [LabelText("最大容量")]
#endif
        private int maxSize;

        /// <summary>
        ///  获取原始数据的最大容量
        /// </summary>
        public int MaxSize => Mathf.Clamp(maxSize, 1, CapacityLimit);

        /// <summary>
        ///  图表的绘制方式允许保留的最大原始点数。
        /// </summary>
        protected virtual int CapacityLimit => int.MaxValue;

#if UNITY_EDITOR || !UNITY_2020_3_OR_NEWER
        /// <summary>在 Inspector 中显示的当前图表数据快照。</summary>
        /// <remarks>Unity 2019.4 的 Editor 和 Player 使用相同的泛型图表序列化字段布局。</remarks>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("真实数据")]
        [ReadOnly]
#endif
        private List<TPoint> realData;
#endif

#if UNITY_EDITOR
        /// <summary>
        ///  Inspector 上次显示的数据容器。
        /// </summary>
        private FixedUniqueArray<TPoint> _previewSource;

        /// <summary>
        ///  Inspector 上次显示的数据版本。
        /// </summary>
        private int _previewVersion;
#endif

        /// <summary>
        ///  序列化的固定容量数组
        /// </summary>
        private FixedUniqueArray<TPoint> _dataList;

        /// <summary>
        ///  去重比较器
        /// </summary>
        protected abstract IEqualityComparer<TPoint> Comparer { get; }

        /// <summary>
        ///  基类使用的数据点集合
        /// </summary>
        protected override ICollection<TPoint> DataList
        {
            get
            {
                // 按配置创建数据容器，初始容量至少为一。
                int capacity = MaxSize;
                if (_dataList == null)
                {
#if !UNITY_EDITOR && !UNITY_2020_3_OR_NEWER
                    // 旧版 Player 读取旧预制体的 Inspector 快照后立即释放它。
                    if (realData != null) realData = null;
#endif
                    // 业务数据由运行时容器独立保存。
                    _dataList = new FixedUniqueArray<TPoint>(capacity, Comparer);
                }
                else if (_dataList.MaxSize != capacity)
                {
                    // 修改运行时容量时保留最新的数据及其顺序。
                    var resized = new FixedUniqueArray<TPoint>(capacity, Comparer);
                    int first = Mathf.Max(0, _dataList.Count - capacity);
                    for (int index = first; index < _dataList.Count; index++)
                        resized.Add(_dataList[index]);

                    // 新容量的数据准备好后再替换旧容器。
                    _dataList = resized;
                }

                return _dataList;
            }
        }

        /// <summary>
        ///  校验容量并更新编辑器中的图表预览。
        /// </summary>
        protected override void OnValidate()
        {
            // 容量始终保持合法。
            maxSize = MaxSize;

            // 只在编辑器预览时重建临时数据，运行时修改刷新率保留原数据。
            if (!Application.isPlaying)
            {
                _dataList = null;

                // 从头部裁剪超过容量的预览点。
                if (editorPoint != null && editorPoint.Count > maxSize)
                    editorPoint.RemoveRange(0, editorPoint.Count - maxSize);
            }

            // 更新图表组件和绘制状态。
            base.OnValidate();
#if UNITY_EDITOR
            // 更新 Inspector 中的数据视图。
            UpdatePreviewData();
#endif
        }

        /// <summary>
        ///  在编辑器中同步 Inspector 的数据预览。
        /// </summary>
        protected virtual void LateUpdate()
        {
#if UNITY_EDITOR
            // 只在数据变化时更新已有的 Inspector 列表。
            UpdatePreviewData();
#endif
        }

#if UNITY_EDITOR
        /// <summary>
        ///  将当前数据写入 Inspector 的预览列表。
        /// </summary>
        private void UpdatePreviewData()
        {
            // 确保预览读取的容器已按照当前容量初始化。
            var data = DataList;
            var buffered = data as FixedUniqueArray<TPoint>;
            if (buffered != null && ReferenceEquals(_previewSource, buffered) && _previewVersion == buffered.Version)
                return;

            // 复用预览列表，各点的逻辑顺序与图表数据保持一致。
            if (realData is null) realData = new List<TPoint>(data.Count);
            realData.Clear();
            realData.AddRange(data);

            // 保存容器实例和版本，以区分缩容和预览重置。
            _previewSource = buffered;
            _previewVersion = buffered?.Version ?? 0;
        }
#endif
    }
}
