param(
    [Parameter(Mandatory=$true)][string]$GameRoot,
    [string]$StockRoot = $GameRoot
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $GameRoot).Path
$stock = (Resolve-Path -LiteralPath $StockRoot).Path
$mod = Split-Path -Parent $PSScriptRoot
$cc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

$assemblies = @(
    'Assembly-CSharp', 'UnityEngine', 'UnityEngine.CoreModule', 'UnityEngine.PhysicsModule',
    'UnityEngine.AnimationModule', 'UnityEngine.ImageConversionModule', 'UnityEngine.AudioModule',
    'UnityEngine.ParticleSystemModule', 'UnityEngine.ScreenCaptureModule', 'UnityEngine.InputLegacyModule'
)
$references = @($assemblies | ForEach-Object { "$stock\KSP_x64_Data\Managed\$_.dll" })
$references += @(
    "$root\GameData\Kopernicus\Plugins\Kopernicus.dll",
    "$root\GameData\Kopernicus\Plugins\Kopernicus.Parser.dll",
    "$root\GameData\000_Harmony\0Harmony.dll"
)
foreach ($file in @($cc) + $references) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing build dependency $file" }
}

$refs = $references | ForEach-Object { "/r:$_" }
$sources = @("$PSScriptRoot\Littoral.cs", "$PSScriptRoot\LivingOceans.cs", "$PSScriptRoot\IslandTrees.cs")
$out = "$mod\GameData\TropicalLaythe\Plugins"
$log = "$mod\logs\build.log"
New-Item -ItemType Directory -Force -Path $out, "$mod\logs" | Out-Null
$dest = "$out\TropicalLaythe.dll"
& $cc /nologo /target:library /optimize+ /out:$dest $refs $sources *> $log
if ($LASTEXITCODE -ne 0) {
    Get-Content -LiteralPath $log
    throw "Compilation failed. See $log"
}
"Built $dest" | Tee-Object -FilePath $log -Append
