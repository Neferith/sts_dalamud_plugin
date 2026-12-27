<#
.SYNOPSIS
Met reference.json a jour depuis l'API.

.DESCRIPTION
A lancer avant une version, pour reprendre dans le depot ce qui a ete modifie dans l'admin.
Compatible avec Windows PowerShell 5.1. Le fichier n'est remplace que si la reponse est complete.

.EXAMPLE
powershell -ExecutionPolicy Bypass -File tools\Update-ReferenceData.ps1
#>
param(
    [string]$ApiUrl = 'https://api.nlrp.fr',
    [string]$File = (Join-Path (Split-Path -Parent $PSScriptRoot) 'STS.Domain/Data/reference.json')
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$download = [IO.Path]::GetTempFileName()
try {
    # Le contenu est ecrit tel quel : l'API rend exactement le format du fichier.
    Invoke-WebRequest -UseBasicParsing -Uri "$($ApiUrl.TrimEnd('/'))/api/v2/data" -OutFile $download

    $text = [IO.File]::ReadAllText($download, [Text.Encoding]::UTF8)
    $data = $text | ConvertFrom-Json
    foreach ($list in 'characteristics', 'actionTypes', 'actions', 'traits', 'jobs', 'abilities') {
        if (@($data.$list).Count -eq 0 -or $null -eq $data.$list) { throw "Reponse incomplete : '$list' est vide." }
    }

    [IO.File]::WriteAllText($File, $text, (New-Object Text.UTF8Encoding $false))
    Write-Host "Mis a jour : $File"
    Write-Host "$(@($data.actions).Count) actions, $(@($data.traits).Count) traits, $(@($data.jobs).Count) jobs, $(@($data.abilities).Count) competences. Verifier avec git diff."
}
finally {
    Remove-Item $download -ErrorAction SilentlyContinue
}
