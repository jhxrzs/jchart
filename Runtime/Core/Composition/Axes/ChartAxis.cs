using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  一根可由多个系列引用的数值或类目坐标轴。
    /// </summary>
    public sealed class ChartAxis
    {
        /// <summary>轴线、网格和刻度使用的独立外观。</summary>
        private Dictionary<ChartElementKey, ChartElementAppearance> _elementAppearances;

        /// <summary>安装由图表定义保存的一项坐标轴外观。</summary>
        /// <param name="style">和当前轴的绘制对象对应的外观。</param>
        internal void AddElementAppearance(ChartElementStyle style)
        {
            // 只有用户编辑过的对象才为这根轴创建独立外观表。
            if (!style.Appearance.HasOverride) return;
            if (_elementAppearances == null) _elementAppearances = new Dictionary<ChartElementKey, ChartElementAppearance>();
            if (_elementAppearances.ContainsKey(style.Key))
                throw new InvalidOperationException($"坐标轴 {Id} 的图元外观重复。");
            _elementAppearances.Add(style.Key, style.Appearance);
        }

        /// <summary>取得指定轴图元使用的独立外观。</summary>
        /// <param name="key">这一根轴内的轴线、网格或刻度身份。</param>
        /// <returns>作者选择的外观，未配置时使用默认外观。</returns>
        internal ChartElementAppearance ReadElementAppearance(ChartElementKey key)
        {
            // 没有覆盖的坐标轴沿用原有颜色和绘制设置。
            return _elementAppearances != null && _elementAppearances.TryGetValue(key, out var appearance)
                ? appearance : default;
        }

        /// <summary>设置改变后由所属绘图区安排刷新。</summary>
        private Action _changed;

        /// <summary>调用方显式指定的范围。</summary>
        private Vector2? _fixedRange;

        /// <summary>图表内部保存的本轮自动范围贡献。</summary>
        private Vector2? _automaticRange;

        /// <summary>当前刻度数量。</summary>
        private int _tickCount = 5;

        /// <summary>将刻度值转换为可读标签的规则。</summary>
        private Func<float, string> _formatter;

        /// <summary>已经按显示次序配置的类目。</summary>
        private ChartCategory[] _categories = Array.Empty<ChartCategory>();

        /// <summary>类目轴提供给外部读取的只读视图。</summary>
        private IReadOnlyList<ChartCategory> _categoryView = Array.Empty<ChartCategory>();

        /// <summary>通过原始标识查询类目位置的索引。</summary>
        private Dictionary<string, int> _categoryIndices = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>影响刻度文本的配置版本。</summary>
        internal int LabelVersion { get; private set; }

        /// <summary>在绘图区配置的类目顺序，空集合表示数值轴。</summary>
        public IReadOnlyList<ChartCategory> Categories => _categoryView;

        /// <summary>绘图区内唯一的轴标识。</summary>
        public string Id { get; }

        /// <summary>轴在绘图区边缘的位置。</summary>
        public ChartAxisSide Side { get; private set; }

        /// <summary>将同一根轴切换到绘图区的另一侧。</summary>
        /// <param name="side">坐标轴需要显示的位置。</param>
        public void SetSide(ChartAxisSide side)
        {
            // 柱形方向切换时保留类目、格式、范围及业务标识。
            if (Side == side) return;
            Side = side;
            LabelVersion++;
            _changed?.Invoke();
        }

        /// <summary>轴是否沿水平方向展开。</summary>
        public bool IsHorizontal => Side == ChartAxisSide.Bottom || Side == ChartAxisSide.Top;

        /// <summary>最近一次解析出的有效范围。</summary>
        public Vector2 Range { get; private set; } = new Vector2(0f, 1f);

        /// <summary>手动范围，空值表示使用可见系列的范围。</summary>
        public Vector2? FixedRange
        {
            // 让调用方可以读取原始配置。
            get => _fixedRange;
            set
            {
                // 非有限数值无法参与投影。
                if (value.HasValue && !IsFinite(value.Value))
                    throw new ArgumentOutOfRangeException(nameof(value));

                // 一次配置变化对应一次绘图请求。
                if (Nullable.Equals(_fixedRange, value)) return;
                _fixedRange = value;
                _changed?.Invoke();
            }
        }

        /// <summary>轴上显示的目标刻度数量。</summary>
        public int TickCount
        {
            // 使用经过校验的运行时设置。
            get => _tickCount;
            set
            {
                // 允许零个刻度，以便隐藏参考标签。
                int count = Mathf.Clamp(value, 0, 20);
                if (count == _tickCount) return;
                _tickCount = count;
                _changed?.Invoke();
            }
        }

        /// <summary>自定义刻度标签，空值使用默认数字格式。</summary>
        public Func<float, string> Formatter
        {
            // 保留已绑定的业务格式化规则。
            get => _formatter;
            set
            {
                // 替换格式只改变轴展示。
                if (_formatter == value) return;
                _formatter = value;
                LabelVersion++;
                _changed?.Invoke();
            }
        }

        /// <summary>创建一个可绑定数值系列的坐标轴。</summary>
        /// <param name="id">当前绘图区唯一的标识。</param>
        /// <param name="side">轴所在的绘图区边缘。</param>
        public ChartAxis(string id, ChartAxisSide side)
        {
            // 确保系列可以通过有效标识定位此轴。
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("坐标轴需要标识。", nameof(id));
            Id = id;
            Side = side;
        }

        /// <summary>配置按身份对齐的类目及其显示次序。</summary>
        /// <param name="categories">按轴方向排列的类目，空值恢复数值轴。</param>
        public void SetCategories(IReadOnlyList<ChartCategory> categories)
        {
            // 在发布前检查全部类目，失败时保留原配置。
            var next = new ChartCategory[categories?.Count ?? 0];
            var indices = new Dictionary<string, int>(next.Length, StringComparer.Ordinal);
            for (int index = 0; index < next.Length; index++)
            {
                // 保留业务身份与轴刻度位置的独立对应。
                var category = categories[index];
                if (string.IsNullOrWhiteSpace(category.Id) || indices.ContainsKey(category.Id))
                    throw new ArgumentException("类目标识为空或重复。", nameof(categories));
                indices.Add(category.Id, index);
                next[index] = category;
            }

            // 两份索引同时发布，依赖该轴的系列会在下一次刷新中重新布局。
            _categories = next;
            _categoryView = Array.AsReadOnly(next);
            _categoryIndices = indices;
            LabelVersion++;
            _changed?.Invoke();
        }

        /// <summary>按分类身份查询该类目在轴上的位置。</summary>
        /// <param name="id">业务类目标识。</param>
        /// <param name="position">当前轴配置中对应的轴值。</param>
        /// <returns>当前轴包含类目时返回 true。</returns>
        public bool TryGetCategoryPosition(string id, out float position)
        {
            // 位置可随轴排序变化，数据记录保留原始标识。
            if (id != null && _categoryIndices.TryGetValue(id, out int index))
            {
                // 以整数索引表达类目槽的中心位置。
                position = index;
                return true;
            }

            // 当前轴没有为该标识分配位置。
            position = 0f;
            return false;
        }

        /// <summary>读取指定刻度的标签。</summary>
        /// <param name="value">刻度对应的轴值。</param>
        /// <returns>用于绘制的文本。</returns>
        public string Format(float value)
        {
            // 调用方可以统一覆盖数值与类目标签。
            if (_formatter != null) return _formatter(value);

            // 类目轴使用整数槽对应的名称，其余位置沿用数值格式。
            if (value >= 0f && value < _categories.Length && value == Mathf.Floor(value))
                return _categories[(int)value].Label;
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        /// <summary>使依赖外部状态的自定义刻度缓存失效。</summary>
        internal void RefreshFormatter()
        {
            // 默认数字和类目由当前轴范围与配置决定，无需重新格式化。
            if (_formatter != null) LabelVersion++;
        }

        /// <summary>将轴绑定到绘图区管理的刷新操作。</summary>
        /// <param name="changed">刷新操作。</param>
        internal void Attach(Action changed)
        {
            // 每根轴只属于一个图表，避免多张图覆盖同一自动范围。
            if (_changed != null) throw new InvalidOperationException("坐标轴已经属于一个绘图区。");
            _changed = changed;
        }

        /// <summary>释放对原绘图区的引用以便重新使用。</summary>
        internal void Detach()
        {
            // 坐标轴自身设置可以在重新绑定时继续使用。
            _changed = null;
        }

        /// <summary>开始收集一帧中的系列范围。</summary>
        internal void BeginRange()
        {
            // 每帧从当前可见系列重新合并。
            _automaticRange = null;
        }

        /// <summary>合并一个可见系列提供的完整轴范围。</summary>
        /// <param name="range">该系列的轴值下界和上界。</param>
        internal void Include(Vector2 range)
        {
            // 忽略无法覆盖轴空间的值，并规范贡献者的端点顺序。
            if (!IsFinite(range)) return;
            float low = Mathf.Min(range.x, range.y);
            float high = Mathf.Max(range.x, range.y);
            var previous = _automaticRange;
            _automaticRange = previous.HasValue
                ? new Vector2(Mathf.Min(previous.Value.x, low), Mathf.Max(previous.Value.y, high))
                : new Vector2(low, high);
        }

        /// <summary>确定本帧用于坐标投影的范围。</summary>
        internal void ResolveRange()
        {
            // 类目范围为首尾数据各预留半个槽，保留配置好的空类目。
            Vector2? categoryRange = _categories.Length == 0 ? (Vector2?)(null) : new Vector2(-0.5f, _categories.Length - 0.5f);

            // 显式范围优先，空图也有可绘制的默认范围。
            Range = _fixedRange ?? categoryRange ?? _automaticRange ?? new Vector2(0f, 1f);
        }

        /// <summary>检查范围的两个端点可用于计算。</summary>
        /// <param name="range">待验证的范围。</param>
        /// <returns>两个端点均有效时返回 true。</returns>
        private static bool IsFinite(Vector2 range)
        {
            // 与已有二维投影的有限值要求一致。
            return ChartRuntimeCompatibility.IsFinite(range.x) && ChartRuntimeCompatibility.IsFinite(range.y);
        }
    }
}
