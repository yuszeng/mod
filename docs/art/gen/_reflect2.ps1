$asm = [Reflection.Assembly]::LoadFrom('C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\Assembly-CSharp.dll')
$gi = $asm.GetType('GameItem')
foreach ($n in @('MayTarget','CanTarget','Target')) {
  $gi.GetMethods() | Where-Object { $_.Name -eq $n } | ForEach-Object {
    $ps = ($_.GetParameters() | ForEach-Object { $_.ParameterType.Name + ' ' + $_.Name }) -join ', '
    Write-Output ("$n :: $ps => " + $_.ReturnType.Name)
  }
}
Write-Output '===== InitPhoneClientDict ====='
$sc = $asm.GetType('StorePhoneClient')
$sc.GetMethod('InitPhoneClientDict').GetParameters() | ForEach-Object { Write-Output $_.ParameterType.Name }
Write-Output '===== DialogFuncs ====='
$pl = $asm.GetType('PhoneClientList')
$f = $pl.GetField('DialogFuncs')
Write-Output $f.FieldType.FullName
Write-Output '===== ShownInPhoneBook ====='
$sc.GetMethod('ShownInPhoneBook').ToString()
$asm.GetTypes() | ForEach-Object { } 
try {
  $asm.GetTypes() | Out-Null
} catch [Reflection.ReflectionTypeLoadException] {
  $_.Exception.Types | Where-Object { $_ -and ($_.Name -match 'Card|Phone') } | ForEach-Object { Write-Output $_.FullName }
}
$mod = $asm.ManifestModule
foreach ($tok in @(0x040010B7, 0x040010BD, 0x040010B6, 0x040010B8, 0x040010B9, 0x040010BA, 0x040010BB)) {
  try {
    $f = $mod.ResolveField($tok)
    Write-Output ("TOK {0:X} {1} {2}" -f $tok, $f.FieldType.Name, $f.Name)
  } catch { Write-Output ("TOK fail {0:X}" -f $tok) }
}
$sc.GetNestedType('PhoneClientType').GetEnumNames() | ForEach-Object { $v = [int]([enum]::Parse($sc.GetNestedType('PhoneClientType'), $_)); Write-Output ("ENUM $_ = $v") }
function DumpIL($typeName, $method) {
  Write-Output "===== IL $typeName.$method ====="
  $t = $asm.GetType($typeName)
  $m = $t.GetMethod($method)
  $il = $m.GetMethodBody().GetILAsByteArray()
  ($il | ForEach-Object { '{0:X2}' -f $_ }) -join ' '
  Write-Output ''
}
DumpIL 'StorePhoneClient' 'ShownInPhoneBook'
DumpIL 'StorePhoneClient' 'GetMiningPhoneClient'
DumpIL 'PhoneClientList' 'CreateMining'
Write-Output '===== strings electronic ====='
$bytes = [IO.File]::ReadAllBytes('C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\Assembly-CSharp.dll')
$text = [Text.Encoding]::ASCII.GetString($bytes)
$matches = [regex]::Matches($text, 'electronic[a-zA-Z0-9_]{0,40}')
$matches | ForEach-Object { $_.Value } | Sort-Object -Unique
