# Cursores Glow

Cursores para **Windows** y **Mac** en **cualquier color** y tres estilos: **Claro**, **Oscuro** y **Gamer** (neón).
Además, dos RGB animados. Gratis y de código abierto.

| | Descarga | Código |
| --- | --- | --- |
| Windows 10 y 11 | [CursoresGlow.exe](https://github.com/saimooon/cursores-glow/releases/latest/download/CursoresGlow.exe) | [`src/`](src) (C#) |
| macOS 11 o posterior | [CursoresGlow.dmg](https://github.com/saimooon/cursores-glow/releases/latest/download/CursoresGlow.dmg) | [`mac/`](mac) (Swift) |

![Ventana del programa](docs/ventana.png)

![Los 17 cursores en varios colores](docs/cursores.png)

**RGB 1:** una luz recorre el borde y lo va dibujando (en Gamer). **RGB 2:** una línea de pocos colores vecinos que va
pasando por todo el arcoíris.

![RGB 1 arriba y RGB 2 abajo, cuadro a cuadro](docs/rgb.png)

## En Windows

1. Abre `CursoresGlow.exe`. No pide permisos de administrador.
2. Elige estilo, color (15 listos, dos RGB animados o el que quieras con **+**) y tamaño, de ×1 a ×3.
3. Pasa el mouse por la muestra para probarlos y aprieta **Instalar y usar**.

Funciona en Windows 10 y 11, que ya traen lo necesario (.NET Framework 4).

El programa no está firmado, así que Windows puede mostrar "Windows protegió su PC" al abrirlo descargado de
internet. Cada versión publica su huella SHA-256 para comprobar que el archivo es el original.

### Qué toca y qué no

- Solo cambia los cursores de tu usuario. No escribe en `C:\Windows` ni borra otros esquemas.
- Los archivos quedan en `%LOCALAPPDATA%\CursoresGlow`, y cada combinación aparece en la lista de esquemas de Windows.
- El tamaño es el del puntero de Windows, así que vale también para otros cursores hasta que vuelvas atrás.
- Antes de instalar guarda los cursores y el tamaño que tenías. **Volver a mis cursores de antes** los deja igual.
- **Quitar todo lo instalado** borra los archivos y los esquemas que agregó.

### Desde la consola

```
CursoresGlow.exe --instalar gamer rgb2
CursoresGlow.exe --instalar oscuro FF8800 1.75
CursoresGlow.exe --restaurar
CursoresGlow.exe --desinstalar
```

No muestra nada; responde con el código de salida: 0 listo, 1 error, 2 argumentos inválidos, 3 nada que restaurar.

## En Mac

![La versión para Mac](docs/ventana-mac.png)

1. Abre `CursoresGlow.dmg` y arrastra la app a **Aplicaciones**.
2. Ábrela desde ahí. Como no tiene la firma pagada de Apple, la primera vez macOS la bloquea: ve a **Ajustes del
   Sistema > Privacidad y seguridad**, baja hasta el aviso de Cursores Glow y aprieta **Abrir de todos modos**. En
   macOS 14 o anterior basta con clic derecho sobre la app y **Abrir**.
3. Elige y aprieta **Instalar y usar**. **Volver al puntero de Apple** deja todo como venía.

Sirve en los Mac con Apple Silicon y con Intel. Probada en los dos con macOS 15 y 26, y
también funcionó en un Mac con macOS 12 Monterey. Está hecha para funcionar desde macOS 11.

- Apple no ofrece una forma oficial de cambiar los cursores de todo el sistema. La app usa las mismas funciones
  internas que [Mousecape](https://github.com/alexzielenski/Mousecape), así que una actualización de macOS podría
  dejarla sin efecto. No pide contraseña ni modifica archivos del sistema.
- macOS olvida los cursores al cerrar sesión: un ayudante de la misma app los vuelve a poner al entrar
  (`~/Library/LaunchAgents/cl.simonandaur.cursoresglow.plist`). Se borra al volver al puntero de Apple.
- Las capturas de pantalla de macOS que incluyen el puntero muestran repetidos los cursores animados. Es solo la captura.
- Para quitarla: **Volver al puntero de Apple** y luego la app a la papelera.
- Las señales de copiar y de enlace que aparecen al arrastrar archivos siguen siendo las de Apple. Algunos programas
  traen sus propios cursores, y esos no cambian.

En la terminal acepta las mismas opciones que en Windows:

```
"/Applications/Cursores Glow.app/Contents/MacOS/CursoresGlow" --instalar gamer rgb2 1.75
```

## Compilar

### Windows

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Usa el compilador de C# que trae Windows, corre las pruebas (en un registro aparte, sin tocar tus cursores) y deja el
programa en `dist\`. `tests\prueba-real.ps1` instala y desinstala de verdad, y comprueba que todo quede como estaba.

| Archivo | Qué hace |
| --- | --- |
| `src/Look.cs` | Estilos y colores |
| `src/Glyphs.cs` | La forma de cada uno de los 17 cursores |
| `src/Renderer.cs` | Dibujo a cualquier tamaño, con brillo |
| `src/Contour.cs` | El borde de cada cursor, por donde corre la luz de RGB 1 |
| `src/CursorFile.cs` | Archivos `.cur` y `.ani` |
| `src/Installer.cs` | Instalar, volver atrás y quitar |
| `src/MainForm.cs`, `src/Controls.cs` | La ventana |

### Mac

```
bash mac/build.sh
```

Necesita las herramientas de Apple (`xcode-select --install`). Las formas salen de `docs/glow-shapes.js`, que genera la
versión de Windows: los dos programas y la página dibujan los mismos cursores. Cada cambio se compila y se prueba en los
Mac de GitHub (`.github/workflows/mac.yml`): instala los cursores de verdad, los lee de vuelta y comprueba que al
quitarlos queden los de Apple.

| Archivo | Qué hace |
| --- | --- |
| `mac/Sources/Look.swift` | Estilos, colores y tamaños |
| `mac/Sources/Shapes.swift` | Lee las formas |
| `mac/Sources/Renderer.swift` | Dibujo a cualquier tamaño, con brillo |
| `mac/Sources/CursorServer.swift` | Pone los cursores en macOS y devuelve los de Apple |
| `mac/Sources/Installer.swift` | Recuerda la elección y la repone al iniciar sesión |
| `mac/Sources/Window.swift` | La ventana |

## Code signing policy

[Política de firma de código](docs/politica-de-firma.md) · [Política de privacidad](docs/privacidad.md). El programa no
se conecta a internet ni recopila datos. Por ahora las versiones **no están firmadas**: se prepara la postulación a
[SignPath Foundation](https://signpath.org) para firmar la de Windows.

## Licencia

[MIT](LICENSE): úsalo, cámbialo y compártelo. Las funciones internas de macOS se conocen gracias a Mousecape, de Alex
Zielenski, y a Alacatia Labs.

Hecho por Simón Andaur.
