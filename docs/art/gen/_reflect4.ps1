$asm = [Reflection.Assembly]::LoadFrom('C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\Assembly-CSharp.dll')
try { $asm.GetTypes() | Out-Null; Write-Output 'ok' } catch {
  Write-Output $_.Exception.GetType().FullName
  $ex = $_.Exception.InnerException
  if ($ex) { Write-Output $ex.GetType().FullName; Write-Output $ex.Message }
  if ($_.Exception.LoaderExceptions) { $_.Exception.LoaderExceptions | Select-Object -First 3 | ForEach-Object { Write-Output $_.Message } }
}
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
$md = $asm.GetType('MaterialDirectory')
Write-Output ("MD " + ($null -ne $md))
if ($md) {
  $md.GetMethods($flags) | ForEach-Object { Write-Output $_.Name }
}
