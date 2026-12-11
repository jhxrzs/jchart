using System;
using System.Linq;
#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using UnityEngine;
using UnityEngine.UI;

namespace JChart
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

        /// <summary>
        ///  记录悬停控制器是否已经发出第一个可见状态。
        /// </summary>
        private bool _hasHoverState;

        /// <summary>
        ///  兼容初始状态仍将竖线设为可见的旧图表。
        /// </summary>
        private void Awake()
        {
            // 悬停竖线和分割线使用同一套相机旁路规则。
            if (verticalLine) ChartGridAntialiasing.Attach(verticalLine.GetComponent<Image>());

            // 首次悬停激活预制体的竖线时，保留控制器刚发出的状态。
            if (!_hasHoverState && verticalLine) verticalLine.gameObject.SetActive(false);
        }

        /// <summary>
        ///  当鼠标悬浮状态改变时同步竖线和交点的可见性。
        /// </summary>
        /// <param name="newHoverState">鼠标是否命中了可见折线。</param>
        public void OnHoverStateChanged(bool newHoverState)
        {
            // 激活竖线可能会同步触发 Awake，先标记状态已经由控制器接管。
            _hasHoverState = true;
            if (verticalLine) verticalLine.gameObject.SetActive(newHoverState);
        }

        /// <summary>
        ///  将悬停竖线移到取样点的横坐标。
        /// </summary>
        /// <param name="sample">当前可见折线上的取样点。</param>
        public void OnSample(LineVertexInfo sample)
        {
            if (!verticalLine) return;

            var container = parent ? parent : verticalLine.parent;
            var worldPoint = sample.BoundaryHandler.GetWorldPosition(sample.OSPosition);
            var position = verticalLine.localPosition;
            position.x = container.InverseTransformPoint(worldPoint).x;
            verticalLine.localPosition = position;
        }

        /// <summary>
        ///  在编辑器中保持悬停竖线的引用与锚点正确。
        /// </summary>
        private void OnValidate()
        {
            // 找到预制体中初始禁用的竖线并保留引用。
            var rectChildren = GetComponentsInChildren<RectTransform>(true);
            verticalLine = rectChildren.FirstOrDefault(i => i.name == "竖线");

            var rectTransform = verticalLine?.GetComponent<RectTransform>();
            if (rectTransform)
            {
                rectTransform.anchorMin = Vector2.zero;
                rectTransform.anchorMax = new Vector2(0, 1);
                // 让竖线绕采样位置对称展开，交点仍位于竖线中心。
                rectTransform.pivot = new Vector2(0.5f, 0f);
                rectTransform.sizeDelta = new Vector2(rectTransform.sizeDelta.x, 0);
                rectTransform.anchoredPosition = new Vector2(0, 0);

                parent = rectTransform.parent as RectTransform;
            }
        }
    }
}
