# Twilight Key Companion

A Windows companion for **.hack//Epitaph**. Keep your character sheet on a second screen, find a field you visited last week, and save the three words that got you there.

**[Download for Windows x64](https://github.com/pkkshadow/twilight-key-companion/releases/latest/download/Twilight-Key-Companion-win-x64.zip)** · [Installation](INSTALL.md) · [Release notes and checksum](https://github.com/pkkshadow/twilight-key-companion/releases/latest) · [Build from source](docs/BUILD.md)

![Dashboard showing a sample Wavemaster, HP, SP, experience, status effects and recent visits](docs/dashboard.png)

*The screenshots use a fictional character and synthetic visit history.*

## Start playing

1. Download the **Windows x64 ZIP** under Releases. The GitHub source archives contain code only.
2. Extract **Twilight Key Companion** beside your **Epitaph** and **ChaosGate-*** folders.
3. If you need a live feed, copy the included **EpitaphLog** folder into ChaosGate’s **data/plugins** folder and enable the plugin. If Epitaph Log 1.0.1 already works, keep your existing installation.
4. Start Epitaph through ChaosGate and open **Twilight Key Companion.exe**.

The ZIP includes the desktop runtime. You supply the game and ChaosGate. The bundled reader targets **ChaosGate API 18** and Epitaph **0.1.825** and **0.1.825a_1** builds. Check the [exact version list and setup steps](INSTALL.md) before installing. The desktop app can browse previously recorded visits while the game is closed.

## What you can do

| Tab | Use it to |
| --- | --- |
| Dashboard | Check your character, HP, SP, EXP when reported, effects and session time. |
| Adventure Log | Search visits by character or phrase, rate an area, write notes and export selected history. |
| Keywords | Copy a phrase, bookmark a destination and see which words you have encountered on each server. |
| Collection | Keep a list of item names seen in local notifications and mark favorites. |
| Chronicles | Track personal milestones and time observed in towns, fields and dungeons. |
| Connection | Check local feed freshness, game version and plugin configuration. |
| Settings | Enable large text, high contrast, always-on-top, name masking, break reminders or an optional USB display. |

Use **Ctrl+1** through **Ctrl+7** to switch tabs. **F5** refreshes the local sources.

![Keyword history showing searchable phrases, bookmarks and visit counts](docs/keywords.png)

## What the records mean

- Visits show observed area entries. A field and its dungeon usually count as one trip. Quick warps may be missed. A restart or long loading pause can create a repeat.
- Seeing a word does not prove that your character has unlocked it. The embedded lookup covers 362 keyword IDs. A server inferred from those IDs is labeled.
- Only a matching preview from an existing Twilight Key planner supplies a battle level and element. The planner is optional and separately maintained.
- Item quantities reflect the latest notification files across characters. The companion cannot reconstruct inventory or lifetime drops from them.
- Session time starts with fresh character snapshots while the app is open. A stale feed clears live readings after four seconds.

## Local data and privacy

The **desktop app** reads files locally. The optional **Epitaph Log plugin** uses ChaosGate’s framework to observe client state and write the local feed. Neither component needs your game password or sends gameplay commands. Check your server’s plugin rules before enabling it.

| Location | Contents |
| --- | --- |
| `%LOCALAPPDATA%\Epitaph Log` | Current snapshot and visit journals, including character names |
| `%LOCALAPPDATA%\Twilight Key\companion.json` | Personal notes, item observations, recorded time and settings |
| `Epitaph\Data\Notifications` | Existing item notification files, read only |

Name masking affects the display, exported name fields and optional USB output. It leaves local records and free-text notes intact. Review exports before sharing. The plugin keeps recording when you close the desktop window. Disable it in ChaosGate to stop logging.

## Development

See [Build and verification](docs/BUILD.md) for desktop and plugin builds, and [Local integrations](docs/INTEGRATIONS.md) for the feed format and optional USB protocol. Reports are welcome under [Issues](https://github.com/pkkshadow/twilight-key-companion/issues). Include the app, game and ChaosGate versions, expected behavior and steps to reproduce. Please omit personal logs, game files and account information.

## License and credits

Original work is available under [MIT + NO CLAUDE (MITNC-1.0)](LICENSE). See [third-party notices and acknowledgments](NOTICE.md). Twilight Key Companion is an independent fan project.
