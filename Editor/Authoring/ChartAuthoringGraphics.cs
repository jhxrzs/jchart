using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace JH
{
    /// <summary>把投影图元绑定到编辑树上真正绘制该图元的 Unity 对象。</summary>
    internal sealed class ChartAuthoringGraphics
    {
        /// <summary>拥有真实绘制对象的场景编辑树。</summary>
        private readonly ChartAuthoring _source;

        /// <summary>编辑器预览是否可以为新数据创建持久图元。</summary>
        private readonly bool _create;

        /// <summary>按原始 ID 找到轴线、刻度和网格的父对象。</summary>
        private readonly Dictionary<string, Transform> _axes = new Dictionary<string, Transform>(StringComparer.Ordinal);

        /// <summary>按原始 ID 找到各数据图元的系列父对象。</summary>
        private readonly Dictionary<string, Transform> _series = new Dictionary<string, Transform>(StringComparer.Ordinal);

        /// <summary>按完整数据身份保存已有的真实绘制组件。</summary>
        private readonly Dictionary<ChartElementKey, ChartElementAuthoring> _elements =
            new Dictionary<ChartElementKey, ChartElementAuthoring>();

        /// <summary>用于核对删除或替换了原生组件的编辑操作。</summary>
        private readonly Dictionary<ChartElementKey, MaskableGraphic> _graphics =
            new Dictionary<ChartElementKey, MaskableGraphic>();

        /// <summary>当前绑定是否增加了可以保存的组件或对象。</summary>
        private bool _dirty;

        /// <summary>从实际保存的 Hierarchy 读取这张图的编辑对象。</summary>
        /// <param name="source">轴、系列和独立图元的编辑入口。</param>
        /// <param name="create">允许同步投影中新增的原生图元。</param>
        internal ChartAuthoringGraphics(ChartAuthoring source, bool create)
        {
            // 按所属编辑树过滤，嵌套图表可以重复使用相同业务名称。
            _source = source;
            _create = create;
            foreach (var axis in source.GetComponentsInChildren<ChartAxisAuthoring>(true))
                if (axis.Configuration != null && ChartAuthoringHierarchy.FindAncestor<ChartAuthoring>(axis) == source)
                    _axes.Add(axis.Configuration.Id, axis.transform);

            // 系列名用于浏览，但真正的分组关系依据系列 ID。
            foreach (var series in source.GetComponentsInChildren<ChartSeriesAuthoring>(true))
                if (series.Configuration != null && ChartAuthoringHierarchy.FindAncestor<ChartAuthoring>(series) == source)
                    _series.Add(series.Configuration.Id, series.transform);

            // 先保存引用，之后只为缺少绘制组件的业务身份补齐实际对象。
            foreach (var element in source.GetComponentsInChildren<ChartElementAuthoring>(true))
            {
                // 正式定义编译已经检查身份完整性，预览使用同一份校验结果。
                if (ChartAuthoringHierarchy.FindAncestor<ChartAuthoring>(element) != source) continue;
                _elements.Add(element.Key, element);
                _graphics.Add(element.Key, FindGraphic(element));
            }
        }

        /// <summary>比较实际绑定的组件是否被作者删除、替换或移到另一根轴。</summary>
        /// <param name="other">本次从 Hierarchy 重新建立的绑定。</param>
        /// <returns>真实绘制组件和现有身份全部一致时返回 true。</returns>
        internal bool Matches(ChartAuthoringGraphics other)
        {
            // 资产摘要相同也可能对应不同的实际 Unity 对象。
            if (other == null || _create != other._create || _elements.Count != other._elements.Count) return false;
            foreach (var pair in _elements)
                if (!other._elements.TryGetValue(pair.Key, out var element) || element != pair.Value ||
                    !other._graphics.TryGetValue(pair.Key, out var graphic) ||
                    !ReferenceEquals(graphic, _graphics[pair.Key])) return false;
            return true;
        }

        /// <summary>取得真正绘制图像、轮廓或文字的编辑对象。</summary>
        /// <param name="key">系列、轴或其他独立几何的身份。</param>
        /// <param name="kind">当前图元实际使用的 Unity UI 组件类型。</param>
        /// <param name="color">该图元从当前布局取得的默认颜色。</param>
        /// <returns>在作者对象上接管实际绘制的组件。</returns>
        internal Graphic Resolve(ChartElementKey key, ChartElementRendererKind kind, Color32 color)
        {
            // 没有稳定业务身份的动态数据只为本次预览临时实例化。
            if (key.Part < 0) return null;
            if (!_elements.TryGetValue(key, out var element))
            {
                // 图元始终位于其所属的数据系列或坐标轴下。
                var owners = key.IsAxisElement ? _axes : _series;
                if (!_create || !owners.TryGetValue(key.SeriesId, out var parent)) return null;
                if (kind == ChartElementRendererKind.Text) parent = FindLabelGroup(parent);
                var host = new GameObject(ChartElementNames.Format(key), typeof(RectTransform));
                host.transform.SetParent(parent, false);

                // 保存业务身份，让同一个 Unity 对象一直负责这个图元。
                element = host.AddComponent<ChartElementAuthoring>();
                element.Configure(key);
                _elements.Add(key, element);
            }

            // 每个源图元的绘制组件直接安装在该 GameObject 上。
            var graphic = FindGraphic(element);
            if (!graphic)
            {
                // 在同一对象上增加对应的原生矩形、文字或独立轮廓组件。
                graphic = CreateGraphic(element.gameObject, kind);
                graphic.raycastTarget = false;

                // 新对象从源记录读取默认设置，之后由实际组件持有材质和显隐。
                var appearance = element.Appearance;
                graphic.material = appearance.Material;
                graphic.enabled = !appearance.Hidden;
                if (graphic is Image image)
                {
                    // 原生图像直接持有纹理与颜色，旧有覆盖与数据缺省值分别处理。
                    image.sprite = appearance.ColumnSprite;
                    image.preserveAspect = appearance.PreserveSpriteAspect;
                    image.color = appearance.Color ?? color;
                    if (!appearance.Color.HasValue) element.SetDefaultColor(color);
                }
                _dirty = true;
            }
            else if (graphic is Image && element.UsesDefaultColor(graphic.color) && !graphic.color.Equals((Color)color))
            {
                // 作者未改过颜色时，系列样式或热力数据变化仍会刷新 Image。
                graphic.color = color;
                element.SetDefaultColor(color);
                _dirty = true;
            }

            // 在原生对象被直接修改时，下一次绑定可比较实际引用。
            _graphics[key] = graphic;
            return graphic;
        }

        /// <summary>取得位于几何上方的实际文字容器。</summary>
        /// <param name="parent">拥有文字与真实图元的轴或数据系列。</param>
        /// <returns>同一轴或系列中承载文字对象的层级。</returns>
        private Transform FindLabelGroup(Transform parent)
        {
            // 文字集中在其所属系列中，保持自身可选中且位于数据图形上方。
            var group = parent.Find("文字");
            if (!group)
            {
                // 原生矩形不依赖额外渲染器，只作为文本布局的父对象。
                group = new GameObject("文字", typeof(RectTransform)).transform;
                group.SetParent(parent, false);
                _dirty = true;
            }
            group.SetAsLastSibling();
            return group;
        }

        /// <summary>安装一个源图元真正使用的标准 UI 绘制组件。</summary>
        /// <param name="host">作者选择的实际图元。</param>
        /// <param name="kind">决定组件类型的图元绘制职责。</param>
        /// <returns>负责提交该图元绘制结果的 Unity 组件。</returns>
        private static MaskableGraphic CreateGraphic(GameObject host, ChartElementRendererKind kind)
        {
            // 各组件加入 Canvas 后只提交自己的实际几何。
            switch (kind)
            {
                case ChartElementRendererKind.Image: return host.AddComponent<Image>();
                case ChartElementRendererKind.Text: return host.AddComponent<TextMeshProUGUI>();
                default: return host.AddComponent<ChartElementGraphic>();
            }
        }

        /// <summary>把新增的真实对象纳入场景或预制体的保存范围。</summary>
        internal void SaveNewObjects()
        {
            // 预览反复投影既有图元时无需反复标记场景。
            if (!_dirty || !_source.gameObject.scene.IsValid()) return;

            // 先完成该系列所有形状的布局，再把同系列文字放在这些形状上面。
            foreach (var parent in _axes.Values) MoveTextAboveShapes(parent);
            foreach (var parent in _series.Values) MoveTextAboveShapes(parent);
            EditorSceneManager.MarkSceneDirty(_source.gameObject.scene);
            _dirty = false;
        }

        /// <summary>让轴或系列的所有文字显示在自己负责的形状上方。</summary>
        /// <param name="parent">真实图元所属的轴或系列。</param>
        private static void MoveTextAboveShapes(Transform parent)
        {
            // 文字与几何的内部顺序均保持已有层级。
            var labels = parent.Find("文字");
            if (labels && labels.GetSiblingIndex() != parent.childCount - 1) labels.SetAsLastSibling();
        }

        /// <summary>读取一个数据图元所在对象的实际绘制组件。</summary>
        /// <param name="element">要检查的独立编辑对象。</param>
        /// <returns>用户可直接配置的原生图像或图表轮廓组件。</returns>
        internal static MaskableGraphic FindGraphic(ChartElementAuthoring element)
        {
            // 直接检查同一个对象上由 Canvas 使用的原生组件。
            if (element.TryGetComponent<Image>(out var image)) return image;
            if (element.TryGetComponent<TextMeshProUGUI>(out var label)) return label;
            return element.GetComponent<ChartElementGraphic>();
        }

        /// <summary>把实际原生组件使用的外观读取到图表定义。</summary>
        /// <param name="element">在数据层级内拥有真实组件的源图元。</param>
        /// <returns>可由运行时安装到同类型绘制组件的外观。</returns>
        internal static ChartElementAppearance ReadAppearance(ChartElementAuthoring element)
        {
            // 还未显示的源对象使用自己的图种参数。
            var graphic = FindGraphic(element);
            if (!graphic) return element.Appearance;
            var saved = new SerializedObject(graphic);
            var material = saved.FindProperty("m_Material")?.objectReferenceValue as Material;
            var sprite = (graphic as Image)?.overrideSprite;

            // 文本使用 TextMeshPro 绑定的材质，项目资产由 Player 直接加载。
            if (graphic is TextMeshProUGUI label)
            {
                // 字体自动提供的材质随字体加载，独立分配的材质单独保存。
                var textMaterial = label.fontSharedMaterial;
                material = label.font && textMaterial == label.font.material ? null : textMaterial;
                return element.Appearance.WithGraphic(graphic, material, element.UsesDefaultColor(graphic.color))
                    .WithLabel(element.ReadLabelAppearance(label));
            }

            // 精灵由同一个 Player 可以直接加载的项目资产提供。
            if (sprite && !EditorUtility.IsPersistent(sprite))
                throw new InvalidOperationException($"{element.name} 请使用已保存到项目中的精灵。");
            return element.Appearance.WithGraphic(graphic, material, element.UsesDefaultColor(graphic.color));
        }
    }
}
