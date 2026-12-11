using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  竖向分割线Mono
    /// </summary>
    public class EachVerticalDividingLine : BasicDivisionLine
    {
        /// <summary>
        ///  设置分割线的位置，平行于Y轴的分割线
        /// </summary>
        /// <param name="newValue">新的分割线对应的值</param>
        protected override void OnSetValue(float newValue)
        {
            //设置分割线位置
            SetPosition(newValue);
        }

        /// <summary>
        ///  以本次投影的位置布置竖向分割线。
        /// </summary>
        /// <param name="newValue">分割线对应的 X 轴数据值。</param>
        private void SetPosition(float newValue)
        {
            // 使用同一份投影取得数据点的局部 X 坐标。
            var rect = GetComponent<RectTransform>();
            var position = BoundaryHandler.CaptureProjection().GetOsPositionByOriginPoint(new Vector2(newValue, 0f));

            // 使分割线的中心对齐刻度坐标。
            rect.anchoredPosition = new Vector2(position.x - rect.sizeDelta.x / 2f, 0f);
        }

        /// <summary>校验刻度的纵向拉伸布局。</summary>
        protected override void OnValidate()
        {
            base.OnValidate();
            var rect = GetComponent<RectTransform>();
            if (rect)
            {
                rect.anchorMin = new Vector2(0, 0);
                rect.anchorMax = new Vector2(0, 1);
                rect.pivot = new Vector2(0, 0);
                rect.anchoredPosition = new Vector2(0, 0);
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, 0);
            }
        }
    }
}