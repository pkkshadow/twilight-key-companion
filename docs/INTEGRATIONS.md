# Local integrations

## Epitaph Log

The desktop app consumes UTF-8 files under `%LOCALAPPDATA%\Epitaph Log`. A compatible local producer can supply these files without a planner or a USB device. Use a single producer. Replace Live.json atomically and append one JSON record per line to Visits-*.jsonl. Keep the UTC offset in all timestamps.

A synthetic live snapshot follows. Use the current time when testing because the desktop expires stale samples.

```json
{
  "At": "2026-01-01T12:00:00+00:00",
  "State": "Live",
  "Player": {
    "Name": "Mira", "Class": "Wavemaster", "Level": 16,
    "HP": 374, "MaxHP": 420, "SP": 79, "MaxSP": 120,
    "Exp": 0.62, "Effects": ["Haste"]
  },
  "Place": {
    "Scene": "Field", "Server": "Δ Delta",
    "Area": "Unmatched  /  Prejudiced  /  Aqua Field",
    "Ids": [265, 225, 26], "Inferred": false
  }
}
```

A visit uses the same At and Place fields. Player is a string containing the character name. Provide three keyword IDs in order and separate the three keyword parts with slashes. EXP is an optional fraction. Missing EXP should be null. Player and Place may be null while loading.

## Optional planner bridge

The desktop looks for `app/twilight.sqlite3` in the application folder, then `Twilight Key/app/twilight.sqlite3` next to the application folder. It reads server, a, b, c, level, element and saved from the previews table in read-only mode. A visit without a preview remains searchable. Local bookmarks never modify the planner or game.

## Optional Twilight Desk USB display

Use Settings to select a trusted native USB serial device. The default is off. Set the serial link to 115200 baud, 8N1. A compatible device requests a line with `TK1?` or acknowledges and requests another with `TK1+`. Terminate each request with a newline. The companion responds with a single JSON line when a fresh frame is available. No Wi-Fi, board firmware or extra hardware is required for the desktop app.

A frame includes protocol version tk, local clock, remaining freshness ttl in milliseconds, name, job, lv, hp, mh, sp, ms, xp, effects, server, scene, area, preview, seconds and reminder. Clear readings when ttl expires or a state-only packet arrives. Up to twelve effects are included. Display text is ASCII. Name masking sends Player in place of the character name. Turn the port off before changing devices.
