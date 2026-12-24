#!/bin/bash
# Prueba la app de verdad: la instala desde el .dmg, pone los cursores, comprueba que el inicio automático los
# vuelve a poner y que al quitarla no queda nada. Uso: instalada.sh ARCHIVO.dmg CARPETA_CAPTURAS
set -euo pipefail
cd "$(dirname "$0")/../.."
DMG=$1 SHOTS=$2
P=build/mac/Pruebas.app/Contents/MacOS/Pruebas
E="/Applications/Cursores Glow.app/Contents/MacOS/CursoresGlow"
AGENT="$HOME/Library/LaunchAgents/cl.simonandaur.cursoresglow.plist"
JOB="gui/$(id -u)/cl.simonandaur.cursoresglow"

hdiutil attach -nobrowse -readonly "$DMG" -mountpoint build/mac/montado
ls -l build/mac/montado
ditto "build/mac/montado/Cursores Glow.app" "/Applications/Cursores Glow.app"
hdiutil detach build/mac/montado
codesign --verify --strict "/Applications/Cursores Glow.app"
lipo -archs "$E"

"$E" --instalar nada rojo && exit 1 || [ $? = 2 ]
"$E" --restaurar && exit 1 || [ $? = 3 ]
"$E" --instalar gamer rgb1 2
"$P" puestos gamer rgb1 2
sleep 3; launchctl print "$JOB" | grep -E "state|program|last exit"
screencapture -C -x "$SHOTS/pantalla-gamer.png" || echo "sin permiso para capturar"

echo "--- como al iniciar sesión: sin cursores nuestros y el agente parte de cero"
launchctl bootout "$JOB"; sleep 2
"$P" "$SHOTS" > /dev/null      # its last step puts Apple's back
"$P" puestos gamer rgb1 2 && exit 1
launchctl bootstrap "gui/$(id -u)" "$AGENT"; sleep 6
"$P" puestos gamer rgb1 2

echo "--- cambiar de estilo con el agente andando"
"$E" --instalar claro verde 1.75; sleep 4
"$P" puestos claro verde 1.75

echo "--- la ventana"
open "/Applications/Cursores Glow.app"; sleep 6
pgrep -fl CursoresGlow
screencapture -C -x "$SHOTS/pantalla-ventana.png" || true
osascript -e 'quit app "Cursores Glow"' || true

echo "--- quitar"
"$E" --desinstalar; sleep 2
"$P" originales
[ ! -e "$AGENT" ]
! launchctl print "$JOB" > /dev/null 2>&1
echo "instalada: todo bien"
