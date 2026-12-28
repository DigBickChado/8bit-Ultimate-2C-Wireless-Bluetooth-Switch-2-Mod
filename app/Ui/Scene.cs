// SPDX-License-Identifier: GPL-3.0-or-later
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
namespace PadDock;

internal enum Mood { Shop, Working, Done, Trouble }

/// <summary>Everything on screen, drawn at 256x240 and scaled up. All artwork is original and drawn in code.</summary>
internal sealed class Scene : IDisposable
{
    public const int Width = 256, Height = 240, TextTop = 122;
    public Bitmap Canvas { get; } = new(Width, Height, PixelFormat.Format32bppPArgb);
    private static readonly Color Ink = C(0x101018), Paper = C(0xF8F8F8), Gold = C(0xF8B800), Red = C(0xD82800), Teal = C(0x00A8A8),
        Deep = C(0x182050), Steel = C(0x7C7C98), Dark = C(0x383850), Fur = C(0xF09850), FurDark = C(0xA85010), Cream = C(0xFCE0B0), Green = C(0x00A844);
    private readonly (int X, int Y, int Speed)[] _stars;
    private static Color C(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));

    public Mood Mood; public int Frame; public double Progress; public bool Talking, Demo, Muted;
    public string Heading = "", Stage = ""; public List<string> Lines = []; public int Visible = int.MaxValue;
    public List<string> Menu = []; public int Selected;

    public Scene()
    {
        var random = new Random(81);
        _stars = Enumerable.Range(0, 46).Select(_ => (random.Next(256), random.Next(4, 110), random.Next(1, 4))).ToArray();
    }

    public Rectangle MenuRow(int index) => new(14, 236 - Menu.Count * 13 + index * 13 - 3, 228, 13);

    public void Draw()
    {
        using var g = Graphics.FromImage(Canvas);
        g.SmoothingMode = SmoothingMode.None; g.PixelOffsetMode = PixelOffsetMode.Half; g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.Clear(Ink);
        if (Mood == Mood.Working) Flight(g); else { Hangar(g); Mechanic(g, 98, 25); }
        Box(g, 0, 114, 256, 126);
        if (Heading != "") PixelFont.Draw(g, Heading, 14, TextTop, Mood == Mood.Trouble ? C(0xF87858) : Gold);
        int y = TextTop + (Heading != "" ? 14 : 0), left = Visible;
        foreach (var line in Lines)
        {
            if (left <= 0) break;
            PixelFont.Draw(g, line.Length <= left ? line : line[..left], 14, y, Paper);
            left -= line.Length; y += PixelFont.LineHeight;
        }
        if (Mood == Mood.Working) Bar(g);
        for (int i = 0; i < Menu.Count; i++)
        {
            var row = MenuRow(i);
            if (i == Selected)
            {
                Fill(g, Deep, row.X, row.Y, row.Width, row.Height);
                int nudge = Frame / 16 % 2;
                Poly(g, Gold, row.X + 3 + nudge, row.Y + 3, row.X + 9 + nudge, row.Y + 6, row.X + 3 + nudge, row.Y + 10);
            }
            PixelFont.Draw(g, Menu[i], row.X + 14, row.Y + 3, i == Selected ? Paper : C(0xA8A8C0));
        }
        if (Demo) PixelFont.Draw(g, "DEMO", 222, 4, Red);
        if (Muted) PixelFont.Draw(g, "MUTE", Mood == Mood.Working ? 6 : 4, Mood == Mood.Working ? 17 : 4, Steel);
    }

    private void Stars(Graphics g, Rectangle clip, int speed)
    {
        foreach (var (sx, sy, s) in _stars)
        {
            int x = ((sx - Frame * s * speed / 4) % 256 + 256) % 256;
            if (clip.Contains(x, sy)) Fill(g, s == 3 ? Paper : s == 2 ? Steel : Dark, x, sy, s == 3 && speed > 2 ? 3 : 1, 1);
        }
    }

    private void Hangar(Graphics g)
    {
        Fill(g, C(0x283060), 0, 0, 256, 114);
        for (int x = 0; x < 256; x += 32) Fill(g, C(0x202850), x, 0, 1, 114);
        // Wide window onto space, with a ringed planet and a passing patrol ship.
        Fill(g, Steel, 76, 16, 104, 72); Fill(g, Ink, 80, 20, 96, 64);
        Stars(g, new Rectangle(80, 20, 95, 64), 1);
        var state = g.Save(); g.SetClip(new Rectangle(80, 20, 96, 64));
        Oval(g, C(0x5030A0), 146, 26, 24, 24); Oval(g, C(0x7858D0), 148, 27, 16, 14); Fill(g, C(0xF878B8), 140, 38, 36, 2);
        Ship(g, Frame / 2 % 180 + 60, 28, false);
        g.Restore(state);
        // Sign
        Fill(g, Ink, 78, 2, 100, 13); Fill(g, Frame / 40 % 6 == 0 ? Dark : Teal, 79, 3, 98, 11);
        PixelFont.Draw(g, "RIVET'S DOCK", 87, 5, Frame / 40 % 6 == 0 ? Steel : Paper);
        // Shelves of pads and power cells
        for (int side = 0; side < 2; side++)
        {
            int x0 = side == 0 ? 6 : 188;
            for (int shelf = 0; shelf < 3; shelf++)
            {
                int y = 18 + shelf * 26;
                Fill(g, C(0x181C40), x0, y, 62, 22); Fill(g, Steel, x0, y + 22, 62, 3); Fill(g, Paper, x0, y + 22, 62, 1);
                for (int i = 0; i < 3; i++)
                {
                    int x = x0 + 3 + i * 20;
                    if ((shelf + i + side) % 2 == 0) Gamepad(g, x, y + 9, new[] { Red, Teal, Gold, Green }[(shelf * 3 + i + side) % 4]);
                    else Cell(g, x + 4, y + 5, new[] { Green, Gold, C(0x3CBCFC) }[(shelf + i) % 3], (Frame / 20 + i + shelf) % 4);
                }
            }
        }
        // Counter
        Fill(g, C(0x984800), 0, 100, 256, 14); Fill(g, C(0xF0A040), 0, 98, 256, 3); Fill(g, C(0x582800), 0, 106, 256, 1);
    }

    // Rivet: an orange tabby mechanic with welding goggles.
    private void Mechanic(Graphics g, int x, int y)
    {
        int bob = Frame / 30 % 2; y += bob;
        bool blink = Frame % 170 < 7, open = Talking && Frame / 5 % 2 == 0;
        Oval(g, Ink, x - 3, y + 48, 66, 50); Oval(g, C(0x2858B8), x - 1, y + 50, 62, 48);
        Fill(g, C(0x183880), x + 16, y + 52, 5, 24); Fill(g, C(0x183880), x + 39, y + 52, 5, 24); Fill(g, Gold, x + 17, y + 62, 3, 3); Fill(g, Gold, x + 40, y + 62, 3, 3);
        Poly(g, Ink, x + 2, y + 26, x + 5, y - 5, x + 26, y + 10); Poly(g, Ink, x + 58, y + 26, x + 55, y - 5, x + 34, y + 10);
        Poly(g, Fur, x + 5, y + 22, x + 7, y, x + 22, y + 11); Poly(g, Fur, x + 55, y + 22, x + 53, y, x + 38, y + 11);
        Poly(g, C(0xF8A0A0), x + 8, y + 14, x + 9, y + 5, x + 16, y + 11); Poly(g, C(0xF8A0A0), x + 52, y + 14, x + 51, y + 5, x + 44, y + 11);
        Oval(g, Ink, x + 1, y + 7, 58, 50); Oval(g, Fur, x + 3, y + 9, 54, 46);
        Fill(g, FurDark, x + 4, y + 36, 7, 2); Fill(g, FurDark, x + 5, y + 41, 6, 2); Fill(g, FurDark, x + 49, y + 36, 7, 2); Fill(g, FurDark, x + 49, y + 41, 6, 2);
        Oval(g, Cream, x + 17, y + 36, 26, 18);
        // Goggles pushed up on the forehead
        Fill(g, Ink, x + 5, y + 17, 50, 5);
        foreach (int gx in new[] { 13, 32 })
        { Oval(g, Ink, x + gx - 1, y + 10, 18, 15); Oval(g, Steel, x + gx, y + 11, 15, 12); Oval(g, C(0x3CBCFC), x + gx + 2, y + 13, 11, 8); Fill(g, Paper, x + gx + 4, y + 14, 3, 2); }
        foreach (int ex in new[] { 14, 36 })
        {
            if (Mood == Mood.Done || blink) { Fill(g, Ink, x + ex, y + 33, 10, 2); if (Mood == Mood.Done) { Fill(g, Ink, x + ex, y + 35, 2, 1); Fill(g, Ink, x + ex + 8, y + 35, 2, 1); } continue; }
            Oval(g, Ink, x + ex - 1, y + 26, 12, 13); Oval(g, Paper, x + ex, y + 27, 9, 10); Fill(g, Green, x + ex + 2, y + 29, 5, 7); Fill(g, Ink, x + ex + 3, y + 30, 3, 6); Fill(g, Paper, x + ex + 3, y + 30, 1, 2);
        }
        if (Mood == Mood.Trouble) { Fill(g, Ink, x + 13, y + 25, 9, 2); Fill(g, Ink, x + 38, y + 25, 9, 2); Poly(g, C(0x3CBCFC), x + 56, y + 22, x + 59, y + 28, x + 53, y + 28); }
        Poly(g, C(0xD85060), x + 27, y + 39, x + 33, y + 39, x + 30, y + 43); Fill(g, Ink, x + 30, y + 42, 1, 3);
        if (open) { Oval(g, Ink, x + 25, y + 44, 11, 9); Oval(g, C(0xD85060), x + 27, y + 47, 7, 4); }
        else { Fill(g, Ink, x + 25, y + 45, 5, 1); Fill(g, Ink, x + 31, y + 45, 5, 1); Fill(g, Ink, x + 24, y + 44, 1, 1); Fill(g, Ink, x + 36, y + 44, 1, 1); }
        // Paws on the counter, holding a wrench
        int lift = Mood == Mood.Done ? Frame / 8 % 2 * 3 + 6 : 0;
        Fill(g, Steel, x + 66, y + 58 - lift, 4, 20); Oval(g, Steel, x + 61, y + 50 - lift, 14, 12); Fill(g, C(0x283060), x + 66, y + 49 - lift, 4, 7);
        Oval(g, Ink, x + 57, y + 65 - lift, 17, 13); Oval(g, Fur, x + 58, y + 66 - lift, 14, 10);
        Oval(g, Ink, x - 9, y + 68, 17, 13); Oval(g, Fur, x - 8, y + 69, 14, 10);
    }

    // While the tool works, a courier ship clears a path through drifting rocks.
    private void Flight(Graphics g)
    {
        Fill(g, C(0x080818), 0, 0, 256, 114); Stars(g, new Rectangle(0, 0, 256, 114), 6);
        for (int i = 0; i < 9; i++) Oval(g, i % 2 == 0 ? C(0x181C48) : C(0x202858), ((i * 40 - Frame / 2) % 340 + 340) % 340 - 50, 98 + i % 3 * 3, 56, 40);
        int shipY = 50 + (int)(22 * Math.Sin(Frame / 31.0));
        for (int i = 0; i < 4; i++)
        {
            int cycle = 150 + i * 17, phase = (Frame + i * 41) % cycle, x = 262 - phase * 2, y = 18 + (i * 37 + (Frame + i * 41) / cycle * 23) % 74;
            bool hit = Math.Abs(y + 6 - (shipY + 6)) < 12 && x < 150;
            if (!hit) Rock(g, x, y, i); else if (x > 110) { int r = (150 - x) / 3; Oval(g, Gold, x + 6 - r, y + 6 - r, r * 2, r * 2); Oval(g, Paper, x + 6 - r / 2, y + 6 - r / 2, r, r); }
        }
        for (int s = 0; s < 3; s++) { int x = 70 + (Frame * 5 + s * 62) % 190; Fill(g, C(0xF8D878), x, shipY + 6, 8, 2); Fill(g, Paper, x + 5, shipY + 6, 3, 2); }
        Ship(g, 44, shipY, true);
        PixelFont.Draw(g, Stage, 6, 5, Teal);
    }

    private void Bar(Graphics g)
    {
        Fill(g, Paper, 14, 212, 228, 14); Fill(g, Ink, 15, 213, 226, 12);
        int cells = (int)Math.Round(Math.Clamp(Progress, 0, 1) * 28);
        for (int i = 0; i < cells; i++) Fill(g, i >= 22 ? Green : i >= 11 ? Gold : Red, 17 + i * 8, 215, 6, 8);
    }

    private void Ship(Graphics g, int x, int y, bool big)
    {
        if (!big) { Fill(g, Paper, x, y + 2, 10, 2); Fill(g, Red, x, y, 3, 2); Fill(g, Teal, x + 6, y + 1, 2, 1); return; }
        int flame = Frame / 3 % 3 * 3;
        Poly(g, Gold, x - 4 - flame, y + 7, x + 2, y + 4, x + 2, y + 10);
        Poly(g, Red, x, y - 4, x + 5, y - 4, x + 14, y + 4, x, y + 4); Poly(g, Red, x, y + 18, x + 5, y + 18, x + 14, y + 10, x, y + 10);
        Fill(g, Steel, x, y + 3, 18, 8); Poly(g, Paper, x + 2, y + 3, x + 18, y + 3, x + 28, y + 7, x + 18, y + 9, x + 2, y + 9);
        Oval(g, Teal, x + 11, y + 1, 9, 6); Fill(g, Paper, x + 14, y + 2, 2, 1);
    }

    private static void Rock(Graphics g, int x, int y, int kind)
    {
        var c = kind % 2 == 0 ? C(0x885830) : C(0x686880);
        Poly(g, c, x + 3, y, x + 11, y + 1, x + 15, y + 7, x + 10, y + 14, x + 3, y + 13, x, y + 6);
        Fill(g, C(0x383040), x + 8, y + 8, 3, 3); Fill(g, C(0xC8A078), x + 4, y + 2, 4, 2);
    }

    private static void Gamepad(Graphics g, int x, int y, Color c)
    {
        Oval(g, c, x, y + 1, 8, 11); Oval(g, c, x + 9, y + 1, 8, 11); Fill(g, c, x + 3, y + 1, 11, 7);
        Fill(g, Ink, x + 3, y + 4, 4, 1); Fill(g, Ink, x + 4, y + 3, 2, 3); Fill(g, Paper, x + 11, y + 3, 1, 1); Fill(g, Paper, x + 13, y + 4, 1, 1); Fill(g, Paper, x + 11, y + 5, 1, 1);
    }

    private static void Cell(Graphics g, int x, int y, Color c, int level)
    {
        Fill(g, Steel, x + 3, y, 5, 2); Fill(g, Paper, x, y + 2, 11, 15); Fill(g, Ink, x + 1, y + 3, 9, 13);
        for (int i = 0; i <= level; i++) Fill(g, c, x + 2, y + 13 - i * 3, 7, 2);
    }

    private static void Box(Graphics g, int x, int y, int w, int h)
    {
        Fill(g, Ink, x, y, w, h); Fill(g, Paper, x + 4, y + 2, w - 8, h - 4); Fill(g, Teal, x + 5, y + 3, w - 10, h - 6); Fill(g, C(0x080818), x + 7, y + 5, w - 14, h - 10);
        foreach (int cx in new[] { x + 4, x + w - 6 }) foreach (int cy in new[] { y + 2, y + h - 4 }) Fill(g, Ink, cx, cy, 2, 2);
    }

    private static void Fill(Graphics g, Color c, int x, int y, int w, int h) { using var b = new SolidBrush(c); g.FillRectangle(b, x, y, w, h); }
    private static void Oval(Graphics g, Color c, int x, int y, int w, int h) { using var b = new SolidBrush(c); g.FillEllipse(b, x, y, w, h); }
    private static void Poly(Graphics g, Color c, params int[] p) { using var b = new SolidBrush(c); g.FillPolygon(b, p.Chunk(2).Select(q => new Point(q[0], q[1])).ToArray()); }
    public void Dispose() => Canvas.Dispose();
}
