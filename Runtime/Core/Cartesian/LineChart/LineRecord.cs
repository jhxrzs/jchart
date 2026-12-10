using System;
using UnityEngine;

namespace JH
{
    /// <summary>一条带稳定标识、轴坐标及缺测状态的折线记录。</summary>
    [Serializable]
    public struct LineRecord : IChartDefinitionRecord<LineRecord>
    {
        /// <summary>在折线各次刷新之间对应同一记录的编号。</summary>
        [SerializeField] private long id;

        /// <summary>测量值在横纵轴上的位置。</summary>
        [SerializeField] private Vector2 position;

        /// <summary>此条记录是否缺测并需要断开曲线。</summary>
        [SerializeField] private bool missing;

        /// <summary>在折线各次刷新之间对应同一记录的编号。</summary>
        public long Id => id;

        /// <summary>实际可见数据的二维轴值。</summary>
        public Vector2 Position => position;

        /// <summary>此条记录是否缺测并需要断开曲线。</summary>
        public bool Missing => missing;

        /// <summary>取得由实际折线系列保存的有类型记录。</summary>
        /// <returns>包含身份、坐标与缺测状态的当前记录。</returns>
        public LineRecord ToValue()
        {
            // 折线在编辑和运行时使用同一个输入类型。
            return this;
        }

        /// <summary>创建一条折线业务记录。</summary>
        /// <param name="id">记录独立的业务编号。</param>
        /// <param name="position">记录的真实二维坐标。</param>
        /// <param name="missing">缺测时保留身份并断开折线。</param>
        public LineRecord(long id, Vector2 position, bool missing = false)
        {
            // 非有限值也由缺测标志表示，便于在表格中修改并恢复。
            this.id = id;
            this.position = position;
            this.missing = missing || !ChartRuntimeCompatibility.IsFinite(position.x) ||
                !ChartRuntimeCompatibility.IsFinite(position.y);
        }
    }
}
