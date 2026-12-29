# Render a JSON edit using the FP Utility package in one connected Unity Editor.
param(
    [Parameter(Mandatory)][ValidateSet('preview','export')][string]$Command,
    [Parameter(Mandatory)][string]$ProjectPath,
    [Parameter(Mandatory)][string]$InputPath
)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath $ProjectPath).Path
if (!(Test-Path -LiteralPath (Join-Path $project 'ProjectSettings/ProjectVersion.txt'))) {
    throw 'ProjectPath must point to a Unity project root.'
}
$path = (Resolve-Path -LiteralPath $InputPath).Path
$encoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($path))
$method = if ($Command -eq 'preview') { 'Preview' } else { 'Export' }
$code = "var path = System.Text.Encoding.UTF8.GetString(System.Convert.FromBase64String(`"$encoded`")); return FuzzPhyte.Utility.Editor.FPAudioEditCli.$method(System.IO.File.ReadAllText(path));"
$result = unity command --project-path $project --caller plugin --skill unity-pipeline --result-only script eval $code
if ($LASTEXITCODE -ne 0) { throw "Audio $Command failed. Check the Editor and output before retrying. $result" }
$report = ($result -join "`n") | ConvertFrom-Json
if ($report -is [string]) { $report = $report | ConvertFrom-Json }
if (!$report.frames -or !$report.frequency) { throw 'Unexpected audio report. Check the Editor and output.' }
$report | ConvertTo-Json -Compress
