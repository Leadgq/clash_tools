param([switch]$SkipTests)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '未找到 64 位 .NET Framework C# 编译器。请在 Windows 上安装 .NET Framework 4.8 开发环境。' }
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Path $dist -Force | Out-Null
$widget = Join-Path $dist 'ClashFloat.exe'
$setup = Join-Path $dist 'ClashFloat-Setup.exe'
$widgetRefs = @('WPF\PresentationCore.dll','WPF\PresentationFramework.dll','WPF\WindowsBase.dll','System.Xaml.dll','System.Core.dll','System.dll','Microsoft.CSharp.dll')
$widgetArgs = @('/nologo','/target:winexe','/platform:x64',('/out:' + $widget))
foreach ($ref in $widgetRefs) { $widgetArgs += '/reference:' + (Join-Path $framework $ref) }
$widgetArgs += (Join-Path $root 'src\ClashFloat.cs')
& $compiler @widgetArgs
if ($LASTEXITCODE -ne 0) { throw '悬浮工具编译失败' }

$setupRefs = @('System.dll','System.Core.dll','System.Windows.Forms.dll','System.Drawing.dll')
$setupArgs = @('/nologo','/target:winexe','/platform:x64',('/out:' + $setup),('/resource:' + $widget + ',ClashFloat.exe'))
foreach ($ref in $setupRefs) { $setupArgs += '/reference:' + (Join-Path $framework $ref) }
$setupArgs += (Join-Path $root 'src\Setup.cs')
& $compiler @setupArgs
if ($LASTEXITCODE -ne 0) { throw '安装程序编译失败' }

if (-not $SkipTests) {
    $test = Join-Path $dist 'Setup.SelfTest.exe'
    $testArgs = @('/nologo','/target:exe','/platform:x64',('/out:' + $test))
    foreach ($ref in $setupRefs) { $testArgs += '/reference:' + (Join-Path $framework $ref) }
    $testArgs += (Join-Path $root 'src\Setup.cs')
    try {
        & $compiler @testArgs
        if ($LASTEXITCODE -ne 0) { throw '安装逻辑测试程序编译失败' }
        & $test '--self-test'
        if ($LASTEXITCODE -ne 0) { throw '安装逻辑自检失败' }
    }
    finally { Remove-Item -LiteralPath $test -Force -ErrorAction SilentlyContinue }
}
Write-Output ('构建完成：' + $setup)
