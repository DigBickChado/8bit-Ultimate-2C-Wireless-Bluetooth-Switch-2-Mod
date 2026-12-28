// SPDX-License-Identifier: GPL-3.0-or-later
using PadDock;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args is ["--preview", var folder]) { Preview(folder); return; }
        using var single = new Mutex(true, @"Local\PadDock.SingleInstance", out bool first);
        if (!first) return;
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        // Backups hold pairing keys, so they stay in the user folder itself, which cloud tools do not sync by default.
        var home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "PadDock");
        bool demo = args.Contains("--demo");
        // "--demo --no-software" rehearses a PC without 8BitDo's software; "--demo --look-in <folder>" searches only there.
        int look = Array.IndexOf(args, "--look-in");
        string[]? places = !demo ? null : args.Contains("--no-software") ? [] : look >= 0 && look + 1 < args.Length ? [args[look + 1]] : null;
        if (demo) home = Path.Combine(home, "demo");
        Application.Run(new DockForm(home, demo, new FirmwareStore(home, places)));
    }

    // Renders sample screens and tunes to files, without a window or any USB access.
    private static void Preview(string folder)
    {
        Directory.CreateDirectory(folder);
        using var scene = new Scene(); using var music = new Chiptune();
        void Shot(string name, Mood mood, string heading, string text, string[] menu, int frame, double progress = 0)
        {
            scene.Mood = mood; scene.Heading = heading; scene.Lines = PixelFont.Wrap(text, 32); scene.Menu = [.. menu]; scene.Frame = frame; scene.Progress = progress; scene.Stage = "STAGE 4-5";
            scene.Draw();
            using var big = new Bitmap(768, 720); using var g = Graphics.FromImage(big);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            g.DrawImage(scene.Canvas, 0, 0, 768, 720); big.Save(Path.Combine(folder, name + ".png"));
        }
        Shot("shop", Mood.Shop, "WELCOME TO THE DOCK!", "I'M RIVET. PLUG YOUR ULTIMATE 2C WIRELESS IN WITH A USB CABLE AND PICK A JOB.", ["MOD CONTROLLER FOR SWITCH 2", "PUT ORIGINAL FIRMWARE BACK", "CHECK THE USB DONGLE", "LEAVE THE DOCK"], 50);
        Shot("confirm", Mood.Shop, "ONE CLICK DOES IT ALL", "I UPDATE IT TO 1.09, SAVE A BACKUP, THEN ADD THE MOD. IT'S UNOFFICIAL, SO THERE IS SOME RISK. DON'T UNPLUG IT WHILE I WORK!", ["START THE JOB", "NOT NOW"], 90);
        Shot("working", Mood.Working, "INSTALLING MOD", "WRITING NOW. DON'T UNPLUG IT, DON'T TOUCH IT, AND KEEP THE PC ON!", [], 230, 0.62);
        Shot("done", Mood.Done, "ALL DONE!", "THE MOD IS IN AND CHECKED. UNPLUG, SET THE SWITCH TO BT, TAP HOME, THEN HOLD PAIR FOR 3 SECONDS.", ["BACK TO THE DOCK"], 60);
        Shot("trouble", Mood.Trouble, "DON'T UNPLUG IT YET!", "WRITING STOPPED PARTWAY. LEAVE IT PLUGGED IN AND CHOOSE RESTORE.", ["RESTORE ORIGINAL", "BACK TO THE DOCK"], 60);
        foreach (var song in new[] { "shop", "work", "win" }) File.WriteAllBytes(Path.Combine(folder, song + ".wav"), music.Wave(song));
    }
}
