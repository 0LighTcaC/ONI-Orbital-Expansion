param([Parameter(Mandatory=$true)][string]$Managed,[Parameter(Mandatory=$true)][string]$Compiler)
$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$m=$Managed
$c=$Compiler
$refs='mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule','Assembly-CSharp','Assembly-CSharp-firstpass','0Harmony','UnityEngine.UI','UnityEngine.UIModule','FMODUnity','Unity.TextMeshPro','UnityEngine.TextRenderingModule'
$argsList=$refs|ForEach-Object {"/r:$m\$_.dll"}
& $c /nologo /nostdlib /target:library /optimize /utf8output /out:SpaceIndustry/SpaceIndustry.dll $argsList SpaceIndustry.cs Station.cs StationKit.cs Logistics.cs DockScreen.cs Berth.cs Expansion.cs StationSolar.cs Starlight.cs OrbitalFarming.cs
if($LASTEXITCODE){exit 1}
$stage=Join-Path $env:TEMP ("SI-release-"+[guid]::NewGuid())
$runtime=New-Item -ItemType Directory -Path "$stage/SpaceIndustry" -ErrorAction Stop
Copy-Item SpaceIndustry/SpaceIndustry.dll,SpaceIndustry/mod.yaml,SpaceIndustry/mod_info.yaml,SpaceIndustry/anim -Destination $runtime.FullName -Recurse -ErrorAction Stop
Compress-Archive $runtime.FullName SpaceIndustry-2.0.3.zip -Force -ErrorAction Stop

