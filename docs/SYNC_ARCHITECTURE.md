# Sync architecture — proposal

## Priorities

- **P0:** shared encrypted sync framework + WebDAV.
- **P1:** Dropbox and OneDrive OAuth providers.
- **P2:** Google Drive OAuth provider, including any publisher verification requirements.
- **Later:** automatic background sync and record-level merge.

## Repository layout

```text
src/
  Energize.Sync/                 # Contracts, manifest, conflict handling
  Energize.Sync.Crypto/          # Versioned encrypted envelope
  Energize.Sync.WebDav/
  Energize.Sync.Dropbox/
  Energize.Sync.OneDrive/
  Energize.Sync.GoogleDrive/
```

Each provider implements the same interface for authentication, connection testing,
listing, atomic upload, download and deletion. Provider-specific OAuth code stays
isolated from sync semantics.

## Remote data

- Sync encrypted Energize backup snapshots, not the live SQLite database.
- Use a versioned manifest with snapshot names, hashes, device IDs and timestamps.
- Include a format version so Windows, Linux and Android can share the same contract.
- Upload with temporary names and rename/move atomically where the provider supports it.
- Never overwrite the only remote copy without retaining the previous snapshot.
- Detect conflicts; never silently discard a device's changes.

## Encryption

- Authenticated encryption with a per-file random nonce.
- Versioned envelope containing KDF parameters and salt.
- Derive the key from a user recovery passphrase using a memory-hard KDF.
- Encrypt locally before any provider upload; provider tokens and plaintext never coexist remotely.
- Keep encryption test vectors in shared fixtures for the Android implementation.
- Do not sync or back up OAuth tokens or WebDAV passwords in the Energize database.

## Credentials

- Use the OS credential vault for WebDAV passwords and OAuth refresh tokens.
- Public OAuth clients use authorization code + PKCE; no embedded client secrets.
- Show clear connection status, last sync time and actionable errors without exposing secrets.

## Conflict behavior

P0 uses encrypted snapshots and explicit conflict detection. If local and remote both
changed, preserve the remote snapshot and present a clear choice before applying or
overwriting. Automatic merge is deferred until record-level versioning exists.