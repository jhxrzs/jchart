using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>
    ///  将图种提供的二维几何分批提交给 Unity Canvas。
    /// </summary>
    public sealed class ChartGeometryGraphic : MaskableGraphic
    {
        /// <summary>运行时用于重复提交当前批次的网格。</summary>
        private readonly ChartGeometryUpload _upload = new();

        /// <summary>已经提交的几何内容。</summary>
        private ChartGeometry _displayed = new();

        /// <summary>准备中的几何内容。</summary>
        private ChartGeometry _working = new();

        /// <summary>额外批次共用的子 Graphic。</summary>
        private readonly List<ChartGeometryGraphic> _overflow = new();

        /// <summary>子 Graphic 的所属图形。</summary>
        private ChartGeometryGraphic _source;

        /// <summary>此 Graphic 对应的批次位置。</summary>
        private int _batch;

        /// <summary>开始一次图层几何写入。</summary>
        /// <returns>由图层复用的写入缓冲。</returns>
        public ChartGeometry BeginFrame()
        {
            // 等本轮图元完整写入后才替换已有画面。
            _working.Clear();
            return _working;
        }

        /// <summary>发布完整的图层几何。</summary>
        public void CommitFrame()
        {
            // 首批画面由当前 Graphic 提交。
            (_displayed, _working) = (_working, _displayed);
            SetVerticesDirty();

            // 只在超过顶点预算时创建额外绘制组件。
            int required = Mathf.Max(0, _displayed.BatchCount - 1);
            while (_overflow.Count < required) _overflow.Add(CreateOverflow(_overflow.Count + 1));

            // 数据收缩后回收多余批次，后续增长时复用。
            for (int index = 0; index < _overflow.Count; index++)
            {
                // activeSelf 保持和最新提交的批次数量一致。
                var graphic = _overflow[index];
                graphic.gameObject.SetActive(index < required);
                if (index < required) graphic.SetVerticesDirty();
            }
        }

        /// <summary>在 uGUI 重建阶段提交当前图形批次。</summary>
        protected override void UpdateGeometry()
        {
            // 保留编辑器和 Shadow、Outline 等网格效果的 uGUI 原有路径。
            if (!Application.isPlaying || !_upload.CanSubmit(this))
            {
                // 旧路径承担网格特效及编辑器预览。
                base.UpdateGeometry();
                return;
            }

            // 运行时画面直接读取当前提交的几何缓冲。
            var source = _source ? _source : this;
            source._displayed.SubmitBatch(_batch, _upload, canvasRenderer);
        }

        /// <summary>释放图层持有的运行时网格。</summary>
        protected override void OnDestroy()
        {
            // 先解除 Canvas 注册，再释放图形资源。
            base.OnDestroy();
            _upload.Release();
        }

        /// <summary>将当前批次交给 uGUI 生成网格。</summary>
        /// <param name="vertices">由 uGUI 提供的顶点缓冲。</param>
        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            // 追加 Graphic 和主 Graphic 读取同一份已经提交的缓冲。
            var source = _source ? _source : this;
            source._displayed.CopyBatch(_batch, vertices);
        }

        /// <summary>创建能重用相同坐标原点的额外绘制组件。</summary>
        /// <param name="batch">要提交的批次序号。</param>
        /// <returns>对应此批次的子 Graphic。</returns>
        private ChartGeometryGraphic CreateOverflow(int batch)
        {
            // 所有批次使用完全相同的图层尺寸与原点。
            var child = new GameObject("Geometry batch", typeof(RectTransform));
            var rect = (RectTransform)child.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero;
            rect.offsetMin = rect.offsetMax = Vector2.zero;

            // 子批次共用当前几何来源，并交由图表管理拾取。
            var graphic = child.AddComponent<ChartGeometryGraphic>();
            graphic._source = this;
            graphic._batch = batch;
            graphic.raycastTarget = false;
            return graphic;
        }
    }
}
