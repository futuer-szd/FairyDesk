# Register only the two SAPI5 list entries. No DLL registration, defaults or OneCore changes.
$ErrorActionPreference='Stop'
$guid='{DD717D1A-9445-4907-8913-F6BF4A912419}'
$path='SOFTWARE\Microsoft\Speech\Voices\Tokens'
$name='FairyLocal_ZhCN_v1'
$label='Fairy - Chinese (Simplified)'
$attrs=@{Name='Fairy';Language='804';Gender='Female';Age='Adult';Vendor='Fairy Local';Version='1.0'}
if(![Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Administrator approval required.'}
$parents=@()
try{
 foreach($v in 'Registry64','Registry32'){
  $base=[Microsoft.Win32.RegistryKey]::OpenBaseKey('LocalMachine',$v)
  try{$k=$base.OpenSubKey($path,$true)}finally{$base.Dispose()}
  if(!$k){throw "Missing SAPI category $v"}
  $parents+=$k
  $old=$k.OpenSubKey($name)
  if($old){
   try{if($old.GetValue('CLSID') -ne $guid -or $old.GetValue('') -ne $label){throw 'Existing different voice'}}finally{$old.Dispose()}
  }
 }
 foreach($k in $parents){
  $token=$k.CreateSubKey($name)
  try{
   $token.SetValue('',$label);$token.SetValue('804',$label);$token.SetValue('409',$label)
   $a=$token.CreateSubKey('Attributes')
   try{foreach($item in $attrs.GetEnumerator()){$a.SetValue($item.Key,$item.Value)}}finally{$a.Dispose()}
   $token.SetValue('CLSID',$guid)
  }finally{$token.Dispose()}
 }
}finally{foreach($p in $parents){$p.Dispose()}}
