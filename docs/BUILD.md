# Building Twilight Key Companion

Use Windows x64, PowerShell 7 and a .NET 8 SDK that can target WPF. NuGet restores System.IO.Ports and the runtime packs. The CI workflow runs the desktop checks without access to a game installation.

## Desktop package

From the repository root run

```powershell
./scripts/build.ps1
```

The script publishes a self-contained .NET 8 Windows executable, checks all seven views with synthetic data, and writes a ZIP, runtime notices and SHA-256 file under a new `artifacts/build-*` directory. The desktop-only ZIP omits Epitaph Log. The generated verification images use synthetic records. Keep your own logs, settings, database and local builds outside Git.

## Complete package

To build the log plugin too, supply the absolute path to **ChaosGate.Framework.dll** from your local API 18 installation. The release was built using framework 0.8.45.3. The framework is never copied into the release.

```powershell
./scripts/build.ps1 -ChaosGateFramework 'D:\Games\ChaosGate-0.8.34\framework\ChaosGate.Framework.dll'
```

The full build also runs the plugin tests against simulated client data and packages EpitaphLog.dll and plugin.json. If the desktop tests or plugin tests fail, the script stops before creating the ZIP.

## Before a release

1. Test the full build. Check the DLL and manifest are together in EpitaphLog, and that the ZIP contains no player data, game assets or third-party framework binaries.
2. Extract to a clean folder and launch the packaged EXE with `--verify` followed by an absolute scratch directory. Check the process exit code and `verification.txt`. This creates sample data only.
3. For a manual gameplay check, compare displayed stats with the HUD, visit a field and enter its dungeon, then return to town. Verify one logged visit. Close the game and confirm stale data clears. Verify USB separately if hardware is available.
4. Tag the tested commit and upload the full Windows ZIP and SHA256SUMS.txt together. The CI desktop-only package does not contain the required live reader.

## Source layout

- `src/Companion` contains the WPF desktop, local data reader, USB serial output and synthetic UI checks.
- `src/EpitaphLog/Plugin` contains the ChaosGate plugin and keyword and condition labels.
- `src/EpitaphLog/Tests` checks version selection, player identification, status labels and visit deduplication.
- `src/EpitaphLog/Records.cs` defines the snapshot and visit records.
