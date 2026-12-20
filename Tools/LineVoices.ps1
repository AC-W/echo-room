# Render offline switchboard messages. The player needs no speech engine.
param([Parameter(Mandatory=$true)][string]$Destination)
$ErrorActionPreference='Stop'
$bank=Get-Content -Raw -Encoding utf8 -LiteralPath "$PSScriptRoot\..\Assets\Resources\Line\Messages.json" | ConvertFrom-Json
$voice=New-Object -ComObject SAPI.SpVoice
$voices=$voice.GetVoices()
$folder=New-Item -ItemType Directory -Path $Destination -Force
foreach($line in $bank.lines){
    if($line.key -notmatch '^[A-Za-z0-9]+$'){throw 'Invalid cue ID'}
    $file=New-Object -ComObject SAPI.SpFileStream
    $file.Open((Join-Path $folder.FullName ($line.key+'.wav')),3,$false)
    try {
        $voice.AudioOutputStream=$file
        $index=if($line.key -match '(In|Out)$'){0}elseif($line.key -match 'Pumps|RainOpen|Study|Mirror|Receipt|HouseOpen|Melody|Final'){2}else{1}
        $voice.Voice=$voices.Item($index)
        $voice.Rate=if($index -eq 1){-1}else{0}
        [void]$voice.Speak(($line.body -replace '\bMei\b','May'),0)
    } finally {$file.Close()}
}
Write-Output "Rendered $($bank.lines.Count) speech clips."
