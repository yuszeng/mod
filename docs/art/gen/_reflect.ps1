$asm = [Reflection.Assembly]::LoadFrom('C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\Assembly-CSharp.dll')
function Dump($name) {
  Write-Output "===== $name ====="
  $t = $asm.GetType($name)
  if ($null -eq $t) { Write-Output 'NOT FOUND'; return }
  $t.GetFields() | ForEach-Object { Write-Output ("F " + $_.FieldType.Name + " " + $_.Name) }
  $t.GetMethods() | Where-Object { $_.DeclaringType.Name -eq $name } | ForEach-Object { Write-Output ("M " + $_.Name) }
}
$sc = $asm.GetType('StorePhoneClient')
$sc.GetNestedTypes() | ForEach-Object { Write-Output ("NEST " + $_.FullName) }
$sc.GetConstructors() | ForEach-Object { Write-Output $_.ToString() }
$pl = $asm.GetType('PhoneClientList')
Write-Output ("MINING PARAMS " + $pl.GetMethod('CreateMining').GetParameters().Count)
$enum = $sc.GetNestedType('PhoneClientType')
if ($enum) { [enum]::GetNames($enum) | ForEach-Object { Write-Output $_ } }
Dump 'StorePhoneClient'
$gi = $asm.GetType('GameItem')
$m = $gi.GetMethod('Target')
Write-Output '===== Target signature ====='
Write-Output $m.ToString()
$ps = $asm.GetType('PlayerStore')
$ps.GetFields() | Where-Object { $_.Name -match 'Phone' } | ForEach-Object { Write-Output ("PF " + $_.FieldType + " " + $_.Name) }
$ps.GetProperties() | Where-Object { $_.Name -match 'Phone' } | ForEach-Object { Write-Output ("PP " + $_.PropertyType + " " + $_.Name) }
Dump 'PhoneClientList'
Write-Output '===== GameItem methods containing Target ====='
$gi = $asm.GetType('GameItem')
$gi.GetMethods() | Where-Object { $_.Name -match 'Target|May|Can' } | ForEach-Object { Write-Output $_.Name }
Write-Output '===== ItemDirectory methods ====='
$asm.GetType('ItemDirectory').GetMethods() | Where-Object { $_.DeclaringType.Name -eq 'ItemDirectory' } | ForEach-Object { Write-Output $_.Name }
