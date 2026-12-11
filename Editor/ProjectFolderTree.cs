using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace JChart
{
    /// <summary>读取 Unity Project 目录树当前重绘所用的选中状态。</summary>
    internal static class ProjectFolderTree
    {
        /// <summary>查找 Project 面板内部成员所用的可见性。</summary>
        private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>Unity 编辑器程序集。</summary>
        private static readonly Assembly EditorAssembly = typeof(EditorWindow).Assembly;

        /// <summary>Project 面板的内部窗口类型。</summary>
        private static readonly System.Type BrowserType = EditorAssembly.GetType("UnityEditor.ProjectBrowser");

        /// <summary>正在处理 OnGUI 事件的视图，包含未聚焦的停靠窗口。</summary>
        private static readonly PropertyInfo CurrentGuiViewProperty = EditorAssembly.GetType("UnityEditor.GUIView")?
            .GetProperty("current", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        /// <summary>停靠视图当前显示的编辑器窗口。</summary>
        private static readonly PropertyInfo HostedWindowProperty = EditorAssembly.GetType("UnityEditor.HostView")?
            .GetProperty("actualView", InstanceMembers);

        /// <summary>双列布局中的文件夹树。</summary>
        private static readonly FieldInfo FolderTreeField = BrowserType?.GetField("m_FolderTree", InstanceMembers);

        /// <summary>单列布局中的资源树。</summary>
        private static readonly FieldInfo AssetTreeField = BrowserType?.GetField("m_AssetTree", InstanceMembers);

        /// <summary>目录树在 Project 面板内的显示区域。</summary>
        private static readonly FieldInfo TreeRectField = BrowserType?.GetField("m_TreeViewRect", InstanceMembers);

        /// <summary>单列布局用这个过滤器决定是否以搜索列表代替目录树。</summary>
        private static readonly FieldInfo SearchFilterField = BrowserType?.GetField("m_SearchFilter", InstanceMembers);

        /// <summary>读取 Project 面板是否正在显示搜索结果的方法。</summary>
        private static readonly MethodInfo IsSearchingMethod = SearchFilterField?.FieldType.GetMethod("IsSearching", InstanceMembers);

        /// <summary>在当前树中按原生资源标识定位节点的方法。</summary>
        private static readonly MethodInfo FindItemMethod = FolderTreeField?.FieldType.GetMethod("FindItem", InstanceMembers);

        /// <summary>Unity 绘制当前树节点时使用的选中判断，包含拖动选区。</summary>
        private static readonly MethodInfo IsItemSelectedMethod = FolderTreeField?.FieldType
            .GetMethod("IsItemDragSelectedOrSelected", InstanceMembers);

        /// <summary>当前树在本轮绘制开始时记录的焦点状态。</summary>
        private static readonly FieldInfo TreeFocusField = FolderTreeField?.FieldType.GetField("m_HadFocusLastEvent", InstanceMembers);

        /// <summary>当前编辑器树节点所用的资源标识读取方法。</summary>
        private static readonly MethodInfo ReadAssetIdMethod = typeof(Object).GetMethod(
            FindItemMethod?.GetParameters()[0].ParameterType == typeof(int) ? "GetInstanceID" : "GetEntityId",
            InstanceMembers);

        /// <summary>获取 Unity 目录树使用的资源标识。</summary>
        /// <param name="asset">Project 面板中的文件夹资源。</param>
        /// <returns>可用于原生树查找的标识，接口不可用时返回空。</returns>
        internal static object GetItemId(Object asset)
        {
            // 旧编辑器使用 Instance ID，新编辑器使用 Entity ID。
            return ReadAssetIdMethod?.Invoke(asset, null);
        }

        /// <summary>读取正在绘制的 Project 目录树对应行的状态。</summary>
        /// <param name="row">Project 回调提供的行区域。</param>
        /// <param name="itemId">所属目录在原生树中的标识。</param>
        /// <param name="selected">原生目录行是否已选中。</param>
        /// <param name="focused">目录树在本轮绘制时是否拥有键盘焦点。</param>
        /// <returns>确认当前回调对应目录树且找到节点时返回 true。</returns>
        internal static bool TryReadRow(Rect row, object itemId, out bool selected, out bool focused)
        {
            // 缺少原生树状态时保留 Unity 自己绘制的整行。
            selected = focused = false;
            var view = CurrentGuiViewProperty?.GetValue(null);
            if (view == null || HostedWindowProperty == null || !HostedWindowProperty.DeclaringType.IsInstanceOfType(view)) return false;
            var browser = HostedWindowProperty.GetValue(view) as EditorWindow;
            if (!browser || browser.GetType() != BrowserType || !(TreeRectField?.GetValue(browser) is Rect bounds)) return false;

            // 右侧结果列表也会触发回调，只在目录树实际显示范围内绘制。
            var panelPoint = GUIUtility.GUIToScreenPoint(new Vector2(row.xMin, row.center.y)) - browser.position.position;
            if (!bounds.Contains(panelPoint)) return false;

            // 单列布局的搜索结果和目录树共用显示区域，搜索期间保留原生列表。
            object tree = FolderTreeField?.GetValue(browser);
            if (tree == null)
            {
                // 确认资源树正在显示后，再读该树本轮的行状态。
                object filter = SearchFilterField?.GetValue(browser);
                if (filter == null || IsSearchingMethod?.Invoke(filter, null) is bool searching && searching) return false;
                tree = AssetTreeField?.GetValue(browser);
            }

            // 双列文件夹树与单列资源树共用原生状态读取逻辑。
            return TryReadState(tree, itemId, out selected, out focused);
        }

        /// <summary>从指定目录树读取原生选择和焦点。</summary>
        /// <param name="tree">Project 面板当前布局对应的目录树控制器。</param>
        /// <param name="itemId">在此树中查找的原生节点标识。</param>
        /// <param name="selected">目录节点是否已被原生树选中。</param>
        /// <param name="focused">当前绘制是否使用聚焦样式。</param>
        /// <returns>当前目录状态完整可读取时返回 true。</returns>
        internal static bool TryReadState(object tree, object itemId, out bool selected, out bool focused)
        {
            // 接口变化或节点缺失时让原生标签继续绘制。
            selected = focused = false;
            if (tree == null || itemId == null || FindItemMethod == null || IsItemSelectedMethod == null || TreeFocusField == null) return false;
            object item = FindItemMethod.Invoke(tree, new[] { itemId });
            if (item == null) return false;

            // 复用原生树在本轮选中条绘制时使用的判断和焦点。
            selected = (bool)IsItemSelectedMethod.Invoke(tree, new[] { item });
            focused = (bool)TreeFocusField.GetValue(tree);
            return true;
        }
    }
}
