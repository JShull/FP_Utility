# Offline regression checks for the connected Editor transport. Run with pwsh -File.
$ErrorActionPreference = 'Stop'
$tool = Join-Path $PSScriptRoot '../elevenlabs.ps1'
$project = Join-Path ([IO.Path]::GetTempPath()) ('fp-speech-' + [guid]::NewGuid().ToString('N'))
$descriptorDir = Join-Path $project 'Library/Pipeline'
$settings = Join-Path $project 'ProjectSettings'
$reply = $null
$calls = [System.Collections.Generic.List[string]]::new()
function unity {
    @{success=$true;data=@{instances=@(@{project=$project;port=1;pid=1})}} | ConvertTo-Json -Depth 6
}
function Invoke-RestMethod {
    $calls.Add('eval')
    return $reply
}
try {
    New-Item -ItemType Directory -Path $descriptorDir,$settings | Out-Null
    Set-Content -LiteralPath "$settings/ProjectVersion.txt" -Value 'test'
    Set-Content -LiteralPath "$project/in.json" -Value '{}'
    @{projectPath=$project;port=1;pid=1;evalToken='fake'} | ConvertTo-Json |
        Set-Content -LiteralPath "$descriptorDir/.unity-pipeline-port"
    $cases = @(
        @{ok=$true; body=@{success=$true;result='manifest'}}
        @{ok=$true; body=@{success=$true;result=@{success=$true;result='manifest'}}}
        @{ok=$false;body=@{success=$false;result='manifest'}}
        @{ok=$false;body=@{success=$true;result=@{success=$false;result='manifest'}}}
        @{ok=$false;body=@{success=$true;result=''}}
        @{ok=$false;body=@{success=$true;result=@{unexpected='foo'}}}
        @{ok=$false;body=@{success='false';result='manifest'}}
    )
    foreach ($case in $cases) {
        $reply = [pscustomobject]$case.body
        $calls.Clear()
        $value = $null
        try {
            $value = & $tool prepare -ProjectPath $project -InputPath "$project/in.json" -OutputPath "$project/out.json"
        } catch {
            if ($case.ok -or $_.Exception.Message -notlike 'Pipeline command failed*') { throw }
        }
        if ($calls.Count -ne 1 -or ($case.ok -and $value -cne 'manifest') -or (!$case.ok -and $null -ne $value)) {
            throw "Unexpected result or retry for $($case.body | ConvertTo-Json -Compress)"
        }
    }
    Write-Output "$($cases.Count) response cases passed"
} finally {
    foreach ($path in @("$descriptorDir/.unity-pipeline-port","$settings/ProjectVersion.txt","$project/in.json",
                       $descriptorDir,"$project/Library",$settings,$project)) {
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
    }
}
