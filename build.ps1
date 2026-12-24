$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    throw "Microsoft .NET Framework 4.x csc.exe not found at $csc"
}

$outExe = Join-Path $root "ClaudeCodeOptimizerSetup.exe"

$resources = @(
    "/resource:`"$root\config\settings.template.json`",settings.template.json",
    "/resource:`"$root\config\CLAUDE.md`",CLAUDE.md",
    "/resource:`"$root\config\CLAUDE.en.md`",CLAUDE.en.md",
    "/resource:`"$root\config\vscode-settings.patch.json`",vscode-settings.patch.json",
    "/resource:`"$root\config\agents\Explore.md`",Explore.md",
    "/resource:`"$root\config\agents\coder.md`",coder.md",
    "/resource:`"$root\config\output-styles\caveman.md`",caveman.md",
    "/resource:`"$root\config\hooks\token-guard-read.py`",token-guard-read.py",
    "/resource:`"$root\config\hooks\token-guard-bash.py`",token-guard-bash.py",
    "/resource:`"$root\config\hooks\token-guard-delegate.py`",token-guard-delegate.py",
    "/resource:`"$root\config\skills\3d-spatial-assets\SKILL.md`",3d-SKILL.md",
    "/resource:`"$root\config\skills\3d-spatial-assets\references\threejs-scene-setup.md`",3d-threejs-scene-setup.md",
    "/resource:`"$root\config\skills\3d-spatial-assets\references\threejs-materials-lighting.md`",3d-threejs-materials-lighting.md",
    "/resource:`"$root\config\skills\3d-spatial-assets\references\threejs-gltf-loading.md`",3d-threejs-gltf-loading.md",
    "/resource:`"$root\config\skills\3d-spatial-assets\references\shader-programming.md`",3d-shader-programming.md"
)

$sources = @(
    "$root\src\CoreInstaller.cs",
    "$root\src\WizardForm.cs",
    "$root\src\Program.cs"
)

Write-Host "Compiling single-file Windows Setup Wizard -> $outExe ..."
& $csc /nologo /target:winexe /optimize+ /platform:anycpu `
    /out:"$outExe" `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    /reference:System.Web.Extensions.dll `
    /reference:System.IO.Compression.dll `
    /reference:System.IO.Compression.FileSystem.dll `
    @resources `
    @sources

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$item = Get-Item $outExe
$hash = (Get-FileHash -Algorithm SHA256 $outExe).Hash
Write-Host ("SUCCESS: Built {0} ({1} KB) | SHA256={2}" -f $item.Name, [math]::Round($item.Length / 1KB, 1), $hash)
