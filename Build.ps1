$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot/src"
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$csc = & $vswhere -latest -products '*' -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1
if (!$csc) { throw 'Install Visual Studio Build Tools with Roslyn.' }
$ref = "${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
$flags = @('/nologo','/deterministic','/noconfig','/nostdlib','/codepage:65001','/resource:Languages.txt,Languages.txt','/resource:Portraits.bin,Portraits.bin')
foreach ($lib in 'mscorlib','System','System.Core','System.Windows.Forms','System.Drawing','System.Web.Extensions','System.Xml','System.Runtime.Serialization','System.Data') {
    $flags += "/reference:$ref\$lib.dll"
}
$files = Get-ChildItem *.cs -Exclude Tests.cs | Sort-Object Name | ForEach-Object Name
$dir = Join-Path $PSScriptRoot 'build'
New-Item $dir -ItemType Directory -Force | Out-Null
& $csc @flags /target:exe /main:Tests "/out:$dir\Tests.exe" @files Tests.cs
if ($LASTEXITCODE) { throw 'Test compilation failed' }
& "$dir\Tests.exe" | Tee-Object "$dir\Tests.txt"
if ($LASTEXITCODE) { throw 'Test run failed' }
$app = "$dir\Suppinis-Auto-Accept-Tool.exe"
& $csc @flags /target:winexe /win32icon:DuoLink.ico "/out:$app" @files
if ($LASTEXITCODE) { throw 'Compilation failed' }
$version = [Reflection.AssemblyName]::GetAssemblyName($app).Version.ToString(3)
$hash = (Get-FileHash $app -Algorithm SHA256).Hash.ToLowerInvariant()
@{version=$version;sha256=$hash} | ConvertTo-Json -Compress | Set-Content "$dir\version.json" -Encoding ASCII
Write-Output "Suppinis Auto Accept Tool $version SHA256 $hash"
if ($env:GITHUB_ACTIONS -eq 'true') {
    & $csc @flags /target:winexe /main:FailedStart "/out:$dir\FailedStart.exe" @files ../ci/FailedStart.cs
    if ($LASTEXITCODE) { throw 'Failure simulator compilation failed' }
}
