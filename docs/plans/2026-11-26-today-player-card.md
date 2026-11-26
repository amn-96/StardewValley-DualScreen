# Today: player card + Skills overlay

## Goal

1. Today's stat row becomes **Luck | Player | Tomorrow** (the crops card is being removed by another change; this plan assumes the row is back to three equal cells, `Stat(0..2)`).
2. The player card shows the farmer (same renderer path as the game's `SkillsPage`) and the name.
3. Tapping it opens a bottom-screen overlay that recreates the Skills page (portrait, five skill rows, Community Center stars, house/skull/stardrop counters, walnuts/Qi gems, mastery). It never touches `Game1.activeClickableMenu`, so the top screen is unaffected.

## Findings: the game's SkillsPage (decompiled `StardewValley.Menus.SkillsPage`)

Verified with `ilspycmd -t StardewValley.Menus.SkillsPage`, `Farmer`, `FarmerRenderer`, `MasteryTrackerMenu`, `NumberSprite`, `Utility`. The page is `draw()` only; all reads are live, nothing is cached.

**There is no wallet / special-items area on this page.** `specialItems` is declared and wired for neighbours but never populated. The "special items" band the screenshot shows is: Community Center area stars, house level, Skull Cavern depth, stardrops, mastery bar. Golden walnuts and Qi gems are drawn under the portrait only when non-zero.

### Levels, buffs
- `Farmer.FarmingLevel/MiningLevel/ForagingLevel/FishingLevel/CombatLevel` = `Math.Max(baseLevel + buffs.XLevel, 0)`. The page uses these for bars and the number, so buff-boosted levels show automatically.
- Number colour: `Game1.player.buffs.XLevel > 0` ? `Color.LightGreen` : `Color.SandyBrown` (x0.75 alpha when the level is 0). Drawn with `NumberSprite.draw(level, b, pos, color, scale, 0.87f, 1f, 0)` (digits are `mouseCursors` (512,128) 8x8, origin (4,4), drawn at `4*scale`, step `8*scale*4-4-spaceBetweenDigits`). The page draws a black x0.35 copy 4 px (at 4x) down-left first as a shadow.
- Luck is in the loop's switch (`case 5`) but the loop is `j < 5`, so **Luck is never shown**. Five rows only.
- Row order and label strings (`Strings\StringsFromCSFiles:SkillsPage.cs.N`): 11604 Farming, 11605 Mining, 11606 Foraging, 11607 Fishing, 11608 Combat.
- Skill icons, `mouseCursors` 10x10 at y=428: Farming x=10, Mining x=30, Foraging x=60, Fishing x=20, Combat x=120.
- Bars: 10 segments, segment `i` lit when `level > i`.
  - Normal segment (i%5 != 4): `mouseCursors` 8x9 at (129,338) unlit (drawn x0.65 alpha), (137,338) lit.
  - Every 5th (i=4, 9): 14x9 at (145,338) unlit (x0.65), (159,338) lit (the page draws the lit one via `skillBars` components, only when `level > i`; profession choice is irrelevant to the sprite).
  - Game x position at 4x: `i*36 + (i>=5 ? 24 : 0)`. Shadow = same sprite, black x0.35, offset (-4,+4).
- Professions: lit 5/10 blocks have hover tooltips (profession icon `mouseCursors` (id%6*16, 624+id/6*16) 16x16 via `Farmer.getProfessionForSkill`, `LevelUpMenu.getProfessionTitleFromNumber`). **Out of scope** (YAGNI; the hover text is also unreachable on touch).
- Skill-row hover tooltips (level bonus text) are also skipped.

### Portrait + name
- Name `Game1.player.Name`, title `Game1.player.getTitle()` (from `Farmer.Level` = sum of six base levels / 2).
- Frame: `Game1.daybg` (or `Game1.nightbg` when `Game1.timeOfDay >= 1900`), drawn at native size, no scale. `LooseSprites\daybg` is LZX-compressed in the xnb, so its pixel size was not read; it is ~130x190 from the game's `playerPanel` (128x192) and the screenshot. **Read `Game1.daybg.Width/Height` on first run and fix the layout constants.**
- Farmer: `FarmerRenderer.isDrawingForUI = true; Game1.player.FarmerRenderer.draw(b, new FarmerSprite.AnimationFrame(frame, 0, false, false), frame, new Rectangle(frame*16, srcY, 16, 32), pos, Vector2.Zero, 0.8f, 2, Color.White, 0f, 1f, Game1.player)` with `frame = bathingClothes ? 108 : playerPanelFrames[idx]` (idx animates 0,1,0,2 only on hover; we use frame 0) and `srcY = bathingClothes ? 576 : 0`. At night it draws a second pass with `Color.DarkBlue * 0.3f`, `bathingClothes` ignored. `pos` = frame origin + (32, 16-4) in the game; fixes 1x scale (farmer is 64x128 on screen).
- The renderer only places clothing correctly at scale 1 and needs depth sort, so the mod already draws it by ending the batch, beginning `SpriteSortMode.FrontToBack` with `Matrix.CreateScale(s)`, calling with `pos / s`, then restarting a Deferred batch (see the `LoadGameMenu` slot code in `Panels.cs`, ~line 2610, which uses s = 0.5).

### Bottom band
Sprites are `Game1.mouseCursors_1_6` unless noted, all at 4x in the game (we draw 2x).
- **Community Center stars** shown if `MasterPlayer.mailReceived has JojaMember` or `hasOrWillReceiveMail("canReadJunimoText")` (MasterPlayer or player). Per area 11x11 at (`hasOrWillReceiveMail(mail) ? 374 : 363`, 298 + (joja ? 11 : 0)), mails ccBulletin, ccBoilerRoom, ccVault, ccCraftsRoom, ccFishTank, ccPantry. Offsets at 4x from the cluster origin: Bulletin (0,0), Boiler (60,28), Vault (60,88), Crafts (-60,28), FishTank (-60,88), Pantry (0,120).
  - Joja member: instead one 51x48 image at (363,250) at (-80,-16).
  - Can't read Junimo text yet: one 52x47 image at (414,250) at (-80,-16).
  - CC complete and not Joja route finished: Junimo 13x15 at (386,299) in the middle; extra (311,251,51,48) image if `mailReceived has activatedJungleJunimo`. Treat as cosmetic; implement only stars + the two single images, skip the Junimo click easter egg.
- **House level:** `mouseCursors` (653,880,10,10) + `Strings\UI:Inventory_PortraitHover_Level` formatted with `houseUpgradeLevel.Value + 1`. Steam particles at level >= 3 skipped.
- **Skull Cavern depth:** `n = MineShaft.lowestLevelReached`; if `n > 120` then `n -= 120` and draw the skull overlay (412,319,8,9). Icon 13x13 at (n == 0 ? 434 : 385, 315); number drawn only if `n != 0`.
- **Stardrops:** `c = Utility.numStardropsFound()`; if `c > 0`, (399,314,12,14) + `"x " + c`, text `new Color(160,30,235)` when `c >= 7`; else silhouette (421,314,12,14).
- **Golden walnuts / Qi gems** (under portrait): `Game1.netWorldState.Value.GoldenWalnuts > 0` / `Game1.player.QiGems > 0`; game draws `objectSpriteSheet` index 73 and 858 at 2x with the count. Use `Item(b, ItemRegistry.Create("(O)73"), ...)` / `"(O)858"` via the existing `Item` helper instead of the raw sheet.
- **Mastery:** if `Game1.stats.Get("MasteryExp") != 0`: label `Strings\1_6_Strings:Mastery` (trim ':'), star icon (457,298,11,11), bar, level `MasteryTrackerMenu.getCurrentMasteryLevel()` as a `NumberSprite` in SandyBrown (x0.75 at 0). Else the "???" strip, 142x12 at (366,236). Bar fill ratio = `(exp - need(level)) / (need(level+1) - need(level))`, full at level 5, with `MasteryTrackerMenu.getMasteryExpNeededForLevel` = 0, 10000, 25000, 45000, 70000, 100000. The game's own `MasteryTrackerMenu.drawBar` hardcodes 4x geometry and prints "x/y" text, so draw our own bar with `staminaRect` using the page's colours: outer (60,60,25), inner track (173,129,79), fill (0,113,62) with a (60,180,80) top edge.
- Decorations skipped: season/weather picture (394,120+seasonIndex*23,33x23), Winter Star mugshot, the divider lines (keep one divider: `staminaRect`, colour (214,143,84), 4 px).

## Layout

Canvas rects are pixels of the 640x480 / 620x540 canvas. Overlay card = `Page(w,h)` with `Height -= Pad` (same as Today's area), under the tab strip so the header stays drawn and tappable. Backdrop: `Black * 0.45f` over `L.Canvas` below the strip (numpad pattern).

```
Thor 620x540                              Duo 640x480
card (8,70) 604x456                       card (8,70) 624x402
inner = card inset 16: (24,86) 572x424    inner (24,86) 592x370

+-card-----------------------------[X]+   X = Close, 44x44 at (Card.Right-48, Card.Y+4)
| +-frame-+  Farming  ico [segments..] 10|   left col 148 wide (x 24..172), gap 12
| | 136x  |  Mining   ico [segments..]  8|   right col x = 184, rows RowW 376
| | ~204  |  Foraging ...                 |   row i = (184, 86 + i*RowH, 376, RowH)
| +-------+  Fishing  ...                 |   RowH = 44 (Thor, page >= 470) / 40 (Duo)
|  Name      Combat   ...                 |
|  Title    ----------------------------- |   divider 4 px at Row(4).Bottom + 6
|  walnut x  [CC stars 84x82] | Mastery bar|   bottom band y = divider.Bottom + 8, 82 high
|  qi gem x  [             ]  | house|skull|stardrop
+----------------------------------------+
```
Fits: Duo rows end y=286, divider 292, band 304..386, left col ends ~382, inner bottom 456. Thor rows end 306, band 324..406, inner bottom 510. Both have 70+ px spare; if the real daybg is taller than 204, the left column still fits on Duo up to ~290 tall.

Within a skill row (x relative to the row, 2x): label right-aligned to x=108, icon 20x20 at x=112, segments start x=138, `x_i = 138 + i*18 + (i >= 5 ? 12 : 0)`, segment 16x18 (blocks 28x18), level digits centred near x=138+224 (+6 when >= 10). Row content ends ~ x=376.

Bottom band: CC cluster rect (184, y, 84, 82) with 22x22 icons at 2x offsets Bulletin (30,0), Boiler (60,14), Vault (60,44), Crafts (0,14), FishTank (0,44), Pantry (30,60); right region x = 280, width `rightW - 96` (Thor 316, Duo 336): Mastery strip 28 high at y, counters row 32 high at y+40 split in three equal cells (house / skull / stardrops).

Player card on Today, `Stat(1)` (196x84 Thor / 202x80 Duo; cell x Thor 212, Duo 218): farmer at 0.5 scale (32x64) at `(card.X+14, card.Y + (statH-64)/2)`, text at `card.X+58`: line 1 title `getTitle()` in `Faint` at `TextTop`, line 2 name in `Ink` at `StatLine2` (mirrors Luck's label/value). 124 px for text on Thor.

## Files and changes

Do not start until the in-flight crops-card edit has landed; rebase `Stat`/`DrawToday` on it.

**`mod/PanelLayouts.cs`**
- `Layouts`: `public readonly SkillsLayout Skills;` + `Skills = new(w, h);`.
- `TodayLayout`: `Stat(i)` doc comment becomes "Luck, player, tomorrow's weather"; no rect math change if the crops removal left `statW = (width - 2*Pad)/3`.
- New `public sealed class SkillsLayout` (Rectangle/Point only): `Card`, `Close`, `Portrait`, `Name`, `Title`, `Counters` (walnut/Qi row), `Row(i)`, `Divider`, `CC`, `Mastery`, `CounterCell(i)`; consts `RowW=376, LabelW=108, IconX=112, BarsX=138, BarStep=18, BlockGap=12, PortraitW=136, PortraitH=204`, plus `Segment(i)` and `Level` helpers. Use `TakeLeft/TakeTop/Cell` from `Layout.cs`; roomy via `RoomyPageH`.

**`mod/Panels.cs`**
- State: `bool skillsOpen;` and `bool SkillsOpen => skillsOpen && Showing == Tab.Today;` (same shape as `InfoOpen`). `Open(Tab)` also sets `skillsOpen = false` (next to `infoItem = null`) so tab changes and header taps close it.
- `DrawToday`: reorder to Luck `Stat(0)`, new player card `Stat(1)`, Tomorrow `Stat(2)`.
- New `DrawFarmer(SpriteBatch b, Farmer f, Point at, float scale)` extracted from the `LoadGameMenu` slot code (`End`, `Begin(FrontToBack, ..., Matrix.CreateScale(scale))`, `isDrawingForUI`, `draw(...)` at `at / scale`, restore `Deferred`); the load list then calls it with `0.5f`. This is the only reuse refactor; keep the existing frame/rect args and add the bathing-clothes + night second pass only in the skills portrait.
- New `DrawSkills(SpriteBatch b)` and `TapSkills(int x, int y)`, in a `// ---------- Skills overlay ----------` section next to the numpad. Reuse `Card`, `Icon`, `Text`, `Item`, `RightText`, `Paper/Ink/Faint`.
- `Draw`: after `if (InfoOpen) DrawInfo(b);` add `if (SkillsOpen) DrawSkills(b);`. Header is drawn after, so it stays on top (as with the numpad).
- `Tap`: after the numpad line, add `if (SkillsOpen && !(HeaderShown && y < TabH)) { TapSkills(x, y); return; }`; add `else if (Showing == Tab.Today && L.Today.Stat(1).Contains(x, y)) OpenSkills();` to the tab chain (there is no Today tap handler today). `TapSkills`: `if (L.Skills.Close.Contains(x, y) || !L.Skills.Card.Contains(x, y)) { skillsOpen = false; Game1.playSound("bigDeSelect"); }`; taps inside the card do nothing. `OpenSkills` sets the flag and plays `"bigSelect"` (the sound `ShowInfo` already uses).
- `Touch`: no new case. The generic `Down` branch is enough (no scrolling, no drag since `Showing != Bag`).
- Close button: the game's own X, `mouseCursors` (337,494,12,12) from `IClickableMenu.upperRightCloseButton`, drawn at 3x (36 px) centred in the 44x44 `Close` rect. Tap outside the card also closes. Header taps close it through `Open()`.

**`docs/GAME-DATA.md`**: add a "Skills page (`SkillsPage`)" section with everything under Findings: level props incl. buffs, the 11604-11608 strings, sprite rects, CC mails, skull/stardrop/walnut/Qi/mastery rules, "no wallet on this page", "Luck row not drawn", the portrait draw call, `daybg` size once measured. Also note the portrait helper next to the Title-screen farmer note if one exists.
**`docs/FEATURES.md`**: Today paragraph: replace "crops ready and dry" per the other change, add "tap your portrait for your skills". Replace `docs/screenshots/today.png` with a new shot.

## StateKey
- Always: `h.Add(skillsOpen)`.
- Today case: add `h.Add(Game1.player.Level)` (title) and the appearance tuple `hat.Value?.QualifiedItemId`, `shirtItem.Value?.QualifiedItemId`, `pantsItem.Value?.QualifiedItemId`, `boots.Value?.QualifiedItemId` (card shows the farmer; cheap string reads). Night frame: `Game1.timeOfDay >= 1900` only matters while the overlay is open (the card itself has no sky).
- If `SkillsOpen`: levels with buffs (`FarmingLevel`, `MiningLevel`, `ForagingLevel`, `FishingLevel`, `CombatLevel`), `Game1.stats.Get("MasteryExp")`, `houseUpgradeLevel.Value`, `MineShaft.lowestLevelReached`, `Utility.numStardropsFound()`, `GoldenWalnuts`, `QiGems`, `timeOfDay >= 1900`, and the six CC mails as a bitmask. The existing `Game1.player?.Money` and tool index entries stay as is.

## Tests (`tests/LayoutTests.cs`)

- Add a `Skills` `Screen` to `Screens()`: `Blocks = { Card }`, `Groups = { (Card, [Portrait, Name, Title, Counters, Row(0..4), Divider, CC, Mastery, CounterCell(0..2), Close]) }`, `Targets = { Close }`, `UnderHeader: true`. The existing theories then cover: inside canvas, kids inside the card, no kid overlaps (rows vs Close, left column vs right column), 44 px target >= 40, below the tab strip, at both 620x540 and 640x480.
- Today `Screen`: update `Blocks` for the three-card row (`Stat(0..2)`) and add `Stat(1)` to `Targets`.
- One value test: `Skills_segments_stay_inside_their_row`: `Segment(0..9)` and `Level` inside `Row(i)` for both sizes.
- Run `tests/` (`dotnet test`); then deploy and capture `devshots/<sha>/today.png` and `skills.png` at both sizes (`devshots/` already has this convention).

## Risks / open questions

- **daybg size unknown** (compressed xnb). Layout constants 136x204 are an estimate; read `Game1.daybg.Bounds` and adjust `PortraitW/H` before writing the test. If larger than ~250 tall the Duo left column (title, walnuts) needs to drop the walnut row below the CC band.
- **Half-scale farmer in an 80 px card**: 64 px tall sprite leaves ~8 px above and below, overlapping the ~12 px card border by ~4 px. Hair/shoes are transparent at the sprite edge so it should look fine; if not, raise `statH` by 8 in the compact variant (birthdays has ~20 px spare on Duo per `today-before.png`) rather than clipping.
- **Long names/titles**: no truncate helper exists in the mod. Names can be 15 chars (~130 px) vs 124 px available. Options: show only the name (drop title), or measure with `Game1.smallFont` and drop the title line when it doesn't fit. Needs a decision.
- **Number digit spacing at 2x**: `NumberSprite.draw(..., 0.5f, ..., spaceBetweenDigits: -2)` reproduces the game's 4 px overlap ratio; verify visually.
- **Non-integer scales**: the game's text and `NumberSprite` are not pixel-doubled; everything drawn from `mouseCursors` uses integer 2x (the game uses 4x). The portrait frame is 1x, and the Today portrait is 0.5x of the farmer (already used by the load list).
- **Mastery bar** is a custom draw, not `MasteryTrackerMenu.drawBar` (4x geometry, embedded text). Colours copied from the page.
- Skipped on purpose: profession hover icons, skill hover text, CC star taps (the game opens `JunimoNoteMenu`, which would break "independent of the top screen"), Junimo click easter egg, house steam particles, hover animation of the farmer.
- `Panels.cs` is the only place with overlay logic; if the other agent is still editing `mod/*.cs`, land this after their merge to avoid conflicts in `DrawToday`/`Tap`/`StateKey`.
