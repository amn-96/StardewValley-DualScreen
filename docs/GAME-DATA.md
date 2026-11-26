# Game data reference

A running reference for the Stardew Valley 1.6 data the mod reads. Update it whenever a new structure gets used.

At runtime everything is loaded on the device through the game's own loaders (`DataLoader.X(Game1.content)`), so mods that patch the data are picked up. To look up shapes while developing, decompile the refs with [ilspycmd](https://github.com/icsharpcode/ILSpy) (`dotnet tool install -g ilspycmd`):

```sh
# a GameData model (typed asset)
DOTNET_ROLL_FORWARD=Major ilspycmd -t StardewValley.GameData.Locations.LocationData refs/StardewValley.GameData.dll
# game code that parses a string asset
DOTNET_ROLL_FORWARD=Major ilspycmd -t StardewValley.GameLocation "refs/Stardew Valley.dll" > /tmp/GameLocation.cs
```

Item IDs: data files mix qualified (`(O)145`) and unqualified (`145`) IDs. Normalise with `ItemRegistry.QualifyItemId(id)` before comparing. `ItemRegistry.GetDataOrErrorItem(id).DisplayName` gives the display name of any ID.

## Typed assets (`StardewValley.GameData.dll`)

| Loader | Model | Fields used |
|---|---|---|
| `DataLoader.Locations` | `Dictionary<string, LocationData>` keyed by location name | `Fish: List<SpawnFishData>`, `Forage: List<SpawnForageData>`, `DisplayName` (tokenised), `ArtifactSpots` |
| | `SpawnFishData` | `ItemId`, `Season?`, `Condition`, `FishAreaId`, `MinFishingLevel`, `IsBossFish`, `CatchLimit` |
| | `SpawnForageData` | `ItemId`, `Season?` (null = all seasons), `Chance` |
| `DataLoader.Crops` | `Dictionary<string, CropData>` keyed by **seed** item ID | `Seasons`, `DaysInPhase` (sum = days to grow), `RegrowDays` (-1 = none), `HarvestItemId`, `IsRaised`, `IsPaddyCrop` |
| `DataLoader.FarmAnimals` | `Dictionary<string, FarmAnimalData>` | `DisplayName` (tokenised), `House`, `ProduceItemIds` / `DeluxeProduceItemIds: List<FarmAnimalProduce>` (`ItemId`, `MinimumFriendship`, `Condition`), `DeluxeProduceMinimumFriendship`, `HarvestTool`, `ShopTexture` / `ShopSourceRect` (the purchase menu's animal icon; `ShopTexture` can be null for modded animals) |
| `DataLoader.MonsterSlayerQuests` | `Dictionary<string, MonsterSlayerQuestData>` keyed by goal id | `DisplayName` (tokenised), `Targets: List<string>` (monster names), `Count`, `RewardItemId` (may be null) |
| `Game1.fruitTreeData` (`DataLoader.FruitTrees`) | `IDictionary<string, FruitTreeData>` keyed by **sapling** item ID | `DisplayName` (tokenised) |
| `DataLoader.Machines` | `Dictionary<string, MachineData>` keyed by machine's qualified ID, e.g. `(BC)12` | `OutputRules[].Triggers[].RequiredItemId` / `RequiredTags`, `OutputRules[].OutputItem[].ItemId`, `MinutesUntilReady`, `DaysUntilReady` |

`SpawnFishData`, `SpawnForageData` and `MachineItemOutput` all extend `GenericSpawnItemData` (`ItemId`, `RandomItemId`, `MinStack`, `Quality`, ...).

Tokenised strings like `[LocalizedText Strings\\...]` go through `TokenParser.ParseText`. For a location name, `Game1.getLocationFromName(name)?.DisplayName` is easier.

Machine outputs can be item queries rather than plain IDs, e.g. `FLAVORED_ITEM Wine DROP_IN_ID`. A plain ID comparison skips those (wine, jelly, juice, pickles).

## String assets (slash-delimited)

### `DataLoader.Fish` → `Dictionary<string, string>`, keyed by unqualified object ID

Parsed in `GameLocation.CheckGenericFishRequirements`.

| Index | Rod fish | Crab-pot fish (`[1] == "trap"`) |
|---|---|---|
| 0 | name | name |
| 1 | difficulty | `trap` |
| 2 | behaviour (`mixed`, `dart`, ...) | chance |
| 4 | max size | `ocean` / `freshwater` |
| 5 | time spans `"600 1900 ..."` (start/end pairs) | |
| 6 | seasons `"spring summer"` (legacy, still accurate for vanilla) | |
| 7 | weather `sunny` / `rainy` / `both` | |
| 9, 10, 11 | max depth, spawn chance, depth multiplier | |
| 12 | min fishing level | |
| 13 | tutorial fish (bool) | |

Where a fish can be caught comes from `LocationData.Fish`, not from this file.

### `DataLoader.Monsters` → `Dictionary<string, string>`, keyed by monster name

Parsed in `Monster.parseMonsterInfo`.

| Index | Field |
|---|---|
| 0 | health |
| 1 | damage |
| 4 | is glider |
| 6 | drops: `"itemId chance itemId chance ..."` (unqualified IDs) |
| 7 | resilience |
| 10 | speed |
| 12 | mine monster |
| 13 | experience |
| 14 | display name |

## Bundles (`StardewValley.Menus`)

- `JunimoNoteMenu`: `specificBundlePage`, `currentPageBundle`, `bundles`, `ingredientList` (`ClickableTextureComponent.item` per required item), `ingredientSlots`, `inventory`, `heldItem`, `backButton`.
- `Bundle`: `label`, `ingredients[].completed`, `numberOfIngredientSlots`, `complete`, `rewardDescription` (standard item text). `getReward()` turns it into an `Item`; it can be null.

## Collections (`StardewValley.Menus.CollectionsPage`)

The Items tab's "Not shipped / donated / caught / cooked" callout applies the page's own rules, read from the decompiled `CollectionsPage` constructor: the item's `ParsedItemData.ObjectType` picks the collection (`Arch` artifacts, `Fish`, `Minerals` or category -2, `Cooking` or category -7, else shipped). Done-checks:

- shipped: `Farmer.basicShipped` (unqualified id), only if `Object.isPotentialBasicShipped(id, category, objectType)`.
- fish: `Farmer.fishCaught` (qualified id), skipping `ObjectData.ExcludeFromFishingCollection`.
- museum: `LibraryMuseum.HasDonatedArtifact(id)`.
- cooking: `Farmer.recipesCooked` (unqualified id). Only shown when the recipe is known (`Farmer.cookingRecipes`, keyed by recipe name; seven names differ from `InternalName`, see `RecipeNames`), minus the page's skipped ids 217, 772, 773, 279, 873.

Icons are the page's side tabs in `Game1.mouseCursors`: shipped (640,80), fish (640,64), artifacts (656,64), minerals (672,64), cooking (688,64), all 16x16. Only `(O)` items qualify (`Item.TypeDefinitionId`; held furniture is also an `Object`).

## Seed planner

A held (or shop-picked) `(O)` item whose `ItemId` is a key of `DataLoader.Crops` shows the crop's plan instead of loves/likes. Days to grow = `sum(DaysInPhase)`, ready day = today + that (fertilizer and professions ignored). A season is 28 days: the crop survives through the last season of the run of consecutive `CropData.Seasons` starting now (`Game1.seasonIndex`, `Season` enum order Spring..Winter), so it warns when `dayOfMonth + days > 28 * run`, or when the current season isn't in the list. `GameLocation.SeedsIgnoreSeasonsHere()` (greenhouse, Ginger Island farm) suppresses the warning. Verified by decompiling `CropData`, `GameLocation.SeedsIgnoreSeasonsHere` and `Utility.getSeasonNameFromNumber`; the date maths mirrors `Utility.getDateStringFor`.

## Fish biting here (`FishHere`)

On the Here tab (no rod needed) the fish that can bite now. The candidates are `DataLoader.Locations["Default"].Fish` plus `GameLocation.GetData().Fish`, the two lists `GameLocation.GetFishFromLocationData` concatenates. A spawn is kept when:

- `Season` is null or equals `Game1.GetSeasonForLocation(location)`.
- `FishAreaId` is null or equals the area from `GameLocation.TryGetFishAreaForTile(Game1.player.Tile, ...)` (the game uses the bobber's tile; we use the player's).
- `CatchLimit` isn't used up in `Farmer.fishCaught` (the `[0]` count).
- `GameStateQuery.CheckConditions(spawn.Condition, location)` passes.
- Unless `IgnoreFishDataRequirements`: `Game1.timeOfDay` is inside a start/end pair of `Data/Fish` field 5, and field 7 weather matches `GameLocation.IsRainingHere()`.

Only plain `(O)` ids that have a non-trap `Data/Fish` row are shown (this drops trash and item queries). Ignored because they change odds or the pick, not eligibility: bait, curiosity lure, luck, water depth, fishing level, `PlayerPosition`/`BobberPosition`. "Not caught" is `!Farmer.fishCaught.ContainsKey(qualifiedId)`; the bundle mark reuses `BundlesNeeding` with a quality-0 fish. Verified against the decompiled `GetFishFromLocationData` and `CheckGenericFishRequirements`. Because the player's position isn't checked against water, any location with fish data counts as having fish here (and so lights the Here tab).

## Farm animals (`StardewValley.FarmAnimal`, `AnimalHouse`)

The Here tab's roster lists `AnimalHouse.animals` (a `NetLongDictionary<long, FarmAnimal>`; `animalLimit` is the building's capacity) when you're inside one. Members read, all from the decompiled `FarmAnimal`:

- `displayName` (the animal's given name), `friendshipTowardFarmer` (0-1000; the query menu's heart bar is `/1000`, so 5 hearts = `/200`).
- Petted today: `wasPet || wasAutoPet`.
- Fed: `fullness`, set to 255 when fed and compared as `< 200` in `dayUpdate` ("hungry"), so fed = `>= 200`.
- Produce for a tool: `currentProduce` (unqualified id, null when none), `isAdult()`, and `GetAnimalData().HarvestTool` non-null (`FarmAnimalData.HarvestTool` is the tool name; mirrors `MilkPail`'s check `currentProduce != null && isAdult() && CanGetProduceWithTool`). `DropOvernight` animals never set `currentProduce`; `dayUpdate` drops the item into the building's `objects` with `CanBeSetDown = false`, so produce lying around = `objects.Values.Count(o => !o.CanBeSetDown)` (hay and other placed items keep `CanBeSetDown` true).
- Type icon: `GetAnimalData()` (`Game1.farmAnimalData[type]`), `ShopTexture` loaded with `Game1.content` and cut by `ShopSourceRect`, as `PurchaseAnimalsMenu` draws it (it skips animals whose `ShopTexture` is null, and so do we).
- Hay: `GameLocation.piecesOfHay` (a `NetInt`) on the Farm, which is where `Game1.StoreHayInAnySilo` ends up for a barn or coop (their own `piecesOfHay` stays 0, as they have no buildings), and `GameLocation.GetHayCapacity()`, the sum of `Building.hayCapacity` over completed buildings (`daysOfConstructionLeft <= 0`). The silo's own tooltip prints the same pair (`Strings\Buildings:PiecesOfHay`). Hay's item is `(O)178`.

## Crops and fruit trees (`CropTracker`)

Built for the current `GameLocation` only, from `terrainFeatures` and `objects`, then cached per location until a day starts, a tool swing ends or the bag changes.

- Crop tiles: `HoeDirt` in `terrainFeatures`, and `IndoorPot.hoeDirt` in `objects`. Only those with a `crop` whose `indexOfHarvest` is non-null (the harvest item's unqualified id) are listed; forage crops (Ginger Island ginger) have no `indexOfHarvest` and are left out.
- Ready: `HoeDirt.readyForHarvest()` and not `crop.dead`. Dry: not ready, not dead, `needsWatering() && !isWatered()` and not (outdoors and `IsRainingHere()`). Dead: `crop.dead`.
- Days until ready, from `Crop.newDay`: a growing crop advances `dayOfCurrentPhase` by one a night and moves to the next `phaseDays` entry when it reaches that phase's length; the last `phaseDays` entry is a 99999 placeholder. Left = `phaseDays[currentPhase] - dayOfCurrentPhase` plus the lengths of every later phase except the placeholder. A regrowing crop (`fullyGrown`) counts `dayOfCurrentPhase` down to 0, so left = `dayOfCurrentPhase`. Watering is ignored, as in the seed planner.
- Fruit trees: `FruitTree` in `terrainFeatures`, not `stump`. `treeId` is the sapling's item id (`Object.placementAction` calls `new FruitTree(ItemId)`), so the icon is `(O)<treeId>` and the name is `Game1.fruitTreeData[treeId].DisplayName`. Young = `growthStage < FruitTree.treeStage` (4); days to mature = `daysUntilMature` (counts down nightly); fruit = `fruit.Count`.

## Monster Slayer (`AdventureGuild`, `Stats`)

A goal is shown when any `Targets` name matches the `Name` of a `StardewValley.Monsters.Monster` in `Game1.currentLocation.characters` (`GameLocation.onMonsterKilled` calls `Stats.monsterKilled(monster.Name)`, the same name). Killed = sum of `Game1.stats.getMonstersKilled(target)` over `Targets`, as `AdventureGuild.IsComplete` does; done = killed `>= Count`. The reward is collected when `AdventureGuild.HasCollectedReward(player, goalId)` (`mailReceived` contains `Gil_<goalId>`); a done goal not yet collected is what Gil pays out. Goals with null `Targets` count as complete in the game and cannot match a monster, so they never show.

## Skills page (`StardewValley.Menus.SkillsPage`)

`draw()` only; every read is live. The Skills overlay copies it (Luck row, professions, hover text, Junimo easter egg, house steam, season picture and Winter Star mugshot are skipped). There is no wallet or special-items list on this page: `specialItems` is never filled.

- Levels: `Farmer.FarmingLevel/MiningLevel/ForagingLevel/FishingLevel/CombatLevel` are `Math.Max(base + buffs.XLevel, 0)`, so buffs show automatically. The number is `Color.LightGreen` when `buffs.XLevel > 0`, else `SandyBrown`, at x0.75 alpha when 0. Drawn with `NumberSprite.draw` (`mouseCursors` (512,128), 8x8 digits, origin 4,4, step `32*scale - 4 - spaceBetweenDigits`), with a black x0.35 copy 4 px down-left. The loop is `j < 5`, so Luck (`case 5`) is never drawn.
- Rows: strings `Strings\StringsFromCSFiles:SkillsPage.cs.11604`..`11608` = Farming, Mining, Foraging, Fishing, Combat. Icons are `mouseCursors` 10x10 at y=428, x = 10, 30, 60, 20, 120.
- Bar: 10 segments, segment `i` lit when `level > i`. `mouseCursors` y=338: normal 8x9 at x=129 (unlit, drawn x0.65 alpha) / 137 (lit); every fifth (i=4, 9) 14x9 at x=145 / 159. Game x is `i*36`, plus 24 from segment 5 on, at 4x.
- Portrait: frame `Game1.daybg`, or `nightbg` at `timeOfDay >= 1900`, drawn unscaled. The xnb is LZX-compressed so the size wasn't read offline; the game's `playerPanel` is 128x192, the name is drawn at frame y+195, and the reference screenshot has the same 2:3 ratio, so it is taken as 128x192 (the overlay draws it into a 128x192 rect either way). Farmer: `FarmerRenderer.isDrawingForUI = true`, `FarmerRenderer.draw(b, new FarmerSprite.AnimationFrame(frame, 0, false, false), frame, new Rectangle(0, srcY, 16, 32), pos, Vector2.Zero, 0.8f, 2, Color.White, 0f, 1f, farmer)` with `pos` = frame origin + (32, 32), `frame` 108 and `srcY` 576 when `bathingClothes`, else 0. At night a second pass with `Color.DarkBlue * 0.3f`. The renderer only places clothing right at scale 1 and needs `FrontToBack` sorting; `Panels.DrawFarmer` ends the batch and scales it instead (the load list and the Today card use 0.5). Name is `Player.Name`, title `getTitle()` (from `Farmer.Level`).
- Community Center stars (`mouseCursors_1_6`, 11x11): shown when `MasterPlayer.mailReceived` has `JojaMember` or `hasOrWillReceiveMail("canReadJunimoText")` (master or player). Per area `ccBulletin`, `ccBoilerRoom`, `ccVault`, `ccCraftsRoom`, `ccFishTank`, `ccPantry`: x=374 when `MasterPlayer.hasOrWillReceiveMail(mail)` else 363, y=298 (+11 for Joja). Joja: the Bulletin star is replaced by one 51x48 image at (363,250). Can't read Junimo text yet: one 52x47 image at (414,250) instead of stars.
- House level: `mouseCursors` (653,880,10,10) and `Strings\UI:Inventory_PortraitHover_Level` with `houseUpgradeLevel + 1`.
- Skull Cavern: `n = MineShaft.lowestLevelReached`; above 120, subtract 120 and add the skull overlay (412,319,8,9). Icon 13x13 at x=385 (434 when `n == 0`), y=315; number only when `n != 0`.
- Stardrops: `Utility.numStardropsFound()`; above 0, (399,314,12,14) and `"x " + n` (purple `(160,30,235)` at 7), else the silhouette (421,314,12,14).
- Golden walnuts (`netWorldState.GoldenWalnuts`) and Qi gems (`Farmer.QiGems`) show under the portrait only when above 0, as `objectSpriteSheet` 73 and 858.
- Mastery: when `stats.Get("MasteryExp") != 0`: `Strings\1_6_Strings:Mastery` (trim ':'), star (457,298,11,11), bar, level `MasteryTrackerMenu.getCurrentMasteryLevel()` in `SandyBrown`. Else the "???" strip, 142x12 at (366,236). Fill is `(exp - need(level)) / (need(level + 1) - need(level))` with `getMasteryExpNeededForLevel` = 0, 10000, 25000, 45000, 70000, 100000 (full at level 5). `drawBar` hardcodes 4x geometry and prints text, so the overlay draws its own with the page's colours: outer (60,60,25), track (173,129,79), fill (0,113,62) with a (60,180,80) top edge.

## Not in data (game code only)

Fishing treasure, geode contents (partly in `Data/Objects` `GeodeDrops`), the Traveling Cart's stock and Krobus's daily items are rolled in code. `ItemSources` shows no source for these.

## Shop doors (map tile actions)

Town-style shop doors are `Action` properties on the location map's `Buildings` layer: `LockedDoorWarp <x> <y> <location> <openTime> <closeTime> [npcName] [minFriendship]`. Doors with a friendship requirement are villager homes. Read with `location.doesTileHaveProperty(x, y, "Action", "Buildings")`.

The opening rules live in code, in `GameLocation.lockedDoorWarp` (decompiled, 1.6):
- Festival day in the valley (`GameLocation.AreStoresClosedForFestival()` and `InValleyContext()`): every door is locked.
- `SeedShop` is closed on Wednesdays until event `191393` (Community Center restored) has been seen, unless you have the town key.
- `FishShop` opens at 8:00 instead once the `willyHours` mail has been received.
- `Game1.player.HasTownKey` overrides the hours.
- Otherwise a door is open while `openTime <= timeOfDay < closeTime`.

These are door hours. A shopkeeper can still be away from the counter while the door is open.

## Festivals

- `DataLoader.Festivals_FestivalDates`: one-day festivals, keyed `"{season}{day}"` (e.g. `spring13`), mapped to the display name.
- `DataLoader.PassiveFestivals`: `Dictionary<string, PassiveFestivalData>` for multi-day festivals (Night Market, Desert Festival, Trout Derby, SquidFest). Fields: `DisplayName` (tokenised), `Season`, `StartDay`, `EndDay`, `StartTime`, `Condition`, `ShowOnCalendar`. Look one up with `Utility.TryGetPassiveFestivalDataForDay(day, season, null, out id, out data)`. For today it reads `netWorldState.ActivePassiveFestivals`; for other days it checks the dates and `Condition`.
