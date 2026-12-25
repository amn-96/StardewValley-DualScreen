# SVDualScreen

A free SMAPI mod that turns a dual-screen Android handheld's second screen into a touch companion for Stardew Valley,
on the AYN Thor and Retroid Pocket Duo. Runs under [Cinderbox](https://github.com/Ekyso/Cinderbox) or, in beta, Droid Deck.

A fork of [stardew-thor-dual-screen](https://github.com/hung-eggie-do-covergo/stardew-thor-dual-screen), changed since
November 2026 ([changelog](CHANGELOG.md)). See [Credits](#credits).

| **Today** | **Here** | **Items** |
|---|---|---|
| <img src="docs/screenshots/duo/today-light.png" alt="Today"> | <img src="docs/screenshots/duo/here-farm-light.png" alt="Here"> | <img src="docs/screenshots/duo/items-light.png" alt="Items"> |
| **People** | **Skills** | **Dark mode** |
| <img src="docs/screenshots/duo/people-light.png" alt="People"> | <img src="docs/screenshots/duo/skills-profession-light.png" alt="Skills"> | <img src="docs/screenshots/duo/here-fish-dark.png" alt="Dark mode"> |

More, including dark mode and the Thor: [gallery](docs/GALLERY.md).

## Goals

Stardew Valley is one of my favorite games, and it benefits greatly from a dual-screen companion: character and item
references, and general information about what's around you. I tried a few existing projects, but they were all designed
for the Thor (hard-coded to it, in fact) and some seemed abandoned, with weird issues. So I forked one and fixed it, with
support for the Duo as well as the Thor. The point is to spend less time digging through wiki pages.

- **Add, don't duplicate.** No minimap repeating the top screen, no second clock or money readout.
- **Don't change the game.** No free items, money or skips. Menu actions go through the game's own code, so prices and
  rules are the game's.
- **Stay out of the way.** Your controller stays in charge, and the panels never hold the screen awake.

## Features

- **Today:** luck, weather, crops, birthdays and events, plus a skills overview for your character.
- **Here:** what's around you, such as animals to look after, fish biting now and when your crops will be ready.
- **Items:** what people think of what you're holding, calling out anyone nearby. Tap a portrait to jump to People.
- **People:** where everyone is, and what they like and dislike.
- **Bag, Craft and Aim:** manage your inventory, craft, and place items by tapping a tile.
- **Game menus:** touch versions of shops, shipping, chests, geodes, bundles and the title screen.
- **Your tabs:** hide or reorder them, and hold the tab strip for a quick switcher (nice with a stylus).
- **Dark mode and OLED burn-in protection.**
- **Sizes itself to the screen.** I've tested my Duo, the original Thor layout and a quick 16:9 run. If you try something
  else, such as a screen attachment or a TV with the handheld as the controller, open an issue and say how it went. It
  would probably need its own layout.

Tab by tab: [feature guide](docs/FEATURES.md).

## Requirements

- AYN Thor or Retroid Pocket Duo. Other dual-screen devices may work; the Thor layout is unit tested, and playtesting
  has been on the Duo.
- One of:
  - [Cinderbox](https://github.com/Ekyso/Cinderbox) with its SMAPI.
  - Droid Deck 0.9.0 or later with the Steam copy of the game.
- I haven't tried it with SMAPI on the Play Store version of the game.

> [!IMPORTANT]
> **Bring your own game.** You need your own copy of Stardew Valley from
> [Steam](https://store.steampowered.com/app/413150/Stardew_Valley/) or
> [GOG](https://www.gog.com/en/game/stardew_valley). No game files ship with this mod.

## Install

> [!WARNING]
> Back up your saves before trying any new mod (Cinderbox keeps them in `/sdcard/StardewValley/desktop/Saves`).

### Cinderbox

1. Download `SVDualScreen-<version>.zip` from the [releases page](../../releases), or build it (below).
2. Add the zip as a mod, or copy its folder to `/sdcard/StardewValley/desktop/Mods/SVDualScreen/`. If you had the
   original (`Mods/ThorDualScreen`), delete it: both draw on the bottom screen.
3. Start the game from Cinderbox. The bottom screen lights up on the title screen.

### Droid Deck

Droid Deck support is in the 0.8.0 pre-releases.

1. Download `svdualscreen-<version>.ddcompanion` from the [releases page](../../releases).
2. Copy it to `Download/DroidDeck/Companions` on the device and import it from **More > Companions**.
3. Turn off the `stardew-dual-screen` package if you have it, then turn SVDualScreen on for Stardew Valley. It installs
   SMAPI for you.
4. In Stardew's settings in Droid Deck, set the compatibility tool to a **DroidDeck-Proton** build (not DroidDeck-Bionic,
   where SMAPI crashes) and the FEX preset to **Performance + TSO** (under an Extreme preset the game hangs at launch).
5. Restart the game. If the second screen doesn't show the panels, pick **Companion** in its panel picker.

The panels take the closest of three layouts (Thor, Duo, or Duo under Droid Deck's top bar) and switch when you hide or
show the bar. A screen of another shape gets black bars.

## How it works

Cinderbox runs SMAPI inside the same Android process as the game, so a mod can reach Android directly. This one opens a
`Presentation` window on the second display, draws each panel offscreen with the game's own `SpriteBatch`, textures and
fonts, and copies the pixels into that window a few times a second (30 on Aim). Touches are read on the Android side and
replayed on the game thread as clicks on the game's own menus.

On Droid Deck the mod runs inside the Windows game and streams the same frames to a web page on the bottom screen. See
[droiddeck/README.md](droiddeck/README.md) for building and testing it.

## Build

`refs/` holds the assemblies the mod compiles against. They're the game's and Cinderbox's, so they
aren't in this repo; pull them from your own device:

- `Stardew Valley.dll`, `StardewValley.GameData.dll`, `xTile.dll` from `/sdcard/StardewValley/desktop/GameFiles`
- `StardewModdingAPI.dll` from `/sdcard/StardewValley/smapi-internal`
- `Mono.Android.dll`, `Java.Interop.dll`, `MonoGame.Framework.dll` unpacked from Cinderbox's
  `lib/arm64-v8a/libassembly-store.so` (LZ4 blocks with an `XALZ` header)

```sh
cd mod && dotnet build -c Release
adb push mod/bin/Release/net10.0/DualScreen.dll mod/manifest.json /sdcard/StardewValley/desktop/Mods/SVDualScreen/
```

## Credits

- **[Hung (Eggie) Do](https://github.com/hung-eggie-do-covergo)** wrote the original
  [stardew-thor-dual-screen](https://github.com/hung-eggie-do-covergo/stardew-thor-dual-screen). This fork is very much
  grounded in his work, and most of the mod is still his.
- **[ConcernedApe](https://www.stardewvalley.net/)** made Stardew Valley. The panels draw from your own copy of the game.
- **[Ekyso](https://github.com/Ekyso)** made [Cinderbox](https://github.com/Ekyso/Cinderbox) and
  [SMAPI for Cinderbox](https://github.com/Ekyso/SMAPI-For-Cinderbox).
- **[Pathoschild](https://github.com/Pathoschild)** and contributors made [SMAPI](https://smapi.io).

The original and this fork were written with heavy help from an AI coding assistant (Claude), directed, tested and
reviewed on real hardware by their authors.

## Licence

[GPL-3.0](LICENSE), as upstream. Copyright of the original code stays with its author; this fork's changes are released
under the same licence. Stardew Valley and its assets belong to ConcernedApe; this licence covers only the code in this
repository.
