# Changelog

All notable changes to this project are documented here.
Format based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [0.8.0] - 2026-12-25
The panels now also run on Droid Deck. Droid Deck support is beta: it has only been tried on a simulated second screen, on an AYN Odin 3. I cannot test on a Retroid Pocket Duo itself until late January.

### Added
- `KeepStartupButtons` option in `config.json` (default `false`): New, Load, Co-op and Exit stay on the game's title screen too.

#### Droid Deck
- Companion package for the Windows game, with the same panels on Droid Deck's bottom screen. It needs a DroidDeck-Proton build and the Performance + TSO FEX preset.
- A shorter layout fits the Retroid Pocket Duo under the top bar, and hiding or showing the bar switches layouts.
- The Aim tab redraws 20 times a second while you move (30 on Cinderbox), to save CPU.

### Changed
- The Here tab no longer pulses when it has something to show, so other tabs stop redrawing ten times a second.
- On Cinderbox, a second screen shorter than the Duo's gets the compact layout sizes.

## [0.8.0-beta2] - 2026-12-24
Pre-release: the Droid Deck panels fit the bottom screen with its top bar shown.

### Changed
- On Droid Deck the panels follow the shape of the page: the Thor layout, the Retroid Pocket Duo layout, or a new shorter one for the Duo under the top bar. Hiding or showing the bar switches between them.

## [0.8.0-beta1] - 2026-12-24
Pre-release: the panels now also run on Droid Deck.

### Added
- Droid Deck companion package for the Windows game, with the same panels on Droid Deck's bottom screen. It needs a DroidDeck-Proton build and the Performance + TSO FEX preset.
- `KeepStartupButtons` option in `config.json` (default `false`): New, Load, Co-op and Exit stay on the game's title screen too.

### Changed
- The Here tab no longer pulses when it has something to show, so other tabs stop redrawing ten times a second.

## [0.7.0] - 2026-12-14

### Added
- `SwapScreens` option in `config.json` (default `false`): puts the game on the second screen and the panels
  on the built-in one, for example with an external display attached above the handheld. Takes effect at launch.
  Tested on the Retroid Pocket Duo (game on the bottom, panels on the 1080p top screen).

### Fixed
- Launching the game on the second screen (for example from a launcher) no longer draws the panels on top of
  the game; they go to whichever screen the game isn't on.

## [0.6.1] - 2026-11-26

### Fixed
- Dark mode: game-font text on cards (end-of-day Total and Continue, level-up profession names) is readable.
- End-of-day bottom screen shows less of the near-black top of the night sky.

## [0.6.0] - 2026-11-26

Compatible with RP Duo with dynamic bottom screen layout; OLED burn-in protections and dark mode;
context-aware "Here" tab and various fixes.

> [!IMPORTANT]
> The new layout has only been tested on the Retroid Pocket Duo. If anything looks wrong on the
> AYN Thor or another device, please open an issue with screenshots of both screens.

### Headline
- Renamed to **SVDualScreen** (`amn96.SVDualScreen`, author amn96), a fork of Hung's Thor Dual Screen.
  Install to `Mods/SVDualScreen` and remove `Mods/ThorDualScreen`.
- Retroid Pocket Duo support. The layout is no longer hard-coded: it is sized relative to the
  viewport's aspect ratio. Thor 620×540; Duo 640×480 (2×).
- OLED burn-in protection, always on: the picture shifts one pixel every 2 minutes, dims after
  2 idle minutes and goes dark after 10 (the touch that wakes it is ignored).
- Dark mode: Auto (follows Android's dark theme) / Light / Dark, from the top of the Tabs page.

### Feature Additions
- **Here** tab: fish biting now, villagers present, animal roster (hay, floor produce), crop and
  fruit-tree tables, Monster Slayer goals, and shop doors with open hours. The tab pulses gold when
  its location has something to show.
- **Items** tab (renamed from Gifts):
  - flags held items missing from collections
  - shows a crop plan for held and shop seeds
  - shows animals in a coop or barn, or the nearest one outside
- Gifts heads: tap to select, tap again to open on People.
- Bundle ingredients: tapping one shows where and when to get it. The reward now sits beside Back.
- **Today** player card, with a Skills overlay (profession popups included) when you tap it.
- Tab picker: hold the tab strip, slide down the list of tabs, lift to open one.
- Compact birthday rows. "Coming up" shows as many events as fit.

### Changes and Fixes to Existing Work

#### Changed
- Today drops the crops card. Luck and Tomorrow share one stat row.
- Fish and animal info moved from Items to Here.
- Cards have a thinner wood frame (the frame's inner bevel no longer eats into the text).
- Here's crop and fruit-tree tables head their count column "All".

#### Fixed
- Cutscene SKIP sign drawn at the game's 4× scale instead of 8×.
- Today stat cards tall enough for two lines of text.
- Items and Gifts: selection clears on open and on blank taps, and heads are only tappable while drawn.
- Items card stacks rows by content, and its collection note sits on its own line.
- Here tables share one wider column grid.
- Skills house cell fits "Level N".
- "Coming up" includes multi-day festivals such as the Night Market.
- People villager strip fits a two-line location.
- Today: "Coming up" rows no longer overlap the label or each other; birthday rows fit their card.
- Bag: "Stack to chests" second line clears the card border on the Duo.
- Tapping a half-hidden tab scrolls it fully into view.

[0.6.1]: https://github.com/amn-96/stardew-thor-dual-screen/compare/v0.6.0...v0.6.1
[0.6.0]: https://github.com/amn-96/stardew-thor-dual-screen/compare/v0.5.2...v0.6.0
