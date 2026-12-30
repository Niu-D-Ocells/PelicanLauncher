# PelicanLauncher

**English** · [Español](README.es.md) · [Download for Windows or Linux x64](https://github.com/Niu-D-Ocells/PelicanLauncher/releases/latest)

Play on a Pelican 4Ever server without changing your personal Stardew Valley mods. Each server has its own mods folder. Start SMAPI directly to use your usual mods again. Both ways of launching the game use the same saves.

## Get started

1. Install Stardew Valley 1.6.15 and SMAPI 4.1.10 or later for the preview server.
2. Download the **win-x64.zip** or **linux-x64.tar.gz** package from [Releases](https://github.com/Niu-D-Ocells/PelicanLauncher/releases/latest). Extract the whole archive into a folder you can write to. Both packages include .NET.
3. On Windows, open `PelicanLauncher.App.exe`. On Linux, run `./PelicanLauncher.App` from the extracted folder. If the launcher can't find the game, choose **Select folder** and select the directory containing SMAPI.
4. Choose **Pelican 4Ever — Preview Server** and click **Update mods**. Use **Download** for third-party mods. Get the exact versions shown in the list and drop the ZIP files into the launcher or select **Import ZIP**. The Nature In The Valley archive supplies two entries.
5. If you have already paired your device, go to **Settings → Import** and select `Mods/Pelican4Ever/data/device_key.json` from your previous installation. Keep that file private.
6. When the selected mods are ready, click **Play**. In the game, choose **Co-op → Join LAN Game**. Get the address and pairing instructions from [the official Discord](https://discord.gg/kKxqKGK7b9). Stardew Valley remembers the last host you entered.

## Language

The launcher uses Spanish on Spanish-language systems and English everywhere else. Choose **Settings → Language / Idioma** to switch between **English**, **Español** and **System language**. The setting applies immediately and is saved across profiles. It does not change the game language.

## Optional mods

The preview profile has six required entries. Select **Corazón Pelican** or **Pelican Chat** and click **Update mods** to install them. Turn them off to move their files and settings into the profile’s `DisabledMods/` folder. Turn them on again to restore them. Close the game before changing mods.

If the launcher finds an unexpected mod, open **Settings → Open profile**, move that mod out of the profile’s mods folder, then click **Refresh**. The launcher checks your selection again before starting SMAPI with `--mods-path`.

## Updates and local files

The launcher checks for a newer stable release at startup. Click the version number to check again. Choose **View changes**, **Not now** or **Update and restart**. The download starts only after you confirm. The launcher verifies the package size, SHA-256 digest and version. If the new window fails to open, it tries to restore the previous installation.

If you're upgrading from 0.1.0, the first prompt is in Spanish. Click **Actualizar y reiniciar** to install the bilingual version or **Ahora no** to postpone it.

The official profile checks its [mod list](https://github.com/Niu-D-Ocells/PelicanLauncher/blob/main/manifests/pelican-preview.json) at startup and when you click **Refresh**. If the server is unavailable it uses a cached or bundled copy. Automatic mod downloads require HTTPS and SHA-256. Only add profiles you trust. Mods run code on your computer.

Profiles and settings are stored under `%LOCALAPPDATA%/PelicanLauncher` on Windows and `$XDG_DATA_HOME/PelicanLauncher` on Linux (normally `~/.local/share/PelicanLauncher`). Android uses the [manual installation process](https://github.com/Niu-D-Ocells/Pelican4Ever/blob/main/docs/despliegue/cliente-android.en.md).

## Development

Use the .NET 8 SDK and run `dotnet test -c Release`. Edit both [translation catalogs](https://github.com/Niu-D-Ocells/PelicanLauncher/tree/main/src/PelicanLauncher.Core/Localization) together. Tests check all referenced keys, empty strings and formatting arguments. On Linux, run `./scripts/package.sh` with zip and tar installed to build both self-contained packages and their checksums in `publish/`. Publish the two archives with a stable `X.Y.Z` or `vX.Y.Z` tag. The updater checks each GitHub asset’s SHA-256 digest.

[Pixelify Sans](https://github.com/google/fonts/tree/main/ofl/pixelifysans) is distributed under the [SIL Open Font License](https://github.com/Niu-D-Ocells/PelicanLauncher/blob/main/src/PelicanLauncher.App/Assets/Fonts/OFL.txt).
