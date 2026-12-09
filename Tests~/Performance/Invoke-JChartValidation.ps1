#Requires -Version 7.0

param(
    [Parameter(Mandatory)] [string] $ProjectPath,
    [Parameter(Mandatory)] [string] $UnityExe,
    [string] $Revision = 'HEAD',
    [string] $Baseline,
    [switch] $AnimationBenchmark,
    [switch] $MeshData,
    [switch] $MeshComparison
)

$ErrorActionPreference = 'Stop'

# 使用独立工程，保留原来的包清单、版本锁和验证用的项目资源。
$project = (Resolve-Path -LiteralPath $ProjectPath).Path
$unity = (Resolve-Path -LiteralPath $UnityExe).Path
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$manifest = Join-Path $project 'Packages/manifest.json'
$lock = Join-Path $project 'Packages/packages-lock.json'
$savedManifest = [IO.File]::ReadAllBytes($manifest)
$savedLock = if (Test-Path -LiteralPath $lock) { ,([IO.File]::ReadAllBytes($lock)) }
$savedBuildPath = $env:JCHART_VALIDATION_BUILD
$savedScenePath = $env:JCHART_VALIDATION_SCENE

# 使用专用目录安装测试脚本，避免覆盖工程中已经存在的文件。
$fixture = Join-Path $project 'Assets/JChartValidationHarness'
if ((Test-Path -LiteralPath $fixture) -or (Test-Path -LiteralPath "$fixture.meta")) {
    throw "验证目录已存在，请使用新的独立工程或移除上轮留下的验证目录。$fixture"
}
# 优先用当前包的导入目录，也支持只导入了上一个版本样例的历史基准工程。
$samples = Join-Path $project 'Assets/Samples/JH_Chart'
$version = (Get-Content -LiteralPath (Join-Path $repository 'package.json') -Raw | ConvertFrom-Json).version
$scene = Join-Path $samples "$version/LineChartSample/LineChartSample.unity"
if (!(Test-Path -LiteralPath $scene) -and (Test-Path -LiteralPath $samples)) {
    $scene = Get-ChildItem -LiteralPath $samples -Directory |
        Sort-Object Name -Descending |
        ForEach-Object { Join-Path $_.FullName 'LineChartSample/LineChartSample.unity' } |
        Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (!$scene -or !(Test-Path -LiteralPath $scene)) {
    throw '请先在独立工程中导入 LineChartSample 和 TMP Essential Resources。'
}

# 产物目录保留每一轮构建、日志和截图。
$runName = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 6)
$run = Join-Path $project "JChartValidationRuns/$runName"
[void](New-Item -ItemType Directory -Path $run)
[void](New-Item -ItemType Directory -Path (Join-Path $fixture 'Editor'))

# 记录脚本创建的资产，以便构建结束后只清理这些文件。
$installed = [System.Collections.Generic.List[string]]::new()

<#
.SYNOPSIS
将指定提交构建为 Windows Player 并按相同负载运行。
.PARAMETER Ref
需要导出的提交、分支或标签。
.PARAMETER BenchmarkOnly
基线只运行两个版本都具备的数据和绘制入口。
#>
function Invoke-Revision([string] $Ref, [bool] $BenchmarkOnly) {
    # 从 Git 导出版本，给临时包加计时点，不修改仓库工作树。
    $hash = git -C $repository rev-parse --verify "$Ref^{commit}"
    if ($LASTEXITCODE -ne 0) { throw "无效的 Git 版本 $Ref" }

    $label = if ($BenchmarkOnly) { 'baseline' } else { 'revision' }
    $output = Join-Path $run "$label-$($hash.Substring(0, 9))"
    $package = Join-Path $output 'package'
    [void](New-Item -ItemType Directory -Path $output)
    $zip = Join-Path $output 'package.zip'
    git -C $repository archive --format=zip "--output=$zip" $hash
    if ($LASTEXITCODE -ne 0) { throw "无法导出 Git 提交 $hash" }
    Expand-Archive -LiteralPath $zip -DestinationPath $package

    # 仅在运行时刷新处注入等量计时代码。
    $submitHook = '(?m)^(?<indent> {12,16})base\.RefreshRenderers\(\);'
    $chartPaths = @(
        'Runtime/Core/Basic/Chart/CartesianChart.cs'
        'Runtime/Core/Basic/Chart/Vector2CartesianChart.cs'
        'Runtime/Core/Cartesian/LineChart/Vector2LineChart.cs'
        'Runtime/Core/LineChart/Vector2Data/ChartData/Vector2LineChart.cs'
    )

    # 同时支持旧基线的具体图表和当前的泛型调度入口。
    $chart = $chartPaths | ForEach-Object { Join-Path $package $_ } | Where-Object {
        (Test-Path -LiteralPath $_) -and [regex]::Matches([IO.File]::ReadAllText($_), $submitHook).Count -eq 1
    } | Select-Object -First 1
    if (!$chart) { throw '找不到唯一的运行时刷新入口，请先核对计时注入位置。' }

    # 如果图表有准备步骤，将数据准备也计入本轮 CPU 时间。
    $source = [IO.File]::ReadAllText($chart)
    $prepareHook = '(?m)^(?<indent> {12})PreparePlot\(\);'
    $startHook = if ([regex]::Matches($source, $prepareHook).Count -eq 1) { $prepareHook } else { $submitHook }
    $begin = '${indent}var started = System.Diagnostics.Stopwatch.GetTimestamp();'
    $end = '${indent}JChartTimingProbe.Complete(started);'
    $source = [regex]::Replace($source, $startHook, ($begin + [Environment]::NewLine + '$0'))
    $source = [regex]::Replace($source, $submitHook, ('$0' + [Environment]::NewLine + $end))
    [IO.File]::WriteAllText($chart, $source)
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'JChartTimingProbe.cs') -Destination (Join-Path $package 'Runtime')

    # 按运行时脚本名识别能力，让历史基线与新目录都能安装对应的用例。
    $runtimeScripts = Get-ChildItem -LiteralPath (Join-Path $package 'Runtime/Core') -Filter '*.cs' -File -Recurse |
        Select-Object -ExpandProperty Name

    # 基线只装入共享的运行代码，当前版本再装入功能用例。
    $scripts = @('JChartEndToEnd.cs', 'JChartValidationLog.cs', 'Editor/JChartValidationEditor.cs')
    if ($runtimeScripts -contains 'LiquidSeries.cs') {
        # 可选压力对照在所有支持动态液位的版本使用同一个驱动。
        if (!$BenchmarkOnly -or $AnimationBenchmark) { $scripts += 'JChartAnimationValidation.cs' }
    }
    if (!$BenchmarkOnly) {
        $scripts += @('JChartValidation.cs', 'JChartTimingValidation.cs', 'JChartMeshValidation.cs', 'JChartDataValidation.cs',
            'JChartGridWidthValidation.cs')
        if (($runtimeScripts -contains 'ChartLineInterpolation.cs') -or ($runtimeScripts -contains 'LineSeries.Shapes.cs')) {
            # 用真实线段和面积网格检查插值及裁剪语义。
            $scripts += 'JChartLineShapeValidation.cs'
        }
        if ($runtimeScripts -contains 'Pyramid3DSeries.cs') {
            # 空间测试使用可见网格检查投影、遮挡和旋转。
            $scripts += 'JChartSpatialValidation.cs'
        }
        if ($runtimeScripts -contains 'SankeySeries.cs') {
            # 验证树节点、连接和流量在实际图形中对应源数据。
            $scripts += 'JChartTopologyValidation.cs'
        }
        if ($runtimeScripts -contains 'GanttSeries.cs') {
            # 从实际已提交的几何验证业务图种。
            $scripts += 'JChartIndicatorValidation.cs'
        }
        if ($runtimeScripts -contains 'CalendarHeatmapSeries.cs') {
            # 独立坐标保留原始值和可见位置。
            $scripts += 'JChartCoordinateValidation.cs'
        }
        if ($runtimeScripts -contains 'RadarSeries.cs') {
            # 多维图测试包含真实轴标签、闭合面积与独立值域。
            $scripts += 'JChartMultivariateValidation.cs'
        }
        if ($runtimeScripts -contains 'HeatmapSeries.cs') {
            # 验证金融实体和对应不同强度的实际颜色网格。
            $scripts += 'JChartFinancialHeatValidation.cs'
        }
        if ($runtimeScripts -contains 'RingSeries.cs') {
            # 检查新增图种的几何、数据比例和真实拾取行为。
            $scripts += 'JChartRadialScatterValidation.cs'
        }
        if ($runtimeScripts -contains 'BarSeriesGroup.cs') {
            # 混合类型共享轴、缺测和网格分批均由实际 Canvas 验收。
            $scripts += @('JChartCompositionValidation.cs', 'JChartDepthEffect.cs')
        }
        if ($runtimeScripts -contains 'ChartRefreshScheduler.cs') {
            # 只在支持运行时组件重绑的版本上安装归属回归。
            $scripts += @('JChartOwnershipValidation.cs', 'JChartOwnershipProbe.cs')
        }
        if (($runtimeScripts -contains 'IChartComponent.cs') -and ($runtimeScripts -contains 'IChartProcessorLookup.cs')) {
            # 检查同时提供子组件和处理器查询接口的版本。
            $scripts += @('JChartComponentRoleValidation.cs', 'JChartCustomProcessorProbe.cs')
        }
        if ($runtimeScripts -contains 'LineChart.cs') {
            # 自定义结构体验收只安装到具有泛型折线入口的版本。
            $scripts += @('JChartGenericLineValidation.cs', 'JChartSensorLine.cs', 'JChartSensorSample.cs')
        }
    }
    foreach ($script in $scripts) {
        # Editor 代码进入 Unity 专用目录。
        $destination = Join-Path $fixture $script
        $sourceName = Split-Path $script -Leaf
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $sourceName) -Destination $destination
        if (!$installed.Contains($destination)) { $installed.Add($destination) }
    }

    # 其余工程依赖始终读取运行前的清单。
    $configuration = [Text.Encoding]::UTF8.GetString($savedManifest).TrimStart([char]0xFEFF) | ConvertFrom-Json
    $configuration.dependencies.'com.jh.jchart' = 'file:' + $package.Replace('\', '/')
    $configuration | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $manifest -Encoding utf8NoBOM

    # 按同一个 Windows Development Build 配置构建当前包。
    $buildLog = Join-Path $output 'build.log'
    $env:JCHART_VALIDATION_BUILD = Join-Path $output 'JChartValidation.exe'
    $env:JCHART_VALIDATION_SCENE = [IO.Path]::GetRelativePath($project, $scene).Replace('\', '/')
    $unityArgs = @('-batchmode', '-nographics', '-quit', '-projectPath', ('"{0}"' -f $project),
        '-executeMethod', 'JChartValidationEditor.Build', '-logFile', ('"{0}"' -f $buildLog))
    $editor = Start-Process -FilePath $unity -ArgumentList $unityArgs -WindowStyle Hidden -Wait -PassThru
    if ($editor.ExitCode -ne 0) { throw "Unity 构建失败，日志位于 $buildLog" }

    # 跑相同的端到端基准。当前版本在两种分辨率上额外验证示例。
    $runs = @(@{ Mode = 'jchart-end-to-end'; Width = 1280; Height = 720; Completion = 'JCHART E2E DONE' })
    if ($AnimationBenchmark -and ($scripts -contains 'JChartAnimationValidation.cs')) {
        # 以同一个 20 图运行负载对照当前与支持液位动画的基线。
        $runs += @{ Mode = 'jchart-mixed-benchmark'; Width = 1920; Height = 1080; Completion = 'JCHART MIXED BENCHMARK DONE failed=False' }
    }
    if (!$BenchmarkOnly) {
        $runs += @{ Mode = 'verify-jchart'; Width = 1280; Height = 720; Completion = 'JCHART PASS no runtime errors' }
        $runs += @{ Mode = 'verify-jchart'; Width = 1024; Height = 768; Completion = 'JCHART PASS no runtime errors' }
        $runs += @{ Mode = 'verify-jchart-timing'; Width = 1280; Height = 720; Completion = 'JCHART TIMING DONE failed=False' }
        $runs += @{ Mode = 'verify-jchart-mesh'; Width = 1280; Height = 720; Completion = 'JCHART MESH DONE failed=False' }
        $runs += @{ Mode = 'verify-jchart-data'; Width = 1280; Height = 720; Completion = 'JCHART DATA DONE failed=False' }
        $runs += @{ Mode = 'verify-jchart-grid-width'; Width = 1280; Height = 720; Completion = 'JCHART GRID WIDTH DONE failed=False' }
        if ($scripts -contains 'JChartAnimationValidation.cs') {
            # 完整套件检查仅动画提交与整图数据刷新之间的边界。
            $runs += @{ Mode = 'verify-jchart-animation'; Width = 1280; Height = 720; Completion = 'JCHART ANIMATION DONE failed=False' }
        }
        if ($scripts -contains 'JChartLineShapeValidation.cs') {
            # 保持基本折线行为及新增曲线几何都可复现。
            $runs += @{ Mode = 'verify-jchart-line-shapes'; Width = 1280; Height = 720; Completion = 'JCHART LINE SHAPES DONE failed=False' }
        }
        if ($scripts -contains 'JChartSpatialValidation.cs') {
            # 使用相同 Canvas 与图形设备核对各类空间图。
            $runs += @{ Mode = 'verify-jchart-spatial'; Width = 1280; Height = 720; Completion = 'JCHART SPATIAL DONE failed=False' }
        }
        if ($scripts -contains 'JChartTopologyValidation.cs') {
            # 检查无效层级保护和不同关系集合的稳定命中。
            $runs += @{ Mode = 'verify-jchart-topology'; Width = 1280; Height = 720; Completion = 'JCHART TOPOLOGY DONE failed=False' }
        }
        if ($scripts -contains 'JChartIndicatorValidation.cs') {
            # 测试各图种的可见裁切区域和原始命中。
            $runs += @{ Mode = 'verify-jchart-indicators'; Width = 1280; Height = 720; Completion = 'JCHART INDICATORS DONE failed=False' }
        }
        if ($scripts -contains 'JChartCoordinateValidation.cs') {
            # 验证角度、反向数值轴和自然日格的真实命中。
            $runs += @{ Mode = 'verify-jchart-coordinate'; Width = 1280; Height = 720; Completion = 'JCHART COORDINATE DONE failed=False' }
        }
        if ($scripts -contains 'JChartMultivariateValidation.cs') {
            # 逐个确认已提交的多维几何和源记录匹配。
            $runs += @{ Mode = 'verify-jchart-multivariate'; Width = 1280; Height = 720; Completion = 'JCHART MULTIVARIATE DONE failed=False' }
        }
        if ($scripts -contains 'JChartFinancialHeatValidation.cs') {
            # 用真实网格验证 K 线和热力图的轴、数值和拾取。
            $runs += @{ Mode = 'verify-jchart-financial-heat'; Width = 1280; Height = 720; Completion = 'JCHART FINANCIAL HEAT DONE failed=False' }
        }
        if ($scripts -contains 'JChartRadialScatterValidation.cs') {
            # 用真实显示验证径向几何和散点的交互区域。
            $runs += @{ Mode = 'verify-jchart-radial-scatter'; Width = 1280; Height = 720; Completion = 'JCHART RADIAL SCATTER DONE failed=False' }
        }
        if ($scripts -contains 'JChartCompositionValidation.cs') {
            # 用同一个绘图区验证双轴、混合系列和真实网格。
            $runs += @{ Mode = 'verify-jchart-composition'; Width = 1280; Height = 720; Completion = 'JCHART COMPOSITION DONE failed=False' }
        }
        if ($scripts -contains 'JChartOwnershipValidation.cs') {
            # 在嵌套和动态组件场景运行同一刷新入口。
            $runs += @{ Mode = 'verify-jchart-ownership'; Width = 1280; Height = 720; Completion = 'JCHART OWNERSHIP DONE failed=False' }
        }
        if ($scripts -contains 'JChartComponentRoleValidation.cs') {
            # 在嵌套图表上检查组件归属和处理器查询。
            $runs += @{ Mode = 'verify-jchart-component-roles'; Width = 1280; Height = 720; Completion = 'JCHART COMPONENT ROLES DONE failed=False' }
        }
        if ($scripts -contains 'JChartGenericLineValidation.cs') {
            # 在真实 Canvas、坐标轴和悬停组件上验收泛型入口。
            $runs += @{ Mode = 'verify-jchart-generic-line'; Width = 1280; Height = 720; Completion = 'JCHART GENERIC LINE DONE failed=False' }
        }
    }

    if ($MeshComparison -and !$BenchmarkOnly) {
        # 交错运行三轮，所有样本来自同一个 Player 构建。
        $trial = 0
        foreach ($backend in @('A', 'B', 'B', 'A', 'A', 'B')) {
            $trial++
            $runs += @{
                Mode = 'jchart-mesh-benchmark'; Width = 1920; Height = 1080; MeshBackend = $backend
                FileLabel = "trial-$trial-$backend"; Completion = 'JCHART MESH BENCHMARK DONE failed=False'
            }
        }
    }

    foreach ($test in $runs) {
        # 每项使用独立的批处理 Player 和日志，保留 D3D11 图形设备。
        $mode = $test.Mode
        $suffix = if ($test.FileLabel) { "-$($test.FileLabel)" } else { '' }
        $log = Join-Path $output "$mode-$($test.Width)x$($test.Height)$suffix.log"
        $playerArgs = @('-batchmode', "-$mode", '-force-d3d11', '-screen-fullscreen', '0',
            '-screen-width', $test.Width, '-screen-height', $test.Height, '-logFile', ('"{0}"' -f $log))
        # 对照用例自行选择路径，常规回归可统一启用 MeshData。
        if ($test.MeshBackend -eq 'B' -or ($MeshData -and !$BenchmarkOnly -and !$test.MeshBackend)) {
            $playerArgs += '-jchart-mesh-data'
        }

        $player = Start-Process -FilePath $env:JCHART_VALIDATION_BUILD -ArgumentList $playerArgs -WindowStyle Hidden -PassThru

        # 超时时只结束当前脚本启动的验证 Player。
        if (!$player.WaitForExit(60000)) {
            Stop-Process -InputObject $player
            throw "测试超时，日志位于 $log"
        }

        # 同时检查功能成功标记和运行期间由 Unity 报告的真实错误。
        $messages = Select-String -LiteralPath $log -Pattern '^JCHART ' |
            ForEach-Object Line
        $messages | Write-Output
        $runtimeFailures = $messages -match '^JCHART RUNTIME FAILURE '
        if ($player.ExitCode -ne 0 -or !$messages -or !($messages -contains $test.Completion) -or $runtimeFailures) {
            throw "测试失败，日志位于 $log"
        }
    }
}

try {
    # 先跑基线，随后使用同一工程构建当前提交。
    if ($Baseline) { Invoke-Revision $Baseline $true }
    Invoke-Revision $Revision $false
    Write-Output "验证产物 $run"
}
finally {
    # 恢复项目依赖及输出环境，只移除本轮放入 Assets 的代码与 Unity 元数据。
    [IO.File]::WriteAllBytes($manifest, $savedManifest)
    if ($null -ne $savedLock) { [IO.File]::WriteAllBytes($lock, $savedLock) }
    elseif (Test-Path -LiteralPath $lock) { Remove-Item -LiteralPath $lock }

    $env:JCHART_VALIDATION_BUILD = $savedBuildPath
    $env:JCHART_VALIDATION_SCENE = $savedScenePath
    foreach ($file in $installed) {
        Remove-Item -LiteralPath $file, "$file.meta" -ErrorAction SilentlyContinue
    }

    # 如果工程在此期间加入了其他文件，继续保留对应目录。
    foreach ($folder in (Join-Path $fixture 'Editor'), $fixture) {
        if ((Test-Path -LiteralPath $folder) -and !(Get-ChildItem -LiteralPath $folder -Force)) {
            Remove-Item -LiteralPath $folder
            Remove-Item -LiteralPath "$folder.meta" -ErrorAction SilentlyContinue
        }
    }
}
