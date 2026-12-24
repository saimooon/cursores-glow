# Compila con el compilador de C# que ya trae Windows (no hay que instalar nada), prueba y deja
# dist\CursoresAColor.exe con su huella SHA-256.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$common = '/nologo', '/utf8output', '/codepage:65001', '/optimize+', '/warnaserror+', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll'
New-Item -ItemType Directory -Force build, dist | Out-Null

function Invoke-Checked([string]$exe, [string[]]$arguments) {
  & $exe @arguments
  if ($LASTEXITCODE -ne 0) { throw "Falló: $exe" }
}

Invoke-Checked $csc ($common + '/main:Tests' + '/out:build\pruebas.exe' + 'src\*.cs' + 'tests\Tests.cs')
Invoke-Checked .\build\pruebas.exe @()
Invoke-Checked .\build\pruebas.exe @('icon', 'build\app.ico')
Invoke-Checked .\build\pruebas.exe @('sheet', 'docs\cursores.png')
Invoke-Checked .\build\pruebas.exe @('window', 'docs\ventana.png')
Invoke-Checked $csc ($common + '/target:winexe' + '/win32icon:build\app.ico' + '/win32manifest:src\app.manifest' + '/out:dist\CursoresAColor.exe' + 'src\*.cs')
$hash = (Get-FileHash dist\CursoresAColor.exe -Algorithm SHA256).Hash.ToLower()
[IO.File]::WriteAllText("$PSScriptRoot\dist\CursoresAColor.exe.sha256", "$hash  CursoresAColor.exe`n")
"dist\CursoresAColor.exe  $([math]::Round((Get-Item dist\CursoresAColor.exe).Length / 1KB)) KB  $hash"
