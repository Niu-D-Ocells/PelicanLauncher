# Pelican Launcher

Lanzador multiplataforma (Windows, Linux/Steam Deck y macOS) en **.NET 8 + Avalonia UI 11** que separa la instalación local de Stardew Valley de los mods exigidos por cada servidor **Pelican 4Ever**.

## Cómo funciona el aislamiento

El lanzador ejecuta SMAPI usando su argumento nativo `--mods-path`:

```bash
StardewModdingAPI --mods-path "<datos_del_launcher>/profiles/<serverId>/Mods"
```

- Tu carpeta `Mods/` habitual de Steam/GOG **no se modifica** ni interfiere con el servidor.
- Cada servidor dispone de un perfil independiente (mods, caché de manifiesto y copias de seguridad).
- Al actualizar un mod propietario (`managed: "auto"`), se verifica el `SHA-256` (si está definido) y se preservan `data/device_key.json` y `config.json`.
- Para mods de terceros (`managed: "external"`), el lanzador redirige a la página oficial del autor y permite arrastrar y soltar los `.zip` descargados (incluyendo packs multi-mod como *Nature In The Valley*).

> **Nota:** En Android, el lanzador actual de SMAPI no acepta `--mods-path` desde otra aplicación; Android mantiene su flujo manual habitual.

## Estructura de la solución

- `src/PelicanLauncher.Core/` — Lógica de dominio pura (sin dependencias de UI): manifiestos, escáner SMAPI, evaluador exacto, actualizador con backup de clave, importador ZIP seguro contra *Zip Slip*, identidad `device_key.json`, detector de Stardew/SMAPI y lanzador de proceso.
- `src/PelicanLauncher.App/` — Interfaz de escritorio en Avalonia UI 11.
- `tests/PelicanLauncher.Tests/` — Pruebas unitarias xUnit.
- `manifests/pelican-preview.json` — Manifiesto por defecto del servidor preview.

## Formato de `modpack.json`

```json
{
  "schemaVersion": 1,
  "serverId": "pelican-preview",
  "serverName": "Pelican 4Ever — Servidor Preview",
  "serverAddress": "",
  "discordUrl": "https://discord.gg/kKxqKGK7b9",
  "smapiMinVersion": "4.1.0",
  "stardewVersion": "1.6.15",
  "mods": [
    {
      "id": "Pelican4Ever.SVRTMP",
      "name": "Pelican 4Ever",
      "version": "0.7.1",
      "managed": "auto",
      "required": true,
      "downloadUrl": "https://github.com/Niu-D-Ocells/Pelican4Ever/releases/download/0.7.1/Pelican4Ever.0.7.1.zip",
      "sha256": "",
      "preservePaths": ["data/device_key.json", "config.json"]
    },
    {
      "id": "Pathoschild.ContentPatcher",
      "name": "Content Patcher",
      "version": "2.9.1",
      "managed": "external",
      "required": true,
      "pageUrl": "https://www.nexusmods.com/stardewvalley/mods/1915?tab=files"
    }
  ]
}
```

## Compilar y probar

```bash
dotnet build PelicanLauncher.sln -c Release
dotnet test PelicanLauncher.sln -c Release
```
