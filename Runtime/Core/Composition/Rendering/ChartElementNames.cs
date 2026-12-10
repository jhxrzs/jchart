namespace JH
{
    /// <summary>为 Hierarchy 中直接绘制图元的对象提供可读名称。</summary>
    public static class ChartElementNames
    {
        /// <summary>根据业务记录与几何用途生成图元对象名。</summary>
        /// <param name="element">需要在 Hierarchy 中展示的图元身份。</param>
        /// <returns>包含记录或对应面片次序的名称。</returns>
        public static string Format(ChartElementKey element)
        {
            // 图符和线段明确显示所对应的记录及形状。
            string label = Describe(element.Role);
            string name;
            if (element.Role == ChartElementRole.Symbol)
                name = $"{label} {element.RecordId} · {element.Ordinal + 1}";
            else if (element.OtherRecordId != 0)
                name = $"{label} {element.RecordId} → {element.OtherRecordId}";
            else
                name = element.Ordinal == 0 ? $"{label} {element.RecordId}" :
                    $"{label} {element.RecordId} · {element.Ordinal + 1}";

            // 不连续的重复面片可以分别定位到真实画面。
            return element.Part > 0 ? $"{name} · 面片 {element.Part + 1}" :
                element.Part < 0 ? $"{label} {-element.Part}" : name;
        }

        /// <summary>为某一种实际绘制用途提供显示名称。</summary>
        /// <param name="role">图元在数据布局中承担的用途。</param>
        /// <returns>可以直接显示在 Hierarchy 或 Inspector 中的名称。</returns>
        public static string Describe(ChartElementRole role)
        {
            // 统一显示同类图元的中文名称。
            switch (role)
            {
                case ChartElementRole.Column: return "柱形";
                case ChartElementRole.Symbol: return "图符";
                case ChartElementRole.Segment: return "线段";
                case ChartElementRole.Area: return "面积";
                case ChartElementRole.Point: return "数据点";
                case ChartElementRole.Sector: return "扇区";
                case ChartElementRole.Cell: return "格子";
                case ChartElementRole.Node: return "节点";
                case ChartElementRole.Link: return "连线";
                case ChartElementRole.Interval: return "区段";
                case ChartElementRole.SpatialItem: return "空间图元";
                case ChartElementRole.Indicator: return "指示图形";
                case ChartElementRole.Track: return "底图";
                case ChartElementRole.Axis: return "轴线";
                case ChartElementRole.Grid: return "参考线";
                case ChartElementRole.Tick: return "刻度";
                case ChartElementRole.Label: return "标签";
                case ChartElementRole.AxisLabel: return "刻度文字";
                default: return "辅助图形";
            }
        }
    }
}
