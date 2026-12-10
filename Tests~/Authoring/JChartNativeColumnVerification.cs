using System;
using System.IO;
using JH;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>检验组合图中的柱形在编辑器和 Windows Player 内均直接由 Image 绘制。</summary>
public static class JChartNativeColumnVerification
{
    /// <summary>独立回归工程导入的正式组合图场景路径。</summary>
    private const string SamplePath = "Assets/JChartNativeColumn/CompositeChartSample/CompositeChartSample.unity";

    /// <summary>放置此项回归写入的场景和资源。</summary>
    private const string Fixture = "Assets/JChartNativeColumn/Fixture";

    /// <summary>测试精灵和材质在独立 Player 内可从此目录加载。</summary>
    private const string PlayerResources = Fixture + "/Resources/JChartNativeColumn";

    /// <summary>经过保存后应由 Player 真实绘制的图像颜色。</summary>
    private static readonly Color32 PlayerColor = new Color32(72, 217, 142, 255);

    /// <summary>验证正常保存生成正式组合图使用的柱形配置。</summary>
    public static void CompileSample()
    {
        // 使用随包原始场景和真实 Scene 保存回调。
        var scene = EditorSceneManager.OpenScene(SamplePath);
        var column = FindColumn(scene, out var authoring, out _);
        ChartAuthoringPreview.Refresh(authoring);
        Require(string.IsNullOrEmpty(ChartAuthoringPreview.GetError(authoring)), "柱形预览出现错误。");
        Require(column.rectTransform.rect.width > 0f && column.rectTransform.rect.height > 0f,
            "柱形 Image 没有获得图表投影位置。");

        // 原生编辑组件保存后使用安装目录内生成的定义。
        EditorSceneManager.SaveScene(scene);
        ChartAuthoringSave.Flush();
        ChartCompiledAssets.ValidateScene(scene);
        Debug.Log($"JCHART NATIVE COLUMN GENERATED {Application.unityVersion} {AssetDatabase.GetAssetPath(authoring.Compiled)}");
    }

    /// <summary>检查原生 Image 负责实际绘制，并构建显示和隐藏两种保存结果。</summary>
    public static void VerifyAndBuild()
    {
        // 从包中实际导入的场景取出两根相邻且各自绘制的柱形。
        var scene = EditorSceneManager.OpenScene(SamplePath);
        var image = FindColumn(scene, out var authoring, out _);
        var neighbor = FindColumn(scene, out _, out _, 304);
        ChartAuthoringPreview.Refresh(authoring);
        Require(string.IsNullOrEmpty(ChartAuthoringPreview.GetError(authoring)), "初始编辑预览失败。");

        // 采样实际画面，核实关闭此 Image 后没有重复的柱形留在原系列网格里。
        var preview = RenderColumn(image, Environment.GetEnvironmentVariable("JCHART_NATIVE_COLUMN_CAPTURE"));
        Undo.IncrementCurrentGroup();
        Undo.RecordObject(image, "关闭柱形图像");
        image.enabled = false;
        Undo.FlushUndoRecordObjects();
        var hidden = RenderColumn(image);
        Require(ColorDistance(preview, hidden) > 60, $"关闭 Image 后柱形仍然可见。{preview} / {hidden}");
        Undo.PerformUndo();

        // 原生组件的撤销和颜色属性立即改变实际 Scene 绘制。
        var reverted = RenderColumn(image);
        Require(image.enabled && ColorDistance(preview, reverted) <= 8, "撤销未恢复原生柱形。");
        var initial = image.color;
        image.color = PlayerColor;
        Require(ColorDistance(preview, RenderColumn(image)) > 60, "原生 Image 的颜色没有更新 Scene 绘制。");
        image.color = initial;

        // 改变系列可见性时，整张图的布局也需要清除这个原生绘制区域。
        var series = authoring.Chart.GetSeries("capacity");
        series.Visible = false;
        Require(image.rectTransform.rect.size == Vector2.zero, "关闭系列后原生图像仍保留绘制区域。");
        series.Visible = true;
        Require(image.rectTransform.rect.width > 0f, "恢复系列后没有重新布局原生图像。");

        // 用真实项目资产验证 Image 的纹理、材质和停用状态都通过场景保存进入 Player。
        var (material, otherMaterial, sprite) = CreateAssets();
        VerifySeparateMaterials(image, neighbor, material, otherMaterial);
        string shownPath = CreateScenario("NativeColumnShown", material, otherMaterial, sprite, true);
        string hiddenPath = CreateScenario("NativeColumnHidden", material, otherMaterial, sprite, false);
        string output = Environment.GetEnvironmentVariable("JCHART_NATIVE_COLUMN_PLAYER");
        Require(!string.IsNullOrEmpty(output), "缺少独立测试 Player 的构建路径。");
        var report = BuildPipeline.BuildPlayer(new[] { shownPath, hiddenPath }, output, BuildTarget.StandaloneWindows64,
            BuildOptions.Development);
        Require(report.summary.result == BuildResult.Succeeded && report.summary.totalWarnings == 0,
            $"原生柱形构建结果 {report.summary.result}，警告 {report.summary.totalWarnings}。");
        Debug.Log($"JCHART NATIVE COLUMN EDITOR PASS {Application.unityVersion} shown={preview} hidden={hidden}");
    }

    /// <summary>为用户打开已经安装的组合图，并在 Hierarchy 里选中真实柱形。</summary>
    public static void OpenPreview()
    {
        // 使用正式样例，保持编辑模式和原生 Inspector。
        var scene = EditorSceneManager.OpenScene(SamplePath);
        var image = FindColumn(scene, out var authoring, out _);
        ChartAuthoringPreview.Refresh(authoring);
        Require(string.IsNullOrEmpty(ChartAuthoringPreview.GetError(authoring)), "无法建立柱形预览。");
        Selection.activeGameObject = image.gameObject;
        Require(Selection.activeGameObject == image.gameObject, "无法选中真实柱形对象。");

        // 为窗口框选整个图表，用户可直接检视柱形所在的位置。
        var view = SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView : EditorWindow.GetWindow<SceneView>();
        var corners = new Vector3[4];
        ((RectTransform)image.canvas.transform).GetWorldCorners(corners);
        var frame = new Bounds(corners[0], Vector3.zero);
        foreach (var corner in corners) frame.Encapsulate(corner);
        view.in2DMode = true;
        view.Frame(frame, true);
        EditorGUIUtility.PingObject(image.gameObject);
        view.Focus();
        Debug.Log($"JCHART NATIVE COLUMN OPEN {image.name} size={image.rectTransform.rect.size}");
    }

    /// <summary>使用相机真实绘制编辑画布，并读取柱身内部的一点颜色。</summary>
    /// <param name="image">正在核对的原生柱形图像。</param>
    /// <param name="capture">可选的完整预览截图输出位置。</param>
    /// <returns>柱形下部的实际像素值。</returns>
    private static Color32 RenderColumn(Image image, string capture = null)
    {
        // 真实样例由 World Space Canvas 提供编辑模式的可视布局。
        var canvas = image.GetComponentInParent<Canvas>();
        var surface = (RectTransform)canvas.transform;
        var camera = new GameObject("原生柱形验收相机").AddComponent<Camera>();
        var center = surface.TransformPoint(surface.rect.center);
        camera.transform.SetPositionAndRotation(center - surface.forward * 100f, surface.rotation);
        camera.enabled = false;
        camera.orthographic = true;
        camera.orthographicSize = surface.rect.height * Mathf.Abs(surface.lossyScale.y) * 0.52f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(13, 21, 31, 255);
        camera.allowHDR = false;
        camera.allowMSAA = false;

        // 使用独立纹理绘制真实 Canvas，同时保留原场景相机和全局渲染目标。
        var target = new RenderTexture(1360, 760, 24);
        var readback = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            // 全量提交 uGUI 后读取同一张实际画面中的柱身像素。
            Canvas.ForceUpdateCanvases();
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
            var rect = image.rectTransform;
            var position = camera.WorldToScreenPoint(rect.TransformPoint(new Vector3(0f, -0.23f * rect.rect.height)));
            if (!string.IsNullOrEmpty(capture))
            {
                // 把真实的编辑画面保留为用户可直接查看的验收输出。
                File.WriteAllBytes(capture, readback.EncodeToPNG());
            }
            return readback.GetPixel(Mathf.RoundToInt(position.x), Mathf.RoundToInt(position.y));
        }
        finally
        {
            // 归还所有渲染资源，重复测试不累积画布外的对象。
            RenderTexture.active = previous;
            camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(readback);
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
        }
    }

    /// <summary>读取两次截图在同一个采样位置的颜色差异。</summary>
    /// <param name="first">修改前画面中的颜色。</param>
    /// <param name="second">修改后画面中的颜色。</param>
    /// <returns>RGB 三个分量的绝对差值之和。</returns>
    private static int ColorDistance(Color32 first, Color32 second)
    {
        // 柱身和背景颜色在任一渲染色彩空间中都有明显差异。
        return Math.Abs(first.r - second.r) + Math.Abs(first.g - second.g) + Math.Abs(first.b - second.b);
    }

    /// <summary>建立可在 Windows Player 读回的持久材质和纹理资源。</summary>
    /// <returns>组合图测试 Image 实际引用的材质和精灵。</returns>
    private static (Material material, Material otherMaterial, Sprite sprite) CreateAssets()
    {
        // 将测试资源保存在独立工程中，便于验证实际构建资源引用。
        Directory.CreateDirectory(PlayerResources);
        AssetDatabase.Refresh();
        string materialPath = PlayerResources + "/ColumnMaterial.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material)
        {
            // 使用可参与现有 Canvas 合成的 uGUI 材质。
            material = new Material(Shader.Find("UI/Default")) { color = new Color(1f, 0.22f, 0.24f) };
            AssetDatabase.CreateAsset(material, materialPath);
        }

        // 邻柱使用不同的项目材质，核对更换其中一根时不会污染另一根。
        string otherPath = PlayerResources + "/NeighborMaterial.mat";
        var otherMaterial = AssetDatabase.LoadAssetAtPath<Material>(otherPath);
        if (!otherMaterial)
        {
            // 第二枚材质拥有自己的颜色和资源身份。
            otherMaterial = new Material(Shader.Find("UI/Default")) { color = new Color(0.25f, 0.68f, 1f) };
            AssetDatabase.CreateAsset(otherMaterial, otherPath);
        }

        // 非正方形源图能让等比模式和实际 UV 得到验证。
        string spritePath = PlayerResources + "/ColumnSprite.png";
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (!sprite)
        {
            // 绘制简单的双色纹理，整个过程发生在测试工程。
            var texture = new Texture2D(8, 16, TextureFormat.RGBA32, false);
            var pixels = new Color32[8 * 16];
            for (int index = 0; index < pixels.Length; index++)
                pixels[index] = index % 8 < 4 ? new Color32(255, 240, 244, 255) : new Color32(180, 210, 240, 255);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(spritePath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(spritePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(spritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        }

        // 强制测试使用真实保存的素材。
        Require(material && otherMaterial && sprite, "未能创建原生柱形验证资源。");
        return (material, otherMaterial, sprite);
    }

    /// <summary>从实际预览像素验证两根柱子可独立分配材质。</summary>
    /// <param name="image">第一根柱用来直接显示的 Image。</param>
    /// <param name="neighbor">保持原样的邻柱 Image。</param>
    /// <param name="first">第一根柱采用的项目材质。</param>
    /// <param name="second">第二根柱独立使用的项目材质。</param>
    private static void VerifySeparateMaterials(Image image, Image neighbor, Material first, Material second)
    {
        // 先为两根柱分别指定材质和白色顶点色，区分素材差异。
        image.color = Color.white;
        neighbor.color = Color.white;
        image.material = first;
        neighbor.material = second;
        var original = RenderColumn(image);
        var adjacent = RenderColumn(neighbor);
        Require(ColorDistance(original, adjacent) > 70, $"两种材质没有分别显示。{original} / {adjacent}");

        // 改动第一根柱身的材质，用相机再次读取两个实际绘制点。
        image.material = second;
        Require(ColorDistance(RenderColumn(image), original) > 70 &&
            ColorDistance(RenderColumn(neighbor), adjacent) <= 8, "替换一根柱的材质时影响了邻柱。");
    }

    /// <summary>创建一份真实组合图场景并使用原生保存入口记录柱形属性。</summary>
    /// <param name="name">运行时区分可见和隐藏情况的场景名。</param>
    /// <param name="material">由 Image 引用的项目材质。</param>
    /// <param name="neighborMaterial">邻柱自己引用的项目材质。</param>
    /// <param name="sprite">由 Image 采样的项目精灵。</param>
    /// <param name="visible">是否在场景保存前启用这一枚 Image。</param>
    /// <returns>用于 Windows Player 构建的场景路径。</returns>
    private static string CreateScenario(string name, Material material, Material neighborMaterial, Sprite sprite, bool visible)
    {
        // 每种输入使用独立的场景和编译产物，正式样例继续保留原始状态。
        var sample = EditorSceneManager.OpenScene(SamplePath);
        string path = $"{Fixture}/{name}.unity";
        Require(EditorSceneManager.SaveScene(sample, path, true), "未能复制组合测试场景。");
        var scene = EditorSceneManager.OpenScene(path);
        var image = FindColumn(scene, out var authoring, out _);
        var neighbor = FindColumn(scene, out _, out _, 304);

        // 模拟使用 Unity 的原生组件操作，然后通过场景保存发布数据。
        image.color = PlayerColor;
        image.material = material;
        image.sprite = sprite;
        image.preserveAspect = true;
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Vertical;
        image.fillOrigin = (int)Image.OriginVertical.Bottom;
        image.fillAmount = 0.65f;
        image.enabled = visible;

        // 另一个图元通过自己的材料引用独立绘制。
        neighbor.material = neighborMaterial;
        EditorSceneManager.SaveScene(scene);
        ChartAuthoringSave.Flush();
        ChartCompiledAssets.ValidateScene(scene);

        // 样例脚本的显式运行时引用跟随复制后生成的独立配置。
        foreach (var root in scene.GetRootGameObjects())
        {
            // 查找同一个真实组合样例的数据入口。
            var driver = root.GetComponent<CompositeChartSample>();
            if (!driver) continue;
            var reference = new SerializedObject(driver);
            reference.FindProperty("authoredDefinition").objectReferenceValue = authoring.Compiled;
            reference.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene);
            ChartAuthoringSave.Flush();
            return path;
        }
        throw new InvalidOperationException("测试场景缺少组合样例脚本。");
    }

    /// <summary>从当前组合图找到真正挂在记录 303 上的 Image。</summary>
    /// <param name="scene">独立工程中的组合样例场景。</param>
    /// <param name="authoring">柱形所属的编辑树。</param>
    /// <param name="element">该柱形自己的编辑组件。</param>
    /// <param name="recordId">用于定位柱形的数据记录编号。</param>
    /// <returns>负责这根柱形实际预览的原生图像。</returns>
    private static Image FindColumn(Scene scene, out ChartAuthoring authoring, out ChartElementAuthoring element,
        long recordId = 303)
    {
        // 按业务身份查找，不依赖中文对象名或文件实例 ID。
        foreach (var root in scene.GetRootGameObjects())
        {
            // 组合样例每根矩形柱都拥有自己的原生 Image。
            foreach (var item in root.GetComponentsInChildren<ChartElementAuthoring>(true))
            {
                // 同样的数字可能出现在其他系列或其他图元用途中。
                if (item.Key.SeriesId != "capacity" || item.Key.RecordId != recordId ||
                    item.Key.Role != ChartElementRole.Column) continue;
                element = item;
                authoring = item.GetComponentInParent<ChartAuthoring>();
                var image = item.GetComponent<Image>();
                Require(authoring && image && item.GetComponent<CanvasRenderer>(), $"未找到柱形 {recordId} 的真实组件。");
                return image;
            }
        }
        throw new InvalidOperationException($"组合图中缺少柱形 {recordId}。");
    }

    /// <summary>使批处理报告能够明确定位失败的行为。</summary>
    /// <param name="condition">当前断言的实际结果。</param>
    /// <param name="message">被检查的场景或操作。</param>
    private static void Require(bool condition, string message)
    {
        // 如果断言失败，Unity 批处理应结束并返回错误。
        if (!condition) throw new InvalidOperationException(message);
    }
}
