#Requires -Version 7.0
[CmdletBinding()]
param([switch]$CheckOnly)
$ErrorActionPreference='Stop'
if (!$IsWindows -or [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString() -ne 'X64' -or ![Environment]::Is64BitProcess) {throw 'Use x64 PowerShell 7 on Windows x64.'}
foreach($name in @('FairyDesk.exe','FairyEngine.exe','FairyCore.dll','onnxruntime.dll','data/fairy.dat','x64/FairySapi.dll','x86/FairySapi.dll','data/approval.wav','data/compact.wav','data/ready.wav','Register.ps1')){
 if(!(Test-Path -LiteralPath (Join-Path $PSScriptRoot $name) -PathType Leaf)){throw "Missing $name. Use the Release ZIP."}
}
$p=Start-Process -FilePath "$PSScriptRoot\FairyDesk.exe" -ArgumentList '--check' -PassThru -Wait -WindowStyle Hidden
if($p.ExitCode){throw 'Desktop check failed'}
$pi=[Diagnostics.ProcessStartInfo]::new("$PSScriptRoot\FairyEngine.exe",'1.0')
$pi.UseShellExecute=$false
$pi.CreateNoWindow=$true
$pi.RedirectStandardInput=$true
$pi.RedirectStandardOutput=$true
$pi.StandardInputEncoding=[Text.UTF8Encoding]::new($false)
$engine=[Diagnostics.Process]::Start($pi)
$pcm=[IO.MemoryStream]::new()
try {
 $stream=$engine.StandardOutput.BaseStream.CopyToAsync($pcm)
 $engine.StandardInput.Write('你好，语音测试。')
 $engine.StandardInput.Close()
 if(!$engine.WaitForExit(90000)){throw 'Synthesis timed out'}
 $stream.GetAwaiter().GetResult() | Out-Null
 if($engine.ExitCode -or $pcm.Length -lt 12000){throw 'Synthesis failed. Check AVX2 and the x64 VC++ runtime.'}
 Write-Host "Local synthesis OK ($($pcm.Length) bytes, silent)."
} finally {
 if(!$engine.HasExited){$engine.Kill()}
 $engine.Dispose()
 $pcm.Dispose()
}
if($CheckOnly){return}
& "$PSScriptRoot\Register.ps1"
$token=New-Object -ComObject SAPI.SpObjectToken
$token.SetId('HKEY_CURRENT_USER\SOFTWARE\Microsoft\Speech\Voices\Tokens\FairyLocal_ZhCN_v1','',$false)
$voice=New-Object -ComObject SAPI.SpVoice
$voice.Voice=$token
$voice.AudioOutputStream=New-Object -ComObject SAPI.SpMemoryStream
$null=$voice.Speak('测试完成。',16)
if($voice.Status.LastHResult -lt 0 -or $voice.AudioOutputStream.GetData().Length -lt 12000){throw 'SAPI test failed'}
Write-Host 'FairyDesk is installed for this account. Open FairyDesk.exe.'
