# Repository structure

## Implemented

```text
apps/windows/Energize/   WinUI 3 desktop client
tests/Verifier/          Synthetic-data verification harness
installer/               Windows installer
docs/                    Architecture and product notes
docs/tickets/            One Markdown file per backlog item
tools/tickets.py         Ticket validator and index generator
```

## Planned

```text
apps/linux/                  Avalonia desktop client
apps/android/                Material Design Android client
src/Energize.Core/           Shared domain models and calculations
src/Energize.Data/           Shared SQLite and repository layer
src/Energize.Backup/         Energize-compatible backup format
src/Energize.Sync/           Provider-neutral sync contracts
src/Energize.Sync.Crypto/    Encrypted sync envelope
src/Energize.Sync.WebDav/    WebDAV provider, P0
src/Energize.Sync.Dropbox/   Dropbox provider, P1
src/Energize.Sync.OneDrive/  OneDrive provider, P1
src/Energize.Sync.GoogleDrive/ Google Drive provider, P2
```

The Windows client remains self-contained until shared libraries can be moved without destabilizing it. Shared libraries should contain platform-neutral domain logic only. WinUI and Avalonia UI code stays in the app projects. The Android client can share data, backup and sync contracts, but not C# implementation code.

## Branches

- `main` is release-ready.
- `develop` is the integration branch for ongoing feature work.