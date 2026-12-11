using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  横向分割线Mono
    /// </summary>
    public class EachHorizontalDividingLine : BasicDivisionLine
    {
        /// <summary>
        ///  设置分割线的位置，平行于X轴的分割线
        /// </summary>
        /// <param name="newValue">新的分割线对应的值</param>
        protected override void OnSetValue(float newValue)
        {
            //设置分割线位置
            SetPosition(newValue);
        }

        /// <summary>
        ///  以本次投影的位置布置水平分割线。
        /// </summary>
        /// <param name="newValue">分割线对应的 Y 轴数据值。</param>
        private void SetPosition(float newValue)
        {
            // 使用同一份投影取得数据点的局部 Y 坐标。
            var rect = GetComponent<RectTransform>();
            var position = BoundaryHandler.CaptureProjection().GetOsPositionByOriginPoint(new Vector2(0f, newValue));

            // 使分割线的中心对齐刻度坐标。
            rect.anchoredPosition = new Vector2(0f, position.y - rect.sizeDelta.y / 2f);
        }

        /// <summary>校验刻度的横向拉伸布局。</summary>
        protected override void OnValidate()
        {
            base.OnValidate(); 
            var rect = GetComponent<RectTransform>();
            if (rect)
            {
                rect.anchorMin = new Vector2(0, 0);
                rect.anchorMax = new Vector2(1, 0);
                rect.pivot = new Vector2(0.5f, 0);
                rect.sizeDelta = new Vector2(0, rect.sizeDelta.y);
            }
        }
    }
}