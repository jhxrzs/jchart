using System;
using UnityEngine;

namespace JH
{
    /// <summary>在图表编辑层级中保存的一条极坐标观测记录。</summary>
    [Serializable]
    public struct PolarRecord : IChartDefinitionRecord<PolarValue>
    {
        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        [SerializeField] private long id;

        /// <summary>记录的角度。</summary>
        [SerializeField] private float angle;

        /// <summary>记录与极点的距离。</summary>
        [SerializeField] private float radius;

        /// <summary>记录在提示中显示的名称。</summary>
        [SerializeField] private string label;

        /// <summary>系列内用于保留业务关联的记录标识。</summary>
        public long Id => id;

        /// <summary>从已有业务数据建立一条可在 Inspector 中编辑的记录。</summary>
        /// <param name="point">业务侧的原始记录。</param>
        /// <param name="fallbackId">原记录缺少稳定标识时使用的编号。</param>
        public PolarRecord(PolarValue point, long fallbackId)
        {
            // 保存已有的业务身份和图种处理所需的数据。
            id = point.RecordId ?? fallbackId;
            angle = point.Angle;
            radius = point.Radius;
            label = point.Label;
        }

        /// <summary>创建交给图种处理的极坐标观测数据。</summary>
        /// <returns>可以传给现有系列的业务数据。</returns>
        public PolarValue ToValue()
        {
            // 映射回已有系列使用的原始数据类型。
            return new PolarValue(angle, radius, id, label);
        }
    }
}
