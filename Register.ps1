# Only adds this voice under the interactive user's own registry.
$ErrorActionPreference='Stop'
$guid='{DD717D1A-9445-4907-8913-F6BF4A912419}'
$voice='Software\Microsoft\Speech\Voices\Tokens\FairyLocal_ZhCN_v1'
$cls="Software\Classes\CLSID\$guid"
$label='Fairy - Chinese (Simplified)'
$attrs=@{Name='Fairy';Language='804';Gender='Female';Age='Adult';Vendor='Fairy Local';Version='1.0'}
if([Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Run as the current non-elevated user.'}
foreach($arch in 'x64','x86'){
 $dll=Join-Path $PSScriptRoot "$arch\FairySapi.dll"
 if(!(Test-Path -LiteralPath $dll -PathType Leaf)){throw "Missing $dll"}
 $view=if($arch -eq 'x64'){'Registry64'}else{'Registry32'}
 $user=[Microsoft.Win32.RegistryKey]::OpenBaseKey('CurrentUser',$view)
 try{
  $old=$user.OpenSubKey($cls)
  if($old){$server=$old.OpenSubKey('InprocServer32');if(!$server -or $server.GetValue('') -ne $dll){throw "CLSID conflict for $arch"}; $server.Close();$old.Close()}
  $old=$user.OpenSubKey($voice)
  if($old){if($old.GetValue('CLSID') -ne $guid){throw 'Existing unrelated voice'};$old.Close()}
  $k=$user.CreateSubKey("$cls\InprocServer32")
  $k.SetValue('',$dll)
  $k.SetValue('ThreadingModel','Both')
  $k.Close()
  $k=$user.CreateSubKey($voice)
  $k.SetValue('',$label);$k.SetValue('804',$label);$k.SetValue('409',$label)
  $k.SetValue('CLSID',$guid)
  $a=$k.CreateSubKey('Attributes')
  foreach($item in $attrs.GetEnumerator()){$a.SetValue($item.Key,$item.Value)}
  $a.Close();$k.Close()
  Write-Host "$view Fairy registered for current user only."
 }finally{$user.Close()}
}
