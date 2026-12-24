#!/bin/bash
# Compila Cursores Glow para Mac (Apple Silicon e Intel), prueba y deja build/mac/CursoresGlow.dmg con su huella.
# Necesita las herramientas de Apple: xcode-select --install
set -euo pipefail
cd "$(dirname "$0")/.."
VERSION=1.5.0
OUT=build/mac
APP="$OUT/Cursores Glow.app"
TESTS="$OUT/Pruebas.app"
rm -rf "$OUT"
mkdir -p "$OUT/capturas" "$APP/Contents/MacOS" "$APP/Contents/Resources" "$TESTS/Contents/MacOS" "$TESTS/Contents/Resources"

compile() { # destination, sources...
  local to=$1; shift
  for arch in arm64 x86_64; do
    swiftc -O -swift-version 5 -target "$arch-apple-macos11.0" -o "$OUT/$arch.bin" "$@"
  done
  lipo -create -output "$to" "$OUT/arm64.bin" "$OUT/x86_64.bin"
  rm "$OUT/arm64.bin" "$OUT/x86_64.bin"
}

shared=()
for f in mac/Sources/*.swift; do [ "$(basename "$f")" = main.swift ] || shared+=("$f"); done
compile "$TESTS/Contents/MacOS/Pruebas" "${shared[@]}" mac/Tests/main.swift
cp docs/glow-shapes.js "$TESTS/Contents/Resources/"
sed -e "s/@VERSION@/$VERSION/" -e 's/>CursoresGlow</>Pruebas</' -e 's/cl.simonandaur.cursoresglow/cl.simonandaur.cursoresglow.pruebas/' mac/Info.plist > "$TESTS/Contents/Info.plist"
"$TESTS/Contents/MacOS/Pruebas" "$OUT/capturas"
"$TESTS/Contents/MacOS/Pruebas" icono "$OUT/icono.iconset"

compile "$APP/Contents/MacOS/CursoresGlow" mac/Sources/*.swift
cp docs/glow-shapes.js LICENSE "$APP/Contents/Resources/"
iconutil -c icns -o "$APP/Contents/Resources/icono.icns" "$OUT/icono.iconset"
sed "s/@VERSION@/$VERSION/" mac/Info.plist > "$APP/Contents/Info.plist"
plutil -lint "$APP/Contents/Info.plist"
# El ayudante que repone los cursores al iniciar sesión: el mismo programa con otra identidad.
HELPER="$APP/Contents/Helpers/Ayudante.app"
mkdir -p "$HELPER/Contents/MacOS" "$HELPER/Contents/Resources"
cp "$APP/Contents/MacOS/CursoresGlow" "$HELPER/Contents/MacOS/"
cp docs/glow-shapes.js "$APP/Contents/Resources/icono.icns" "$HELPER/Contents/Resources/"
sed 's/cl.simonandaur.cursoresglow/cl.simonandaur.cursoresglow.ayudante/' "$APP/Contents/Info.plist" > "$HELPER/Contents/Info.plist"
# Firma local: sin cuenta de desarrollador de Apple no hay otra. Los Mac con Apple Silicon exigen al menos esta.
codesign --force --sign - "$HELPER"
codesign --force --sign - "$APP"
codesign --verify --deep --strict "$APP"

mkdir "$OUT/disco"
cp -R "$APP" "$OUT/disco/"
ln -s /Applications "$OUT/disco/Aplicaciones"
for try in 1 2 3; do
  hdiutil create -volname "Cursores Glow" -srcfolder "$OUT/disco" -format UDZO -ov "$OUT/CursoresGlow.dmg" && break
  [ $try = 3 ] && exit 1
  sleep 5
done
(cd "$OUT" && shasum -a 256 CursoresGlow.dmg > CursoresGlow.dmg.sha256 && cat CursoresGlow.dmg.sha256 && ls -l CursoresGlow.dmg)
