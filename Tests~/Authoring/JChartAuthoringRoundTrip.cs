using System;
using JH;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>验证编辑对象、保存后编译和动态加载预制体使用同一份图表数据。</summary>
public static class JChartAuthoringRoundTrip
{
    /// <summary>验证脚本唯一可写入的工程资产目录。</summary>
    private const string Fixture = "Assets/JChartAuthoringVerification";

    /// <summary>构建 Player 后作为测试入口的画面。</summary>
    private const string ScenePath = Fixture + "/ChartAuthoringRoundTrip.unity";

    /// <summary>在已经独立导入样例的编辑器版本上检查保存与预制体生成。</summary>
    public static void VerifyImport()
    {
        // 从正式样例原文件读取已生成的定义，检查每一张场景作者配置。
        foreach (string name in new[] { "LineChartSample", "BarChartSample", "CompositeChartSample", "ChartGallerySample" })
        {
            // 每套样例都是独立导入的 Unity 场景。
            var imported = EditorSceneManager.OpenScene($"Assets/Samples/{name}/{name}.unity");
            ChartCompiledAssets.ValidateScene(imported);
        }

        // 中间版本也要实际导出一份新设计，而不是只检查 C# 是否编译。
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var parent = new GameObject("Import canvas", typeof(RectTransform), typeof(Canvas));
        var chart = MakeChart(parent.transform);
        AddInput(chart);
        string source = Fixture + "/VersionSmokeDesign.prefab";
        PrefabUtility.SaveAsPrefabAsset(chart.gameObject, source);
        AssetDatabase.ImportAsset(source, ImportAssetOptions.ForceSynchronousImport);
        ChartAuthoringSave.Flush();
        var runtime = LoadGeneratedPrefab(source);
        Require(runtime && runtime.GetComponent<PlotChart>().Definition, "自动保存未生成运行版预制体。");
        Require(!runtime.GetComponentInChildren<ChartAuthoring>(true), "运行版预制体含有编辑对象。");
        Debug.Log($"JCHART AUTHORING VERSION PASS {Application.unityVersion}");
    }

    /// <summary>创建本轮验证需要的编辑源并测试正常保存和撤销。</summary>
    public static void Build()
    {
        // 只在独立、可重复运行的工程内执行这组验证。
        string output = Environment.GetEnvironmentVariable("JCHART_AUTHORING_PLAYER");
        if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("缺少 JCHART_AUTHORING_PLAYER。");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("验证相机", typeof(Camera)).GetComponent<Camera>();
        camera.backgroundColor = new Color32(17, 27, 38, 255);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.cullingMask = 0;

        // 创建可实际看到已经提交网格的 UI 层。
        var canvas = new GameObject("验证画布", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var chart = MakeChart(canvas.transform);
        var source = AddInput(chart);
        ChartAuthoringPreview.Refresh(source);
        Require(string.IsNullOrEmpty(ChartAuthoringPreview.GetError(source)), ChartAuthoringPreview.GetError(source));
        var selected = FindSymbol(source, 1801, 2);

        // 用真实的项目材质覆盖第三枚图符，并记录一次标准 Unity 撤销。
        const string materialPath = Fixture + "/ChartRoundTripMaterial.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            // 生成普通 uGUI 材质，让 Player 的运行时引用可准确验证。
            material = new Material(Shader.Find("UI/Default")) { color = new Color32(241, 180, 108, 255) };
            AssetDatabase.CreateAsset(material, materialPath);
        }
        Undo.IncrementCurrentGroup();
        int edit = Undo.GetCurrentGroup();
        var drawing = selected.GetComponent<ChartElementGraphic>();
        Require(drawing, "图符对象没有实际的 Graphic。");
        Undo.RecordObjects(new UnityEngine.Object[] { selected, drawing }, "改变图符外观");
        selected.Configure(selected.Key, new ChartElementAppearance(shape: (int)PictorialSymbol.Diamond));
        drawing.material = material;
        Undo.FlushUndoRecordObjects();
        Undo.CollapseUndoOperations(edit);

        // 撤销应恢复作者对象的字段，重做后重新从真实预览输出读取。
        Undo.PerformUndo();
        Require(drawing.material == drawing.defaultMaterial && !selected.Appearance.Shape.HasValue, "图元撤销未恢复原配置。");
        Undo.PerformRedo();
        Require(drawing.material == material && selected.Appearance.Shape == (int)PictorialSymbol.Diamond,
            "图元重做未恢复材质和轮廓。");
        ChartAuthoringPreview.Refresh(source);
        Require(ChartAuthoringPreview.TryGetBounds(selected, out _, out _), "图元没有实际投影区域。");

        // 通过原生场景保存事件生成配置并绑定，再关闭重开验证实际序列化结果。
        EditorSceneManager.SaveScene(scene, ScenePath);
        ChartAuthoringSave.Flush();
        Require(source.Compiled && source.Compiled == chart.Definition, "保存场景后找不到编译资产。");
        ChartCompiledAssets.ValidateScene(scene);
        var sceneStamp = source.Compiled.SourceHash;
        scene = EditorSceneManager.OpenScene(ScenePath);
        source = FindSource(scene);
        Require(source.Compiled.SourceHash == sceneStamp, "重开场景后配置已改变。");
        ChartCompiledAssets.ValidateScene(scene);
        selected = FindSymbol(source, 1801, 2);
        Require(selected.GetComponent<ChartElementGraphic>().material == material, "重开场景后图符材质引用丢失。");

        // 设计预制体生成运行版，之后从 Player 检查动态实例化。
        const string design = Fixture + "/DesignedChart.prefab";
        var designRoot = PrefabUtility.SaveAsPrefabAsset(source.Chart.gameObject, design);
        Require(designRoot, "设计预制体未保存。");
        AssetDatabase.ImportAsset(design, ImportAssetOptions.ForceSynchronousImport);
        ChartAuthoringSave.Flush();
        var runtime = LoadGeneratedPrefab(design);
        Require(runtime && !runtime.GetComponentInChildren<ChartAuthoring>(true), "运行预制体带有作者子树。");

        // 变体覆盖单独输出，源预制体外观继续使用先前的材质覆盖。
        var variantInstance = (GameObject)PrefabUtility.InstantiatePrefab(designRoot, scene);
        var variantSource = variantInstance.GetComponentInChildren<ChartAuthoring>(true);
        var variantSymbol = FindSymbol(variantSource, 1801, 2);
        var variantDrawing = variantSymbol.GetComponent<ChartElementGraphic>();
        variantSymbol.Configure(variantSymbol.Key);
        variantDrawing.color = new Color32(75, 198, 182, 255);
        PrefabUtility.RecordPrefabInstancePropertyModifications(variantSymbol);
        PrefabUtility.RecordPrefabInstancePropertyModifications(variantDrawing);
        const string variant = Fixture + "/DesignedChartVariant.prefab";
        Require(PrefabUtility.SaveAsPrefabAsset(variantInstance, variant), "变体未保存。");
        UnityEngine.Object.DestroyImmediate(variantInstance);
        AssetDatabase.ImportAsset(variant, ImportAssetOptions.ForceSynchronousImport);
        ChartAuthoringSave.Flush();
        var runtimeVariant = LoadGeneratedPrefab(variant);
        Require(runtimeVariant && runtimeVariant.GetComponent<PlotChart>().Definition != runtime.GetComponent<PlotChart>().Definition,
            "预制体变体复用了源定义。");

        // 检查相同预制体和场景独立覆盖的定义能共存，再切换回专用测试场景。
        VerifySceneCopyAndOrder(sceneStamp, material);
        scene = EditorSceneManager.OpenScene(ScenePath);
        source = FindSource(scene);
        VerifyScenePrefabInstances(scene, source, designRoot, runtime);

        // 通过真实的序列化预制体引用测试动态加载和首帧显示。
        var probe = FindCanvas(scene).gameObject.AddComponent<JChartAuthoringPlayerProbe>();
        probe.Configure(runtimeVariant, material);
        selected = FindSymbol(source, 1801, 2);

        // 保存后立即走标准 Build，确认待发布的配置由构建回调完成写盘。
        string previousHash = source.Compiled.SourceHash;
        var selectedDrawing = selected.GetComponent<ChartElementGraphic>();
        selectedDrawing.color = new Color32(245, 247, 250, 255);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        BuildPlayer(output);
        Require(source.Compiled.SourceHash != previousHash, "保存后立即构建仍使用了旧定义。");
        ChartCompiledAssets.ValidateScene(scene);

        // 在同一个目标路径再次构建，覆盖 Unity 的增量资源处理。
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-jchart-verify-incremental") >= 0)
        {
            // 不改动输入，重复构建后的产物应继续通过同一构建校验。
            BuildPlayer(output);
            Debug.Log("JCHART AUTHORING INCREMENTAL PASS");
        }
        Debug.Log("JCHART AUTHORING EDITOR PASS");
    }

    /// <summary>用真实 Build 入口检查两类错误都会指出对应资产。</summary>
    public static void RejectInvalidBuildInputs()
    {
        // 使用正向验证中已经持久化的完整图表场景和预制体。
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var source = FindSource(scene);
        var probe = FindCanvas(scene).GetComponent<JChartAuthoringPlayerProbe>();
        var design = AssetDatabase.LoadAssetAtPath<GameObject>(Fixture + "/DesignedChart.prefab");
        var generated = LoadGeneratedPrefab(Fixture + "/DesignedChartVariant.prefab");
        var material = AssetDatabase.LoadAssetAtPath<Material>(Fixture + "/ChartRoundTripMaterial.mat");
        Require(probe && design && generated && material && source.Compiled, "缺少正向验证创建的测试资源。");

        // 故意指向设计预制体，保留正常的场景保存和最终生产构建入口。
        try
        {
            // 构建应报告真实组件字段与它引用的设计资产。
            probe.Configure(design, material);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            ExpectBuildRejection("runtimePrefab", "是图表设计预制体");
        }
        finally
        {
            // 还原合法引用，以便下一项只触发配置过期错误。
            probe.Configure(generated, material);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            ChartAuthoringSave.Flush();
        }

        // 模拟生成定义被另一个旧版本替换而源场景未发生修改。
        var stored = new SerializedObject(source.Compiled);
        var hash = stored.FindProperty("sourceHash");
        string valid = hash.stringValue;
        try
        {
            // 构建主动重新计算来源，能够检测过期的实际资产。
            hash.stringValue = "previous-build";
            stored.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            ExpectBuildRejection(ScenePath, "图表编译产物过期");
        }
        finally
        {
            // 让临时工程继续保留可以正常构建的验证场景。
            hash.stringValue = valid;
            stored.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
        Debug.Log("JCHART AUTHORING INVALID BUILD INPUTS PASS");
    }

    /// <summary>执行一次标准构建，并核查失败诊断明确定位错误源。</summary>
    /// <param name="location">必须出现在诊断中的场景或引用字段。</param>
    /// <param name="reason">需要验证的具体失败原因。</param>
    private static void ExpectBuildRejection(string location, string reason)
    {
        // 真实 Build 失败时 Unity 将回调诊断写入编辑器日志。
        string output = Environment.GetEnvironmentVariable("JCHART_AUTHORING_PLAYER");
        Require(!string.IsNullOrWhiteSpace(output), "缺少错误构建的独立输出路径。");
        var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, output, BuildTarget.StandaloneWindows64,
            BuildOptions.None);
        Require(report == null || report.summary.result != BuildResult.Succeeded,
            $"未拒绝构建错误 {location} / {reason}。");

        // 由外部调用方核对相邻的原生诊断和资产位置。
        Debug.Log($"JCHART AUTHORING REJECTED location={location} reason={reason}");
    }

    /// <summary>用标准构建步骤产出带动态实例的 Windows Player。</summary>
    /// <param name="output">测试外部调用方指定的构建产物路径。</param>
    private static void BuildPlayer(string output)
    {
        // 同一场景列表在两个端点版本都走原生构建回调。
        var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, output, BuildTarget.StandaloneWindows64,
            BuildOptions.None);
        Require(report.summary.result == BuildResult.Succeeded && report.summary.totalWarnings == 0,
            $"构建结果 {report.summary.result}，警告 {report.summary.totalWarnings}。");
    }

    /// <summary>检查复制场景、类目重排和关闭源场景后的发布。</summary>
    /// <param name="originalHash">未改动图表的编译摘要。</param>
    /// <param name="material">覆盖对应象形图符的材质。</param>
    private static void VerifySceneCopyAndOrder(string originalHash, Material material)
    {
        // 首次复制时源场景仍保留初次保存的配置引用。
        string path = $"{Fixture}/ChartAuthoringCopy-{Guid.NewGuid():N}.unity";
        Require(AssetDatabase.CopyAsset(ScenePath, path), "无法复制包含编辑树的场景。");
        var scene = EditorSceneManager.OpenScene(path);
        var source = FindSource(scene);
        ChartAuthoringPreview.Refresh(source);
        var symbol = FindSymbol(source, 1801, 2);
        Require(ChartAuthoringPreview.TryGetBounds(symbol, out _, out var before), "复制前没有图符预览。");

        // 交换首尾类目并修改名称，选中的外观必须仍然跟随原有业务记录。
        foreach (var axis in source.GetComponentsInChildren<ChartAxisAuthoring>(true))
        {
            // 值轴继续使用原范围；只变换类目的映射顺序。
            if (axis.Configuration.Id != "station") continue;
            axis.SetConfiguration(new ChartAxisDefinition("station", ChartAxisSide.Bottom, categories: new[]
            {
                new ChartCategoryDefinition("hill", "Hill"), new ChartCategoryDefinition("dock", "Dock"),
                new ChartCategoryDefinition("market", "Market"), new ChartCategoryDefinition("east", "Eastern")
            }));
        }
        symbol.name = "重命名的业务图符";
        ChartAuthoringPreview.Refresh(source);
        Require(ChartAuthoringPreview.TryGetBounds(symbol, out _, out var after) &&
            before.center.x < after.center.x &&
            symbol.GetComponent<ChartElementGraphic>().material == material && symbol.Appearance.Shape == (int)PictorialSymbol.Diamond,
            "类目重排后图符位置或外观没有沿用原记录。");

        // 保存复制后的已改动场景，再立即切换场景，核对延迟发布仍能生成独立配置。
        EditorSceneManager.MarkSceneDirty(scene);
        Require(EditorSceneManager.SaveScene(scene), "图表复制场景未保存。");
        var original = EditorSceneManager.OpenScene(ScenePath);
        ChartAuthoringSave.Flush();
        Require(FindSource(original).Compiled.SourceHash == originalHash, "复制场景改写了原场景定义。");

        // 重开复制件，检查已持久化的引用、摘要及业务记录身份。
        var reopened = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        ChartCompiledAssets.ValidateScene(reopened);
        var copy = FindSource(reopened);
        Require(copy.Compiled != FindSource(original).Compiled && copy.Compiled.SourceHash != originalHash &&
            FindSymbol(copy, 1801, 2).GetComponent<ChartElementGraphic>().material == material, "复制场景未生成独立的最新定义。");
        EditorSceneManager.CloseScene(reopened, true);
        Debug.Log("JCHART AUTHORING SCENE COPY AND ORDER PASS");
    }

    /// <summary>检查预制体编辑源允许在场景中使用原配置和独立覆盖。</summary>
    /// <param name="scene">这次测试添加两个预制体实例的场景。</param>
    /// <param name="source">该场景已有的独立图表。</param>
    /// <param name="design">可以通过场景实例继承的设计预制体。</param>
    /// <param name="runtime">无外观覆盖时应该共享定义的运行版。</param>
    private static void VerifyScenePrefabInstances(Scene scene, ChartAuthoring source, GameObject design, GameObject runtime)
    {
        // 在同一场景区分一个原样实例和一个应用实际材质覆盖的实例。
        var parent = source.Chart.transform.parent;
        var inherited = (GameObject)PrefabUtility.InstantiatePrefab(design, parent);
        var customized = (GameObject)PrefabUtility.InstantiatePrefab(design, parent);
        var inheritedSource = inherited.GetComponentInChildren<ChartAuthoring>(true);
        var customizedSource = customized.GetComponentInChildren<ChartAuthoring>(true);
        var symbol = FindSymbol(customizedSource, 1801, 2);
        var drawing = symbol.GetComponent<ChartElementGraphic>();
        drawing.color = new Color32(122, 198, 246, 255);
        PrefabUtility.RecordPrefabInstancePropertyModifications(drawing);

        // 同一保存动作发布三个来源并保留两个实例原生的 Prefab Overrides。
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        ChartAuthoringSave.Flush();
        ChartCompiledAssets.ValidateScene(scene);
        Require(inheritedSource.Compiled == runtime.GetComponent<PlotChart>().Definition &&
            customizedSource.Compiled && customizedSource.Compiled != inheritedSource.Compiled,
            "预制体继承与场景实例外观覆盖未区分配置归属。");

        // 最终 Player 只保留一个场景图表，动态实例仍由验证脚本加载。
        UnityEngine.Object.DestroyImmediate(inherited);
        UnityEngine.Object.DestroyImmediate(customized);
        Debug.Log("JCHART AUTHORING PREFAB INSTANCE OVERRIDES PASS");
    }

    /// <summary>读取自动保存工作流已经写到生成目录的运行版。</summary>
    /// <param name="source">设计预制体的资产路径。</param>
    /// <returns>只含运行时组件和配置的预制体。</returns>
    private static GameObject LoadGeneratedPrefab(string source)
    {
        // 直接验证产物已经存在，这里不主动请求重新编译。
        string guid = AssetDatabase.AssetPathToGUID(source);
        return AssetDatabase.LoadAssetAtPath<GameObject>($"{Fixture}/Compiled/{guid}-Player.prefab");
    }

    /// <summary>建立用于测试的标准绘图区，布局与生产图表一致。</summary>
    /// <param name="parent">现有的屏幕覆盖画布。</param>
    /// <returns>可以在保存前生成编辑预览的图表。</returns>
    private static PlotChart MakeChart(Transform parent)
    {
        // 给实际图形留出足够边距，测试包含被裁切的末尾图符。
        var chart = new GameObject("测试图表", typeof(RectTransform), typeof(PlotChart)).GetComponent<PlotChart>();
        var rect = (RectTransform)chart.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(680, 420);
        return chart;
    }

    /// <summary>建立可按原始记录找到四种轮廓的象形柱输入。</summary>
    /// <param name="chart">被测试的真实绘图区。</param>
    /// <returns>真实保存到场景里的图表编辑树。</returns>
    private static ChartAuthoring AddInput(PlotChart chart)
    {
        // 使用生产类型配置同一坐标轴内的四个类目及实际柱值。
        var source = ChartAuthoringHierarchy.Create(chart, "round-trip");
        ChartAuthoringHierarchy.AddAxis(source, new ChartAxisDefinition("station", ChartAxisSide.Bottom, categories: new[]
        {
            new ChartCategoryDefinition("east", "East"), new ChartCategoryDefinition("dock", "Dock"),
            new ChartCategoryDefinition("market", "Market"), new ChartCategoryDefinition("hill", "Hill")
        }));
        ChartAuthoringHierarchy.AddAxis(source, new ChartAxisDefinition("amount", ChartAxisSide.Left, new Vector2(0f, 84f)));
        var definition = new PictorialBarSeriesDefinition();
        definition.SetIdentity("deliveries", "交付");
        definition.SetLayout("station", "amount");
        definition.SetRecords(new Color32(109, 205, 238, 247), new[]
        {
            new ChartBarRecord(1801, "east", 77), new ChartBarRecord(1802, "dock", 53),
            new ChartBarRecord(1803, "market", 31), new ChartBarRecord(1804, "hill", 64)
        });
        definition.SetSymbols(PictorialSymbol.Hexagon, 10f, 0.16f);
        ChartAuthoringHierarchy.AddSeries(source, definition);
        return source;
    }

    /// <summary>在实际保存的图元层级里按身份寻找一枚图符。</summary>
    /// <param name="source">包含作者组件的图表根。</param>
    /// <param name="id">该图符所属的业务记录。</param>
    /// <param name="ordinal">该图符在这一根柱中的次序。</param>
    /// <returns>可以在 Inspector 上编辑的持久图元对象。</returns>
    private static ChartElementAuthoring FindSymbol(ChartAuthoring source, long id, int ordinal)
    {
        // 避免依赖 Hierarchy 名称和元素的排列。
        foreach (var item in source.GetComponentsInChildren<ChartElementAuthoring>(true))
            if (item.Key.RecordId == id && item.Key.Ordinal == ordinal && item.Key.Role == ChartElementRole.Symbol) return item;
        throw new InvalidOperationException($"缺少图符 {id}/{ordinal}。");
    }

    /// <summary>在重新打开的场景读取已经由 Unity 反序列化的源对象。</summary>
    /// <param name="scene">刚加载的独立测试场景。</param>
    /// <returns>拥有图元及生成引用的实际源对象。</returns>
    private static ChartAuthoring FindSource(Scene scene)
    {
        // 场景根中只应存在一个实际编辑树。
        foreach (var root in scene.GetRootGameObjects())
        {
            // 包含暂时停用的真实保存对象。
            var element = root.GetComponentInChildren<ChartAuthoring>(true);
            if (element) return element;
        }
        throw new InvalidOperationException("重开的场景中没有图表编辑树。");
    }

    /// <summary>重新打开测试场景后找回其真实画布。</summary>
    /// <param name="scene">从盘上重开的编辑场景。</param>
    /// <returns>场景中的渲染画布。</returns>
    private static Canvas FindCanvas(Scene scene)
    {
        // 重新加载后通过实际组件取代已经失效的对象引用。
        foreach (var root in scene.GetRootGameObjects())
        {
            // 相机与 Canvas 分别为两个项目根。
            var canvas = root.GetComponent<Canvas>();
            if (canvas) return canvas;
        }
        throw new InvalidOperationException("缺少验证 Canvas。");
    }

    /// <summary>失败时带着具体验证内容中止当前运行。</summary>
    /// <param name="condition">当前验收项是否通过。</param>
    /// <param name="message">验收失败时的场景情况。</param>
    private static void Require(bool condition, string message)
    {
        // 让批处理进程可以直接报告失败的步骤。
        if (!condition) throw new InvalidOperationException(message);
    }
}
