param(
    [string]$Tag,
    [string]$Package
)

$ErrorActionPreference = 'Stop'

# Checks that a STSPlugin release is consistent. Used by .github/workflows/verify.yml,
# and can be run manually before setting a tag:
#   powershell -ExecutionPolicy Bypass -File tools\Test-Release.ps1 -Tag v25.5.1
# It never changes a file.
$toolsDirectory = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDirectory = Split-Path -Parent $toolsDirectory

$properties = [xml](Get-Content -Raw -Encoding UTF8 (Join-Path $rootDirectory 'Directory.Build.props'))
$version = [string]@($properties.Project.PropertyGroup)[0].Version
$versionMatch = [regex]::Match($version, '^(\d+\.\d+\.\d+)\.0$')
if (-not $versionMatch.Success) {
    throw "Directory.Build.props: Version must have the form X.Y.Z.0; found '$version'."
}

if ($PSBoundParameters.ContainsKey('Tag')) {
    $expectedTag = "v$($versionMatch.Groups[1].Value)"
    if ($Tag -cne $expectedTag) {
        throw "Tag '$Tag' does not match Directory.Build.props; expected '$expectedTag'."
    }

    # Assign first: Windows PowerShell 5.1 returns a JSON array as a single object.
    $entries = Get-Content -Raw -Encoding UTF8 (Join-Path $rootDirectory 'repo.json') | ConvertFrom-Json
    $entry = @($entries | Where-Object { $_.InternalName -ceq 'STSPlugin' })
    if ($entry.Count -ne 1) {
        throw "repo.json must contain exactly one STSPlugin entry; found $($entry.Count)."
    }
    if ([string]$entry[0].AssemblyVersion -cne $version) {
        throw "repo.json announces STSPlugin '$($entry[0].AssemblyVersion)'; expected '$version'. Run a Release build."
    }
}

if ($PSBoundParameters.ContainsKey('Package')) {
    if (-not (Test-Path -LiteralPath $Package -PathType Leaf)) {
        throw "Package not found: $Package"
    }

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Package).ProviderPath)
    try {
        $names = @($archive.Entries | ForEach-Object { $_.FullName })
        $required = @(
            'STSPlugin.dll', 'STSPlugin.json', 'reference.json',
            'STS.Domain.dll', 'STS.Domain.Character.dll', 'STS.Domain.Dice.dll', 'STS.Domain.User.dll'
        )
        $missing = @($required | Where-Object { $names -cnotcontains $_ })
        if ($missing.Count -gt 0) {
            throw "Package is missing at its root: $($missing -join ', ')."
        }

        $reader = New-Object System.IO.StreamReader($archive.GetEntry('STSPlugin.json').Open())
        try { $manifest = $reader.ReadToEnd() | ConvertFrom-Json }
        finally { $reader.Dispose() }
        if ([string]$manifest.AssemblyVersion -cne $version) {
            throw "Package contains STSPlugin '$($manifest.AssemblyVersion)'; expected '$version'."
        }
    }
    finally {
        $archive.Dispose()
    }
}

Write-Host "STSPlugin ${version}: OK"
