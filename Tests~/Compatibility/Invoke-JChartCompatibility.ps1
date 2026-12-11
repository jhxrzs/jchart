#Requires -Version 7.0

param(
    [Parameter(Mandatory)] [string] $UnityExe,
    [Parameter(Mandatory)] [string] $ProjectPath,
    [Parameter(Mandatory)] [string] $UnityVersion,
    [string] $PackagePath = (Join-Path $PSScriptRoot '../..'),
    [ValidateNotNullOrEmpty()]
    [ValidateSet('Mono2x', 'IL2CPP')]
    [string[]] $ScriptingBackend = @('Mono2x', 'IL2CPP')
)

$ErrorActionPreference = 'Stop'
$unity = (Resolve-Path -LiteralPath $UnityExe).Path
$package = (Resolve-Path -LiteralPath $PackagePath).Path

# 只在专用工程里导入样例和验证脚本。
$project = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ProjectPath)
$marker = Join-Path $project '.jchart-compatibility-project'
if (!(Test-Path -LiteralPath $marker) -and (Test-Path -LiteralPath "$project/Assets") -and
    (Get-ChildItem -LiteralPath "$project/Assets" -Force | Select-Object -First 1)) {
    throw '请选择新的独立 Unity 工程路径。'
}
foreach ($folder in @('Assets/JChartCompatibility/Editor', 'Packages', 'ProjectSettings', 'JChartCompatibility')) {
    [void](New-Item -ItemType Directory -Path "$project/$folder" -Force)
}
[IO.File]::WriteAllText($marker, 'JChart compatibility fixture')

# 通过真实的项目清单解析 Git 版 UniTask 和当前版本的 JChart。
$manifest = @{ dependencies = @{
    'com.jh.jchart' = 'file:' + $package.Replace('\', '/')
    'com.cysharp.unitask' = 'https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.10'
} }
$manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath "$project/Packages/manifest.json" -Encoding utf8NoBOM
if (!(Test-Path -LiteralPath "$project/ProjectSettings/ProjectVersion.txt")) {
    "m_EditorVersion: $UnityVersion" | Set-Content -LiteralPath "$project/ProjectSettings/ProjectVersion.txt" -Encoding utf8NoBOM
}
$run = Join-Path "$project/JChartCompatibility" ((Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-' +
    [Guid]::NewGuid().ToString('N').Substring(0, 6))
[void](New-Item -ItemType Directory -Path $run)

<#
.SYNOPSIS
用指定编辑器打开当前隔离工程，并等待编辑器报告结束。
.PARAMETER Gate
日志及构建状态采用的步骤标识。
.PARAMETER EditorMethod
需要运行的编辑器方法，空值仅触发项目初始化。
#>
function Invoke-CompatibilityEditor([string] $Gate, [string] $EditorMethod) {
    # 引号保证工程路径中的空格正确传给 Unity。
    $log = "$run/$Gate.log"
    $arguments = @('-batchmode', '-quit', '-projectPath', ('"{0}"' -f $project), '-logFile', ('"{0}"' -f $log))

    # Player 构建使用 D3D11，初始化和资源定位可以跳过图形设备。
    $isPlayerBuild = $EditorMethod -eq 'JChartCompatibilityBuild.Run'
    if ($isPlayerBuild) { $arguments += '-force-d3d11' }
    else { $arguments += '-nographics' }
    if ($EditorMethod) { $arguments += @('-executeMethod', $EditorMethod) }

    # 首次 IL2CPP 构建需要编译 C++，为 Player 构建留出更长的等待时间。
    $timeout = if ($isPlayerBuild) { 900000 } else { 300000 }
    $editor = Start-Process -FilePath $unity -WorkingDirectory $project -WindowStyle Hidden -ArgumentList $arguments -PassThru
    if (!$editor.WaitForExit($timeout)) {
        Stop-Process -InputObject $editor
        throw "Unity 编辑器步骤超时，日志 $log"
    }

    # 编辑器失败时保留末尾诊断并停止当前验证。
    if ($editor.ExitCode -ne 0) {
        Get-Content -LiteralPath $log -Tail 65
        throw "Unity 编辑器步骤失败，日志 $log"
    }
}

# 每个版本先生成自己的默认项目设置，避免用其他版本的 YAML 覆盖。
$settingsPath = "$project/ProjectSettings/ProjectSettings.asset"
if (!(Test-Path -LiteralPath $settingsPath)) { Invoke-CompatibilityEditor 'setup' '' }

# 让新输入系统在各版本实际驱动样例的 EventSystem。
$settings = [IO.File]::ReadAllText($settingsPath)
$settings = $settings -replace '(?m)^  activeInputHandler: \d+', '  activeInputHandler: 1'
$settings = $settings -replace '(?m)^  enableNativePlatformBackendsForNewInputSystem: \d+', '  enableNativePlatformBackendsForNewInputSystem: 1'
$settings = $settings -replace '(?m)^  disableOldInputManagerSupport: \d+', '  disableOldInputManagerSupport: 1'
[IO.File]::WriteAllText($settingsPath, $settings)

# 归档上轮导入的样例，防止已从包中移除的文件进入本轮编译。
$destination = Join-Path $project 'Assets/JChartCompatibility'
$samplesPath = [IO.Path]::GetFullPath((Join-Path $destination 'Samples'))
if (Test-Path -LiteralPath $samplesPath -PathType Container) {
    # 旧样例移到本轮产物目录，Unity 只导入 Assets 中的本轮样例。
    $previousSamples = [IO.Path]::GetFullPath((Join-Path $run 'previous-samples'))
    $projectPrefix = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($project)) +
        [IO.Path]::DirectorySeparatorChar
    if (!$samplesPath.StartsWith($projectPrefix, [StringComparison]::OrdinalIgnoreCase) -or
        !$previousSamples.StartsWith($projectPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw '样例归档路径必须位于当前验证工程内。'
    }

    Move-Item -LiteralPath $samplesPath -Destination $previousSamples
}

# 原样导入包声明的四个样例，保持其场景、预制体和脚本 GUID。
[void](New-Item -ItemType Directory -Path $samplesPath)
$metadata = Get-Content -LiteralPath "$package/package.json" -Raw | ConvertFrom-Json
foreach ($sample in $metadata.samples) {
    Copy-Item -LiteralPath (Join-Path $package $sample.path) -Destination $samplesPath -Recurse -Force
}
Copy-Item -LiteralPath "$PSScriptRoot/JChartCompatibilityValidation.cs" -Destination $destination -Force
Copy-Item -LiteralPath "$PSScriptRoot/JChartCompatibilityBuild.cs" -Destination "$destination/Editor" -Force

# 以当前编辑器的实际解析结果定位并解包 TMP 资源，避免交互式导入在批处理退出时仍未结束。
Invoke-CompatibilityEditor 'packages' 'JChartCompatibilityBuild.LocateEssentials'
$tmpPrefix = 'JCHART TMP ESSENTIALS '
$tmpLine = Select-String -LiteralPath "$run/packages.log" -Pattern "^$tmpPrefix" | Select-Object -Last 1
if (!$tmpLine) { throw "找不到 TMP Essential Resources，日志 $run/packages.log" }
$archive = $tmpLine.Line.Substring($tmpPrefix.Length).Trim()
$staging = Join-Path $run 'tmp-essentials'
[void](New-Item -ItemType Directory -Path $staging)
tar -xf $archive -C $staging
if ($LASTEXITCODE -ne 0) { throw '无法解包 TMP Essential Resources。' }

# 按 Unity 包记录的原始路径复制资源与元数据，只允许写入验证工程的 TMP 资源目录。
$allowed = [IO.Path]::GetFullPath("$project/Assets/TextMesh Pro")
foreach ($entry in Get-ChildItem -LiteralPath $staging -Directory) {
    $pathname = Join-Path $entry.FullName 'pathname'
    if (!(Test-Path -LiteralPath $pathname)) { continue }
    $target = [IO.Path]::GetFullPath([IO.File]::ReadAllText($pathname).Trim(), $project)
    if ($target -ne $allowed -and !$target.StartsWith($allowed + [IO.Path]::DirectorySeparatorChar,
        [StringComparison]::OrdinalIgnoreCase)) { continue }

    # 压缩包用空资源项表示文件夹，用 asset.meta 保存每个原始 GUID。
    $asset = Join-Path $entry.FullName 'asset'
    if (Test-Path -LiteralPath $asset -PathType Leaf) {
        [void](New-Item -ItemType Directory -Path ([IO.Path]::GetDirectoryName($target)) -Force)
        Copy-Item -LiteralPath $asset -Destination $target -Force
    }
    else {
        [void](New-Item -ItemType Directory -Path $target -Force)
    }
    $meta = Join-Path $entry.FullName 'asset.meta'
    if (Test-Path -LiteralPath $meta) { Copy-Item -LiteralPath $meta -Destination "$target.meta" -Force }
}

# 在同一个工程中按顺序构建和运行各个后端，分别保留诊断。
$savedPlayer = $env:JCHART_COMPAT_PLAYER
$savedBackend = $env:JCHART_COMPAT_BACKEND
try {
    foreach ($backend in $ScriptingBackend) {
        # 为当前后端选择独立的日志和 Player 输出路径。
        $gate = "build-$backend"
        $buildLog = Join-Path $run "$gate.log"
        $playerLog = Join-Path $run "player-$backend.log"
        $env:JCHART_COMPAT_BACKEND = $backend
        $env:JCHART_COMPAT_PLAYER = Join-Path $run "$backend/JChartCompatibility.exe"
        Invoke-CompatibilityEditor $gate 'JChartCompatibilityBuild.Run'

        # 核对构建后端与零警告结果，并显示构建诊断。
        $compilation = Select-String -LiteralPath @("$run/packages.log", $buildLog) -Pattern '\b(?:error|warning) CS[0-9]+\b','Shader error in','does not have a valid GUID'
        $summary = Select-String -LiteralPath $buildLog -Pattern "^JCHART BUILD PASS .* backend=$backend warnings=0$"
        $buildWarnings = Select-String -LiteralPath $buildLog -Pattern '^JCHART BUILD WARNING '
        $compilation | ForEach-Object Line
        $buildWarnings | ForEach-Object Line

        # 等待当前后端的 Player 依次运行四个实际样例。
        $arguments = @('-batchmode', '-force-d3d11', '-screen-fullscreen', '0', '-screen-width', '1440',
            '-screen-height', '900', '-jchart-compatibility', '-logFile', ('"{0}"' -f $playerLog))
        $player = Start-Process -FilePath $env:JCHART_COMPAT_PLAYER -WorkingDirectory $project -WindowStyle Hidden -ArgumentList $arguments -PassThru
        if (!$player.WaitForExit(75000)) {
            Stop-Process -InputObject $player
            throw "Unity Player 步骤超时，日志 $playerLog"
        }

        # 从 Player 自身的日志核对实际后端和运行结果。
        $results = Select-String -LiteralPath $playerLog -Pattern '^JCHART ' | ForEach-Object Line
        $results | Write-Output
        if ($player.ExitCode -ne 0 -or !($results -match "^JCHART COMPATIBILITY DONE .* backend=$backend failed=False$") -or
            ($results -match '^JCHART (DIAGNOSTIC|FAIL) ')) {
            throw "真实场景验证失败，日志 $playerLog"
        }
        if ($compilation -or !$summary) {
            throw "编辑器构建与预期后端不符或包含警告，日志 $buildLog"
        }
    }

    # 输出本轮验证的日志根目录。
    Write-Output "JCHART COMPATIBILITY LOGS $run"
}
finally {
    # 只恢复当前脚本借用的输出变量。
    $env:JCHART_COMPAT_PLAYER = $savedPlayer
    $env:JCHART_COMPAT_BACKEND = $savedBackend
}
