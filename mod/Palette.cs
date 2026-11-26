using Microsoft.Xna.Framework;

namespace DualScreen;

/// <summary>Panel UI colours. Card, Off, Hot and the tab colours fill a box inside its wood rim, which keeps the frame thin;
/// Frame tints the wood.</summary>
public sealed record Palette(bool IsDark, Color Page, Color Card, Color Frame, Color Off, Color Hot, Color Ink, Color Faint,
    Color IdleTab, Color GlowTab, Color Good, Color Bad, Color Special, Color Bar, Color Divider, Color Bundle, Color Pick)
{
    public static readonly Palette Light = new(false, new(255, 214, 147), new(255, 210, 132), Color.White, new(200, 132, 62), new(255, 132, 83),
        new(86, 22, 12), new(150, 90, 60), new(200, 132, 62), new(255, 194, 78), Color.DarkGreen, Color.DarkRed,
        new(160, 30, 235), new(214, 147, 86), new(214, 143, 84), Color.LimeGreen, Color.White * 0.5f);

    public static readonly Palette Dark = new(true, new(0x16, 0x12, 0x0F), new(0x2A, 0x21, 0x1B), new(110, 98, 88), new(0x10, 0x0D, 0x0A), new(0x4A, 0x2A, 0x26),
        new(0xF0, 0xDF, 0xC4), new(0xB8, 0x9C, 0x80), new(0x4A, 0x3A, 0x2E), new(0xE0, 0xA9, 0x4A), new(0x8C, 0xCB, 0x8A), new(0xF0, 0x8A, 0x7C),
        new(0xC8, 0x8C, 0xFF), new(0x3A, 0x2B, 0x1F), new(0x5A, 0x43, 0x32), new(0xA0, 0xE6, 0x8C), new Color(0xE0, 0xA9, 0x4A) * 0.3f);
}
