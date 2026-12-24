# Política de firma de código (Code signing policy)

**Estado:** la postulación está en preparación. Las versiones publicadas hasta ahora **no están firmadas**; cada una trae su
huella SHA-256. Esta política se aplicará a las versiones para Windows si SignPath Foundation acepta el proyecto. La
versión para Mac queda fuera.

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by
[SignPath Foundation](https://signpath.org).

## Equipo

| Función | Persona |
| --- | --- |
| Autor y revisor (committer and reviewer) | [Simón Andaur](https://github.com/saimooon) |
| Aprueba cada firma (approver) | [Simón Andaur](https://github.com/saimooon) |

## Reglas

- Solo se firma `CursoresGlow.exe`, compilado por GitHub Actions desde el código de este repositorio
  ([`windows.yml`](../.github/workflows/windows.yml)). Nunca un archivo compilado en otro lado ni de otro proyecto.
- Todo cambio propuesto por otra persona se revisa antes de aceptarlo, incluidos `build.ps1` y los flujos de GitHub.
- Cada versión se aprueba a mano antes de firmarla.
- Las cuentas de GitHub y de SignPath del equipo usan verificación en dos pasos.
- El nombre del producto es siempre «Cursores Glow», y el número de versión es el de la publicación.

## Privacidad

This program will not transfer any information to other networked systems unless specifically requested by the user or
the person installing or operating it. Detalle en la [política de privacidad](privacidad.md).

## Avisar de un problema

Si un archivo firmado parece no cumplir esto, abre un [issue](https://github.com/saimooon/cursores-glow/issues) o
escribe a support@signpath.io.
