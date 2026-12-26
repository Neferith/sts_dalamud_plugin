param(
    [string]$RepoFile = 'repo.json',
    [switch]$SkipOnlineCheck
)

$ErrorActionPreference = 'Stop'

# This script is run manually after a SceneLog release. No project invokes it.
$toolsDirectory = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootDirectory = Split-Path -Parent $toolsDirectory
$projectPath = Join-Path $rootDirectory 'SceneLog/SceneLog.csproj'
$manifestPath = Join-Path $rootDirectory 'SceneLog/SceneLog.json'

if ($PSBoundParameters.ContainsKey('RepoFile')) {
    $repoPath = $RepoFile
    if (-not [System.IO.Path]::IsPathRooted($repoPath)) {
        $repoPath = Join-Path (Get-Location).Path $repoPath
    }
    $repoPath = [System.IO.Path]::GetFullPath($repoPath)
}
else {
    $repoPath = Join-Path $rootDirectory 'repo.json'
}

foreach ($path in @($projectPath, $manifestPath, $repoPath)) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Required file not found: $path"
    }
}

$project = [xml](Get-Content -Raw -Encoding UTF8 $projectPath)
$propertyGroup = @($project.Project.PropertyGroup)[0]
$version = [string]$propertyGroup.Version
$declaredAssemblyVersion = [string]$propertyGroup.AssemblyVersion
$versionMatch = [regex]::Match($version, '^(\d+)\.(\d+)\.(\d+)\.0$')
if (-not $versionMatch.Success) {
    throw "SceneLog Version must have the form X.Y.Z.0; found '$version'."
}
if (-not [string]::IsNullOrWhiteSpace($declaredAssemblyVersion) -and
    $declaredAssemblyVersion -cne $version) {
    throw "SceneLog Version '$version' and AssemblyVersion '$declaredAssemblyVersion' must match."
}

$shortVersion = "$($versionMatch.Groups[1].Value).$($versionMatch.Groups[2].Value).$($versionMatch.Groups[3].Value)"
$downloadLink = "https://github.com/Neferith/sts_dalamud_plugin/releases/download/scenelog-$shortVersion/scenelog.zip"

$manifest = Get-Content -Raw -Encoding UTF8 $manifestPath | ConvertFrom-Json
foreach ($name in @('Name', 'Author', 'Description', 'Tags', 'Punchline')) {
    if ($manifest.PSObject.Properties.Name -notcontains $name) {
        throw "SceneLog.json is missing property '$name'."
    }
}
$tags = @($manifest.Tags)

if (-not $SkipOnlineCheck) {
    try {
        $response = Invoke-WebRequest -Uri $downloadLink -Method Head -UseBasicParsing -TimeoutSec 30
        if ($response.StatusCode -lt 200 -or $response.StatusCode -ge 400) {
            throw "HTTP $($response.StatusCode)"
        }
    }
    catch {
        [System.Console]::Error.WriteLine("SceneLog package is not online: $downloadLink")
        [System.Console]::Error.WriteLine($_.Exception.Message)
        exit 1
    }
}

$originalJson = [System.IO.File]::ReadAllText($repoPath, [System.Text.Encoding]::UTF8)
$entries = ConvertFrom-Json -InputObject $originalJson
if ($entries -isnot [System.Array]) {
    $entries = @($entries)
}
$stsIndex = -1
for ($i = 0; $i -lt $entries.Count; $i++) {
    if ($entries[$i].InternalName -eq 'STSPlugin') {
        $stsIndex = $i
        break
    }
}
if ($stsIndex -lt 0) {
    throw "repo.json has no entry with InternalName = STSPlugin."
}
$sts = $entries[$stsIndex]

function New-SceneLogEntry {
    param(
        $Sts,
        $Manifest,
        [string]$Version,
        [string]$DownloadLink,
        [object[]]$Tags
    )

    $values = [ordered]@{}
    foreach ($property in $Sts.PSObject.Properties) {
        $name = $property.Name
        if ($name -eq 'IconUrl') {
            continue
        }

        switch ($name) {
            'Author' {
                $values[$name] = [string]$Manifest.Author
                break
            }
            'Name' {
                $values[$name] = [string]$Manifest.Name
                break
            }
            'Description' {
                $values[$name] = [string]$Manifest.Description
                break
            }
            'InternalName' {
                $values[$name] = 'SceneLog'
                break
            }
            'AssemblyVersion' {
                $values[$name] = $Version
                break
            }
            'DownloadLinkInstall' {
                $values[$name] = $DownloadLink
                break
            }
            'DownloadLinkUpdate' {
                $values[$name] = $DownloadLink
                break
            }
            'Tags' {
                $values[$name] = $Tags
                break
            }
            'Punchline' {
                $values[$name] = [string]$Manifest.Punchline
                break
            }
            default {
                $values[$name] = $property.Value
            }
        }
    }

    $requiredValues = [ordered]@{
        Author = [string]$Manifest.Author
        Name = [string]$Manifest.Name
        Description = [string]$Manifest.Description
        InternalName = 'SceneLog'
        AssemblyVersion = $Version
        DownloadLinkInstall = $DownloadLink
        DownloadLinkUpdate = $DownloadLink
    }
    foreach ($name in $requiredValues.Keys) {
        if (-not $values.Contains($name)) {
            $values[$name] = $requiredValues[$name]
        }
    }
    if (-not $values.Contains('Tags')) {
        $values['Tags'] = $Tags
    }
    if (-not $values.Contains('Punchline')) {
        $values['Punchline'] = [string]$Manifest.Punchline
    }

    return [pscustomobject]$values
}

$sceneLog = New-SceneLogEntry -Sts $sts -Manifest $manifest -Version $version `
    -DownloadLink $downloadLink -Tags $tags

# Rebuild the array so SceneLog is immediately after STSPlugin, including on update.
$list = New-Object System.Collections.ArrayList
foreach ($entry in $entries) {
    $list.Add($entry) | Out-Null
}
for ($i = $list.Count - 1; $i -ge 0; $i--) {
    if ($list[$i].InternalName -eq 'SceneLog') {
        $list.RemoveAt($i)
    }
}

$stsIndex = -1
for ($i = 0; $i -lt $list.Count; $i++) {
    if ($list[$i].InternalName -eq 'STSPlugin') {
        $stsIndex = $i
        break
    }
}
$list.Insert($stsIndex + 1, $sceneLog)
$updatedEntries = $list.ToArray()
$updatedJson = ConvertTo-Json -InputObject $updatedEntries -Depth 10

if ($updatedJson -ceq $originalJson) {
    Write-Host "SceneLog entry is already up to date: $repoPath"
    exit 0
}

[System.IO.File]::WriteAllText(
    $repoPath,
    $updatedJson,
    [System.Text.UTF8Encoding]::new($false))
Write-Host "Updated SceneLog entry in $repoPath"
Write-Host $downloadLink
