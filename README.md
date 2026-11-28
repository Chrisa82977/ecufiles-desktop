# ecufiles Desktop

Open-source Windows client for [ecufiles.io](https://ecufiles.io) – order ECU tuning files, follow their status and receive finished files automatically.

*Deutsch weiter unten.*

## Features
- Native Windows application (WPF, .NET 8) – no browser window
- Order list with search, status filter and details
- New order dialog: drag & drop the original file, automatic vehicle detection, live price
- Finished files are saved automatically to an output folder, with a Windows notification
- Runs in the background (tray icon)
- UI scaling 75–200 % (Ctrl + / Ctrl − / Ctrl 0, Ctrl + mouse wheel)
- Modular: new features are added as separate modules (`Module/IModul.cs`)

An ecufiles.io account is required. All processing happens on ecufiles.io; this client only talks to its public API (`/api/app/...`) over HTTPS.

## Build
```
dotnet publish -c Release
```
Result: `bin/Release/net8.0-windows/win-x64/publish/ecufiles.exe` (single file, self-contained).
Releases are built by GitHub Actions from this repository.

## Code signing policy
Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Committers and reviewers: [Christopher Laiber-Gödl](https://github.com/Chrisa82977) (owner)
- Approvers: [Christopher Laiber-Gödl](https://github.com/Chrisa82977) (owner)
- Only binaries built by GitHub Actions from this repository are signed. Every release is approved manually.

## Privacy policy
This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.
It connects only to ecufiles.io to sign in, list and create orders and download finished files, as requested by the user. The login token is stored encrypted for the current Windows user (DPAPI). See also the [ecufiles.io privacy policy](https://ecufiles.io/datenschutz).

## License
MIT – see [LICENSE](LICENSE).

---

## Deutsch
Windows-Programm für ecufiles.io: Aufträge anlegen, Status verfolgen, fertige Files automatisch erhalten. Konto auf ecufiles.io nötig.
Bauen: `dotnet publish -c Release`. Neue Funktionen kommen als eigene Bausteine (`Module/`) dazu.
