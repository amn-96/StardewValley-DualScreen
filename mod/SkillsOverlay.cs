using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;

namespace DualScreen;

/// <summary>Today's Skills overlay: the game's SkillsPage redrawn on the bottom screen, so the top screen keeps whatever it shows.</summary>
public partial class Panels
{
    bool skillsOpen;
    // Skill row * 2 + tier (0 = level 5, 1 = level 10) of the tapped profession block, or -1.
    int professionPick = -1;
    // Game skill ids in the page's row order: farming, mining, foraging, fishing, combat.
    static readonly int[] RowSkill = { 0, 3, 2, 1, 4 };
    bool SkillsOpen => skillsOpen && Showing == Tab.Today;

    static readonly Rectangle CloseButton = new(337, 494, 12, 12), HouseIcon = new(653, 880, 10, 10), MasteryStar = new(457, 298, 11, 11),
        MasteryUnknown = new(366, 236, 142, 12);
    // Offsets of each area's star inside the CC rect, the game's 4x cluster halved.
    static readonly (string Mail, Point At)[] CCAreas =
    {
        ("ccBulletin", new(40, 8)), ("ccBoilerRoom", new(70, 22)), ("ccVault", new(70, 52)),
        ("ccCraftsRoom", new(10, 22)), ("ccFishTank", new(10, 52)), ("ccPantry", new(40, 68)),
    };

    void AddSkillsKey(ref System.HashCode h)
    {
        var player = Game1.player;
        h.Add(player.FarmingLevel); h.Add(player.MiningLevel); h.Add(player.ForagingLevel); h.Add(player.FishingLevel); h.Add(player.CombatLevel);
        h.Add(Game1.stats.Get("MasteryExp")); h.Add(player.houseUpgradeLevel.Value); h.Add(MineShaft.lowestLevelReached); h.Add(Utility.numStardropsFound());
        h.Add(professionPick); h.Add(Game1.netWorldState.Value.GoldenWalnuts); h.Add(player.QiGems); h.Add(Game1.timeOfDay >= 1900);
        foreach (var (mail, _) in CCAreas) h.Add(Game1.MasterPlayer.hasOrWillReceiveMail(mail));
    }

    /// <summary>The page's sprite with its black drop shadow, scaled into <paramref name="dst"/>.</summary>
    static void ShadowedSprite(SpriteBatch b, Rectangle src, Rectangle dst, Color tint)
    {
        b.Draw(Game1.mouseCursors, new Rectangle(dst.X - 2, dst.Y + 2, dst.Width, dst.Height), src, Color.Black * 0.35f);
        b.Draw(Game1.mouseCursors, dst, src, tint);
    }

    /// <summary>The game's digit font at 2x, right-aligned in <paramref name="box"/>, with its drop shadow.</summary>
    static void Number(SpriteBatch b, int n, Rectangle box, Color tint)
    {
        var at = new Vector2(box.Right - 8, box.Center.Y);
        NumberSprite.draw(n, b, at + new Vector2(-2, 2), Color.Black * 0.35f, 0.5f, 0.85f, 1f, 0, -2);
        NumberSprite.draw(n, b, at, tint * (n == 0 ? 0.75f : 1f), 0.5f, 0.87f, 1f, 0, -2);
    }

    void DrawSkills(SpriteBatch b)
    {
        var sk = L.Skills;
        var player = Game1.player;
        b.Draw(Game1.staminaRect, L.Canvas, Color.Black * 0.45f);
        Card(b, sk.Card.X, sk.Card.Y, sk.Card.Width, sk.Card.Height);
        Icon(b, Game1.mouseCursors, CloseButton, sk.Close.X + 4, sk.Close.Y + 4, 3);

        bool night = Game1.timeOfDay >= 1900;
        b.Draw(night ? Game1.nightbg : Game1.daybg, sk.Portrait, Color.White);
        var farmerAt = sk.Portrait.Location + new Point(32, 32);
        DrawFarmer(b, player, farmerAt, 1f, player.bathingClothes.Value ? 108 : 0, player.bathingClothes.Value ? 576 : 0);
        if (night) DrawFarmer(b, player, farmerAt, 1f, 0, 0, Color.DarkBlue * 0.3f);
        TextIn(b, Fit(player.Name, SkillsLayout.LeftW), sk.Name, 0, Pal.Ink);
        TextIn(b, Fit(player.getTitle(), SkillsLayout.LeftW), sk.Title, 0, Pal.Ink);

        var counts = new (string Id, int Count)[] { ("(O)73", Game1.netWorldState.Value.GoldenWalnuts), ("(O)858", player.QiGems) }.Where(count => count.Count > 0).ToList();
        for (int i = 0; i < counts.Count; i++)
        {
            var cell = sk.Counter(i);
            Item(b, Cached(counts[i].Id), cell.X, cell.Y, 32);
            Text(b, counts[i].Count.ToString(), new Vector2(cell.X + 38, cell.Y + 4));
        }

        var skills = new[]
        {
            (11604, 10, player.FarmingLevel, player.buffs.FarmingLevel), (11605, 30, player.MiningLevel, player.buffs.MiningLevel),
            (11606, 60, player.ForagingLevel, player.buffs.ForagingLevel), (11607, 20, player.FishingLevel, player.buffs.FishingLevel),
            (11608, 120, player.CombatLevel, player.buffs.CombatLevel),
        };
        for (int i = 0; i < skills.Length; i++)
        {
            var (label, iconX, level, buff) = skills[i];
            var row = sk.Row(i);
            RightText(b, Game1.content.LoadString($"Strings\\StringsFromCSFiles:SkillsPage.cs.{label}"), row.X + SkillsLayout.LabelW, row.Y + (row.Height - (int)Line) / 2 + 2, Pal.Ink);
            ShadowedSprite(b, new Rectangle(iconX, 428, 10, 10), new Rectangle(row.X + SkillsLayout.IconX, row.Y + (row.Height - SkillsLayout.IconSize) / 2, SkillsLayout.IconSize, SkillsLayout.IconSize), Color.White);
            for (int s = 0; s < 10; s++)
            {
                bool lit = level > s;
                var src = s % 5 == 4 ? new Rectangle(145 + (lit ? 14 : 0), 338, 14, 9) : new Rectangle(129 + (lit ? 8 : 0), 338, 8, 9);
                ShadowedSprite(b, src, SkillsLayout.Segment(row, s), Color.White * (lit ? 1f : 0.65f));
            }
            Number(b, level, SkillsLayout.Level(row), buff > 0 ? Color.LightGreen : Color.SandyBrown);
        }

        if (professionPick >= 0) { DrawProfession(b, sk.Profession, professionPick); return; }
        b.Draw(Game1.staminaRect, sk.Divider, Pal.Divider);
        DrawCommunityCenter(b, sk.CC);
        DrawMastery(b, sk.Mastery);

        var house = sk.CounterCell(0);
        // The game's house sprite is dark purple and vanishes on a dark card, so it gets a light chip there.
        if (Pal.IsDark) b.Draw(Game1.staminaRect, new Rectangle(house.X - 2, house.Y + 4, 24, 24), Pal.Faint);
        Icon(b, Game1.mouseCursors, HouseIcon, house.X, house.Y + 6, 2);
        Text(b, Game1.content.LoadString("Strings\\UI:Inventory_PortraitHover_Level", player.houseUpgradeLevel.Value + 1), new Vector2(house.X + 26, house.Y + 4));

        var skull = sk.CounterCell(1);
        int depth = MineShaft.lowestLevelReached;
        bool pastSkullGate = depth > 120;
        if (pastSkullGate) depth -= 120;
        Icon(b, Game1.mouseCursors_1_6, new Rectangle(depth == 0 ? 434 : 385, 315, 13, 13), skull.X, skull.Y + 3, 2);
        if (pastSkullGate) Icon(b, Game1.mouseCursors_1_6, new Rectangle(412, 319, 8, 9), skull.X + 20, skull.Y + 15, 2);
        if (depth != 0) Text(b, depth.ToString(), new Vector2(skull.X + (pastSkullGate ? 38 : 30), skull.Y + 4));

        var drops = sk.CounterCell(2);
        int stardrops = Utility.numStardropsFound();
        Icon(b, Game1.mouseCursors_1_6, new Rectangle(stardrops > 0 ? 399 : 421, 314, 12, 14), drops.X, drops.Y + 2, 2);
        if (stardrops > 0) Text(b, "x " + stardrops, new Vector2(drops.X + 30, drops.Y + 4), stardrops >= 7 ? Pal.Special : Pal.Ink);
    }

    /// <summary>Profession chosen at a level-5/10 block, or -1 if that level isn't reached yet.</summary>
    static int ProfessionAt(int pick) =>
        Game1.player.GetUnmodifiedSkillLevel(RowSkill[pick / 2]) >= (pick % 2 + 1) * 5 ? Game1.player.getProfessionForSkill(RowSkill[pick / 2], (pick % 2 + 1) * 5) : -1;

    static void DrawProfession(SpriteBatch b, Rectangle area, int pick)
    {
        var lines = LevelUpMenu.getProfessionDescription(ProfessionAt(pick));
        Card(b, area.X, area.Y, area.Width, area.Height);
        int x = area.X + Layout.TextInset, width = area.Width - 2 * Layout.TextInset;
        float y = area.Y + Layout.TextTop;
        Text(b, $"{lines[0]} · {Farmer.getSkillDisplayNameFromIndex(RowSkill[pick / 2])} {(pick % 2 + 1) * 5}", new Vector2(x, y));
        y += 32;
        foreach (var line in lines.Skip(1)) Wrapped(b, line, x, ref y, width, Pal.Faint, 2);
    }

    void TapSkills(int x, int y)
    {
        var sk = L.Skills;
        int pick = Enumerable.Range(0, 10).FirstOrDefault(p => SkillsLayout.ProfessionHit(sk.Row(p / 2), p % 2).Contains(x, y) && ProfessionAt(p) >= 0, -1);
        if (pick >= 0) { professionPick = pick == professionPick ? -1 : pick; Game1.playSound("smallSelect"); }
        else if (professionPick >= 0) professionPick = -1;
        else if (sk.Close.Contains(x, y) || !sk.Card.Contains(x, y)) { skillsOpen = false; Game1.playSound("bigDeSelect"); }
    }

    static void DrawCommunityCenter(SpriteBatch b, Rectangle cc)
    {
        bool joja = Game1.MasterPlayer.mailReceived.Contains("JojaMember");
        if (!joja && !Game1.MasterPlayer.hasOrWillReceiveMail("canReadJunimoText") && !Game1.player.hasOrWillReceiveMail("canReadJunimoText"))
        {
            Icon(b, Game1.mouseCursors_1_6, new Rectangle(414, 250, 52, 47), cc.X, cc.Y, 2);
            return;
        }
        if (joja) Icon(b, Game1.mouseCursors_1_6, new Rectangle(363, 250, 51, 48), cc.X, cc.Y, 2);
        foreach (var (mail, at) in CCAreas.Skip(joja ? 1 : 0))
            Icon(b, Game1.mouseCursors_1_6, new Rectangle(Game1.MasterPlayer.hasOrWillReceiveMail(mail) ? 374 : 363, 298 + (joja ? 11 : 0), 11, 11), cc.X + at.X, cc.Y + at.Y, 2);
    }

    static void DrawMastery(SpriteBatch b, Rectangle strip)
    {
        if (Game1.stats.Get("MasteryExp") == 0)
        {
            Icon(b, Game1.mouseCursors_1_6, MasteryUnknown, strip.X, strip.Y + 2, 2);
            return;
        }
        int level = MasteryTrackerMenu.getCurrentMasteryLevel();
        string label = Game1.content.LoadString("Strings\\1_6_Strings:Mastery").TrimEnd(':');
        Text(b, label, new Vector2(strip.X, strip.Y + 4));
        int starX = strip.X + (int)Game1.smallFont.MeasureString(label).X + 8;
        Icon(b, Game1.mouseCursors_1_6, MasteryStar, starX, strip.Y + 3, 2);
        var outer = new Rectangle(starX + 30, strip.Center.Y - 10, strip.Right - 24 - starX - 30, 20);
        var track = outer;
        track.Inflate(-2, -2);
        int need = MasteryTrackerMenu.getMasteryExpNeededForLevel(level), next = MasteryTrackerMenu.getMasteryExpNeededForLevel(level + 1);
        float ratio = level >= 5 ? 1f : ((int)Game1.stats.Get("MasteryExp") - need) / (float)(next - need);
        var fill = new Rectangle(track.X, track.Y, (int)(track.Width * ratio), track.Height);
        b.Draw(Game1.staminaRect, outer, new Color(60, 60, 25));
        b.Draw(Game1.staminaRect, track, new Color(173, 129, 79));
        b.Draw(Game1.staminaRect, fill, new Color(0, 113, 62));
        b.Draw(Game1.staminaRect, new Rectangle(fill.X, fill.Y, fill.Width, 2), new Color(60, 180, 80));
        Number(b, level, strip, Color.SandyBrown);
    }
}
