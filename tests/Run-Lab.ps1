# The real desktop test. It moves the mouse and opens throwaway terminal windows for about two minutes.
# Your own sessions are not read: Relay gets a scratch config folder and its own lock.
# -Before runs the same clicks on the source as received, rebuilt under another name so your copy stays untouched.
# -Ui runs the window checks instead: about one minute. -UiBefore runs them on 2.1 as received from Codex.
param([switch]$Before,[switch]$OnlyBefore,[switch]$Ui,[switch]$UiBefore)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$work=Join-Path $env:TEMP 'relay-lab'
$net="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force $work,"$PSScriptRoot\results" | Out-Null
& "$net\csc.exe" /nologo /codepage:65001 /target:exe "/out:$work\claude.exe" "$PSScriptRoot\FakeClaude.cs"; if($LASTEXITCODE){throw 'build failed'}
& "$net\csc.exe" /nologo /codepage:65001 /target:winexe "/lib:$net\WPF" /r:UIAutomationClient.dll,UIAutomationTypes.dll,WindowsBase.dll "/out:$work\lab.exe" "$PSScriptRoot\Lab.cs" "$PSScriptRoot\LabUi.cs"; if($LASTEXITCODE){throw 'build failed'}

function Invoke-Lab($exe,$name,$mode){
    $p=Start-Process "$work\lab.exe" -ArgumentList "`"$exe`" `"$work\claude.exe`" `"$work\box`" `"$PSScriptRoot\results\$name.txt`" $mode" -PassThru -Wait
    "== $name (exit $($p.ExitCode))"
    Get-Content "$PSScriptRoot\results\$name.txt" -Encoding UTF8
}
if($UiBefore){
    git -C $root archive -o "$work\v21.zip" v2.1-received source themes.json
    Expand-Archive "$work\v21.zip" "$work\v21" -Force
    cmd /c "$work\v21\source\Build.cmd"
    Invoke-Lab "$work\v21\Relay.exe" 'ui-before' 'ui-old'
}
if($Ui){
    cmd /c "$root\source\Build.cmd"; if($LASTEXITCODE){throw 'Relay build failed'}
    Invoke-Lab "$root\Relay.exe" 'ui-after' 'ui'
}
if($Ui -or $UiBefore){return}
if($Before -or $OnlyBefore){
    git -C $root archive -o "$work\received.zip" received source
    Expand-Archive "$work\received.zip" "$work\received" -Force
    $f="$work\received\source\Relay.cs"
    $t=[IO.File]::ReadAllText($f).Replace('RelayWidget','RelayLabReceived')
    [IO.File]::WriteAllText($f,$t,(New-Object Text.UTF8Encoding $true))
    cmd /c "$work\received\source\Build.cmd"
    Invoke-Lab "$work\received\Relay.exe" 'lab-before' 'old'
}
if(-not $OnlyBefore){
    cmd /c "$root\source\Build.cmd"; if($LASTEXITCODE){throw 'Relay build failed'}
    Invoke-Lab "$root\Relay.exe" 'lab-after' 'new'
}
