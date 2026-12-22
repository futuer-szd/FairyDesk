#Requires -Version 7.5
[CmdletBinding(SupportsShouldProcess)]
param()
$ErrorActionPreference='Stop'
$dir=if($env:CODEX_HOME){$env:CODEX_HOME}else{Join-Path $HOME '.codex'}
if(!(Test-Path -LiteralPath $dir -PathType Container)){throw 'Initialize Codex first.'}
$file=Join-Path $dir 'hooks.json'
$exe=(Resolve-Path -LiteralPath "$PSScriptRoot\FairyDesk.exe").Path.Replace('\','/')
if($exe -notmatch '^[A-Za-z]:/[\p{L}\p{N} ._/-]+$'){throw 'Use a simple local path for FairyDesk.'}
$legacy='"'+$exe+'" --hook'
# A quoted path alone is a string in PowerShell. Keep spaced paths usable from cmd.exe too.
$cmd=if($exe.Contains(' ')){
 "pwsh -NoProfile -NonInteractive -Command `"& '$exe' --hook`""
}else{$exe+' --hook'}
$old=Test-Path -LiteralPath $file
if($old){
 $item=Get-Item -LiteralPath $file
 if($item.LinkType -or $item.PSIsContainer){throw 'Expected a regular hooks.json file'}
 $raw=Get-Content -LiteralPath $file -Raw
 $cfg=ConvertFrom-Json -InputObject $raw -AsHashtable -DateKind String -NoEnumerate
}else{$cfg=[ordered]@{}}
if($cfg -isnot [Collections.IDictionary]){throw 'Invalid configuration'}
if(!$cfg.Contains('hooks')){$cfg.hooks=[ordered]@{}}
if($cfg.hooks -isnot [Collections.IDictionary]){throw 'Invalid hooks object'}
$changed=$false
foreach($event in 'Stop','PermissionRequest','PostCompact'){
 if(!$cfg.hooks.Contains($event)){$cfg.hooks[$event]=@()}
 if($cfg.hooks[$event] -isnot [array]){throw "Invalid $event hooks"}
 $existing=@(foreach($entry in $cfg.hooks[$event]){foreach($h in $entry.hooks){if($h.command -match 'FairyDesk\.exe'){$h}}})
 if($existing.Count){
  if($existing.Count -ne 1){throw "Review conflicting $event hook"}
  $hook=$existing[0]
  if($hook.command -eq $cmd){continue}
  if($hook.type -ne 'command' -or $hook.command -ne $legacy){throw "Review conflicting $event hook"}
  $hook.command=$cmd
  $changed=$true
  continue
 }
 $timeout=if($event -eq 'Stop'){440}else{30}
 $cfg.hooks[$event]+=@([ordered]@{hooks=@([ordered]@{type='command';command=$cmd;async=$true;timeout=$timeout})})
 $changed=$true
}
if(!$changed){Write-Host 'Already configured';return}
$json=ConvertTo-Json -InputObject $cfg -Depth 100 -WarningAction Stop
if(!$PSCmdlet.ShouldProcess($file,'Add or update three asynchronous FairyDesk hooks')){return}
if($old){
 if((Get-Content -LiteralPath $file -Raw) -cne $raw){throw 'Concurrent change'}
 $suffix=[guid]::NewGuid().ToString('N')
 $tmp="$file.$suffix.tmp"
 [IO.File]::WriteAllText($tmp,$json)
 [IO.File]::Replace($tmp,$file,"$file.$suffix.bak")
}else{
 $stream=[IO.File]::Open($file,'CreateNew')
 try{$stream.Write([Text.Encoding]::UTF8.GetBytes($json))}finally{$stream.Dispose()}
}
Write-Host 'Review each entry in /hooks. Trust settings were not modified.'
