# PelicanLauncher

[English](README.md) · **Español** · [Descargar para Windows o Linux x64](https://github.com/Niu-D-Ocells/PelicanLauncher/releases/latest)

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

## Idioma

El launcher usa español si el idioma del sistema es español e inglés en los demás casos. En **Ajustes → Idioma / Language** puedes elegir **Español**, **English** o **Idioma del sistema**. El cambio se aplica al instante y se guarda para todos los perfiles. El idioma del juego se mantiene.

## Estructura de la solución

- `src/PelicanLauncher.Core/` — Lógica de dominio pura (sin dependencias de UI): manifiestos, escáner SMAPI, evaluador exacto, actualizador con backup de clave, importador ZIP seguro contra *Zip Slip*, identidad `device_key.json`, detector de Stardew/SMAPI y lanzador de proceso.
- `src/PelicanLauncher.App/` — Interfaz de escritorio en Avalonia UI 11.
- `tests/PelicanLauncher.Tests/` — Pruebas unitarias xUnit.
- `manifests/pelican-preview.json` — Manifiesto por defecto del servidor preview.

## Instalación

1. Instala Stardew Valley 1.6.15 y SMAPI 4.1.10 o posterior para el modpack de preview. Descarga el archivo correspondiente desde [Releases](https://github.com/Niu-D-Ocells/PelicanLauncher/releases). No necesitas instalar .NET.
2. En Windows extrae todo el ZIP y abre `PelicanLauncher.App.exe`. En Linux extrae el tar.gz y ejecuta `./PelicanLauncher.App` dentro de la carpeta. Si el juego no se detecta, selecciona su carpeta.
3. En el perfil preview pulsa **Actualizar mods**. Descarga los ZIP de terceros desde los enlaces del listado y arrástralos a la ventana. Comprueba las versiones exactas. El ZIP de Nature In The Valley instala dos entradas.
4. Si ya tenías acceso, importa tu `Mods/Pelican4Ever/data/device_key.json` desde los ajustes antes de jugar. No compartas ese archivo.
5. Pulsa **Jugar** y usa la conexión LAN con los datos del [Discord oficial](https://discord.gg/kKxqKGK7b9). Consulta la [guía de acceso](https://github.com/Niu-D-Ocells/Pelican4Ever/blob/main/docs/servidor-preview.md).

El perfil oficial consulta [el manifiesto de preview](https://github.com/Niu-D-Ocells/PelicanLauncher/blob/main/manifests/pelican-preview.json) al iniciar y al refrescar. Sin conexión usa la caché o la copia incluida. Los mods automáticos requieren HTTPS y SHA-256. Añade solo perfiles de confianza porque los mods ejecutan código en tu equipo.

## Compilación

Al editar las traducciones en `src/PelicanLauncher.Core/Localization/`, actualiza ambos catálogos. Las pruebas comparan las claves usadas, los textos vacíos y los parámetros de formato. Con el SDK .NET 8 ejecuta `dotnet test -c Release`. Para generar los paquetes autocontenidos y sus sumas en `publish/`, ejecuta `./scripts/package.sh` en Linux con zip y tar instalados.

## Mods opcionales

El perfil preview arranca con seis componentes obligatorios. Marca **Corazón Pelican** o **Pelican Chat** y pulsa **Actualizar mods** para instalarlos. La selección se guarda por perfil. Si desmarcas un mod ya instalado, se mueve a `DisabledMods/`, fuera del directorio que lee SMAPI, junto con su configuración. Vuelve a marcarlo para restaurarlo. Haz los cambios con el juego cerrado.

Antes de jugar, el launcher comprueba de nuevo las versiones seleccionadas. Si detecta un mod ajeno a la lista, indica su identificador y bloquea el arranque hasta que lo retires. Puedes abrir el directorio desde **Ajustes → Abrir perfil**. Para jugar con tus mods personales, inicia SMAPI como de costumbre, sin `--mods-path`. El aislamiento se limita a los mods. Las partidas guardadas siguen siendo las del mismo usuario.

## Actualizar el launcher

Al arrancar se consulta la [última versión estable](https://github.com/Niu-D-Ocells/PelicanLauncher/releases/latest). También puedes pulsar la versión en la parte superior de la ventana. Si hay una nueva, puedes ver las notas, elegir **Ahora no** o confirmar con **Actualizar y reiniciar**. Solo al confirmar se descarga el archivo de tu plataforma. Las betas se instalan manualmente.

Extrae la aplicación en una carpeta propia con permiso de escritura. El actualizador comprueba tamaño, SHA-256 y versión, reemplaza los archivos de la aplicación y conserva una copia hasta que la nueva ventana confirme el arranque. Si falla el inicio intenta restaurar la instalación anterior. Los perfiles se guardan aparte, en `%LOCALAPPDATA%/PelicanLauncher` o `$XDG_DATA_HOME/PelicanLauncher` (por defecto `~/.local/share/PelicanLauncher`).

Para publicar actualizaciones usa etiquetas estables `X.Y.Z` o `vX.Y.Z` y los dos archivos generados por `scripts/package.sh`. El actualizador usa el campo `digest` de cada archivo publicado en GitHub. Ante una descarga sin hash válido se cancela la instalación.

Tipografía [Pixelify Sans](https://github.com/google/fonts/tree/main/ofl/pixelifysans) con [licencia OFL](https://github.com/Niu-D-Ocells/PelicanLauncher/blob/main/src/PelicanLauncher.App/Assets/Fonts/OFL.txt).
