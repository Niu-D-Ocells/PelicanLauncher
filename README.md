# Pelican Launcher

Lanzador multiplataforma (Windows y Linux x64) en **.NET 8 + Avalonia UI 11** que separa la instalación local de Stardew Valley de los mods exigidos por cada servidor **Pelican 4Ever**.

## Cómo funciona el aislamiento

El lanzador ejecuta SMAPI usando su argumento nativo `--mods-path`:

```bash
StardewModdingAPI --mods-path "<datos_del_launcher>/profiles/<serverId>/Mods"
```

- Tu carpeta `Mods/` habitual de Steam/GOG **no se modifica** ni interfiere con el servidor.
- Cada servidor dispone de un perfil independiente (mods, caché de manifiesto y copias de seguridad).
- Al actualizar un mod propietario (`managed: "auto"`), se verifica el `SHA-256` obligatorio y se preservan `data/device_key.json` y `config.json`.
- Para mods de terceros (`managed: "external"`), el lanzador redirige a la página oficial del autor y permite arrastrar y soltar los `.zip` descargados (incluyendo packs multi-mod como *Nature In The Valley*).

> **Nota:** En Android, el lanzador actual de SMAPI no acepta `--mods-path` desde otra aplicación; Android mantiene su flujo manual habitual.

## Estructura de la solución

- `src/PelicanLauncher.Core/` — Lógica de dominio pura (sin dependencias de UI): manifiestos, escáner SMAPI, evaluador exacto, actualizador con backup de clave, importador ZIP seguro contra *Zip Slip*, identidad `device_key.json`, detector de Stardew/SMAPI y lanzador de proceso.
- `src/PelicanLauncher.App/` — Interfaz de escritorio en Avalonia UI 11.
- `tests/PelicanLauncher.Tests/` — Pruebas unitarias xUnit.
- `manifests/pelican-preview.json` — Manifiesto por defecto del servidor preview.

## Instalación

1. Instala Stardew Valley 1.6.15 y SMAPI 4.1.10 o posterior para el modpack de preview. Descarga el archivo correspondiente desde [Releases](https://github.com/Niu-D-Ocells/PelicanLauncher/releases). No necesitas instalar .NET.
2. En Windows extrae todo el ZIP y abre `PelicanLauncher.App.exe`. En Linux extrae el tar.gz y ejecuta `./PelicanLauncher.App` dentro de la carpeta. Si el juego no se detecta, selecciona su carpeta.
3. En el perfil preview pulsa **Actualizar propios**. Descarga los ZIP de terceros desde los enlaces del listado y arrástralos a la ventana. Comprueba las versiones exactas.
4. Si ya tenías acceso, importa tu `Mods/Pelican4Ever/data/device_key.json` desde los ajustes antes de jugar. No compartas ese archivo.
5. Pulsa **Jugar** y usa la conexión LAN con los datos del [Discord oficial](https://discord.gg/kKxqKGK7b9). Consulta la [guía de acceso](https://github.com/Niu-D-Ocells/Pelican4Ever/blob/main/docs/servidor-preview.md).

El perfil oficial consulta [el manifiesto de preview](manifests/pelican-preview.json) al iniciar y al refrescar. Sin conexión usa la caché o la copia incluida. Los mods automáticos requieren HTTPS y SHA-256. Añade solo perfiles de confianza porque los mods ejecutan código en tu equipo.

## Compilación

Con el SDK .NET 8 ejecuta `dotnet test -c Release`. Para generar los paquetes autocontenidos y sus sumas en `publish/`, ejecuta `./scripts/package.sh` en Linux con zip y tar instalados.
