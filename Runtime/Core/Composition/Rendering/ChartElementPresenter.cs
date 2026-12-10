using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>把一层投影几何交给对应的真实 Unity UI 对象。</summary>
    internal sealed class ChartElementPresenter
    {
        /// <summary>提供图元原点、显隐和默认材质的绘制层。</summary>
        private readonly Graphic _owner;

        /// <summary>能够提供编辑源和坐标轴样式的组合图。</summary>
        private readonly PlotChart _chart;

        /// <summary>能够提供图元数据外观的系列。</summary>
        private readonly ChartSeries _series;

        /// <summary>按绘制顺序收纳图元的子层。</summary>
        private RectTransform _parent;

        /// <summary>可按照业务身份持续访问的绘制对象。</summary>
        private readonly Dictionary<ChartElementKey, Entry> _views = new Dictionary<ChartElementKey, Entry>();

        /// <summary>同一图元必须分成多个几何部分时的出现次数。</summary>
        private readonly Dictionary<ChartElementKey, int> _occurrences = new Dictionary<ChartElementKey, int>();

        /// <summary>每个父对象上刚安排好顺序的前一个图元。</summary>
        private readonly Dictionary<Transform, Transform> _previousSiblings = new Dictionary<Transform, Transform>();

        /// <summary>本轮画面结束以后可以释放的图元身份。</summary>
        private readonly List<ChartElementKey> _retired = new List<ChartElementKey>();

        /// <summary>用于区分连续两次投影显示结果的提交序号。</summary>
        private int _frame;

        /// <summary>为普通图表、组合系列或坐标轴建立独立绘制层。</summary>
        /// <param name="owner">提供图元原点和默认样式的绘制组件。</param>
        /// <param name="chart">提供已保存编辑对象的组合图。</param>
        /// <param name="series">提供业务图元外观的系列，坐标轴层为空。</param>
        internal ChartElementPresenter(Graphic owner, PlotChart chart, ChartSeries series)
        {
            // 组合图能够传入自己的编辑源，所有图种使用同样的布局和绘制规则。
            _owner = owner;
            _chart = chart;
            _series = series;

            // 重开场景或实例化预制体时，以序列化的图元身份接续显示同一个 Unity 对象。
            foreach (Transform child in owner.transform)
            {
                // 查找直属图元容器，避免接管同一 Canvas 上其他图表的对象。
                if (!child.TryGetComponent<ChartElementGroup>(out _)) continue;
                _parent = (RectTransform)child;
                foreach (Transform element in _parent)
                    if (element.TryGetComponent<ChartElementView>(out var view) && view.Graphic)
                        _views[view.Key] = new Entry(view.Graphic, view, true);
                break;
            }
        }

        /// <summary>按照投影顺序显示每个真实的 Image 或 Graphic。</summary>
        /// <param name="geometry">本轮已经写好的投影几何。</param>
        internal void Present(ChartGeometry geometry)
        {
            // 现实的遮挡顺序由本次投影的位置和先后顺序决定。
            _frame++;
            _occurrences.Clear();
            _previousSiblings.Clear();
            var plot = _owner.rectTransform;
            long decoration = 0;
            for (int index = 0; index < geometry.RegionCount; index++)
            {
                // 以完整业务身份复用图元，必要时附加面片号保留遮挡顺序。
                geometry.GetViewLayout(index, out var identity, out var bounds, out var color, out bool usesImage, out var name);
                var key = identity ?? new ChartElementKey(_series?.Id ?? string.Empty, ++decoration, ChartElementRole.Decoration);
                if (_occurrences.TryGetValue(key, out int occurrence))
                {
                    // 同一投影内反复出现的面片分别绑定实际组件。
                    _occurrences[key] = ++occurrence;
                    key = key.WithPart(occurrence);
                }
                else _occurrences.Add(key, 0);

                // 布局更新不会改变作者在组件上设置的单独材质、颜色和启用状态。
                var entry = GetView(key, usesImage, color, name);
                entry.Frame = _frame;
                entry.Bounds = bounds;
                entry.Place(plot, geometry, index, color);
                Order(entry.Graphic.transform);

#if UNITY_EDITOR
                // 编辑器中的实际边界也由本次投影发布。
                if (_chart && _chart.HasElementObserver) _chart.ReportElement(key, bounds);
#endif
            }

            // 离开视窗的对象清空画面，可持久编辑的对象仍保留实际组件。
            foreach (var pair in _views)
            {
                // 未编辑过的动态数据随窗口移动退役，避免引用不断累积。
                if (pair.Value.Frame == _frame) continue;
                pair.Value.Clear();
                if (!pair.Value.Saved && !pair.Value.WasEdited) _retired.Add(pair.Key);
            }

            // 遍历完成后移除已经退役的实际绘制对象。
            foreach (var key in _retired)
            {
                // 在帧末销毁之前立即停止向 Canvas 提交。
                _views[key].Release();
                _views.Remove(key);
            }
            _retired.Clear();
        }

        /// <summary>寻找当前投影中的真实图元。</summary>
        /// <param name="key">需要定位的业务图元。</param>
        /// <returns>这一帧对应的原生组件，即使作者手动停用组件也可以找到。</returns>
        internal Graphic Find(ChartElementKey key)
        {
            // 裁掉或已经由作者删除的对象没有绘制区域。
            return _views.TryGetValue(key, out var entry) && entry.Frame == _frame && entry.Graphic ? entry.Graphic : null;
        }

        /// <summary>判断命中的数据是否仍在由一个可见的原生组件绘制。</summary>
        /// <param name="hit">图种提供的原始拾取结果。</param>
        /// <param name="point">指针在图层中的位置。</param>
        /// <param name="radius">原始拾取的允许误差。</param>
        /// <returns>可见的有效绘制对象或没有图元身份时返回 true。</returns>
        internal bool IsHitVisible(ChartHit hit, Vector2 point, float radius)
        {
            // 数据没有明确身份时沿用该图种的拾取结果。
            if (!hit.RecordId.HasValue) return true;
            bool found = false;
            long record = hit.RecordId.Value;
            foreach (var pair in _views)
            {
                // 排除其他记录与已经退出该画面的图元。
                var entry = pair.Value;
                if (entry.Frame != _frame || !MatchesRecord(pair.Key, hit.Source, record)) continue;
                var bounds = entry.Bounds;
                bounds.min -= Vector2.one * radius;
                bounds.max += Vector2.one * radius;
                if (!bounds.Contains(point)) continue;
                found = true;

                // 启用状态直接读取当前 Canvas 上的真实组件。
                if (entry.Graphic && entry.Graphic.isActiveAndEnabled) return true;
            }

            // 某些图种还允许选取业务上有效的端点。
            return !found;
        }

        /// <summary>比较拾取来源和图元承担的数据用途。</summary>
        /// <param name="key">当前几何的业务身份。</param>
        /// <param name="source">原始图种给出的命中来源。</param>
        /// <param name="record">命中的原始记录。</param>
        /// <returns>该图元可能代表当前命中的数据时返回 true。</returns>
        private static bool MatchesRecord(ChartElementKey key, ChartHitSource source, long record)
        {
            // 系列辅助图形和网络中的其他类型不参加此记录的可见性判断。
            if (key.Role == ChartElementRole.Decoration) return false;
            if ((source == ChartHitSource.Node && key.Role != ChartElementRole.Node) ||
                (source == ChartHitSource.Link && key.Role != ChartElementRole.Link)) return false;

            // 线段的两端都可能具有实际数据身份。
            return key.RecordId == record || (key.OtherRecordId != 0 && key.OtherRecordId == record);
        }

        /// <summary>设置直属绘制层成员整体的激活状态。</summary>
        /// <param name="visible">所属层能否被其 Canvas 绘制。</param>
        internal void SetVisible(bool visible)
        {
            // 保留直属成员自己在 Inspector 中设置的开关。
            if (_parent && _parent.gameObject.activeSelf != visible) _parent.gameObject.SetActive(visible);
        }

        /// <summary>把父层最新的默认材质交给仍继承父层的实际组件。</summary>
        internal void RefreshDefaultMaterial()
        {
            // 每个独立材质仍由它所在的 Image 或 Graphic 持有。
            var fallback = GetDefaultMaterial();
            foreach (var entry in _views.Values) entry.View?.UseDefaultMaterial(fallback);
        }

        /// <summary>移除当前呈现器的绘制并归还动态对象。</summary>
        internal void Release()
        {
            // 对仍留在源层级里的编辑对象，只清空投影显示并保留其身份。
            foreach (var pair in _views)
            {
                // 后续重新显示时继续使用已保存的实际组件。
                pair.Value.Release();
                pair.Value.Frame = -1;
                if (!pair.Value.Saved) _retired.Add(pair.Key);
            }

            // 已经销毁的运行时对象可以从图层记录中移除。
            foreach (var key in _retired) _views.Remove(key);
            _retired.Clear();
        }

        /// <summary>读取用户为整层设置的默认材质。</summary>
        /// <returns>空值保留各图元按照形状选择的 Unity 默认材质。</returns>
        private Material GetDefaultMaterial()
        {
            // 默认材质由真正绘制的组件按自身轮廓选择。
            return _owner.material == _owner.defaultMaterial ? null : _owner.material;
        }

        /// <summary>取得能够直接绘制当前布局的实际组件。</summary>
        /// <param name="key">该图元的业务身份。</param>
        /// <param name="usesImage">这种图元是否可以由标准 Image 表达。</param>
        /// <param name="color">Image 的数据默认色。</param>
        /// <param name="name">在 Hierarchy 显示的可选可读名称。</param>
        /// <returns>绑定同一个业务对象的原生绘制入口。</returns>
        private Entry GetView(ChartElementKey key, bool usesImage, Color32 color, string name)
        {
            // 保留同一个图元持有的实际组件，材质和样式可由作者持续编辑。
            if (_views.TryGetValue(key, out var entry) && entry.Graphic) return entry;
#if UNITY_EDITOR
            // 配置驱动的图表可以提供已经保存在场景或预制体中的同一真实对象。
            if (_chart)
            {
                // 编辑源组件由场景拥有，此层只更新它的布局。
                var kind = usesImage ? ChartElementRendererKind.Image : ChartElementRendererKind.Shape;
                var source = _chart.ResolveAuthoringGraphic(key, kind, color);
                if (source) return _views[key] = new Entry(source, null, true);
            }
#endif

            // 新符号直接生成真正的 Image 或 Graphic，图表入口不会改变绘制形式。
            var host = new GameObject(name ?? ChartElementNames.Format(key), typeof(RectTransform));
            host.hideFlags = _owner.gameObject.hideFlags;
            host.transform.SetParent(GetParent(), false);
            MaskableGraphic graphic = usesImage ? (MaskableGraphic)host.AddComponent<Image>() : host.AddComponent<ChartElementGraphic>();
            var view = host.AddComponent<ChartElementView>();

            // 编译后的数据系列可以给这个特定图元提供独立的初始外观。
            var appearance = _series != null ? _series.ReadElementAppearance(key) :
                _chart ? _chart.ReadAxisElementAppearance(key) : default;
            var inherited = GetDefaultMaterial();
            graphic.raycastTarget = appearance.RaycastTarget;
            graphic.maskable = appearance.Maskable && (!(_owner is MaskableGraphic layer) || layer.maskable);
            graphic.material = appearance.Material ? appearance.Material : inherited;
            graphic.color = usesImage ? (Color)(appearance.Color ?? color) : appearance.GraphicTint;
            graphic.enabled = !appearance.Hidden;
            if (graphic is Image image) appearance.ApplyImage(image);

            // 只跟随尚未被单独改动的默认材质和颜色，重开仍能识别角色。
            view.Bind(key, graphic, !appearance.Material, inherited, usesImage && !appearance.Color.HasValue);
            bool saved = !Application.IsPlaying(_owner.gameObject) &&
                (host.hideFlags & HideFlags.DontSaveInEditor) == 0;
            return _views[key] = new Entry(graphic, view, saved);
        }

        /// <summary>在图层下取得承载真实图元的原生矩形。</summary>
        /// <returns>新的独立绘制对象应加入的父节点。</returns>
        private RectTransform GetParent()
        {
            // 矩形和绘制层使用同一个局部位置以及相同的旋转和缩放。
            if (_parent) return _parent;
            var host = new GameObject("图元", typeof(RectTransform), typeof(ChartElementGroup));
            host.hideFlags = _owner.gameObject.hideFlags;
            _parent = (RectTransform)host.transform;
            _parent.SetParent(_owner.transform, false);
            _parent.SetAsFirstSibling();
            _parent.anchorMin = Vector2.zero;
            _parent.anchorMax = Vector2.one;
            _parent.offsetMin = _parent.offsetMax = Vector2.zero;
            SetVisible(_owner.isActiveAndEnabled);
            return _parent;
        }

        /// <summary>在同一父对象内维持透明图形所用的覆盖顺序。</summary>
        /// <param name="current">正在更新的实际绘制对象。</param>
        private void Order(Transform current)
        {
            // 顺序未变化时保留场景原有的父子层级。
            var parent = current.parent;
            if (_previousSiblings.TryGetValue(parent, out var previous) && previous &&
                previous.GetSiblingIndex() >= current.GetSiblingIndex()) current.SetAsLastSibling();
            _previousSiblings[parent] = current;
        }

        /// <summary>记录一个独立绘制对象最近一次使用的布局。</summary>
        private sealed class Entry
        {
            /// <summary>负责显示几何的实际 Unity 组件。</summary>
            internal readonly Graphic Graphic;

            /// <summary>显示对象属于直属图元容器时持有的业务身份组件。</summary>
            internal readonly ChartElementView View;

            /// <summary>对象是否作为场景或预制体的一部分保留。</summary>
            internal readonly bool Saved;

            /// <summary>最新一次参加绘制的提交序号。</summary>
            internal int Frame;

            /// <summary>布局在所属图层中分配的局部范围。</summary>
            internal Rect Bounds;

            /// <summary>运行时对象是否持有作者或用户独立修改的绘制状态。</summary>
            internal bool WasEdited => View && View.WasEdited;

            /// <summary>关联真正承担此次绘制的 UI 组件。</summary>
            /// <param name="graphic">实际显示图元的原生组件。</param>
            /// <param name="view">直属图元的可序列化身份组件，外部编辑源为空。</param>
            /// <param name="saved">是否由场景、预制体或编辑源管理该对象。</param>
            internal Entry(Graphic graphic, ChartElementView view, bool saved)
            {
                // 持有组件引用，数据帧只替换它的布局。
                Graphic = graphic;
                View = view;
                Saved = saved;
            }

            /// <summary>把图元放在实际绘制范围并提交它自己的几何。</summary>
            /// <param name="plot">提供图元局部坐标原点的矩形。</param>
            /// <param name="geometry">当前这一层已经提交的投影。</param>
            /// <param name="index">此对象读取的几何区域。</param>
            /// <param name="color">矩形图元跟随数据时应使用的颜色。</param>
            internal void Place(RectTransform plot, ChartGeometry geometry, int index, Color32 color)
            {
                // 以真实轮廓中心定位，保留用户对图元的旋转和缩放。
                var rect = Graphic.rectTransform;
                if (rect.anchorMin != rect.anchorMax) rect.anchorMax = rect.anchorMin;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = Bounds.size;
                rect.position = plot.TransformPoint(Bounds.center + plot.rect.min);

                // 数据颜色只改变还在继承默认样式的 Image。
                View?.UseDefaultColor(color);
                if (Graphic is ChartElementGraphic shape) shape.Show(geometry, index, Bounds.center);
            }

            /// <summary>让没有当前投影的图元提交空画面。</summary>
            internal void Clear()
            {
                // 保留自己的显示开关、材质和组件层级。
                if (!Graphic) return;
                if (Graphic is ChartElementGraphic shape) shape.Clear();
                else Graphic.rectTransform.sizeDelta = Vector2.zero;
            }

            /// <summary>交还属于当前绘制层的对象。</summary>
            internal void Release()
            {
                // 已经写入场景或预制体的源组件仍由作者管理。
                if (!Graphic) return;
                if (Saved)
                {
                    // 只有图元投影从画面移除。
                    Clear();
                    return;
                }

                // 销毁前停止参加 Canvas 更新。
                Graphic.gameObject.SetActive(false);
                PlotChart.ReleaseLayer(Graphic.gameObject);
            }
        }
    }
}
