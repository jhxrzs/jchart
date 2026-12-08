using System;
using System.Linq;
#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  折线图鼠标悬浮时，显示采样竖线，未悬浮时，不显示采样竖线的类
    /// </summary>
    public class LineActive : MonoBehaviour, IMouseHoverSample
    {
        /// <summary>
        ///  竖线
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("竖线")]
#endif
        private RectTransform verticalLine;

        /// <summary>
        ///  父级RectTransform，用于计算竖线位置
        /// </summary>
        [SerializeField] private RectTransform parent;

        private void Awake()
        {
            // 确保竖线和交点在初始状态下不可见
            if (verticalLine) verticalLine.gameObject.SetActive(false);
        }

        /// <summary>
        ///  当鼠标悬浮状态改变时调用
        /// </summary>
        public void OnHoverStateChanged(bool newHoverState)
        {
            if (verticalLine) verticalLine.gameObject.SetActive(newHoverState);
        }

        /// <summary>
        ///  悬浮时，每帧采样数据调用
        /// </summary>
        public void OnSample(LineVertexInfo sample)
        {
            if (!verticalLine) return;

            var container = parent ? parent : verticalLine.parent;
            var worldPoint = sample.BoundaryHandler.GetWorldPosition(sample.OSPosition);
            var position = verticalLine.localPosition;
            position.x = container.InverseTransformPoint(worldPoint).x;
            verticalLine.localPosition = position;
        }

        private void OnValidate()
        {
            var rectChildren = GetComponentsInChildren<RectTransform>(true);
            verticalLine = rectChildren.FirstOrDefault(i => i.name == "竖线");

            var rectTransform = verticalLine?.GetComponent<RectTransform>();
            if (rectTransform)
            {
                rectTransform.anchorMin = Vector2.zero;
                rectTransform.anchorMax = new Vector2(0, 1);
                rectTransform.pivot = new Vector2(0, 0f);
                rectTransform.sizeDelta = new Vector2(rectTransform.sizeDelta.x, 0);
                rectTransform.anchoredPosition = new Vector2(0, 0);

                parent = rectTransform.parent as RectTransform;
            }
        }
    }
}
