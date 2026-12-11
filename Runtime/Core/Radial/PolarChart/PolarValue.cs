namespace JChart
{
    /// <summary>极坐标图中一条方向与距离记录。</summary>
    public readonly struct PolarValue
    {
        /// <summary>正上方为零、顺时针为正的角度。</summary>
        public float Angle { get; }

        /// <summary>需要显示的径向原值。</summary>
        public float Radius { get; }

        /// <summary>可选业务标识。</summary>
        public long? RecordId { get; }

        /// <summary>命中时显示的记录名称。</summary>
        public string Label { get; }

        /// <summary>创建一个具有独立方向和距离的观察记录。</summary>
        /// <param name="angle">以图形正上方为零的方向角。</param>
        /// <param name="radius">原始径向数值。</param>
        /// <param name="recordId">业务记录的可选稳定身份。</param>
        /// <param name="label">提示文字使用的记录名称。</param>
        public PolarValue(float angle, float radius, long? recordId = null, string label = null)
        {
            // 方向和径向距离分别映射到可见图形。
            Angle = angle;
            Radius = radius;
            RecordId = recordId;
            Label = label;
        }
    }
}
