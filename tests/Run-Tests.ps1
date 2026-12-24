# Builds and runs the regression cases. -Before also runs them on the source as received (git tag "received").
param([switch]$Before)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$work=Join-Path $env:TEMP 'relay-tests'
if($root.StartsWith([IO.Path]::GetTempPath(),'OrdinalIgnoreCase')){throw 'Put the repository outside Temp. Relay ignores files in Temp, so H03 and H08 would fail.'}
$net="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force $work,"$PSScriptRoot\results" | Out-Null
$refs='System.Xaml.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,UIAutomationClient.dll,UIAutomationTypes.dll,UIAutomationProvider.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.Drawing.dll'

function Invoke-Csc { & "$net\csc.exe" /nologo /codepage:65001 "/lib:$net\WPF" "/r:$refs" @args; if($LASTEXITCODE){throw 'build failed'} }

function Invoke-Cases($name,$src,$exe,[string[]]$extra){
    $d="$work\$name"; New-Item -ItemType Directory -Force $d | Out-Null
    $res=@();$files=@(Get-ChildItem $src -Filter *.cs | Where-Object Name -ne 'Verify.cs' | ForEach-Object FullName)
    if(-not $extra){$files+=(Join-Path $PSScriptRoot "AppearanceChecks.cs"),(Join-Path $PSScriptRoot "Stories.cs"),(Join-Path $PSScriptRoot "Detect.cs");Copy-Item "$root\themes.json" "$d\themes.json" -Force;$res=@("/resource:$root\themes.json,themes.json")}
    if($extra){ # the received Main calls Verify, so give it an empty one
        'namespace Relay{static class Verify{public static int Run(){return 0;}}}' | Out-File "$d\NoVerify.cs" -Encoding ascii
        $files+="$d\NoVerify.cs"
    }
    Invoke-Csc /target:winexe /main:Relay.Regressions @res @extra "/out:$d\cases.exe" @files "$PSScriptRoot\Regressions.cs"
    $p=Start-Process "$d\cases.exe" -ArgumentList "`"$d`" `"$work\claude.exe`" `"$exe`" `"$PSScriptRoot\results\$name.txt`"" -PassThru -Wait
    "== $name (exit $($p.ExitCode))"
    Get-Content "$PSScriptRoot\results\$name.txt" -Encoding UTF8
    $script:last=$p.ExitCode
}

Invoke-Csc /target:exe "/out:$work\claude.exe" "$PSScriptRoot\FakeClaude.cs"
if($Before){
    git -C $root archive -o "$work\received.zip" received source
    Expand-Archive "$work\received.zip" "$work\received" -Force
    cmd /c "$work\received\source\Build.cmd"
    Invoke-Cases 'before' "$work\received\source" "$work\received\Relay.exe" @('/define:BASELINE')
}
cmd /c "$root\source\Build.cmd"; if($LASTEXITCODE){throw 'Relay build failed'}
Invoke-Cases 'after' "$root\source" "$root\Relay.exe" @()

# The repo describes itself: small files, true READMEs, a generated manifest.
$bad=@()
foreach($dir in 'source','tests'){
    foreach($m in [regex]::Matches([IO.File]::ReadAllText("$root\$dir\README.md"),'(?m)^- `([^`]+)`')){
        if(-not (Test-Path "$root\$dir\$($m.Groups[1].Value)")){$bad+="$dir\README.md names a missing file: $($m.Groups[1].Value)"}
    }
}
$files=Get-ChildItem "$root\source","$root\tests" -Filter *.cs | ForEach-Object {
    $n=(Get-Content $_.FullName).Count
    if($n -gt 500){$bad+="$($_.Name) has $n lines, the limit is 500"}
    [pscustomobject]@{file=$_.FullName.Substring($root.Length+1).Replace('\','/');lines=$n}
}
$cases=Select-String -Path "$PSScriptRoot\Regressions.cs","$PSScriptRoot\Stories.cs","$PSScriptRoot\Detect.cs" -Pattern 'Case\("(\w+)","(\w+)","([^"]+)"' | ForEach-Object { [pscustomobject]@{id=$_.Matches[0].Groups[1].Value;kind=$_.Matches[0].Groups[2].Value;claim=$_.Matches[0].Groups[3].Value} }
[pscustomobject]@{files=@($files);cases=@($cases)} | ConvertTo-Json -Depth 4 | Out-File "$root\manifest.json" -Encoding utf8
if($bad){$bad;exit 1}
exit $script:last
