#requires -Version 7.0
[CmdletBinding()]
param(
    [string] $Destination = (Join-Path $PSScriptRoot '..\artifacts'),
    [string] $StageDirectory = (Join-Path $PSScriptRoot '..\artifacts\publish')
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path "$PSScriptRoot\..").Path
$dest = [IO.Path]::GetFullPath($Destination)
$stage = [IO.Path]::GetFullPath($StageDirectory)
$project = Join-Path $repo 'src\SnapStack\SnapStack.csproj'
$version = ([xml](Get-Content "$repo\Directory.Build.props" -Raw)).Project.PropertyGroup.Version
$base = "SnapStack-v$version-win-x64"
$names = @($base, "$base-framework-dependent")
$checksums = [Collections.Generic.List[string]]::new()
New-Item -ItemType Directory -Path $dest -Force | Out-Null
foreach ($name in $names) {
    if (Test-Path -LiteralPath "$dest\$name.zip") { throw "Choose an unused destination. $name.zip already exists." }
}
if (Test-Path -LiteralPath "$dest\SHA256SUMS.txt") { throw 'Choose an unused checksum destination.' }
$run = Join-Path $stage ([guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $run | Out-Null
Push-Location $repo
try {
    & dotnet build SnapStack.slnx -c Release -m:1 -p:UseSharedCompilation=false --nologo -v:q
    if ($LASTEXITCODE) { throw 'Build failed.' }
    & dotnet run --project tests\SnapStack.Tests -c Release --no-build
    if ($LASTEXITCODE) { throw 'Tests failed.' }
    $nuget = $env:NUGET_PACKAGES
    if (!$nuget) { $nuget = Join-Path $HOME '.nuget\packages' }
    foreach ($name in $names) {
        $selfContained = $name -eq $base
        $dir = Join-Path $run $name
        $archive = Join-Path $dest "$name.zip"
        & dotnet publish $project -c Release -r win-x64 --self-contained $selfContained.ToString().ToLowerInvariant() -p:PublishTrimmed=false -p:UseSharedCompilation=false -m:1 --nologo -v:q -o $dir
        if ($LASTEXITCODE) { throw "Publish failed for $name." }
        Copy-Item -LiteralPath "$repo\LICENSE" -Destination "$dir\LICENSE.txt"
        $gettingStarted = Get-Content -LiteralPath "$repo\docs\GETTING-STARTED.txt" -Raw
        if ($selfContained) {
            $runtime = 'This package includes the .NET Windows Desktop runtime.'
            $deps = Get-Content -LiteralPath "$dir\SnapStack.deps.json" -Raw | ConvertFrom-Json -AsHashtable
            $notices = New-Item -ItemType Directory -Path "$dir\ThirdParty"
            foreach ($component in 'Microsoft.NETCore.App','Microsoft.WindowsDesktop.App') {
                $id = "$component.Runtime.win-x64"
                $entry = $deps.libraries.Keys | Where-Object { $_ -match "^runtimepack\.$([regex]::Escape($id))/" } | Select-Object -First 1
                if (!$entry) { throw "Missing runtime package identifier for $component." }
                $package = Join-Path $nuget "$($id.ToLowerInvariant())\$($entry.Split('/')[1])"
                $legal = Get-ChildItem -LiteralPath $package -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)(\.txt)?$'
                if (!$legal) { throw "Missing runtime notices for $component." }
                foreach ($file in $legal) {
                    Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $notices.FullName "$component-$($file.BaseName).txt")
                }
            }
        }
        else {
            $runtime = 'This smaller package requires the x64 .NET 10 Desktop Runtime. Get it from https://dotnet.microsoft.com/download/dotnet/10.0 if needed.'
        }
        Set-Content -LiteralPath "$dir\GETTING-STARTED.txt" -Value ($gettingStarted.TrimEnd() + [Environment]::NewLine + [Environment]::NewLine + $runtime) -Encoding utf8
        [IO.Compression.ZipFile]::CreateFromDirectory($dir, $archive, [IO.Compression.CompressionLevel]::Optimal, $false)
        $zip = [IO.Compression.ZipFile]::OpenRead($archive)
        try {
            $required = @('SnapStack.exe','SnapStack.dll','SnapStack.deps.json','SnapStack.runtimeconfig.json','LICENSE.txt','GETTING-STARTED.txt')
            if ($selfContained) { $required += 'coreclr.dll','PresentationFramework.dll','hostfxr.dll','System.Private.CoreLib.dll' }
            foreach ($file in $required) {
                if (!$zip.GetEntry($file) -or $zip.GetEntry($file).Length -eq 0) { throw "Missing $file" }
            }
            $invalid = $zip.Entries | Where-Object { $_.FullName -match '(?i)(settings\.json|PROJECT_STATE|\.git|\.pdb|\.log|\.cs$|\.user$|\.tmp$|[A-Z]:|^\.\.|/\.\./)' }
            if ($invalid) { throw 'Unexpected release archive content.' }
        } finally { $zip.Dispose() }
        $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $archive).Hash.ToLowerInvariant()
        $checksums.Add("$hash  $name.zip")
        Write-Host "Built $name.zip"
    }
    Set-Content -LiteralPath "$dest\SHA256SUMS.txt" -Value $checksums -Encoding ascii
} finally { Pop-Location }
Write-Host "Release ZIPs and checksums are in $dest"
Write-Host "Unpacked publish directories are in $run"
