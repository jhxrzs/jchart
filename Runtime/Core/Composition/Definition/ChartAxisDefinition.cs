using System;
using UnityEngine;

namespace JH
{
    /// <summary>创建一根坐标轴所需的位置、范围和刻度数据。</summary>
    [Serializable]
    public sealed class ChartAxisDefinition
    {
        /// <summary>系列通过此标识引用坐标轴。</summary>
        [SerializeField] private string id = "axis";

        /// <summary>坐标轴在绘图区所在的一侧。</summary>
        [SerializeField] private ChartAxisSide side;

        /// <summary>是否使用用户指定的范围。</summary>
        [SerializeField] private bool fixedRange;

        /// <summary>固定范围的两个有序端点，交换它们即可反向显示。</summary>
        [SerializeField] private Vector2 range = Vector2.up;

        /// <summary>自动生成的数值刻度数量。</summary>
        [SerializeField, Min(2)] private int tickCount = 5;

        /// <summary>用于数值刻度的可选数字格式。</summary>
        [SerializeField] private string numberFormat;

        /// <summary>以业务标识和显示顺序保存的类目列表。</summary>
        [SerializeField] private ChartCategoryDefinition[] categories = Array.Empty<ChartCategoryDefinition>();

        /// <summary>系列通过此标识引用坐标轴。</summary>
        public string Id => id;

        /// <summary>创建供 Inspector 初始化的轴配置。</summary>
        public ChartAxisDefinition()
        {
            // 默认字段值可直接在 Inspector 中修改。
        }

        /// <summary>保存一根轴的方向、刻度和可选类目。</summary>
        /// <param name="id">系列使用的轴标识。</param>
        /// <param name="side">坐标轴在绘图区所在的一侧。</param>
        /// <param name="range">指定固定范围时使用的端点。</param>
        /// <param name="tickCount">自动生成的数值刻度数量。</param>
        /// <param name="categories">与位置一一对应的类目。</param>
        /// <param name="numberFormat">数值刻度采用的格式。</param>
        public ChartAxisDefinition(string id, ChartAxisSide side, Vector2? range = null, int tickCount = 5,
            ChartCategoryDefinition[] categories = null, string numberFormat = null)
        {
            // 序列化同时保留自动范围与用户设置的端点。
            this.id = id;
            this.side = side;
            fixedRange = range.HasValue;
            this.range = range.GetValueOrDefault(Vector2.up);
            this.tickCount = tickCount;
            this.numberFormat = numberFormat;
            this.categories = categories ?? Array.Empty<ChartCategoryDefinition>();
        }

        /// <summary>创建一根可供现有绘图区注册的轴。</summary>
        /// <returns>带有范围、刻度和类目设置的坐标轴。</returns>
        internal ChartAxis CreateAxis()
        {
            // 在安装之前检查格式和固定范围，错误可以直接指向此轴。
            if (fixedRange && (!ChartRuntimeCompatibility.IsFinite(range.x) ||
                !ChartRuntimeCompatibility.IsFinite(range.y) || range.x == range.y))
                throw new InvalidOperationException($"坐标轴 {id} 的固定范围需要两个不同的有限值。");
            var axis = new ChartAxis(id, side) { TickCount = tickCount };
            if (fixedRange) axis.FixedRange = range;
            if (!string.IsNullOrEmpty(numberFormat))
            {
                // 先实际格式化一次，再为这根轴安装格式转换。
                var format = numberFormat;
                0f.ToString(format);
                axis.Formatter = value => value.ToString(format);
            }

            // 有类目时按实际显示顺序创建类目轴。
            if (categories != null && categories.Length != 0)
            {
                // 由现有坐标轴校验标识并保存显示次序。
                var mapped = new ChartCategory[categories.Length];
                for (int index = 0; index < mapped.Length; index++) mapped[index] = categories[index].CreateCategory();
                axis.SetCategories(mapped);
            }
            return axis;
        }
    }
}
