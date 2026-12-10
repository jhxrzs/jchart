#if UNITY_EDITOR
using UnityEngine;

namespace JH
{
    /// <summary>在编辑层级中保存一根坐标轴的设置。</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("JH Chart/Authoring/Chart Axis Authoring")]
    public sealed class ChartAxisAuthoring : MonoBehaviour
    {
        /// <summary>供编译器读取的轴范围、类目和刻度配置。</summary>
        [SerializeField] private ChartAxisDefinition configuration = new ChartAxisDefinition();

        /// <summary>供编译器读取的轴范围、类目和刻度配置。</summary>
        public ChartAxisDefinition Configuration => configuration;

        /// <summary>替换当前编辑对象保存的坐标轴配置。</summary>
        /// <param name="configuration">供图表布局读取的完整设置。</param>
        public void SetConfiguration(ChartAxisDefinition configuration)
        {
            // Inspector 和生成样例的工具使用同一个序列化字段。
            this.configuration = configuration;
        }
    }
}
#endif
