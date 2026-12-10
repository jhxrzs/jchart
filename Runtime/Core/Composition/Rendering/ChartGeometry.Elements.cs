using System;
using UnityEngine;
using UnityEngine.Sprites;

namespace JH
{
    /// <summary>将同一逻辑图元的顶点关联到其独立外观。</summary>
    public sealed partial class ChartGeometry
    {
        /// <summary>接下来写入的图元或特效批次使用的外观。</summary>
        private ChartElementAppearance _elementAppearance;

        /// <summary>当前几何区域所属的业务图元。</summary>
        private ChartElementKey? _elementKey;

        /// <summary>没有业务标识的运行时数据在本轮布局中的图元序号。</summary>
        private int _anonymousElement;

        /// <summary>是否将几何交给各个真实绘制对象。</summary>
        internal bool SeparateElements { get; set; }

        /// <summary>当前画面是否至少有一批使用了独立材质。</summary>
        internal bool HasBatchMaterials { get; private set; }

        /// <summary>当前画面是否至少有一批采样了图元精灵。</summary>
        internal bool HasBatchTextures { get; private set; }

        /// <summary>图层的网格特效输出目前要保留的纹理。</summary>
        private Texture _effectTexture;

        /// <summary>开始写入同一个数据图元的全部顶点。</summary>
        /// <param name="series">绘制当前图元的系列。</param>
        /// <param name="recordId">对应原始业务记录的稳定身份。</param>
        /// <param name="role">记录当前承担的绘图用途。</param>
        /// <param name="ordinal">相同记录和用途下的重复序号。</param>
        /// <param name="otherRecordId">线段等图元使用的另一条记录身份。</param>
        /// <returns>写完图元后恢复默认外观的作用域。</returns>
        internal ElementScope BeginElement(ChartSeries series, long? recordId, ChartElementRole role, int ordinal = 0,
            long otherRecordId = 0)
        {
            // 独立图元使用稳定业务身份；无标识的实时数据按本轮图元次序分配临时身份。
            if (!SeparateElements && (!recordId.HasValue || !series.HasElementAppearances)) return default;
            var key = new ChartElementKey(series.Id, recordId.GetValueOrDefault(), role, ordinal, otherRecordId);
            if (!recordId.HasValue) key = key.WithPart(--_anonymousElement);

            // 已知记录继续使用源系列自己的数据和形状配置。
            var appearance = recordId.HasValue ? series.ReadElementAppearance(key) : default;
            return new ElementScope(this, key, appearance);
        }

        /// <summary>开始一块已有明确身份的轴线、刻度或背景几何。</summary>
        /// <param name="key">独立图形在绘图区使用的身份。</param>
        /// <returns>退出后恢复前一个绘图对象的作用域。</returns>
        internal ElementScope BeginElement(ChartElementKey key)
        {
            // 标准图层的轴线处理支持直接由对应 Graphic 呈现。
            return SeparateElements ? new ElementScope(this, key, default) : default;
        }

        /// <summary>读取实际写入该几何批次的材质。</summary>
        /// <param name="index">该次提交中的批次编号。</param>
        /// <returns>图元材质，空值由图层使用自己的默认材质。</returns>
        internal Material GetBatchMaterial(int index)
        {
            // 避免从上一次使用过的空批次读取旧材质。
            return index >= 0 && index < BatchCount ? _batches[index].Material : null;
        }

        /// <summary>读取实际写入该几何批次的纹理。</summary>
        /// <param name="index">该次提交中的批次编号。</param>
        /// <returns>精灵使用的纹理，空值由图层继续按材质决定。</returns>
        internal Texture GetBatchTexture(int index)
        {
            // 只读取当前提交中仍然存在的几何批次。
            return index >= 0 && index < BatchCount ? _batches[index].Texture : null;
        }

        /// <summary>为接下来追加的 uGUI 特效顶点保留原来的材质和纹理。</summary>
        /// <param name="material">特效输入原来使用的材质。</param>
        /// <param name="texture">特效输入原来使用的精灵纹理。</param>
        internal void SetEffectAppearance(Material material, Texture texture)
        {
            // 顶点已经包含正确颜色及 UV，后续分批使用其原有绘制资源。
            _elementAppearance = new ChartElementAppearance(material: material);
            _effectTexture = texture;
        }

        /// <summary>按普通 uGUI Image 的简单精灵模式绘制一个矩形柱。</summary>
        /// <param name="rect">已投影和裁剪的柱形布局。</param>
        /// <param name="color">没有覆盖时使用的系列颜色。</param>
        internal void AddColumn(Rect rect, Color32 color)
        {
            // 没有精灵时复用原有矩形入口。
            var sprite = _elementAppearance.ColumnSprite;
            if (SeparateElements || !sprite)
            {
                // 独立柱形交给 Image 自己处理 Sprite、填充、裁剪与尺寸。
                AddRect(rect, color);
                return;
            }

            // 等比精灵相对于柱形中心缩小，布局和业务记录仍使用原始柱槽。
            var pixels = sprite.rect.size;
            if (_elementAppearance.PreserveSpriteAspect && pixels.x > 0f && pixels.y > 0f)
            {
                // 先缩放源矩形，再把结果放回柱形中央。
                float scale = Mathf.Min(rect.width / pixels.x, rect.height / pixels.y);
                var size = pixels * scale;
                rect = new Rect(rect.center - size * 0.5f, size);
            }

            // 使用实际打包区域和透明边距，让 Player 沿用 Image 的简单精灵几何。
            var padding = DataUtility.GetPadding(sprite);
            float width = Mathf.Max(1f, Mathf.RoundToInt(pixels.x));
            float height = Mathf.Max(1f, Mathf.RoundToInt(pixels.y));
            float left = rect.xMin + rect.width * padding.x / width;
            float right = rect.xMax - rect.width * padding.z / width;
            float bottom = rect.yMin + rect.height * padding.y / height;
            float top = rect.yMax - rect.height * padding.w / height;
            var uv = DataUtility.GetOuterUV(sprite);

            // 纹理和材质共同确定批次，三角形沿用原柱形的绕序。
            AddQuad(new Vector2(left, bottom), new Vector2(left, top), new Vector2(right, top),
                new Vector2(right, bottom), color, uv, sprite.texture);
        }

        /// <summary>在顶点顺序不变的情况下为当前图元限定一次外观写入。</summary>
        internal readonly struct ElementScope : IDisposable
        {
            /// <summary>写入时实际修改的几何缓冲。</summary>
            private readonly ChartGeometry _geometry;

            /// <summary>在写入图元前正在使用的外观。</summary>
            private readonly ChartElementAppearance _previous;

            /// <summary>进入该范围前使用的业务身份。</summary>
            private readonly ChartElementKey? _previousElement;

            /// <summary>当前已设置的图种专用形状。</summary>
            internal int? Shape => _geometry == null ? (int?)null : _geometry._elementAppearance.Shape;

            /// <summary>当前记录是否关闭这个图元的绘制。</summary>
            internal bool Hidden => _geometry != null && _geometry._elementAppearance.Hidden;

            /// <summary>按业务身份开始一组图元写入。</summary>
            /// <param name="geometry">当前系列的工作几何缓冲。</param>
            /// <param name="key">正在写入的图元身份。</param>
            /// <param name="appearance">该图元的覆盖设置。</param>
            internal ElementScope(ChartGeometry geometry, ChartElementKey key, ChartElementAppearance appearance)
            {
                // 同一图元的全部顶点读取该覆盖，结束时恢复上一层。
                _geometry = geometry;
                _previous = geometry._elementAppearance;
                _previousElement = geometry._elementKey;
                geometry._elementAppearance = appearance;
                geometry._elementKey = key;
            }

            /// <summary>结束这个图元的顶点写入并恢复此前的外观。</summary>
            public void Dispose()
            {
                // 快速路径直接跳过，其他图元恢复此前的材质和颜色。
                if (_geometry == null) return;
                _geometry._elementAppearance = _previous;
                _geometry._elementKey = _previousElement;
            }
        }
    }
}
