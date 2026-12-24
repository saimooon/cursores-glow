# Cursores Glow

Cursores para Windows en **cualquier color** y tres estilos: **Claro**, **Oscuro** y **Gamer** (neón). Además, dos
RGB animados. Un solo archivo de unos 150 KB: se abre, se elige y se instala.

![Ventana del programa](docs/ventana.png)

![Los 17 cursores en varios colores](docs/cursores.png)

**RGB 1:** una luz recorre el borde y lo va dibujando (en Gamer). **RGB 2:** una línea de pocos colores vecinos que va
pasando por todo el arcoíris.

![RGB 1 arriba y RGB 2 abajo, cuadro a cuadro](docs/rgb.png)

## Usarlo

1. Abre `CursoresGlow.exe`. No pide permisos de administrador.
2. Elige estilo, color (15 listos, dos RGB animados o el que quieras con **+**) y tamaño, de ×1 a ×3.
3. Pasa el mouse por la muestra para probarlos y aprieta **Instalar y usar**.

Funciona en Windows 10 y 11, que ya traen lo necesario (.NET Framework 4).

El programa no está firmado, así que Windows puede mostrar "Windows protegió su PC" al abrirlo descargado de
internet. Cada versión publica su huella SHA-256 para comprobar que el archivo es el original.

## Qué toca y qué no

- Solo cambia los cursores de tu usuario. No escribe en `C:\Windows` ni borra otros esquemas.
- Los archivos quedan en `%LOCALAPPDATA%\CursoresGlow`, y cada combinación aparece en la lista de esquemas de Windows.
- El tamaño es el del puntero de Windows, así que vale también para otros cursores hasta que vuelvas atrás.
- Antes de instalar guarda los cursores y el tamaño que tenías. **Volver a mis cursores de antes** los deja igual.
- **Quitar todo lo instalado** borra los archivos y los esquemas que agregó.

## Desde la consola

```
CursoresGlow.exe --instalar gamer rgb2
CursoresGlow.exe --instalar oscuro FF8800 1.75
CursoresGlow.exe --restaurar
CursoresGlow.exe --desinstalar
```

No muestra nada; responde con el código de salida: 0 listo, 1 error, 2 argumentos inválidos, 3 nada que restaurar.

## Compilar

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

Hecho por Simón Andaur.
