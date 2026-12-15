param([switch]$Verify, [switch]$PrepareResourcesOnly, [switch]$Bump, [switch]$Package)
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$sourceDir = Join-Path $projectRoot 'src'
$outputDir = Join-Path $projectRoot 'bin'
New-Item -ItemType Directory -Path $outputDir -Force | Out-Null
# One version file drives the window title, about dialog, changelog and the package name.
$versionFile = Join-Path $projectRoot 'version.txt'
if (-not (Test-Path -LiteralPath $versionFile)) { Set-Content -LiteralPath $versionFile -Value '1' }
$version = [int]((Get-Content -LiteralPath $versionFile -Raw).Trim())
if ($Bump) { $version = $version + 1; Set-Content -LiteralPath $versionFile -Value $version }
$versionSource = Join-Path $sourceDir 'Version.g.cs'
$versionCode = @"
namespace ItemViewer
{
    internal static class AppVersion
    {
        internal const string Number = "$version";
        internal static string Label(bool english) { return (english ? "Item Viewer v" : "物品查看器 v") + Number; }
        internal static string Label(string language) { return Label(language == "en-US"); }
    }
}
"@
[IO.File]::WriteAllText($versionSource, $versionCode, (New-Object System.Text.UTF8Encoding($false)))
Write-Host ('Version: v' + $version)
$compilerPath = Join-Path $projectRoot 'tools/roslyn/csc.exe'
$frameworkDir = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$wpfDir = Join-Path $frameworkDir 'WPF'
$exePath = Join-Path $outputDir '物品查看器.exe'
$compilerArgs = @('/nologo', '/langversion:latest', '/nullable:enable', '/nowarn:CS8618,CS8622,CS8600,CS8601,CS8602,CS8603,CS8604,CS8625,CS8632', '/target:winexe', '/platform:anycpu', '/optimize+', '/utf8output', '/codepage:65001', '/main:ItemViewer.Bootstrap', ('/out:' + $exePath))
foreach ($assembly in @('PresentationFramework.dll', 'PresentationCore.dll', 'WindowsBase.dll')) { $compilerArgs += '/reference:' + (Join-Path $wpfDir $assembly) }
$compilerArgs += '/reference:' + (Join-Path $frameworkDir 'System.Xaml.dll')
$compilerArgs += '/reference:System.Xml.Linq.dll'
$compilerArgs += '/reference:System.Windows.Forms.dll'
$compilerArgs += '/reference:System.Drawing.dll'
$fontPath = Join-Path $projectRoot 'assets/MiSans-Regular.ttf'
$fontResources = Join-Path $projectRoot 'work/ItemViewer.g.resources'
New-Item -ItemType Directory -Path (Split-Path $fontResources) -Force | Out-Null
$writer = New-Object System.Resources.ResourceWriter($fontResources)
$fontStream = [IO.File]::OpenRead($fontPath)
try { $writer.AddResource('resources/fonts/misans-regular.ttf', $fontStream, $true); $writer.Generate() } finally { $writer.Dispose(); $fontStream.Dispose() }
$compilerArgs += '/resource:' + $fontResources + ',' + [IO.Path]::GetFileNameWithoutExtension($exePath) + '.g.resources'
$itemCsv = Join-Path $projectRoot 'assets/items.csv'
$compilerArgs += '/resource:' + $itemCsv + ',Assets.items.csv'
$iconPath = Join-Path $projectRoot 'assets/AppIcon.ico'
$compilerArgs += '/win32icon:' + $iconPath
$compilerArgs += '/resource:' + $iconPath + ',Assets.AppIcon.ico'
foreach($notice in Get-ChildItem -LiteralPath (Join-Path $projectRoot 'licenses') -File){ $compilerArgs += '/resource:' + $notice.FullName + ',Licenses.' + $notice.Name }
foreach ($library in Get-ChildItem -LiteralPath (Join-Path $projectRoot 'lib') -Filter '*.dll') {
    $compilerArgs += '/reference:' + $library.FullName
    $compilerArgs += '/resource:' + $library.FullName + ',Dependencies.' + $library.Name
}
foreach ($file in @('MainWindow.xaml','Resources.xaml')) { $compilerArgs += '/resource:' + (Join-Path $sourceDir $file) + ',App.' + $file }
foreach ($page in Get-ChildItem -LiteralPath (Join-Path $sourceDir 'Pages') -Filter '*.xaml') { $compilerArgs += '/resource:' + $page.FullName + ',App.Pages.' + $page.Name }
foreach ($file in @('Bootstrap.cs','App.cs','Version.g.cs','SettingsController.cs','SettingsRendering.cs','ItemListPage.cs','ItemCart.cs','CustomCategories.cs','CustomCategoryDialog.cs','CustomCategoryPage.cs','RowCells.cs','ItemOrder.cs','ChangelogDialog.cs','AnimatedNavigationSelectionIndicatorBehavior.cs')) { $compilerArgs += Join-Path $sourceDir $file }
if ($PrepareResourcesOnly) { return }
& $compilerPath @compilerArgs
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Host ('Built: ' + $exePath)
if ($Verify) {
    $report = Join-Path $outputDir 'verification.txt'
    if(Test-Path -LiteralPath $report){ Remove-Item -LiteralPath $report }
    $process = Start-Process -FilePath $exePath -ArgumentList '--verify' -PassThru -WindowStyle Hidden
    if (-not $process.WaitForExit(180000)) { $process.Kill(); throw 'Verification timed out.' }
    if ($process.ExitCode -ne 0) { if(Test-Path -LiteralPath $report){Get-Content -LiteralPath $report}; $startupError = Join-Path ([IO.Path]::GetTempPath()) 'ItemViewer-startup-error.txt'; if(Test-Path -LiteralPath $startupError){Get-Content -LiteralPath $startupError}; throw ('Verification failed: ' + $process.ExitCode) }
    Get-Content -LiteralPath $report
}
if ($Package) {
    # Every update ships a fresh package carrying its own version in the file name.
    $packageDir = if ($env:ITEMVIEWER_PACKAGE_DIR) { $env:ITEMVIEWER_PACKAGE_DIR } else { Join-Path $projectRoot 'dist' }
    New-Item -ItemType Directory -Path $packageDir -Force | Out-Null
    $stage = Join-Path $packageDir ('_stage/物品查看器-v' + $version + '-源码')
    if (Test-Path -LiteralPath (Join-Path $packageDir '_stage')) { Remove-Item -LiteralPath (Join-Path $packageDir '_stage') -Recurse -Force }
    New-Item -ItemType Directory -Path $stage -Force | Out-Null
    foreach ($folder in @('assets','lib','licenses','src','tools')) { Copy-Item -LiteralPath (Join-Path $projectRoot $folder) -Destination $stage -Recurse -Force }
    New-Item -ItemType Directory -Path (Join-Path $stage 'bin') -Force | Out-Null
    Copy-Item -LiteralPath $exePath -Destination (Join-Path $stage 'bin/物品查看器.exe') -Force
    foreach ($file in @('Build.cmd','Build.ps1','Run.cmd','README.md','version.txt')) { Copy-Item -LiteralPath (Join-Path $projectRoot $file) -Destination $stage -Force }
    $zip = Join-Path $packageDir ('物品查看器-v' + $version + '-源码.zip')
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal
    Remove-Item -LiteralPath (Join-Path $packageDir '_stage') -Recurse -Force
    Write-Host ('Packaged: ' + $zip)
    # Standalone build: one EXE alone in its own versioned folder, nothing else inside.
    $standaloneDir = Join-Path $packageDir ('物品查看器-v' + $version + '-独立版')
    if (Test-Path -LiteralPath $standaloneDir) { Remove-Item -LiteralPath $standaloneDir -Recurse -Force }
    New-Item -ItemType Directory -Path $standaloneDir -Force | Out-Null
    Copy-Item -LiteralPath $exePath -Destination (Join-Path $standaloneDir '物品查看器.exe') -Force
    $guide = @"
物品查看器 v$version 独立版

1. 本文件夹里只有 物品查看器.exe，双击即可运行，不需要安装。
2. 界面库、依赖与 MiSans 字体全部内嵌在 EXE 内，同目录不需要任何 DLL、配置或字体。
3. 运行需要 Windows 自带的 .NET Framework 4.8（Windows 10 1803 及以上默认自带）。
4. 设置保存在 %LOCALAPPDATA%\ItemViewer\settings.xml，与 EXE 所在位置无关，换文件夹不影响已有设置。
5. 作者：Richard阿辰

版权归属：本作归属 Richard阿辰，最终解释权归作者所有，任何人不得随意修改、转发或魔改。

哔哩哔哩：https://space.bilibili.com/17479419
"@
    [IO.File]::WriteAllText((Join-Path $standaloneDir '使用说明.txt'), $guide, (New-Object System.Text.UTF8Encoding($true)))
    Write-Host ('Standalone: ' + $standaloneDir)
}
