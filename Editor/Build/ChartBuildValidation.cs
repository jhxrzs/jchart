using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JH
{
    /// <summary>校验 Player 使用的图表配置并移除场景中的作者对象。</summary>
    internal sealed class ChartBuildValidation : IPreprocessBuildWithReport, IProcessSceneWithReport
    {
        /// <summary>在默认构建步骤中运行本图表校验。</summary>
        public int callbackOrder => 0;

        /// <summary>在构建前核对已选场景及 Resources 中引用的图表。</summary>
        /// <param name="report">当前这次 Player 构建的报告。</param>
        public void OnPreprocessBuild(BuildReport report)
        {
            // 立即构建前先完成已保存场景排队等待发布的配置。
            ChartAuthoringSave.Flush();
            try
            {
                // 增量构建可能复用场景缓存，仍应检查标准构建列表里的作者内容。
                foreach (var entry in EditorBuildSettings.scenes)
                {
                    // 只检查此配置下实际启用的场景。
                    if (!entry.enabled || string.IsNullOrEmpty(entry.path) ||
                        !AssetDatabase.LoadAssetAtPath<SceneAsset>(entry.path)) continue;
                    ValidateSavedScene(entry.path);

                    // 校验这个场景引用的运行版预制体与相应设计资源。
                    foreach (var dependency in AssetDatabase.GetDependencies(entry.path))
                        if (dependency.EndsWith("-Player.prefab", StringComparison.Ordinal))
                            ChartCompiledAssets.ValidateGeneratedPrefab(dependency);
                }

                // Resources 内容可以在运行期不通过已构建场景直接加载。
                foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
                {
                    // 普通设计资产允许放在项目中供编辑，资源目录则会随 Player 打包。
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (path.Contains("/Resources/")) ValidatePrefab(path);
                }
            }
            catch (Exception exception)
            {
                // 保留原始错误里的资产定位信息并中断构建。
                throw new BuildFailedException(exception.Message);
            }
        }

        /// <summary>处理即将写入 Player 的临时场景。</summary>
        /// <param name="scene">构建器创建的场景副本。</param>
        /// <param name="report">这次 Player 构建的报告。</param>
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            // Unity 在其他导入场合也可能调用场景处理器。
            if (report == null || !scene.IsValid()) return;
            try
            {
                // 校验命令行明确指定但未列在 Build Settings 中的场景。
                ChartCompiledAssets.ValidateScene(scene);
                foreach (var root in scene.GetRootGameObjects()) ValidatePrefabReferences(root);

                // 移除这一临时场景中的编辑对象，不碰工程内保存的源场景。
                foreach (var source in ChartCompiledAssets.FindSources(scene))
                    if (source) UnityEngine.Object.DestroyImmediate(source.gameObject);
            }
            catch (Exception exception)
            {
                // 交由 Unity 报告构建失败，并提供对应的场景名称。
                throw new BuildFailedException($"{scene.path} / {exception.Message}");
            }
        }

        /// <summary>在隔离场景中重新读取实际已保存的作者输入。</summary>
        /// <param name="path">编译目标使用的场景资产。</param>
        private static void ValidateSavedScene(string path)
        {
            // 打开着的干净场景可以直接核对，带有未保存改动则指出具体位置。
            var opened = SceneManager.GetSceneByPath(path);
            if (opened.IsValid() && opened.isLoaded)
            {
                // 禁止使用未保存的作者配置得到旧运行时产物。
                if (opened.isDirty && ChartCompiledAssets.FindSources(opened).Count != 0)
                    throw new InvalidOperationException($"{path} 中的图表设置需要先保存。");
                ChartCompiledAssets.ValidateScene(opened);
                foreach (var root in opened.GetRootGameObjects()) ValidatePrefabReferences(root);
                return;
            }

            // 无需改动用户当前打开的场景集合就能读取构建列表。
#if UNITY_2021_3_OR_NEWER
            var preview = EditorSceneManager.OpenPreviewScene(path);
#else
            // 旧版 Unity 临时附加打开场景，并在核对后恢复工作区。
            var previous = SceneManager.GetActiveScene();
            var preview = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
#endif
            try
            {
                // 旧版和新版 Unity 使用同一个配置校验入口。
                ChartCompiledAssets.ValidateScene(preview);
                foreach (var root in preview.GetRootGameObjects()) ValidatePrefabReferences(root);
            }
            finally
            {
                // 校验完成后关闭临时打开的场景。
#if UNITY_2021_3_OR_NEWER
                EditorSceneManager.ClosePreviewScene(preview);
#else
                // 恢复原来的活动场景，再关掉仅用于校验的附加场景。
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(preview, true);
#endif
            }
        }

        /// <summary>查找场景组件中可能被运行期实例化的持久预制体引用。</summary>
        /// <param name="root">场景中的一个根对象。</param>
        private static void ValidatePrefabReferences(GameObject root)
        {
            // 编辑子树只保存源对象和资源引用，构建前会整体剥离。
            foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                // 一般场景实例中的对象引用不会指向 Project 内的预制体。
                if (!component || ChartAuthoringHierarchy.FindAncestor<ChartAuthoring>(component)) continue;
                var property = new SerializedObject(component).GetIterator();
                while (property.Next(true))
                {
                    // 仅受影响的可动态加载预制体需要通过产物验证。
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var value = property.objectReferenceValue;
                    if (!(value is Component) && !(value is GameObject)) continue;
                    if (!EditorUtility.IsPersistent(value)) continue;
                    var path = AssetDatabase.GetAssetPath(value);
                    if (path.EndsWith(".prefab", StringComparison.Ordinal)) ValidatePrefab(path);
                }
            }
        }

        /// <summary>确认 Player 引用的预制体可以安全地运行时实例化。</summary>
        /// <param name="path">Resources 或场景组件实际引用的资源路径。</param>
        private static void ValidatePrefab(string path)
        {
            // 用资产类型判断来源，避免依据名称误判普通运行时对象。
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (root && root.GetComponentInChildren<ChartAuthoring>(true))
                throw new InvalidOperationException($"{path} 是图表设计预制体，请引用 Compiled 中生成的运行版。");
            ChartCompiledAssets.ValidateGeneratedPrefab(path);
        }
    }
}
