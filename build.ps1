# Windows PowerShell 5.1 or newer. The framework C# compiler ships with Windows.
param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path "$fx\netstandard.dll")) { throw 'Requires 64-bit Windows with .NET Framework 4.8.' }
New-Item -ItemType Directory -Force dist,build | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$packages = @{
    'NAudio.Core' = '794645DBFD30E4880663D52D9D9224D55C301FA54228FF623C95D572C7887347'
    'NAudio.Wasapi' = 'C8396B8DBAB86A2619EDFD9158BEAF18C21CB86677099B5594950FD8651B9D1A'
}
foreach ($name in $packages.Keys) {
    $id = $name.ToLowerInvariant()
    $file = "$id.2.2.1.nupkg"
    $pkg = "$env:USERPROFILE\.nuget\packages\$id\2.2.1\$file"
    if (!(Test-Path $pkg)) {
        $pkg = "$PSScriptRoot\build\$file"
        if (!(Test-Path $pkg)) {
            Invoke-WebRequest -UseBasicParsing "https://api.nuget.org/v3-flatcontainer/$id/2.2.1/$file" -OutFile $pkg
        }
    }
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $pkg).Hash -ne $packages[$name]) { throw "Unexpected hash for $file" }
    $zip = [IO.Compression.ZipFile]::OpenRead($pkg)
    try {
        $entry = $zip.GetEntry("lib/netstandard2.0/$name.dll")
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, "$PSScriptRoot\dist\$name.dll", $true)
    } finally { $zip.Dispose() }
}
$refs = @('System.Xaml','System.Speech','WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object {
    if (Test-Path "$fx\WPF\$_.dll") { "/r:$fx\WPF\$_.dll" } else { "/r:$fx\$_.dll" }
}
$refs += @("/r:$fx\netstandard.dll",'/r:dist\NAudio.Core.dll','/r:dist\NAudio.Wasapi.dll')
$common = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/resource:src\Main.xaml,Main.xaml','/resource:assets\voice-test.wav,demo.wav')
$src = @(Get-ChildItem src\*.cs | ForEach-Object FullName)
& "$fx\csc.exe" @refs @common /target:winexe /out:dist\SideMic.exe @src
if ($LASTEXITCODE) { throw 'SideMic build failed' }
& "$fx\csc.exe" /nologo /optimize+ /out:dist\say.exe cli\Say.cs
if ($LASTEXITCODE) { throw 'CLI build failed' }
Copy-Item LICENSE,NOTICE.md,README.md dist
if ($Test) {
    & "$fx\csc.exe" @refs @common /target:exe /main:Checks /out:dist\Checks.exe @src tests\Checks.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & .\dist\Checks.exe
    if ($LASTEXITCODE) { throw 'Tests failed' }
}
Write-Output 'Ready in dist\SideMic.exe'
