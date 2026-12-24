# Prueba con los cursores reales de este usuario: instala, comprueba lo que Windows usa, desinstala y
# compara el registro con el de antes. Cambia los cursores unos segundos.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class Win {
  [DllImport("user32.dll")] public static extern IntPtr LoadCursor(IntPtr instance, int id);
  [DllImport("user32.dll")] public static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int w, int h, uint step, IntPtr brush, uint flags);
}
'@
$exe = "$PWD\dist\CursoresAColor.exe"
$key = 'HKCU:\Control Panel\Cursors'
$own = "$env:LOCALAPPDATA\CursoresAColor"
if (Test-Path $own) { throw 'Ya tienes Cursores a Color instalado: esta prueba lo borraría.' }

function Get-State {
  foreach ($path in $key, "$key\Schemes") {
    $item = Get-Item $path -ErrorAction SilentlyContinue
    if ($item) { foreach ($n in $item.GetValueNames() | Sort-Object) { "$path|$n|$($item.GetValueKind($n))|$($item.GetValue($n, $null, 'DoNotExpandEnvironmentNames'))" } }
  }
}
function Invoke-App([string[]]$arguments) {
  $p = Start-Process $exe -ArgumentList $arguments -Wait -PassThru
  if ($p.ExitCode -ne 0) { throw "$arguments terminó con $($p.ExitCode)" }
}
# Dibuja los cursores del sistema que Windows entrega a los programas en este momento
function Save-SystemCursors([string]$name) {
  $ids = 32512, 32651, 32650, 32514, 32515, 32513, 32631, 32648, 32645, 32644, 32642, 32643, 32646, 32516, 32649
  $bmp = New-Object Drawing.Bitmap (($ids.Count) * 72), 72
  $g = [Drawing.Graphics]::FromImage($bmp); $g.Clear([Drawing.Color]::Gray)
  $dc = $g.GetHdc(); $x = 4
  foreach ($id in $ids) { [void][Win]::DrawIconEx($dc, $x, 4, [Win]::LoadCursor([IntPtr]::Zero, $id), 0, 0, 0, [IntPtr]::Zero, 3); $x += 72 }
  $g.ReleaseHdc($dc); $g.Dispose(); $bmp.Save("$PWD\build\$name.png"); $bmp.Dispose()
}

$before = (Get-State) -join "`n"
[IO.File]::WriteAllText("$PWD\build\registro-antes.txt", $before)
Save-SystemCursors 'real-0-antes'
try {
  $i = 1
  foreach ($look in @('oscuro', 'rojo'), @('gamer', 'arcoiris')) {
    $time = Measure-Command { Invoke-App (@('--instalar') + $look) }
    Start-Sleep -Milliseconds 700
    Save-SystemCursors "real-$i-$($look[0])"; $i++
    $arrow = (Get-ItemProperty $key).Arrow
    if (-not (Test-Path $arrow) -or $arrow -notlike "$own\$($look[0])*") { throw "Cursor inesperado: $arrow" }
    "ok    $look en $([math]::Round($time.TotalSeconds, 1)) s -> $arrow"
  }
  "ok    ocupan $([math]::Round((Get-ChildItem $own -Recurse -File | Measure-Object Length -Sum).Sum / 1MB, 1)) MB"
} catch { "FALLA $_"; throw } finally { Invoke-App @('--desinstalar') }
Start-Sleep -Milliseconds 700
Save-SystemCursors 'real-3-despues'
if (((Get-State) -join "`n") -ne $before) { throw 'El registro no quedó igual: compara con build\registro-antes.txt' }
if (Test-Path $own) { throw 'Quedaron archivos' }
if ((Get-FileHash build\real-0-antes.png).Hash -ne (Get-FileHash build\real-3-despues.png).Hash) { throw 'Windows no volvió a mostrar los cursores de antes' }
'ok    registro, archivos y cursores quedaron igual que antes'
'PRUEBA REAL: TODO BIEN'
