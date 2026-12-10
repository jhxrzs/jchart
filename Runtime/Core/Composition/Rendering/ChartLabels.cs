using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace JH
{
    /// <summary>在图种自己的图层上复用文字标记。</summary>
    public sealed class ChartLabels
    {
        /// <summary>由持有图层负责创建和销毁的文字对象。</summary>
        private readonly Transform _parent;

        /// <summary>提供系列文字所需的图表字体。</summary>
        private readonly PlotChart _chart;

        /// <summary>可以被不同绘制状态重用的文字组件。</summary>
        private readonly List<TextMeshProUGUI> _items = new List<TextMeshProUGUI>();

        /// <summary>当前绘制提交中的标签数量。</summary>
        private int _count;

        /// <summary>为一个图层建立可复用的文字集合。</summary>
        /// <param name="parent">由图表管理的图层根。</param>
        internal ChartLabels(Transform parent)
        {
            // 文字跟随原图层的显示、隐藏及销毁状态。
            _parent = parent;
            _chart = parent.GetComponentInParent<PlotChart>();
        }

        /// <summary>开始向当前图层写入该帧的标签。</summary>
        public void Begin()
        {
            // 各个文字对象在实际绘制时逐一复用。
            _count = 0;
        }

        /// <summary>显示一个图层内的标注。</summary>
        /// <param name="value">标签实际显示的文字。</param>
        /// <param name="center">文字布局的局部中心。</param>
        /// <param name="size">标签字体大小。</param>
        /// <param name="color">标签颜色。</param>
        /// <param name="width">标签可使用的局部宽度。</param>
        public void Add(string value, Vector2 center, float size, Color32 color, float width = 96f)
        {
            // 空标签不占用池中的空间。
            if (string.IsNullOrEmpty(value)) return;
            if (_count == _items.Count) _items.Add(Create());
            var label = _items[_count++];

            // 仅当文本变化时重建文字内容，位置随当前布局计算。
            if (_chart && _chart.LabelFont && label.font != _chart.LabelFont) label.font = _chart.LabelFont;
            if (label.text != value)
            {
                // 在 Hierarchy 中用当前文本标出这项原生标签。
                label.text = value;
                label.gameObject.name = $"标签 {value}";
            }
            if (label.fontSize != size) label.fontSize = size;
            if (!((Color32)label.color).Equals(color)) label.color = color;
            var rect = label.rectTransform;
            rect.anchoredPosition = center;
            rect.sizeDelta = new Vector2(width, size * 1.45f);
            label.gameObject.SetActive(true);
        }

        /// <summary>回收当前画面未使用的文字。</summary>
        public void Commit()
        {
            // 多余的节点继续由同一图层保存，后续变化可以直接启用。
            for (int index = _count; index < _items.Count; index++) _items[index].gameObject.SetActive(false);
        }

        /// <summary>创建一个相对于图层原点定位的文字节点。</summary>
        /// <returns>初始化完毕的文字组件。</returns>
        private TextMeshProUGUI Create()
        {
            // 各图种都可以用自己的局部坐标放置文本。
            var host = new GameObject("标签", typeof(RectTransform));
            var rect = (RectTransform)host.transform;
            rect.SetParent(_parent, false);
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.one * 0.5f;

            // 标注不拦截同一图层的点击。
            var label = host.AddComponent<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }
    }
}
