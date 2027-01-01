# Install Twilight Key Companion

The complete Windows x64 ZIP includes the desktop app, its .NET runtime, and the Epitaph Log plugin. No administrator access or Python is required. The desktop-only CI package omits the plugin.

## 1. Put the app beside Epitaph

Close the game and ChaosGate. Extract the ZIP and move the **Twilight Key Companion** folder alongside your existing **Epitaph** and **ChaosGate-*** folders. Keep the desktop executable inside its folder.

```text
Games/
  Epitaph/
  ChaosGate-0.8.34/
  Twilight Key Companion/
    Twilight Key Companion.exe
    EpitaphLog/
      EpitaphLog.dll
      plugin.json
```

The app can open elsewhere, but automatic detection of the game, local item notifications and ChaosGate settings depends on this layout.

## 2. Enable the live feed

If Epitaph Log **1.0.1** already works on your PC, keep it and skip the copy step.

1. With ChaosGate closed, copy the **EpitaphLog** folder containing the DLL and manifest into your own ChaosGate installation under `data/plugins/`. The final path should end in `data/plugins/EpitaphLog/plugin.json`. If replacing a different version, back up that folder outside the plugins directory first.
2. Start ChaosGate, allow local plugins and enable **Epitaph Log** in its plugin manager. Only install a local plugin if you are comfortable with its access and the server permits it.
3. Launch Epitaph through ChaosGate, then enter the world. Open **Twilight Key Companion.exe**. It also works if started first.
4. Check **Connection** for a fresh snapshot and compare the HP and SP numbers with your character. Warp to a field and check **Adventure Log**. A dungeon within the same field normally counts as part of that visit.

The desktop app needs no network login. The plugin runs inside ChaosGate and reads client state through its framework. It writes to your local Windows profile. It does not send actions to the game.

## Compatibility and troubleshooting

- Plugin 1.0.1 targets ChaosGate API 18. Tested at build time with framework 0.8.45.3. The reader recognizes Epitaph 0.1.825 / 0.1.825.0 / 0.1.825a and 0.1.825.1 / 0.1.825a_1. Other versions need a compatible reader. Do not assume a newer client works.
- **No fresh update** means the local feed is missing or older than four seconds. Check the plugin is enabled, the game was launched through ChaosGate, and the file `%LOCALAPPDATA%\Epitaph Log\Live.json` updates. Search the latest ChaosGate overlay log for EpitaphLog. Avoid posting raw logs publicly.
- **No EXP or character** can occur during loading, in unsupported scenes or when the plugin cannot identify your own party entry. Use one game instance at a time.
- **Blank level or element** means there is no corresponding confirmed planner record. The optional existing Twilight Key planner can supply a local `Twilight Key/app/twilight.sqlite3` beside the companion folder. No planner download is needed.
- If you use a compatible Twilight Desk device, select only its trusted USB COM port in Settings. Leave the port off otherwise. Firmware is separate.
- The release is unsigned. Check the ZIP hash against the release checksum before opening. From the download folder run `Get-FileHash .\Twilight-Key-Companion-win-x64.zip -Algorithm SHA256` in PowerShell.

## Updating or removing

Close the companion before updating. Back up `%LOCALAPPDATA%\Twilight Key` and `%LOCALAPPDATA%\Epitaph Log` to keep notes, preferences and visits. Replace only the companion folder, keeping the separate planner intact. Update the plugin with ChaosGate closed if needed.

Closing the desktop app leaves the plugin running. Disable Epitaph Log in ChaosGate to stop new snapshots and visits. To remove the software, close both programs, remove the companion folder and remove only the EpitaphLog plugin directory. The two local data directories remain until you choose to delete them.
