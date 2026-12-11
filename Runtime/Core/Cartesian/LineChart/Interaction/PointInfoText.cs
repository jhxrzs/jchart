#if ODIN_INSPECTOR
using Sirenix.OdinInspector;
#endif
using TMPro;
using UnityEngine;

namespace JChart
{
    /// <summary>
    ///  点信息文本组件，用于显示鼠标悬浮时的点信息
    /// </summary>
    public class PointInfoText : MonoBehaviour, IMouseHoverSample
    {
        /// <summary>
        ///  点信息文本组件，用于显示鼠标悬浮时的点信息
        /// </summary>
        [SerializeField] private TextMeshProUGUI pointInfoText;

        /// <summary>
        /// 单位
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("单位")]
#endif
        public string unit;

        /// <summary>
        ///  格式
        /// </summary>
        [SerializeField]
#if ODIN_INSPECTOR
        [LabelText("格式")]
#endif
        private string format = "0.##";

        /// <summary>
        ///  显示或隐藏悬停时的数值标签。
        /// </summary>
        /// <param name="newHoverState">存在可显示的取样点时为 true。</param>
        public void OnHoverStateChanged(bool newHoverState)
        {
            if (pointInfoText != null)
            {
                pointInfoText.gameObject.SetActive(newHoverState);
            }
        }

        /// <summary>将取样点的 Y 值格式化到标签中。</summary>
        /// <param name="sample">当前可见折线上的取样点。</param>
        public void OnSample(LineVertexInfo sample)
        {
            if (!Application.isPlaying) return;

            // 如果点信息文本未设置，直接返回
            if (pointInfoText == null) return;

            // 设置点信息文本内容
            var value = sample.OriginPoint.y.ToString(format);
            pointInfoText.text = string.IsNullOrEmpty(unit) ? value : value + " " + unit;
        }

        /// <summary>绑定预制体里的数值标签。</summary>
        private void OnValidate()
        {
            // 确保点信息文本组件在编辑器中可见
            if (pointInfoText == null)
                pointInfoText = GetComponentInChildren<TextMeshProUGUI>(true);
        }
    }
}
