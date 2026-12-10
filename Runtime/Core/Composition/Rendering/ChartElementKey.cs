using System;
using UnityEngine;

namespace JH
{
    /// <summary>在一张图表中通过业务记录定位一个图元。</summary>
    [Serializable]
    public struct ChartElementKey : IEquatable<ChartElementKey>
    {
        /// <summary>拥有图元的系列标识。</summary>
        [SerializeField] private string seriesId;

        /// <summary>绘制此图元的记录标识。</summary>
        [SerializeField] private long recordId;

        /// <summary>线段等图元需要的另一条记录标识。</summary>
        [SerializeField] private long otherRecordId;

        /// <summary>记录在绘图中承担的用途。</summary>
        [SerializeField] private ChartElementRole role;

        /// <summary>相同用途下从零开始的重复序号。</summary>
        [SerializeField] private int ordinal;

        /// <summary>同一记录因绘制顺序或容量被分开的面片序号。</summary>
        [SerializeField] private int part;

        /// <summary>拥有图元的系列标识。</summary>
        public string SeriesId => seriesId;

        /// <summary>绘制此图元的记录标识。</summary>
        public long RecordId => recordId;

        /// <summary>线段等图元需要的另一条记录标识。</summary>
        public long OtherRecordId => otherRecordId;

        /// <summary>记录在绘图中承担的用途。</summary>
        public ChartElementRole Role => role;

        /// <summary>相同用途下从零开始的重复序号。</summary>
        public int Ordinal => ordinal;

        /// <summary>同一图元按绘制顺序出现的面片序号。</summary>
        public int Part => part;

        /// <summary>此身份是否对应坐标轴的轴线、网格、刻度或刻度文字。</summary>
        public bool IsAxisElement => role == ChartElementRole.Axis || role == ChartElementRole.Grid ||
            role == ChartElementRole.Tick || role == ChartElementRole.AxisLabel;

        /// <summary>定位指定系列的一个图元。</summary>
        /// <param name="seriesId">拥有图元的系列标识。</param>
        /// <param name="recordId">绘制此图元的记录标识。</param>
        /// <param name="role">记录在绘图中承担的用途。</param>
        /// <param name="ordinal">相同用途下的重复序号。</param>
        /// <param name="otherRecordId">线段等图元需要的另一条记录标识。</param>
        public ChartElementKey(string seriesId, long recordId, ChartElementRole role, int ordinal = 0,
            long otherRecordId = 0)
        {
            // 记录业务身份与绘图用途，方便在排序后找到相同图元。
            this.seriesId = seriesId;
            this.recordId = recordId;
            this.role = role;
            this.ordinal = ordinal;
            this.otherRecordId = otherRecordId;
            part = 0;
        }

        /// <summary>从原有业务身份派生一个独立绘制面片的身份。</summary>
        /// <param name="index">当前图元的面片序号。</param>
        /// <returns>保留原始记录并带有所指定面片号的图元身份。</returns>
        internal ChartElementKey WithPart(int index)
        {
            // 拆分绘制不改变这个图元对应的原始业务记录。
            var key = this;
            key.part = index;
            return key;
        }

        /// <summary>判断两个身份是否指向同一张图表内的同一个图元。</summary>
        /// <param name="other">需要比较的图元身份。</param>
        /// <returns>系列、记录、用途和序号相同即返回 true。</returns>
        public bool Equals(ChartElementKey other)
        {
            // 将两个记录标识分别比较，保留线段的起止顺序。
            return seriesId == other.seriesId && recordId == other.recordId &&
                otherRecordId == other.otherRecordId && role == other.role && ordinal == other.ordinal && part == other.part;
        }

        /// <summary>比较放入通用集合的图元身份。</summary>
        /// <param name="obj">需要比较的对象。</param>
        /// <returns>对象代表同一个图元时返回 true。</returns>
        public override bool Equals(object obj)
        {
            // 先核对类型，再沿用图元身份比较。
            return obj is ChartElementKey other && Equals(other);
        }

        /// <summary>计算可在图层内查找的身份散列值。</summary>
        /// <returns>系列、记录与图形用途共同形成的散列值。</returns>
        public override int GetHashCode()
        {
            // 采用与 Unity 2019 兼容的散列组合并允许整数回绕。
            unchecked
            {
                // 按身份中的字段顺序加入散列。
                int hash = seriesId == null ? 0 : StringComparer.Ordinal.GetHashCode(seriesId);
                hash = hash * 397 ^ recordId.GetHashCode();
                hash = hash * 397 ^ otherRecordId.GetHashCode();
                hash = hash * 397 ^ (int)role;
                hash = hash * 397 ^ ordinal;
                return hash * 397 ^ part;
            }
        }
    }
}
