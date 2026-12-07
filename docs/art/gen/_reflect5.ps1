$asm = [Reflection.Assembly]::LoadFrom('C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed\Assembly-CSharp.dll')
$mod = $asm.ManifestModule
$md = $asm.GetType('MaterialDirectory')
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
foreach ($name in @('Electronic','RareElectronic')) {
  $m = $md.GetMethod($name, $flags)
  Write-Output ("METHOD " + $m)
  $il = $m.GetMethodBody().GetILAsByteArray()
  for ($i=0; $i -lt $il.Length-4; $i++) {
    if ($il[$i] -eq 0x72) {
      $tok = [BitConverter]::ToInt32($il, $i+1)
      try { Write-Output ("STR " + $mod.ResolveString($tok)) } catch {}
    }
  }
}
