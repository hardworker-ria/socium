param(
    [ValidateSet('generate','EditMode','PlayMode','windows')] [string]$Task='generate',
    [string]$Unity='C:\Program Files\Unity\Hub\Editor\6000.3.31f1\Editor\Unity.exe'
)
$ErrorActionPreference='Stop'
$Root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$Output=Join-Path $Root 'TestResults'
New-Item -ItemType Directory -Force -Path $Output | Out-Null
$Log=Join-Path $Output "$Task.log"
$Xml=Join-Path $Output "$Task.xml"
$Options=@('-batchmode','-projectPath',('"{0}"' -f $Root),'-logFile',('"{0}"' -f $Log))
switch ($Task) {
    'generate' { $Options+=@('-quit','-executeMethod','Socium.Editor.Demo.Generate') }
    'windows' { $Options+=@('-quit','-buildTarget','Win64','-executeMethod','Socium.Editor.Demo.BuildWindows') }
    default { $Options+=@('-runTests','-testPlatform',$Task,'-testResults',('"{0}"' -f $Xml)) }
}
$Process=Start-Process -FilePath $Unity -ArgumentList $Options -Wait -PassThru
if ($Process.ExitCode -ne 0 -or !(Test-Path $Log) -or (Select-String -Path $Log -Pattern 'error CS[0-9]+|Shader error|Aborting batchmode')) {
    throw "Unity failed. See $Log"
}
if ($Task -in 'EditMode','PlayMode') {
    [xml]$Result=Get-Content -Raw -Path $Xml
    if ($Result.'test-run'.result -ne 'Passed' -or [int]$Result.'test-run'.passed -le 0) { throw "See $Xml" }
}
if ($Task -eq 'windows') {
    foreach ($File in 'Socium.exe','UnityPlayer.dll','Socium_Data') {
        if (!(Test-Path (Join-Path $Root "Builds\Windows\$File"))) { throw "Missing $File" }
    }
}
if ($Task -eq 'generate' -and !(Test-Path (Join-Path $Root 'Assets\Socium\Generated\Demo.unity'))) {
    throw 'Missing generated scene'
}
