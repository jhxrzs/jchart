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
        /// <summary>等待生成编译引用的场景。</summary>
        private static readonly HashSet<Scene> Scenes = new HashSet<Scene>();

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
                // 场景保存后再次检查是否立即出现新的未保存编辑。
                var scenes = new List<Scene>(Scenes);
                Scenes.Clear();
                foreach (var scene in scenes)
                {
                    // 图表编译从一次已完成的保存开始，避免覆盖用户后续的新编辑。
                    if (!scene.isLoaded || scene.isDirty) continue;
                    try
                    {
                        // 首次绑定或场景复制时只补写由工具生成的引用。
                        if (ChartCompiledAssets.UpdateSceneDefinitions(scene))
                            EditorSceneManager.SaveScene(scene);
                    }
                    catch (Exception exception)
                    {
                        // 保留作者源内容，构建门禁还会阻止过期产物进入 Player。
                        Debug.LogError($"JChart 无法编译 {scene.path}。{exception.Message}");
                    }
                }

                // 运行版预制体依据导入后的最终层级生成。
                var prefabs = new List<string>(Prefabs);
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
            }
            finally
            {
                // 下一轮保存可以重新进入队列。
                _publishing = false;
            }
        }

        /// <summary>收到一次正常的 Unity 场景保存后登记图表编译。</summary>
        /// <param name="scene">刚保存到磁盘的场景。</param>
        private static void OnSceneSaved(Scene scene)
        {
            // 嵌套的派生引用保存不注册新任务。
            if (_publishing || !ChartCompiledAssets.IsSourcePath(scene.path)) return;
            Scenes.Add(scene);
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
