using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JH
{
    /// <summary>保存图表定义和由设计预制体生成的运行版资产。</summary>
    public static class ChartCompiledAssets
    {
        /// <summary>存放编译得到的资产的同级子目录。</summary>
        private const string OutputDirectory = "Compiled";

        /// <summary>保存场景中每一棵编辑树的有效配置。</summary>
        /// <param name="scene">刚刚保存的图表场景。</param>
        /// <returns>需要把生成引用随场景一同保存时返回 true。</returns>
        public static bool UpdateSceneDefinitions(Scene scene)
        {
            // 场景数据只使用当前已经确定的输入，不触碰其他打开的场景。
            if (!scene.IsValid() || !scene.isLoaded || !IsSourcePath(scene.path)) return false;
            var sources = FindSources(scene);
            if (sources.Count == 0) return false;

            // 预先核对整批配置，再为实际改变的图表写入资产。
            var definitions = CompileAll(sources);
            try
            {
                // 场景复制和同一预制体的多个实例使用独立源身份。
                bool changed = EnsureUniqueIds(sources);
                for (int index = 0; index < sources.Count; index++)
                {
                    // 按稳定路径更新配置，维持已被其他对象引用的资产 GUID。
                    var source = sources[index];
                    var compiled = FindInherited(source, definitions[index]) ?? Publish(scene.path, source, definitions[index]);
                    changed |= Bind(source, compiled);
                }
                if (changed) EditorSceneManager.MarkSceneDirty(scene);
                return changed;
            }
            finally
            {
                // 写入后立即释放整批编译时使用的内存对象。
                Release(definitions);
            }
        }

        /// <summary>派生一份可以从 Player 动态实例化的干净预制体。</summary>
        /// <param name="sourcePath">包含真实编辑层级的设计预制体路径。</param>
        /// <returns>生成的 Player 预制体路径，普通预制体返回空值。</returns>
        public static string UpdatePrefab(string sourcePath)
        {
            // 跳过这套工具生成的运行版及包里的只读输入。
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (!IsSourcePath(sourcePath) || !asset) return null;
            int chartCount = asset.GetComponentsInChildren<ChartAuthoring>(true).Length;
            if (chartCount == 0) return null;

            // 已导出的预制体只有来源或生成资源变化时才需要重写。
            string outputPath = OutputPath(sourcePath, "Player.prefab");
            string stamp = PrefabStamp(sourcePath);
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(outputPath);
            var existingImporter = AssetImporter.GetAtPath(outputPath);
            if (existing && existingImporter != null && existingImporter.userData == stamp &&
                HasRuntimeDefinitions(existing, sourcePath, chartCount)) return outputPath;

            // 使用隔离的预制体场景读取已保存的编辑对象和变体覆盖。
            var root = PrefabUtility.LoadPrefabContents(sourcePath);
            try
            {
                // 先检查任一图表是否存在配置问题，再写入生成资产。
                var sources = new List<ChartAuthoring>(root.GetComponentsInChildren<ChartAuthoring>(true));
                var definitions = CompileAll(sources);
                try
                {
                    // 输出预制体使用独立图表配置并保留源预制体的实际显示组件。
                    EnsureUniqueIds(sources);
                    for (int index = 0; index < sources.Count; index++)
                    {
                        // 运行版图表引用的是当前预制体解析出来的定义。
                        var source = sources[index];
                        var compiled = Publish(sourcePath, source, definitions[index]);
                        Bind(source, compiled);
                    }

                    // 展开变体和嵌套实例，运行版保存为独立预制体。
                    UnpackInstances(root);
                    foreach (var source in sources)
                        if (source) UnityEngine.Object.DestroyImmediate(source.gameObject);

                    // 缓存已保存的设计资源摘要，增量构建可据此定位过期的产物。
                    PrefabUtility.SaveAsPrefabAsset(root, outputPath, out bool saved);
                    if (!saved) throw new InvalidOperationException($"无法保存运行版预制体 {outputPath}。");
                    var importer = AssetImporter.GetAtPath(outputPath);
                    if (importer != null && importer.userData != stamp)
                    {
                        // 只在构建来源改变时写入导入记录。
                        importer.userData = stamp;
                        importer.SaveAndReimport();
                    }
                    return outputPath;
                }
                finally
                {
                    // 关闭预制体编辑副本之前先释放临时定义。
                    Release(definitions);
                }
            }
            finally
            {
                // 保持打开的 Prefab Stage 和设计预制体原样。
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>确认源场景中使用的配置产物存在且与当前输入一致。</summary>
        /// <param name="scene">将要构建的场景。</param>
        public static void ValidateScene(Scene scene)
        {
            // 构建步骤使用实际盘上输入重新计算摘要。
            foreach (var source in FindSources(scene))
            {
                // 核对实际 Player 持有的配置引用与作者对象的产物登记。
                var compiled = source.Compiled;
                string location = $"{scene.path} / {source.Chart?.name ?? source.name}";
                if (!compiled || !source.Chart || source.Chart.Definition != compiled)
                    throw new InvalidOperationException($"{location} 缺少图表编译产物，请保存场景。");
                var current = ChartDefinitionCompiler.Compile(source);
                try
                {
                    // 每个使用的配置通过实际输入的摘要独立校验。
                    if (current.SourceHash != compiled.SourceHash)
                        throw new InvalidOperationException($"{location} 的图表编译产物过期，请保存场景。");
                }
                finally
                {
                    // 构建校验不保留任何内存资产。
                    UnityEngine.Object.DestroyImmediate(current);
                }
            }
        }

        /// <summary>查出场景里所有可能参与编辑或生成的图表源。</summary>
        /// <param name="scene">要查找的场景。</param>
        /// <returns>包含非激活图表在内的编辑源。</returns>
        internal static List<ChartAuthoring> FindSources(Scene scene)
        {
            // 场景根顺序也是源对象的稳定处理顺序。
            var result = new List<ChartAuthoring>();
            if (!scene.IsValid() || !scene.isLoaded) return result;
            foreach (var gameObject in scene.GetRootGameObjects())
                result.AddRange(gameObject.GetComponentsInChildren<ChartAuthoring>(true));
            return result;
        }

        /// <summary>确认生成预制体与它所使用的设计预制体一致。</summary>
        /// <param name="path">参与构建的运行版预制体。</param>
        internal static void ValidateGeneratedPrefab(string path)
        {
            // 根据导入记录反查设计资源，覆盖构建缓存跳过场景回调的情况。
            var importer = AssetImporter.GetAtPath(path);
            string data = importer?.userData;
            if (string.IsNullOrEmpty(data) || !data.StartsWith("JChart:", StringComparison.Ordinal)) return;
            var parts = data.Split(':');
            string input = parts.Length == 3 ? AssetDatabase.GUIDToAssetPath(parts[1]) : null;
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var source = string.IsNullOrEmpty(input) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(input);
            int charts = source ? source.GetComponentsInChildren<ChartAuthoring>(true).Length : 0;
            if (charts == 0 || PrefabStamp(input) != data || !HasRuntimeDefinitions(existing, input, charts))
                throw new InvalidOperationException($"{path} 的图表运行版预制体过期或缺少定义，请保存设计预制体 {input}。");
        }

        /// <summary>检查运行版预制体的图表配置是否完整。</summary>
        /// <param name="root">自动生成的预制体根对象。</param>
        /// <param name="input">对应的设计预制体路径。</param>
        /// <param name="count">该设计中应生成定义的编辑树数量。</param>
        /// <returns>每张作者图表均引用独立定义且没有编辑树时返回 true。</returns>
        private static bool HasRuntimeDefinitions(GameObject root, string input, int count)
        {
            // 检查剥离结果和设计身份，忽略预制体里用代码管理的额外图表。
            if (!root || root.GetComponentInChildren<ChartAuthoring>(true)) return false;
            string prefix = AssetDatabase.AssetPathToGUID(input) + "-";
            var definitions = new HashSet<ChartDefinition>();
            foreach (var chart in root.GetComponentsInChildren<PlotChart>(true))
            {
                // 同一份定义不能掩盖另一张图表缺少配置的问题。
                var definition = chart.Definition;
                if (!definition || string.IsNullOrEmpty(definition.SourceHash)) continue;
                string name = Path.GetFileName(AssetDatabase.GetAssetPath(definition));
                if (name.StartsWith(prefix, StringComparison.Ordinal)) definitions.Add(definition);
            }
            return definitions.Count == count;
        }

        /// <summary>判断路径是否可作为需要编译的项目资产。</summary>
        /// <param name="path">刚刚保存或导入的资源路径。</param>
        /// <returns>位于工程 Assets 中的源场景或预制体时返回 true。</returns>
        internal static bool IsSourcePath(string path)
        {
            // 生成文件与只读包不反馈到新的作者编译任务。
            return !string.IsNullOrEmpty(path) && path.StartsWith("Assets/", StringComparison.Ordinal) &&
                !path.EndsWith("-Player.prefab", StringComparison.Ordinal);
        }

        /// <summary>更新源图表编辑对象与绘图区中的生成资产引用。</summary>
        /// <param name="source">被编译的源对象。</param>
        /// <param name="definition">供 Player 读取的配置产物。</param>
        /// <returns>需要随场景保存引用时返回 true。</returns>
        private static bool Bind(ChartAuthoring source, ChartDefinition definition)
        {
            // 更新同一资产的内容时无需重写任何场景或预制体引用。
            if (source.Compiled == definition && source.Chart.Definition == definition) return false;
            source.SetCompiledDefinition(definition);
            EditorUtility.SetDirty(source);
            PrefabUtility.RecordPrefabInstancePropertyModifications(source);

            // 序列化入口保留在现有图表组件上，兼容旧场景和预制体的脚本 GUID。
            var serialized = new SerializedObject(source.Chart);
            serialized.FindProperty("definition").objectReferenceValue = definition;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(source.Chart);
            return true;
        }

        /// <summary>为未改变图表配置的场景实例取得其设计预制体的编译资源。</summary>
        /// <param name="source">当前场景里的图表编辑树。</param>
        /// <param name="current">合并所有实例覆盖之后实际得到的配置。</param>
        /// <returns>可由这个场景实例共享的运行配置，存在独立覆盖时返回空值。</returns>
        private static ChartDefinition FindInherited(ChartAuthoring source, ChartDefinition current)
        {
            // 预制体实例把数据和外观确实改变后才拥有自己的配置。
            if (!PrefabUtility.IsPartOfPrefabInstance(source)) return null;
            var original = PrefabUtility.GetCorrespondingObjectFromSource(source);
            var path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(source);
            if (!original || string.IsNullOrEmpty(path)) return null;

            // 使用当前变体或基础预制体自身已生成的资源。
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string guid = AssetDatabase.AssetPathToGUID(path);
            var inherited = AssetDatabase.LoadAssetAtPath<ChartDefinition>(
                $"{parent}/{OutputDirectory}/{guid}-{original.AuthoringId}.asset");
            return inherited && inherited.SourceHash == current.SourceHash ? inherited : null;
        }

        /// <summary>将经过验证的配置发布到固定的生成路径。</summary>
        /// <param name="sourcePath">这张图所在的场景或预制体资产。</param>
        /// <param name="source">需要绑定配置的编辑树。</param>
        /// <param name="current">本轮编译得到的内存定义。</param>
        /// <returns>已经存在于 Assets 中的配置。</returns>
        private static ChartDefinition Publish(string sourcePath, ChartAuthoring source, ChartDefinition current)
        {
            // 位置基于源资产的 GUID 与图表身份，避免复制或变体误写共享配置。
            string path = OutputPath(sourcePath, source.AuthoringId + ".asset");
            var compiled = AssetDatabase.LoadAssetAtPath<ChartDefinition>(path);
            if (compiled && compiled.SourceHash == current.SourceHash) return compiled;
            if (!compiled)
            {
                // 仅在首次保存这种配置时分配新的资源 GUID。
                compiled = ScriptableObject.CreateInstance<ChartDefinition>();
                AssetDatabase.CreateAsset(compiled, path);
            }

            // 写入 Unity 的类型化记录与材质引用，保留此前发布的资源身份。
            compiled.CopyContentsFrom(current);
            EditorUtility.SetDirty(compiled);
#if UNITY_2021_2_OR_NEWER
            AssetDatabase.SaveAssetIfDirty(compiled);
#else
            AssetDatabase.SaveAssets();
#endif
            return compiled;
        }

        /// <summary>确保同一个源文件内的图表编辑树可以分别发布。</summary>
        /// <param name="sources">属于同一个场景或预制体的编辑树。</param>
        /// <returns>实际生成过新身份时返回 true。</returns>
        private static bool EnsureUniqueIds(IReadOnlyList<ChartAuthoring> sources)
        {
            // 原生复制以及拖入多份实例都可能带来重复的局部身份。
            var used = new HashSet<string>(StringComparer.Ordinal);
            bool changed = false;
            foreach (var source in sources)
            {
                // 兼顾预置的样例标识和新建图表使用的随机标识。
                string id = source.AuthoringId;
                if (!string.IsNullOrEmpty(id) && id.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
                    used.Add(id)) continue;

                // 只为当前文件中的重复项分配新值，其现有图元身份保持有效。
                id = Guid.NewGuid().ToString("N");
                used.Add(id);
                source.Configure(source.Chart, id, source.Preview);
                EditorUtility.SetDirty(source);
                PrefabUtility.RecordPrefabInstancePropertyModifications(source);
                changed = true;
            }
            return changed;
        }

        /// <summary>获取一个源资产所派生的 Unity 资产路径。</summary>
        /// <param name="source">图表所在的源资产。</param>
        /// <param name="suffix">区分配置与预制体的文件名后半段。</param>
        /// <returns>生成目录中的可写 Unity 资产路径。</returns>
        private static string OutputPath(string source, string suffix)
        {
            // 生成资源与样例或用户场景保持在同一可移动目录中。
            string parent = Path.GetDirectoryName(source).Replace('\\', '/');
            string folder = parent + "/" + OutputDirectory;
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(parent, OutputDirectory);
            return folder + "/" + AssetDatabase.AssetPathToGUID(source) + "-" + suffix;
        }

        /// <summary>记录用于验证的源预制体及其依赖摘要。</summary>
        /// <param name="source">设计预制体的路径。</param>
        /// <returns>可以在构建时重新计算的预制体导入记录。</returns>
        private static string PrefabStamp(string source)
        {
            // 素材、基础预制体和变体配置的更新均影响来源记录。
            return $"JChart:{AssetDatabase.AssetPathToGUID(source)}:{AssetDatabase.GetAssetDependencyHash(source)}";
        }

        /// <summary>将隔离预制体中所有嵌套实例转换为导出的普通对象。</summary>
        /// <param name="gameObject">即将导出为运行版的预制体根对象。</param>
        private static void UnpackInstances(GameObject gameObject)
        {
            // 展开后可以单独剥离在源预制体中定义的编辑子树。
            if (PrefabUtility.IsAnyPrefabInstanceRoot(gameObject))
                PrefabUtility.UnpackPrefabInstance(gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (Transform child in gameObject.transform) UnpackInstances(child.gameObject);
        }

        /// <summary>在任何持久化修改前编译一份全图的定义集合。</summary>
        /// <param name="sources">同一个场景或预制体需要处理的图表。</param>
        /// <returns>已经通过运行时检查的内存配置。</returns>
        private static ChartDefinition[] CompileAll(IReadOnlyList<ChartAuthoring> sources)
        {
            // 任意一张图的输入无效时都保留原来的持久化结果。
            var definitions = new ChartDefinition[sources.Count];
            try
            {
                // 一个绘图区只能由一棵编辑树生成配置。
                var charts = new HashSet<PlotChart>();
                for (int index = 0; index < definitions.Length; index++)
                {
                    // 在发布任何资源前报告重复归属及当前对象名称。
                    var source = sources[index];
                    if (source.Chart && !charts.Add(source.Chart))
                        throw new InvalidOperationException($"{source.Chart.name} 同时关联了多个图表编辑对象。");
                    definitions[index] = ChartDefinitionCompiler.Compile(source);
                }
                return definitions;
            }
            catch
            {
                // 清理已经完成的配置，再交还原始错误。
                Release(definitions);
                throw;
            }
        }

        /// <summary>释放一轮编辑器编译使用的全部临时配置。</summary>
        /// <param name="definitions">可能尚未完全生成的内存配置。</param>
        private static void Release(IEnumerable<ChartDefinition> definitions)
        {
            // 避免 IDE 反复保存时保留已经写入的临时 Unity 对象。
            foreach (var definition in definitions)
                if (definition) UnityEngine.Object.DestroyImmediate(definition);
        }
    }
}
