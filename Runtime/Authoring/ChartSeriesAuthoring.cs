#if UNITY_EDITOR
using UnityEngine;

namespace JH
{
    /// <summary>在一张图表的编辑层级中保存某个图种的系列配置。</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("JH Chart/Authoring/Chart Series Authoring")]
    public sealed class ChartSeriesAuthoring : MonoBehaviour
    {
        /// <summary>该系列使用的图种、样式及实际记录。</summary>
        [SerializeReference] private ChartSeriesDefinition configuration;

        /// <summary>该系列使用的图种、样式及实际记录。</summary>
        public ChartSeriesDefinition Configuration => configuration;

        /// <summary>为当前场景对象提供具体系列设置。</summary>
        /// <param name="configuration">用于构建此系列的数据与样式配置。</param>
        public void SetConfiguration(ChartSeriesDefinition configuration)
        {
            // 使用具体图种自己的序列化字段保存数据。
            this.configuration = configuration;
        }
    }
}
#endif
