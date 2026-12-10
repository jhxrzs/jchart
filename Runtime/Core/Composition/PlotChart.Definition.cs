using System;
using System.Collections.Generic;
using UnityEngine;

namespace JH
{
    /// <summary>在图表上安装和替换由定义创建的坐标轴与系列。</summary>
    public sealed partial class PlotChart
    {
        /// <summary>图表首次启用时可选的编译配置。</summary>
        [SerializeField] private ChartDefinition definition;

        /// <summary>当前由配置创建的坐标轴。</summary>
        private List<ChartAxis> _definitionAxes;

        /// <summary>当前由配置创建的系列。</summary>
        private List<ChartSeries> _definitionSeries;

        /// <summary>当前启用周期是否已应用一次配置。</summary>
        private bool _definitionApplied;

#if UNITY_EDITOR
        /// <summary>在编辑模式中由原生 Image 绘制的柱形布局。</summary>
        private ChartColumnImagePreview _columnImagePreview;

        /// <summary>安装这张图表需要使用真实 Image 绘制的编辑柱形。</summary>
        /// <param name="images">按柱形图元身份关联的编辑组件，空值用于释放。</param>
        public void SetAuthoringColumnImages(IReadOnlyDictionary<ChartElementKey, UnityEngine.UI.Image> images)
        {
            // 先清理旧的布局结果，再从下一次投影中获取每个原生组件的位置。
            _columnImagePreview?.Clear();
            _columnImagePreview = images != null && images.Count != 0
                ? new ChartColumnImagePreview((RectTransform)transform, images)
                : null;
        }

        /// <summary>尝试使用已经关联的原生绘制组件呈现一个柱形。</summary>
        /// <param name="key">图元对应的业务记录和绘图用途。</param>
        /// <param name="bounds">柱形经过坐标轴剪裁的区域。</param>
        /// <returns>该柱形已由图像组件呈现时返回 true。</returns>
        internal bool TryPresentColumnImage(ChartElementKey key, Rect bounds)
        {
            // 普通系列和正式 Play 模式继续使用现有的批量绘制。
            return _columnImagePreview != null && !Application.IsPlaying(gameObject) &&
                _columnImagePreview.TryPresent(key, bounds);
        }

        /// <summary>报告已投影到预览图表的图元身份和局部边界。</summary>
        public event Action<ChartElementKey, Rect> ElementPresented;

        /// <summary>移除编辑预览的内容，让下次进入 Play 时重新加载编译配置。</summary>
        public void ClearAuthoringPreview()
        {
            // 预览退出时先卸载原生图像，再移除这一份定义创建的轴和系列。
            SetAuthoringColumnImages(null);
            ApplyDefinition(null);
            _definitionApplied = false;
        }

        /// <summary>当前是否正在记录供编辑器显示的图元。</summary>
        internal bool HasElementObserver => ElementPresented != null;

        /// <summary>将一次具体的几何边界报告给最近的编辑器预览。</summary>
        /// <param name="key">可从场景内查找的图元身份。</param>
        /// <param name="bounds">当前几何在图表局部坐标系中的边界。</param>
        internal void ReportElement(ChartElementKey key, Rect bounds)
        {
            // 订阅方可以合并同一图元分次绘制的边界。
            ElementPresented?.Invoke(key, bounds);
        }
#endif

        /// <summary>图表首次启用时可选的编译配置。</summary>
        public ChartDefinition Definition => definition;

        /// <summary>替换由上一次定义创建的轴和系列。</summary>
        /// <param name="configuration">需要安装的配置，传入空值时移除配置所管理的内容。</param>
        public void ApplyDefinition(ChartDefinition configuration)
        {
            // 在触碰绘图区前构建并校验一整份替换内容。
            EnsureStructureWritable();
            var available = new Dictionary<string, ChartAxis>(_axes, StringComparer.Ordinal);
            if (_definitionAxes != null)
            {
                // 程序独立注册的同名轴保持原有归属。
                foreach (var axis in _definitionAxes)
                    if (available.TryGetValue(axis.Id, out var registered) && registered == axis) available.Remove(axis.Id);
            }

            // 处理显式清空配置的调用，用户自己注册的内容继续留在图表。
            List<ChartAxis> axes = null;
            List<ChartSeries> series = null;
            if (configuration) configuration.CreateContents(available, out axes, out series);

            // 系列和轴分别使用自己的身份空间。
            if (series != null)
            {
                // 只允许替换由上一份定义创建的系列。
                foreach (var item in series)
                {
                    // 用户已经移除并替换的系列按程序独立注册处理。
                    if (_seriesById.TryGetValue(item.Id, out var registered) &&
                        (_definitionSeries == null || !_definitionSeries.Contains(registered)))
                        throw new InvalidOperationException($"系列 {item.Id} 已由代码注册。");
                }
            }

            // 新系列全部创建好图层后才替换原有定义。
            _changingStructure = true;
            try
            {
                // 修改注册表期间不允许回调交叉安装其他系列。
                AttachDefinitionSeries(series);
                RemoveDefinitionMembers();

                // 注册验证过的轴，并为每根轴绑定当前图表的刷新回调。
                if (axes != null)
                {
                    // 先安装坐标轴，再公开依赖这些轴的系列。
                    foreach (var axis in axes)
                    {
                        // 按定义中指定的身份发布这一根轴。
                        axis.Attach(RequestPlotRefresh);
                        _axes.Add(axis.Id, axis);
                    }
                }

                // 以定义的绘制顺序发布已经创建完成的系列。
                if (series != null)
                {
                    // 保持与逐个注册系列相同的查找方式。
                    foreach (var item in series)
                    {
                        // 公开次序和身份一起更新。
                        _series.Add(item);
                        _seriesById.Add(item.Id, item);
                    }
                }

                // 保存归属，以便再次应用时只替换这份定义创建的内容。
                _definitionAxes = axes;
                _definitionSeries = series;
                _definitionApplied = true;
            }
            finally
            {
                // 恢复外部注册入口，再请求重新布局。
                _changingStructure = false;
            }
            RequestPlotRefresh();
        }

        /// <summary>为新定义预先创建图层，失败时释放本次创建的图层。</summary>
        /// <param name="series">新定义生成的系列，可能为空。</param>
        private void AttachDefinitionSeries(List<ChartSeries> series)
        {
            // 清空已有配置时无需准备任何新图层。
            if (series == null) return;
            int attached = 0;
            try
            {
                // 保持旧定义可用，直到此处的所有新图层均已就绪。
                for (; attached < series.Count; attached++) series[attached].Attach(this);
            }
            catch
            {
                // 只释放本轮已经完成安装的系列。
                while (attached > 0) series[--attached].Detach();
                throw;
            }
        }

        /// <summary>从当前图表移除仍属于上一份定义的内容。</summary>
        private void RemoveDefinitionMembers()
        {
            // 用户通过公共 API 移除的实例无需再次释放。
            if (_definitionSeries != null)
            {
                // 切换配置时保留全部编程式系列。
                foreach (var item in _definitionSeries)
                {
                    // 身份相同但实例不同的系列有自己的归属。
                    if (!_seriesById.TryGetValue(item.Id, out var registered) || registered != item) continue;
                    _seriesById.Remove(item.Id);
                    _series.Remove(item);
                    item.Detach();
                }
            }

            // 解除坐标轴的回调，保留编程式注册的轴。
            if (_definitionAxes == null) return;
            foreach (var axis in _definitionAxes)
            {
                // 只有原先定义创建的轴才会被移除。
                if (!_axes.TryGetValue(axis.Id, out var registered) || registered != axis) continue;
                _axes.Remove(axis.Id);
                axis.Detach();
            }
        }
    }
}
