using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>把系列的投影结果交给对应的原生绘制对象。</summary>
    internal sealed class ChartElementPresenter
    {
        /// <summary>为元素提供绘图区和编辑预览入口的图表。</summary>
        private readonly PlotChart _chart;

        /// <summary>系列的默认绘制组件及其所在图层。</summary>
        private readonly ChartGeometryGraphic _layer;

        /// <summary>提供数据图元自定义外观的所属系列，坐标轴层为空。</summary>
        private readonly ChartSeries _series;

        /// <summary>统一容纳运行时元素并把它们置于系列文字下方的矩形。</summary>
        private RectTransform _parent;

        /// <summary>按业务身份复用的实际绘制对象。</summary>
        private readonly Dictionary<ChartElementKey, View> _views = new Dictionary<ChartElementKey, View>();

        /// <summary>同一图元需要分成多个连续区域时的面片计数。</summary>
        private readonly Dictionary<ChartElementKey, int> _occurrences = new Dictionary<ChartElementKey, int>();

        /// <summary>本轮在各父对象之下刚刚放好的最后一个图元。</summary>
        private readonly Dictionary<Transform, Transform> _previousSiblings = new Dictionary<Transform, Transform>();

        /// <summary>在遍历图元以后释放不再显示的身份。</summary>
        private readonly List<ChartElementKey> _retired = new List<ChartElementKey>();

        /// <summary>图表重绘时用于区分新旧图元的提交序号。</summary>
        private int _frame;

        /// <summary>创建某一系列或坐标轴的图元呈现器。</summary>
        /// <param name="chart">正在管理这个绘图区的图表。</param>
        /// <param name="layer">贯穿系列提交过程的原绘制组件。</param>
        /// <param name="series">提供样式的系列，坐标轴没有系列。</param>
        internal ChartElementPresenter(PlotChart chart, ChartGeometryGraphic layer, ChartSeries series)
        {
            // 借用系列原图层的尺寸、生命周期和默认材质。
            _chart = chart;
            _layer = layer;
            _series = series;
        }

        /// <summary>利用刚提交的布局显示每个真实的 Image 或自定义图元组件。</summary>
        /// <param name="geometry">本轮已完成的投影几何。</param>
        internal void Present(ChartGeometry geometry)
        {
            // 现实的遮挡顺序只由这次投影生成的顺序决定。
            _frame++;
            _occurrences.Clear();
            _previousSiblings.Clear();
            var plot = _layer.rectTransform;
            long decoration = 0;
            for (int index = 0; index < geometry.BatchCount; index++)
            {
                // 拆开的网格部分仍关联原始记录，但各自有可选中、可着色的组件。
                geometry.GetViewLayout(index, out var identity, out var bounds, out var color, out bool usesImage);
                var key = identity ?? new ChartElementKey(_series?.Id ?? string.Empty, ++decoration, ChartElementRole.Decoration);
                if (_occurrences.TryGetValue(key, out int occurrence))
                {
                    // 仅在同一投影内的同名面片真正重复时分配后缀。
                    _occurrences[key] = ++occurrence;
                    key = key.WithPart(occurrence);
                }
                else _occurrences.Add(key, 0);

                // 数据只更新对象的布局和几何。材质及组件设置留在实际组件上。
                var view = GetView(key, usesImage, color);
                if (view == null) continue;
                view.Frame = _frame;
                view.Bounds = bounds;
                view.Place(plot, geometry, index, color);
                Order(view.Graphic.transform);

#if UNITY_EDITOR
                // 选中及检查工具读取实际绘制对象最后使用的完整边界。
                if (_chart.HasElementObserver) _chart.ReportElement(key, bounds);
#endif
            }

            // 离开视窗的对象停止绘制。作者已有的源对象和显式改过的运行时图元仍可复用。
            foreach (var pair in _views)
            {
                // 默认的实时图元可以随数据淘汰，避免不断积累离开窗口的 GameObject。
                if (pair.Value.Frame == _frame) continue;
                pair.Value.Clear();
                if (!pair.Value.Authored && !pair.Value.WasEdited) _retired.Add(pair.Key);
            }

            // 在字典遍历结束后移除已经销毁的对象。
            foreach (var key in _retired)
            {
                // 批量删除期间先停用，避免 Unity 帧尾销毁前继续参与 Canvas。
                _views[key].Release();
                _views.Remove(key);
            }
            _retired.Clear();
        }

        /// <summary>寻找与本次绘制的身份一致且当前可见的图元。</summary>
        /// <param name="key">需要定位的具体数据图元。</param>
        /// <returns>该元素仍在显示时返回其绘制组件。</returns>
        internal Graphic Find(ChartElementKey key)
        {
            // 忽略裁切掉的图元和已经由用户销毁的对象。
            return _views.TryGetValue(key, out var view) && view.Frame == _frame ? view.Graphic : null;
        }

        /// <summary>判断拾取到的记录是否仍由可见的原生图元显示。</summary>
        /// <param name="hit">原图种的拾取结果。</param>
        /// <param name="point">指针在系列图层内的位置。</param>
        /// <param name="radius">命中的允许距离。</param>
        /// <returns>已知图元隐藏且没有其他可见图元命中时返回 false。</returns>
        internal bool IsHitVisible(ChartHit hit, Vector2 point, float radius)
        {
            // 部分兼容系列和用户自定义系列提供的是没有身份的绘制几何。
            if (!hit.RecordId.HasValue) return true;
            bool found = false;
            long record = hit.RecordId.Value;
            foreach (var pair in _views)
            {
                // 仅检查与当前记录和指针附近对应的绘制对象。
                var key = pair.Key;
                var view = pair.Value;
                if (view.Frame != _frame || !MatchesRecord(key, hit.Source, record)) continue;
                var bounds = view.Bounds;
                bounds.min -= Vector2.one * radius;
                bounds.max += Vector2.one * radius;
                if (!bounds.Contains(point)) continue;
                found = true;

                // Graphic 和其 GameObject 的启用状态直接来自用户正在操作的对象。
                if (view.Graphic && view.Graphic.isActiveAndEnabled) return true;
            }

            // 一些拾取器允许查询未独立绘制的标签或曲线端点。
            return !found;
        }

        /// <summary>根据图元用途和数据记录匹配拾取候选对象。</summary>
        /// <param name="key">当前图元的实际绘制身份。</param>
        /// <param name="source">拾取来自数据点、节点或连线。</param>
        /// <param name="record">当前需要检查的数据记录 ID。</param>
        /// <returns>该图元可能直接表示当前目标时返回 true。</returns>
        private static bool MatchesRecord(ChartElementKey key, ChartHitSource source, long record)
        {
            // 辅助几何使用自己的编号，不能被误认为数据点。
            if (key.Role == ChartElementRole.Decoration) return false;
            if (source == ChartHitSource.Node && key.Role != ChartElementRole.Node ||
                source == ChartHitSource.Link && key.Role != ChartElementRole.Link) return false;

            // 线段可以关联两个业务记录，正常拾取命中的是其中一端。
            return key.RecordId == record || (key.OtherRecordId != 0 && key.OtherRecordId == record);
        }

        /// <summary>移除当前呈现器的全部画面并释放它创建的对象。</summary>
        internal void Release()
        {
            // 编辑源由场景或预制体拥有，关掉几何即可等待下一次预览绑定。
            foreach (var view in _views.Values) view.Release();
            _views.Clear();
        }

        /// <summary>取得可直接绘制布局结果的原生图形。</summary>
        /// <param name="key">要绘制的图元身份。</param>
        /// <param name="usesImage">图种使用标准矩形 Image 绘制此对象。</param>
        /// <param name="color">布局给普通矩形计算的默认颜色。</param>
        /// <returns>当前图元的独立 Canvas 绘制对象。</returns>
        private View GetView(ChartElementKey key, bool usesImage, Color32 color)
        {
            // 缓存组件自身，刷新不会覆盖用户已经在该组件上做的调整。
            if (_views.TryGetValue(key, out var view) && view.Graphic) return view;
#if UNITY_EDITOR
            // 有编辑源时直接让那个对象绘制。它的材质、特效、Unity 选中和撤销都留在原处。
            var source = _chart.ResolveAuthoringGraphic(key, usesImage, color);
            if (source)
            {
                // 作者组件已经持有自己的原生设置，仅补充本帧投影。
                return _views[key] = new View(source, true, color);
            }
#endif

            // 程序新增的数据或 Player 中的元素同样由真实的可操作对象绘制。
            var host = new GameObject(ChartElementNames.Format(key), typeof(RectTransform));
            host.hideFlags = _layer.gameObject.hideFlags;
            host.transform.SetParent(GetParent(), false);
            MaskableGraphic graphic = usesImage ? (MaskableGraphic)host.AddComponent<Image>() : host.AddComponent<ChartElementGraphic>();
            host.AddComponent<ChartElementView>().Bind(key, graphic);

            // 取精确面片的已编译外观，普通动态数据接着使用系列自己的缺省值。
            var appearance = _series == null ? _chart.ReadAxisElementAppearance(key) : _series.ReadElementAppearance(key);
            graphic.raycastTarget = appearance.RaycastTarget;
            graphic.maskable = appearance.Maskable;
            graphic.material = appearance.Material ? appearance.Material : _layer.ElementDefaultMaterial;
            graphic.color = usesImage ? (Color)(appearance.Color ?? color) : appearance.GraphicTint;
            graphic.enabled = !appearance.Hidden;
            if (graphic is Image image) appearance.ApplyImage(image);

            // 记录初始状态，之后只有布局负责重设位置与数据驱动的默认颜色。
            return _views[key] = new View(graphic, false, color, !appearance.Color.HasValue);
        }

        /// <summary>建立容纳运行时绘制对象的原生矩形。</summary>
        /// <returns>新图元插入的系列子对象。</returns>
        private RectTransform GetParent()
        {
            // 整个子层和原绘制层使用完全相同的局部坐标。
            if (_parent) return _parent;
            var host = new GameObject("图元", typeof(RectTransform));
            host.hideFlags = _layer.gameObject.hideFlags;
            _parent = (RectTransform)host.transform;
            _parent.SetParent(_layer.transform, false);
            _parent.SetAsFirstSibling();
            _parent.anchorMin = Vector2.zero;
            _parent.anchorMax = Vector2.one;
            _parent.offsetMin = _parent.offsetMax = Vector2.zero;
            return _parent;
        }

        /// <summary>在同一个父对象下保持透明几何的原始绘制顺序。</summary>
        /// <param name="current">本次投影中的真实绘制对象。</param>
        private void Order(Transform current)
        {
            // 比较的是同一个父对象的相邻画面；未移动时保留已有 Hierarchy 位置。
            var parent = current.parent;
            if (_previousSiblings.TryGetValue(parent, out var previous) &&
                previous.GetSiblingIndex() >= current.GetSiblingIndex()) current.SetAsLastSibling();
            _previousSiblings[parent] = current;
        }

        /// <summary>记录实际绘制一个图元的组件与本轮布局状态。</summary>
        private sealed class View
        {
            /// <summary>承担读取和绘制状态的真实 Unity 组件。</summary>
            internal readonly Graphic Graphic;

            /// <summary>此对象是否由作者保存在图表编辑树内。</summary>
            internal readonly bool Authored;

            /// <summary>图元上一次参与显示的提交序号。</summary>
            internal int Frame;

            /// <summary>用来核对当前可见性的图层局部范围。</summary>
            internal Rect Bounds;

            /// <summary>首次生成后由图元自己使用的材质。</summary>
            private readonly Material _initialMaterial;

            /// <summary>首次生成后由图元自己使用的原生精灵。</summary>
            private readonly Sprite _initialSprite;

            /// <summary>首次生成后这个绘制组件是否启用。</summary>
            private readonly bool _initialEnabled;

            /// <summary>最近一次由数据或默认样式提供给组件的颜色。</summary>
            private Color32 _automaticColor;

            /// <summary>普通 Image 是否继续跟随投影产生的默认颜色。</summary>
            private bool _tracksColor;

            /// <summary>组件被原生 Inspector 或脚本编辑后保持其身份。</summary>
            internal bool WasEdited => Graphic && (Graphic.material != _initialMaterial && Graphic.material != Graphic.defaultMaterial ||
                Graphic.enabled != _initialEnabled || !Graphic.gameObject.activeSelf ||
                !((Color32)Graphic.color).Equals(_automaticColor) ||
                (Graphic is Image image && image.overrideSprite != _initialSprite));

            /// <summary>将一个原生组件纳入当前呈现器。</summary>
            /// <param name="graphic">实际显示这块图形的 Unity 组件。</param>
            /// <param name="authored">是否由原始场景或预制体持有。</param>
            /// <param name="color">图种提供的初始默认矩形颜色。</param>
            /// <param name="tracksColor">新矩形是否随数据继续更新默认颜色。</param>
            internal View(Graphic graphic, bool authored, Color32 color, bool tracksColor = false)
            {
                // 记录真实组件及其初始样式，防止视窗移动时丢失用户控制。
                Graphic = graphic;
                Authored = authored;
                _initialMaterial = graphic.material;
                _initialSprite = (graphic as Image)?.overrideSprite;
                _initialEnabled = graphic.enabled;
                _automaticColor = tracksColor ? color : (Color32)graphic.color;
                _tracksColor = tracksColor;
            }

            /// <summary>利用当前投影更新该对象自己的矩形和几何。</summary>
            /// <param name="plot">提供左下角坐标系的系列图层。</param>
            /// <param name="geometry">这次显示采用的完整投影结果。</param>
            /// <param name="index">由此对象显示的绘制区域编号。</param>
            /// <param name="color">图种为普通矩形计算的当前颜色。</param>
            internal void Place(RectTransform plot, ChartGeometry geometry, int index, Color32 color)
            {
                // 以真实包围盒中心定位。作者可以继续在组件上缩放、旋转或应用 UI 效果。
                var rect = Graphic.rectTransform;
                if (rect.anchorMin != rect.anchorMax) rect.anchorMax = rect.anchorMin;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = Bounds.size;
                rect.position = plot.TransformPoint(Bounds.center + plot.rect.min);

                // 只有仍使用数据默认颜色的 Image 才跟随热力值或系列缺省颜色。
                if (_tracksColor)
                {
                    // 组件一经用户着色，后续不会把这个决定改回去。
                    _tracksColor = ((Color32)Graphic.color).Equals(_automaticColor);
                    if (_tracksColor)
                    {
                        // 缓存此帧使用的自动颜色，便于下次区分用户修改。
                        _automaticColor = color;
                        Graphic.color = color;
                    }
                }

                // 自定义形状仍由它自己的标准 Graphic 填充网格。
                if (Graphic is ChartElementGraphic shape) shape.Show(geometry, index, Bounds.center);
            }

            /// <summary>停止绘制已经不在视口中的对象。</summary>
            internal void Clear()
            {
                // 保留组件原生开关、材质和已保存的场景结构。
                if (!Graphic) return;
                if (Graphic is ChartElementGraphic shape) shape.Clear();
                else Graphic.rectTransform.sizeDelta = Vector2.zero;
            }

            /// <summary>释放这个呈现器拥有的图元。</summary>
            internal void Release()
            {
                // 作者对象的配置由场景管理，只有自动创建的运行时对象随绘图层移除。
                if (!Graphic) return;
                if (Authored)
                {
                    // 尚无投影时让原生组件留在 Hierarchy 中等待重新显示。
                    Clear();
                    return;
                }

                // 帧结束前也要停止把已经移除的图元交给 Canvas。
                Graphic.gameObject.SetActive(false);
                PlotChart.ReleaseLayer(Graphic.gameObject);
            }
        }
    }
}
