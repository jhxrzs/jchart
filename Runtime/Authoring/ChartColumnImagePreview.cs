#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>为使用原生 Image 的柱形编辑对象安排实际的绘制区域。</summary>
    internal sealed class ChartColumnImagePreview
    {
        /// <summary>图表用来把柱形左下角坐标转换为场景位置的矩形。</summary>
        private readonly RectTransform _plot;

        /// <summary>保存外观并实际绘制对应柱形的原生组件。</summary>
        private readonly IReadOnlyDictionary<ChartElementKey, Image> _images;

        /// <summary>这轮布局已经投影到可见范围的柱形。</summary>
        private readonly HashSet<ChartElementKey> _positioned = new HashSet<ChartElementKey>();

        /// <summary>将一组柱形图像绑定到当前图表的投影。</summary>
        /// <param name="plot">使用左下角作为绘图原点的图表矩形。</param>
        /// <param name="images">由编辑树持有、按图元身份查找的图像组件。</param>
        internal ChartColumnImagePreview(RectTransform plot, IReadOnlyDictionary<ChartElementKey, Image> images)
        {
            // 每个编辑图表独立维护本次可见的原生组件。
            _plot = plot;
            _images = images;
        }

        /// <summary>重新统计下一次完整布局仍在绘图区内的柱形。</summary>
        internal void BeginFrame()
        {
            // 保留现有尺寸，只有投影结果改变时才通知 uGUI 更新。
            _positioned.Clear();
        }

        /// <summary>将一个已裁剪的矩形交给对应的原生图像。</summary>
        /// <param name="key">当前柱形的系列和业务记录标识。</param>
        /// <param name="bounds">柱形在绘图区内实际占用的区域。</param>
        /// <returns>已经由编辑对象接管该柱形时返回 true。</returns>
        internal bool TryPresent(ChartElementKey key, Rect bounds)
        {
            // 未专门配置 Image 的柱形继续由系列直接写入网格。
            if (!_images.TryGetValue(key, out var image) || !image) return false;
            _positioned.Add(key);

            // 柱形几何使用图表左下角坐标，原生矩形的中心跟随实际裁剪结果。
            var rect = image.rectTransform;
            var center = _plot.TransformPoint(bounds.center + _plot.rect.min);
            if (rect.pivot != new Vector2(0.5f, 0.5f)) rect.pivot = new Vector2(0.5f, 0.5f);
            if (rect.sizeDelta != bounds.size) rect.sizeDelta = bounds.size;
            if (rect.position != center || rect.rotation != _plot.rotation)
                rect.SetPositionAndRotation(center, _plot.rotation);
            return true;
        }

        /// <summary>清除本轮已经离开视图的原生图形区域。</summary>
        internal void EndFrame()
        {
            // 用空尺寸移除过期几何，组件的原生启用状态仍由用户保存。
            foreach (var pair in _images)
                if (!_positioned.Contains(pair.Key) && pair.Value) Collapse(pair.Value);
        }

        /// <summary>释放当前图表关联的原生预览区域。</summary>
        internal void Clear()
        {
            // 图表关闭、切换场景或进入 Play 时移除本轮预览占用。
            _positioned.Clear();
            EndFrame();
        }

        /// <summary>清除图元当前绘制尺寸并保留源组件自己的序列化设置。</summary>
        /// <param name="image">已不在当前投影范围的图像组件。</param>
        private static void Collapse(Image image)
        {
            // 已经隐藏的图形无需再次向 Canvas 登记重建。
            var rect = image.rectTransform;
            if (rect.sizeDelta != Vector2.zero) rect.sizeDelta = Vector2.zero;
        }
    }
}
#endif
