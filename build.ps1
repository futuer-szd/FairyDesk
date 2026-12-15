param([string]$Part="all",[string[]]$Arch=@('x64','x86'))
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
foreach($dir in $Arch){if($dir -notin "x64","x86"){throw $dir}; if(!(Test-Path $dir)){New-Item -ItemType Directory -Path $dir|Out-Null}}
try{
$vs='C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Tools\MSVC\14.44.35207'
$kits='C:\Program Files (x86)\Windows Kits\10'
$ver='10.0.26100.0'
foreach($a in $Arch){
 if($a -notin 'x86','x64'){throw $a}
 $dest=$a
 $bin="$vs\bin\Hostx64\$a"
 $common=@('/nologo','/std:c++17','/EHsc','/utf-8','/O2','/MT','/W3','/DUNICODE','/D_UNICODE','/D_WIN32_WINNT=0x0A00',"/I$vs\include","/I$vs\atlmfc\include")
 foreach($sub in 'ucrt','shared','um','winrt'){ $common+="/I$kits\Include\$ver\$sub" }
 $link=@('/link',"/LIBPATH:$vs\lib\$a","/LIBPATH:$kits\Lib\$ver\ucrt\$a","/LIBPATH:$kits\Lib\$ver\um\$a",'ole32.lib','sapi.lib','uuid.lib','oleaut32.lib','winhttp.lib','iphlpapi.lib','ws2_32.lib','bcrypt.lib','advapi32.lib','/DYNAMICBASE','/NXCOMPAT')

 if($a -eq 'x64' -and $Part -in 'all','core'){
  & "$bin\cl.exe" @common /LD /fp:fast /arch:AVX2 /Iinclude src\Core.cpp /Fox64\Core.obj /FeFairyCore.dll @link /IMPLIB:x64\Core.lib
  if($LASTEXITCODE){throw "Core compilation failed"}
 }
 if($Part -in 'all','bridge'){
  & "$bin\cl.exe" @common /LD src\Bridge.cpp "/Fo$a\Bridge.obj" "/Fe$a\FairySapi.dll" @link '/DEF:src\Fairy.def'
  if($LASTEXITCODE){throw "SAPI5 compilation failed"}
  & "$bin\cl.exe" @common 'src\Test.cpp' "/Fo$a\Check.obj" "/Fe$a\Check.exe" @link
  if($LASTEXITCODE){throw "Test build failed"}
 }
}
$csc='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if($Part -in 'all','engine'){
 & $csc /nologo /platform:x64 /optimize+ /codepage:65001 /out:FairyEngine.exe src\Engine.cs src\Front.cs
 if($LASTEXITCODE){throw 'Engine build failed'}
}
if($Part -in 'all','desk'){
 & $csc /nologo /platform:x64 /target:winexe /optimize+ /codepage:65001 /r:Microsoft.CSharp.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:FairyDesk.exe src\Desk.cs
 if($LASTEXITCODE){throw 'Desk build failed'}
}
}finally{Pop-Location}
