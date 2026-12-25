# Droid Deck build

The same panels as the Cinderbox build, drawn inside the Windows game and streamed to a web page on Droid Deck's
bottom screen (Droid Deck 0.9.0 or later, Steam copy of the game).

## Build

`droiddeck/refs/` needs, from the Windows game with SMAPI installed: `Stardew Valley.dll`,
`StardewValley.GameData.dll`, `xTile.dll`, `MonoGame.Framework.dll`, `StardewModdingAPI.dll`.

    dotnet build droiddeck/mod -c Release
    python3 <DroidDeck-Companion-Template>/tools/pack.py droiddeck/package --out droiddeck/dist

## Install

Copy the `.ddcompanion` to `Download/DroidDeck/Companions` on the device and import it from More > Companions.
Turn it on for Stardew Valley, then restart the game. Turn off the `stardew-dual-screen` package first.
Stardew also needs a DroidDeck-Proton build and the **Performance + TSO** FEX preset (both below).

On a 4:3 bottom screen such as the Retroid Pocket Duo's, Droid Deck's top bar leaves black bars beside the panels.
Tap the bar's up arrow (**Hide bar**) to fill the screen. The bar returns when you switch panels, and the small tab
that brings it back covers part of the panel's tab strip.

## Proton build

Set Stardew's compatibility tool to a **DroidDeck-Proton** build, not DroidDeck-Bionic. Bionic sends a game's
output to a log file, so there is no console, and SMAPI crashes setting its window title
(`IOException: Invalid access`).

## FEX preset

Set Stardew's FEX preset to **Performance + TSO** (Droid Deck's default). Under an Extreme preset the game hangs at
launch before SMAPI writes a log: those presets turn off FEX's self-modifying-code checks, which .NET needs.

The package also sets `FEX_SMCCHECKS=mtrack` to keep the checks on, but that has not been tested on a device under
an Extreme preset, and a preset picked for Stardew itself overrides it.

## Testing on a single-screen device

Droid Deck needs a second display, so fake one:

1. `adb shell settings put global overlay_display_devices 1280x960/380` (roughly a Retroid Pocket Duo's bottom
   screen), or pick a preset in Developer options > Simulate secondary displays.
2. In Droid Deck, set Dual screen sessions to **On**.
3. Start the game and choose **Companion** in the floating screen's panel picker.

Fingers move the floating window instead of reaching it. To tap, find the display's id with
`adb shell dumpsys display`, then `adb shell input -d <id> tap <x> <y>`.

Undo with `adb shell settings delete global overlay_display_devices`.

To start a save without touching the second screen, set `KeepStartupButtons` to `true` in the mod's
`config.json`: New, Load, Co-op and Exit stay on the game's title screen too.

## What to measure

`SMAPI-latest.txt` gets the panel size once and, every 10 s:

    N frames: X KB avg, Y KB max, pack Z ms, page round trip A ms avg B ms max, C too big to send

`"Diagnostics": true` in `config.json` also logs slow frames and allocations. Compare a still tab with Aim while walking (20 redraws a second while moving). Droid Deck drops lines over 1 MB.
