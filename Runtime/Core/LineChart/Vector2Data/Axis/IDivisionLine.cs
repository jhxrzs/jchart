namespace JH
{
    /// <summary>
    ///  分割线接口
    /// </summary>
    public interface IDivisionLine 
    {
        /// <summary>
        ///  是否展示分割线
        /// </summary>
        public bool ShowLine { get; set; }

        /// <summary>
        ///  是否展示分割线标签
        /// </summary>
        public bool ShowLabel { get; set; }

        /// <summary>
        ///  分割线对应的数据
        /// </summary>
        public float Value { get; set; }
    }
}