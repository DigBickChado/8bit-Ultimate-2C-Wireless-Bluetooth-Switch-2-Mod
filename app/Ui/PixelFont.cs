// SPDX-License-Identifier: GPL-3.0-or-later
namespace PadDock;

/// <summary>Chunky capitals: a 5x7 dot-matrix alphabet drawn two pixels wide.</summary>
internal static class PixelFont
{
    public const int Advance = 7, LineHeight = 11;
    private static readonly byte[] Columns = Convert.FromHexString(
        "0000000000" + "00005F0000" + "0007000700" + "147F147F14" + "242A7F2A12" + "2313086462" + "3649562050" + "0008070300" +
        "001C224100" + "0041221C00" + "2A1C7F1C2A" + "08083E0808" + "0080703000" + "0808080808" + "0000606000" + "2010080402" +
        "3E5149453E" + "00427F4000" + "7249494946" + "2141494D33" + "1814127F10" + "2745454539" + "3C4A494931" + "4121110907" +
        "3649494936" + "464949291E" + "0000140000" + "0040340000" + "0008142241" + "1414141414" + "0041221408" + "0201590906" +
        "3E415D594E" + "7C1211127C" + "7F49494936" + "3E41414122" + "7F4141413E" + "7F49494941" + "7F09090901" + "3E41415173" +
        "7F0808087F" + "00417F4100" + "2040413F01" + "7F08142241" + "7F40404040" + "7F021C027F" + "7F0408107F" + "3E4141413E" +
        "7F09090906" + "3E4151215E" + "7F09192946" + "2649494932" + "03017F0103" + "3F4040403F" + "1F2040201F" + "3F4038403F" +
        "6314081463" + "0304780403" + "6159494D43" + "007F414141" + "0204081020" + "004141417F" + "0402010204" + "4040404040");

    public static void Draw(Graphics g, string text, int x, int y, Color color)
    {
        using var brush = new SolidBrush(color);
        foreach (char raw in text.ToUpperInvariant())
        {
            int glyph = raw is >= ' ' and <= '_' ? raw - ' ' : '?' - ' ';
            for (int c = 0; c < 5; c++)
                for (int r = 0; r < 8; r++)
                    if ((Columns[glyph * 5 + c] >> r & 1) != 0) g.FillRectangle(brush, x + c, y + r, 2, 1);
            x += Advance;
        }
    }

    public static int Width(string text) => text.Length * Advance - 1;

    public static List<string> Wrap(string text, int columns)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Split('\n'))
        {
            var line = "";
            foreach (var word in paragraph.Split(' '))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > columns) { lines.Add(line); line = ""; }
                line = line.Length == 0 ? word : line + " " + word;
            }
            lines.Add(line);
        }
        return lines;
    }
}
