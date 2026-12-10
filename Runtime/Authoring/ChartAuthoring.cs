#if UNITY_EDITOR
using System;
using UnityEngine;

namespace JH
{
    /// <summary>保存在场景或预制体中供搭图和预览的一组编辑对象。</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("JH Chart/Authoring/Chart Authoring")]
    public sealed class ChartAuthoring : MonoBehaviour
    {
        /// <summary>使用这组编辑对象预览和构建的图表。</summary>
        [SerializeField] private PlotChart chart;

        /// <summary>决定编辑对象是否在 Scene 视图预览。</summary>
        [SerializeField] private bool preview = true;

        /// <summary>用来确定本组编辑对象的资产身份。</summary>
        [SerializeField, HideInInspector] private string authoringId;

        /// <summary>直接写在本组编辑对象上的图表配置产物。</summary>
        [SerializeField, HideInInspector] private ChartDefinition compiled;

        /// <summary>编辑对象或其内容发生变化时通知编辑器。</summary>
        public static event Action<ChartAuthoring> InputChanged;

        /// <summary>使用这组编辑对象预览和构建的图表。</summary>
        public PlotChart Chart => chart;

        /// <summary>用来确定本组编辑对象的资产身份。</summary>
        public string AuthoringId => authoringId;

        /// <summary>决定编辑对象是否在 Scene 视图预览。</summary>
        public bool Preview => preview;

        /// <summary>编译工具为这组源对象生成的配置。</summary>
        public ChartDefinition Compiled => compiled;

        /// <summary>为新建的编辑对象绑定需要预览及构建的图表。</summary>
        /// <param name="chart">承载实际运行时内容的图表。</param>
        /// <param name="authoringId">此图表在源文件中的身份。</param>
        /// <param name="preview">是否立即在编辑态预览这张图。</param>
        public void Configure(PlotChart chart, string authoringId, bool preview = true)
        {
            // 编辑对象保存自己的身份，图表只引用编译后的定义。
            this.chart = chart;
            this.authoringId = authoringId;
            this.preview = preview;
            NotifyChanged();
        }

        /// <summary>编辑器保存有效数据时记录该源对应的产物引用。</summary>
        /// <param name="definition">构建及运行时可加载的配置。</param>
        public void SetCompiledDefinition(ChartDefinition definition)
        {
            // 这是构建记录，编辑器中的轴、系列和图元仍是输入。
            compiled = definition;
        }

        /// <summary>在主线程有空时安排一次当前图表的预览更新。</summary>
        public void NotifyChanged()
        {
            // 订阅方负责合并同一帧的多个序列化事件。
            InputChanged?.Invoke(this);
        }

        /// <summary>图表设置在 Inspector 中改变时安排刷新。</summary>
        private void OnValidate()
        {
            // 通知只排队，实际 Unity 对象读写在编辑器更新时完成。
            NotifyChanged();
        }

        /// <summary>隐藏编辑树时安排释放这张图的预览。</summary>
        private void OnDisable()
        {
            // 禁用后的场景对象不继续持有活动的预览图层。
            NotifyChanged();
        }

        /// <summary>激活编辑树时重新登记预览。</summary>
        private void OnEnable()
        {
            // 场景重新打开后同样使用持久化对象建立预览。
            NotifyChanged();
        }
    }
}
#endif
