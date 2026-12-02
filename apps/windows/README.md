# Energize Desktop

WinUI 3 desktop client for Energize.

See the [repository README](../../README.md) for installation and project details.

## Build

```powershell
dotnet restore .\Energize.csproj
dotnet build .\Energize.csproj -c Release -r win-x64
```

For a portable build:

```powershell
.\publish-unpackaged.ps1
```