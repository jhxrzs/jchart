#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using System;
using System.Linq;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  竖线和曲线的交点类
    /// </summary>
    public class IntersectionPoint : MonoBehaviour, IMouseHoverSample
    {
        /// <summary>
        ///  交点
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("交点")]
#endif
        private RectTransform intersectionPoint;

        /// <summary>
        ///  显示或隐藏折线上的悬停交点。
        /// </summary>
        /// <param name="newHoverState">存在可显示的取样点时为 true。</param>
        public void OnHoverStateChanged(bool newHoverState)
        {
            if (intersectionPoint) intersectionPoint.gameObject.SetActive(newHoverState);
        }

        /// <summary>
        ///  鼠标悬浮时，每帧采样数据调用
        /// </summary>
        /// <param name="sample">从当前可见折线插值得到的取样点。</param>
        public void OnSample(LineVertexInfo sample)
        {
            if (intersectionPoint == null) return;
            
            // 使用可见曲线快照的局部 Y 坐标，即使新一批数据已经进入。
            var height = sample.OSPosition.y;
            intersectionPoint.anchoredPosition = new Vector2(0, height - intersectionPoint.sizeDelta.y / 2);
        }

        /// <summary>从预制体子对象中绑定悬停交点。</summary>
        private void OnValidate()
        {
            var rectChildren = GetComponentsInChildren<RectTransform>(true);
            intersectionPoint = rectChildren.FirstOrDefault(i => i.name == "交点");

            var rectTransform = intersectionPoint?.GetComponent<RectTransform>();
            if (rectTransform)
            {
                rectTransform.anchorMin = new Vector2(0.5f, 0);
                rectTransform.anchorMax = new Vector2(0.5f, 0);
                rectTransform.pivot = new Vector2(0.5f, 0);
                rectTransform.anchoredPosition = new Vector2(0, 0);
            }
        }
    }
}
