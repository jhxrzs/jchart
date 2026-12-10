using System;
using System.Collections.Generic;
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

        /// <summary>取得图元自己的标准 Image 或自定义 uGUI 轮廓。</summary>
        /// <param name="key">系列、轴或其他独立几何的身份。</param>
        /// <param name="usesImage">该图元使用标准矩形 Image 绘制。</param>
        /// <param name="color">常规 Image 根据本次数据计算的默认颜色。</param>
        /// <returns>在作者对象上接管实际绘制的组件。</returns>
        internal Graphic Resolve(ChartElementKey key, bool usesImage, Color32 color)
        {
            // 没有稳定业务身份的动态数据只为本次预览临时实例化。
            if (key.Part < 0) return null;
            if (!_elements.TryGetValue(key, out var element))
            {
                // 图元始终位于其所属的数据系列或坐标轴下。
                var owners = key.IsAxisElement ? _axes : _series;
                if (!_create || !owners.TryGetValue(key.SeriesId, out var parent)) return null;
                var host = new GameObject(ChartElementNames.Format(key), typeof(RectTransform));
                host.transform.SetParent(parent, false);

                // 保存业务身份，让同一个 Unity 对象一直负责这个图元。
                element = host.AddComponent<ChartElementAuthoring>();
                element.Configure(key);
                _elements.Add(key, element);
            }

            // 旧样例中的图元也在同一个 GameObject 上补入真正绘制的组件。
            var graphic = FindGraphic(element);
            if (!graphic)
            {
                // Unity 的 UI 组件通过要求的依赖为旧对象安装 RectTransform 和 CanvasRenderer。
                graphic = usesImage ? (MaskableGraphic)element.gameObject.AddComponent<Image>() :
                    element.gameObject.AddComponent<ChartElementGraphic>();
                graphic.raycastTarget = false;

                // 已保存的旧版独立材质只在迁移组件时应用一次。
                var appearance = element.Appearance;
                graphic.material = appearance.Material;
                graphic.enabled = !appearance.Hidden;
                if (graphic is Image image)
                {
                    // 原生图像直接持有纹理与颜色，旧有覆盖与数据缺省值分别处理。
                    image.sprite = appearance.ColumnSprite;
                    image.preserveAspect = appearance.PreserveSpriteAspect;
                    image.color = appearance.Color ?? color;
                    if (!appearance.Color.HasValue) element.SetDefaultImageColor(color);
                }
                _dirty = true;
            }
            else if (graphic is Image && element.UsesDefaultImageColor(graphic.color) && !graphic.color.Equals((Color)color))
            {
                // 作者未改过颜色时，系列样式或热力数据变化仍会刷新 Image。
                graphic.color = color;
                element.SetDefaultImageColor(color);
                _dirty = true;
            }

            // 在原生对象被直接修改时，下一次绑定可比较实际引用。
            _graphics[key] = graphic;
            return graphic;
        }

        /// <summary>把新增的真实对象纳入场景或预制体的保存范围。</summary>
        internal void SaveNewObjects()
        {
            // 预览反复投影既有图元时无需反复标记场景。
            if (!_dirty || !_source.gameObject.scene.IsValid()) return;
            EditorSceneManager.MarkSceneDirty(_source.gameObject.scene);
            _dirty = false;
        }

        /// <summary>读取一个数据图元所在对象的实际绘制组件。</summary>
        /// <param name="element">要检查的独立编辑对象。</param>
        /// <returns>用户可直接配置的原生图像或图表轮廓组件。</returns>
        internal static MaskableGraphic FindGraphic(ChartElementAuthoring element)
        {
            // 支持样例和沿用初次原生柱试验的既有对象。
            var image = element.GetComponent<Image>();
            return image ? (MaskableGraphic)image : element.GetComponent<ChartElementGraphic>();
        }

        /// <summary>把实际原生组件使用的外观读取到图表定义。</summary>
        /// <param name="element">在数据层级内拥有真实组件的源图元。</param>
        /// <returns>可由运行时安装到同类型绘制组件的外观。</returns>
        internal static ChartElementAppearance ReadAppearance(ChartElementAuthoring element)
        {
            // 旧资产在首次显示前仍能拿到此前保存的外观。
            var graphic = FindGraphic(element);
            if (!graphic) return element.Appearance;
            var saved = new SerializedObject(graphic);
            var material = saved.FindProperty("m_Material")?.objectReferenceValue as Material;
            var sprite = (graphic as Image)?.overrideSprite;

            // 精灵和材质都需要由同一个 Player 工程能够加载。
            if (sprite && !EditorUtility.IsPersistent(sprite))
                throw new InvalidOperationException($"{element.name} 请使用已保存到项目中的精灵。");
            return element.Appearance.WithGraphic(graphic, material, element.UsesDefaultImageColor(graphic.color));
        }
    }
}
