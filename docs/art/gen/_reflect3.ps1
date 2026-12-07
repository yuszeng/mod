$asm = [Reflection.Assembly]::LoadFrom('C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\Assembly-CSharp.dll')
$types = $null
try { $types = $asm.GetTypes() } catch { $types = $_.Exception.Types }
$types | Where-Object { $_ -and ($_.Name -match 'Electronic|CardItem|PhoneCard') } | ForEach-Object { Write-Output $_.FullName }
Write-Output '--- methods named *Card* ---'
$types | Where-Object { $_ } | ForEach-Object {
  $_.GetMethods() | Where-Object { $_.Name -match 'cardMining|CardMining|electronicPart' } | ForEach-Object {
    Write-Output ($_.DeclaringType.Name + '.' + $_.Name)
  }
}
