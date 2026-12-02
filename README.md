# Energize

A local-first food tracker with a shared Energize data model.

![Energize Desktop tracking page](docs/tracking.png)

The Windows desktop app is available now. The Android app redesign and Linux client are planned.

## Install

[Download the latest Windows installer](https://github.com/outmanos/energize/releases)

Choose the bundled installer. It includes .NET and the Windows App Runtime, so no separate runtime installation is needed.

Run the installer and launch Energize from the Start menu. The installer is per-user and does not require administrator rights.

Requirements:

- Windows 10 or later

## Windows features

- Track foods and meals with calories, macros and micronutrients
- Search Ciqual and the Swiss Food Composition Database offline
- Search branded products online with Open Food Facts
- Create custom foods, serving sizes and reusable meals
- Set nutrition targets from your body profile and activity level
- Import and export Energize-compatible JSON or encrypted backups
- Quick add, drag and drop, keyboard navigation, tray support and update checks

## Apps

- `apps/windows/Energize`: WinUI 3 desktop client
- `apps/android`: planned Material Design Android client
- `apps/linux`: planned Avalonia desktop client
- `src`: shared platform-neutral libraries
- `tests/Verifier`: synthetic data and backup verification

## Data

### Local database default location

```text
%LOCALAPPDATA%\Energize\energize.db
```

### Save compatibility

Energize Desktop encrypted exports are fully compatible with Energize. Plain JSON exports are for desktop import and inspection only. Plain JSON exports are for desktop import and inspection only.

## Roadmap

We plan to fork the Android app, redesign it in Material Design and add real-time sync with WebDAV. A Linux client is also planned.

For details, see:

- [Roadmap](docs/ROADMAP.md)
- [Backlog](docs/BACKLOG.md)
- [Feature parity](docs/PARITY.md)

## Contributing

Bug reports, feature requests and code changes are welcome. See the [contribution guide](CONTRIBUTING.md) and the [code of conduct](CODE_OF_CONDUCT.md).

## Translations

Energize Desktop supports English and French. Choose a language under **Settings > Language**, then restart the app.

Want to help improve translations? See the [translation guide](CONTRIBUTING.md#translations).

## Windows development

```powershell
dotnet restore .\Energize.slnx
dotnet build .\apps\windows\Energize\Energize.csproj -c Release -r win-x64
dotnet run --project .\tests\Verifier\Verifier.csproj -c Release
```

Build the bundled installer with Inno Setup 6:

```powershell
.\build-installer.ps1 -Bundled
```

Use `.\build-installer.ps1` without `-Bundled` for a smaller framework-dependent package.

## License

Energize is licensed under the GNU Affero General Public License v3.0 or later. See [LICENSE](LICENSE).