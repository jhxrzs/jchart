using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JH
{
    /// <summary>在场景和预制体完成保存后自动同步图表运行资产。</summary>
    [InitializeOnLoad]
    public sealed class ChartAuthoringSave : AssetPostprocessor
    {
        /// <summary>等待生成编译引用的已保存场景路径。</summary>
        private static readonly HashSet<string> Scenes = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>等待检查运行版产物的预制体。</summary>
        private static readonly HashSet<string> Prefabs = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>写入派生引用或生成预制体期间屏蔽来自写入自身的事件。</summary>
        private static bool _publishing;

        /// <summary>在编辑器载入后订阅场景的真实保存事件。</summary>
        static ChartAuthoringSave()
        {
            // 预制体统一由导入入口捕获，包括 Prefab Stage 与脚本保存。
            EditorSceneManager.sceneSaved += OnSceneSaved;
        }

        /// <summary>在当前主线程同步已经保存的待处理图表资产。</summary>
        public static void Flush()
        {
            // 派生资产写盘可能再次触发导入或保存，保持单轮发布。
            if (_publishing) return;
            EditorApplication.delayCall -= Flush;
            _publishing = true;
            try
            {
                // 优先导出预制体，让同一轮保存的场景可以共享无覆盖的定义。
                var prefabs = CollectPrefabSources();
                Prefabs.Clear();
                foreach (var path in prefabs)
                {
                    // 单个预制体的出错不会中断其他图表资源同步。
                    try
                    {
                        // 普通 Unity 预制体会由资产处理入口直接跳过。
                        ChartCompiledAssets.UpdatePrefab(path);
                    }
                    catch (Exception exception)
                    {
                        // 包含具体资产路径，方便返回 Prefab Stage 修改。
                        Debug.LogError($"JChart 无法导出 {path}。{exception.Message}");
                    }
                }

                // 根据路径处理这轮保存，允许用户已经切换至其他场景。
                var scenes = new List<string>(Scenes);
                Scenes.Clear();
                foreach (var path in scenes)
                {
                    // 单个场景的编译出错时继续处理其他已保存源。
                    try
                    {
                        // 已关闭的场景也按最后一次保存处理。
                        UpdateSavedScene(path);
                    }
                    catch (Exception exception)
                    {
                        // 保留作者源内容，构建前仍会指出已经过期的产物。
                        Debug.LogError($"JChart 无法编译 {path}。{exception.Message}");
                    }
                }
            }
            finally
            {
                // 下一轮保存可以重新进入队列。
                _publishing = false;
            }
        }

        /// <summary>从刚保存的场景编译配置并把首次生成的引用写回。</summary>
        /// <param name="path">作者保存时的实际场景路径。</param>
        private static void UpdateSavedScene(string path)
        {
            // 已打开场景只使用刚刚保存的状态，避免写入用户随后开始的编辑。
            var scene = SceneManager.GetSceneByPath(path);
            if (scene.IsValid() && scene.isLoaded)
            {
                // 已经进入新一轮编辑的场景在下一次保存时重新进入队列。
                if (!scene.isDirty && ChartCompiledAssets.UpdateSceneDefinitions(scene))
                    EditorSceneManager.SaveScene(scene);
                return;
            }

            // 保存后马上切换场景时，从磁盘补齐已经保存的那份配置。
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path)) return;
            var previous = SceneManager.GetActiveScene();
            var reopened = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                // 只有首次绑定或场景另存为需要改写场景文件。
                if (ChartCompiledAssets.UpdateSceneDefinitions(reopened)) EditorSceneManager.SaveScene(reopened);
            }
            finally
            {
                // 还原用户原来的活动场景，关闭只为编译打开的临时场景。
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(reopened, true);
            }
        }

        /// <summary>收集刚保存的设计预制体及引用它们的已导出变体。</summary>
        /// <returns>需要核对运行版配置的设计预制体路径。</returns>
        private static List<string> CollectPrefabSources()
        {
            // 普通预制体和生成的运行版不触发设计资源扫描。
            var pending = new HashSet<string>(StringComparer.Ordinal);
            foreach (var path in Prefabs)
            {
                // 只有带有 JChart 源组件的设计预制体需要重新编译。
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset && asset.GetComponentInChildren<ChartAuthoring>(true)) pending.Add(path);
            }
            var sources = new List<string>(pending);
            if (pending.Count == 0) return sources;

            // 根据已经生成的配对资源定位实际受影响的变体或外层预制体。
            foreach (string guid in AssetDatabase.FindAssets("Player t:Prefab", new[] { "Assets" }))
            {
                // 只读取本编译器曾经导出的资源记录。
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path);
                string data = importer?.userData;
                if (string.IsNullOrEmpty(data) || !data.StartsWith("JChart:", StringComparison.Ordinal)) continue;
                var parts = data.Split(':');
                string design = parts.Length == 3 ? AssetDatabase.GUIDToAssetPath(parts[1]) : null;
                if (string.IsNullOrEmpty(design) || pending.Contains(design)) continue;

                // 基础预制体一经保存，依赖它的已发布运行版也会更新。
                foreach (string dependency in AssetDatabase.GetDependencies(design))
                {
                    // 外层预制体与变体直接从其完整已保存的层级重新编译。
                    if (!pending.Contains(dependency)) continue;
                    sources.Add(design);
                    break;
                }
            }
            return sources;
        }

        /// <summary>收到一次正常的 Unity 场景保存后登记图表编译。</summary>
        /// <param name="scene">刚保存到磁盘的场景。</param>
        private static void OnSceneSaved(Scene scene)
        {
            // 嵌套的派生引用保存不注册新任务。
            if (_publishing || !ChartCompiledAssets.IsSourcePath(scene.path)) return;
            Scenes.Add(scene.path);
            Delay();
        }

        /// <summary>读取发生变化的预制体资产，异步处理运行版输出。</summary>
        /// <param name="importedAssets">已导入的资产路径。</param>
        /// <param name="deletedAssets">已经删除的资产路径。</param>
        /// <param name="movedAssets">移动后的资源路径。</param>
        /// <param name="movedFromAssetPaths">资产移动前的旧路径。</param>
        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
            string[] movedAssets, string[] movedFromAssetPaths)
        {
            // 不在导入器回调中直接修改或保存其他 Unity 资产。
            if (_publishing) return;
            EnqueuePrefabs(importedAssets);
            EnqueuePrefabs(movedAssets);
            if (Prefabs.Count != 0) Delay();
        }

        /// <summary>只接收位于项目内的设计预制体路径。</summary>
        /// <param name="paths">这轮导入或移动成功的资产。</param>
        private static void EnqueuePrefabs(IEnumerable<string> paths)
        {
            // 生成的运行版不会成为下一个设计源。
            foreach (var path in paths)
                if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) && ChartCompiledAssets.IsSourcePath(path))
                    Prefabs.Add(path);
        }

        /// <summary>在当前序列化和导入过程之后完成待处理编译。</summary>
        private static void Delay()
        {
            // 一次连续保存只注册一个回调。
            EditorApplication.delayCall -= Flush;
            EditorApplication.delayCall += Flush;
        }
    }
}
