// SPDX-License-Identifier: GPL-3.0-or-later
using System.Media;
namespace PadDock;

/// <summary>Original tunes for this app, synthesized on a console-style chip: two pulse voices, a triangle bass and noise drums.</summary>
internal sealed class Chiptune : IDisposable
{
    private const int Rate = 22050;
    private readonly SoundPlayer _player = new();
    private readonly Dictionary<string, byte[]> _songs = [];
    private string _current = "";
    public bool Muted { get; private set; }

    // One entry per bar: chord root and minor flag. Melody rows hold sixteen steps as semitones above A3; '.' holds, '-' rests.
    private sealed record Song(int Tempo, (int Root, bool Minor)[] Chords, string[] Melody, bool Busy);

    private static readonly Song Shop = new(138,
        [(-2, false), (3, false), (5, true), (1, false), (-2, false), (8, false), (3, false), (5, false)],
        ["10 . . 14 . . 17 . 15 . 14 . 10 . - .", "19 . . 15 . . 12 . 15 . 19 . 22 . - .", "20 . 17 . 12 . 17 . 20 . . 22 . 20 . .",
         "17 . . 13 . 17 . . 20 . 17 . 13 . - .", "22 . . 17 . . 14 . 17 . 22 . 26 . - .", "24 . . 20 . . 15 . 20 . 24 . 27 . . .",
         "27 . 24 . 22 . 19 . 22 . 19 . 15 . - .", "17 . 21 . 24 . 21 . 17 . 19 . 21 . - ."], false);

    private static readonly Song Work = new(160,
        [(0, true), (0, true), (-4, false), (-2, false), (5, true), (0, true), (7, false), (7, false)],
        ["12 . 12 15 . 12 19 . . 17 . 15 . 14 . .", "12 . 12 15 . 19 24 . . 22 . 19 . 17 . .", "20 . 20 15 . 12 20 . . 19 . 15 . 12 . .",
         "22 . 22 17 . 14 22 . . 20 . 17 . 14 . .", "17 . 20 . 24 . 29 . . 27 . 24 . 20 . .", "24 . . 19 . . 15 . 19 . 15 . 12 . - .",
         "23 . 19 . 14 . 19 . 23 . 26 . 23 . 19 .", "19 . 23 . 26 . 31 . . 29 . 26 . 23 . ."], true);

    private static readonly Song Win = new(150,
        [(3, false), (8, false), (10, false), (3, false)],
        ["15 . 19 . 22 . 27 . . . 22 . 27 . . .", "24 . 27 . 32 . . 27 . . 24 . 20 . . .",
         "22 . 26 . 29 . 34 . . . 29 . 26 . . .", "27 . . . 31 . . . 27 . . . - . - ."], false);

    public void Play(string name)
    {
        if (_current == name) return;
        _current = name;
        Restart();
    }

    public void ToggleMute() { Muted = !Muted; Restart(); }

    private void Restart()
    {
        try
        {
            _player.Stop();
            if (Muted || _current == "") return;
            _player.Stream = new MemoryStream(Wave(_current));
            _player.PlayLooping();
        }
        catch (InvalidOperationException) { } // no sound device
    }

    public byte[] Wave(string name)
    {
        if (_songs.TryGetValue(name, out var wave)) return wave;
        return _songs[name] = Render(name switch { "work" => Work, "win" => Win, _ => Shop });
    }

    private static byte[] Render(Song song)
    {
        int step = Rate * 60 / song.Tempo / 4, total = step * 16 * song.Chords.Length;
        var mix = new double[total];
        double leadPhase = 0, arpPhase = 0, bassPhase = 0;
        int noise = 1, lead = -99, leadAge = 0;
        double drum = 0;
        for (int n = 0; n < total; n++)
        {
            int tick = n / step, bar = tick / 16, beat = tick % 16, into = n % step;
            var (root, minor) = song.Chords[bar];
            if (into == 0)
            {
                var note = song.Melody[bar].Split(' ')[beat];
                if (note == "-") lead = -99; else if (note != ".") { lead = int.Parse(note); leadAge = 0; }
            }
            double seconds = (double)into / Rate, sample = 0;
            if (lead > -99)
            {
                double age = (double)leadAge++ / Rate, vibrato = age > 0.15 ? 0.12 * Math.Sin(age * 38) : 0;
                leadPhase = (leadPhase + Pitch(lead + vibrato) / Rate) % 1;
                sample += (leadPhase < 0.25 ? 1 : -1) * 0.20 * Math.Max(0.25, 1 - age * 2.2);
            }
            int[] chord = [0, minor ? 3 : 4, 7, 12];
            arpPhase = (arpPhase + Pitch(root + chord[(song.Busy ? tick : tick / 2) % 4] + 12) / Rate) % 1;
            sample += (arpPhase < 0.5 ? 1 : -1) * 0.075 * Math.Max(0, 1 - seconds * 7);
            int bass = root - 12 + (beat % 4 == 2 ? 12 : beat is 7 or 15 ? 7 : 0);
            bassPhase = (bassPhase + Pitch(bass) / Rate) % 1;
            if (song.Busy || beat % 2 == 0 || seconds < 0.03)
                sample += Math.Round((Math.Abs(bassPhase * 4 - 2) - 1) * 8) / 8 * 0.26;
            bool kick = beat is 0 or 6 or 8, snare = beat is 4 or 12, hat = beat % 2 == 0 || song.Busy;
            if (n % (snare ? 3 : 1) == 0) { int bit = (noise ^ noise >> 1) & 1; noise = noise >> 1 | bit << 14; drum = (noise & 1) * 2 - 1; }
            if (kick) sample += Math.Sin(2 * Math.PI * (55 * seconds + 6 * (1 - Math.Exp(-seconds * 40)))) * 0.30 * Math.Exp(-seconds * 22);
            if (snare) sample += drum * 0.16 * Math.Exp(-seconds * 24);
            else if (hat) sample += drum * 0.05 * Math.Exp(-seconds * 90);
            mix[n] = sample;
        }
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write("RIFF"u8); w.Write(36 + total * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(total * 2);
        foreach (var s in mix) w.Write((short)(Math.Clamp(s, -1, 1) * 22000));
        return stream.ToArray();
    }

    private static double Pitch(double semitones) => 220 * Math.Pow(2, semitones / 12);
    public void Dispose() => _player.Dispose();
}
