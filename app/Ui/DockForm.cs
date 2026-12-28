// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Pad8Lab.Core.Hid;
using Pad8Lab.Core.Protocol;
namespace PadDock;

internal sealed class DockForm : Form, IReporter
{
    private readonly Scene _scene = new();
    private readonly Chiptune _music = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 };
    private readonly string _home; private readonly bool _demo; private readonly FirmwareStore _store;
    private List<(string Label, Action Run)> _choices = [];
    private CancellationTokenSource? _cancel;
    private volatile bool _writing, _busy;
    private StreamWriter? _log;
    private double _shown;

    public DockForm(string home, bool demo, FirmwareStore store)
    {
        _home = home; _demo = demo; _store = store; _scene.Demo = demo;
        Text = "8Bitdo 2C Unlocker  -  press M for music on/off"; BackColor = Color.Black; DoubleBuffered = true; KeyPreview = true;
        ClientSize = new Size(Scene.Width * 3, Scene.Height * 3); MinimumSize = new Size(Scene.Width + 40, Scene.Height + 60);
        StartPosition = FormStartPosition.CenterScreen;
        using (var icon = typeof(DockForm).Assembly.GetManifestResourceStream("PadDock.ico")!) Icon = new Icon(icon);
        _timer.Tick += (_, _) => Step();
        Home(); _timer.Start();
    }

    // ---- Screens ----
    private void Home() => Show(Mood.Shop, "shop", "WELCOME TO THE DOCK!",
        "I'M RIVET. PLUG YOUR ULTIMATE 2C WIRELESS IN WITH A USB CABLE AND PICK A JOB.",
        ("MOD CONTROLLER FOR SWITCH 2", AskMod), ("PUT ORIGINAL FIRMWARE BACK", AskRestore), ("CHECK THE USB DONGLE", AskDongle), ("LEAVE THE DOCK", Close));

    private void AskMod() => Show(Mood.Shop, "shop", "ONE CLICK DOES IT ALL",
        "I UPDATE IT TO 1.09, SAVE A BACKUP, THEN ADD THE MOD. IT'S UNOFFICIAL, SO THERE IS SOME RISK. DON'T UNPLUG IT WHILE I WORK!",
        ("START THE JOB", () => Run(d => d.InstallMod() == ModResult.Installed
            ? ("ALL DONE!", "THE MOD IS IN AND CHECKED. UNPLUG, SET THE SWITCH TO BT, TAP HOME, THEN HOLD PAIR FOR 3 SECONDS.")
            : ("ALREADY MODDED!", "THIS CONTROLLER HAS THE LATEST MOD. I DIDN'T CHANGE A THING."))), ("NOT NOW", Home));

    private void AskRestore() => Show(Mood.Shop, "shop", "UNDO THE MOD?",
        "I'LL PUT 1.09 BACK FROM THIS CONTROLLER'S OWN BACKUP. YOU'LL NEED TO PAIR IT WITH YOUR SWITCH 2 AGAIN IF YOU MOD IT LATER.",
        ("RESTORE ORIGINAL", Restore), ("NOT NOW", Home));

    private void Restore() => Run(d => { d.RestoreOriginal(); return ("GOOD AS NEW!", "YOUR ORIGINAL 1.09 FIRMWARE IS BACK AND EVERY BYTE OF IT CHECKED OUT."); });

    private void AskDongle() => Show(Mood.Shop, "shop", "THE LITTLE USB DONGLE",
        "THE MOD DOESN'T NEED IT. TURN THE CONTROLLER OFF, PLUG IN ONLY THE DONGLE, AND I'LL CHECK ITS VERSION.",
        ("CHECK DONGLE", CheckDongle), ("GO BACK", Home));

    private void CheckDongle() => Run(d => d.CheckDongle() == DongleState.Current ? ("UP TO DATE!", "YOUR DONGLE ALREADY HAS VERSION 1.03.") : ("", ""), done =>
    {
        if (done.Title != "") { Finished(done); return; }
        DongleUpdate();
    });

    private void DongleUpdate(bool again = false)
    {
        if (_store.OfficialSoftware() is { } exe)
            Show(Mood.Shop, "shop", "AN UPDATE IS READY",
                "8BITDO'S OWN SOFTWARE IS THE SAFE WAY TO UPDATE A DONGLE. PICK THE ADAPTER THERE, NOT THE CONTROLLER.",
                ("OPEN 8BITDO SOFTWARE", () => { if (Open(exe)) UpdateOpened(); }), ("GO BACK", Home));
        else if (_store.OfficialZip() is { } zip)
            Show(Mood.Shop, "shop", again ? "STILL ZIPPED UP!" : "IT'S STILL ZIPPED",
                "I FOUND 8BITDO'S DOWNLOAD. RIGHT-CLICK IT, CHOOSE EXTRACT ALL, THEN COME BACK HERE.",
                ("SHOW ME THE ZIP", () => Open("explorer.exe", $"/select,\"{zip}\"")), ("DONE, LOOK AGAIN", () => DongleUpdate(true)), ("FIND IT MYSELF", PickSoftware), ("GO BACK", Home));
        else
            Show(Mood.Shop, "shop", again ? "I CAN'T SEE IT YET" : "YOU NEED 8BITDO'S APP",
                again ? "UNZIP IT IN DOWNLOADS OR ON YOUR DESKTOP AND TRY AGAIN, OR SHOW ME WHERE IT IS."
                    : "YOUR DONGLE HAS AN UPDATE. GET ULTIMATE SOFTWARE V2 FOR WINDOWS FROM 8BITDO, UNZIP IT, THEN COME BACK.",
                ("OPEN DOWNLOAD PAGE", () => Open(FirmwareStore.OfficialPage)), ("GOT IT, LOOK AGAIN", () => DongleUpdate(true)), ("FIND IT MYSELF", PickSoftware), ("GO BACK", Home));
    }

    private void UpdateOpened() => Show(Mood.Shop, "shop", "OVER TO 8BITDO",
        "UPDATE THE ADAPTER IN THEIR WINDOW. WHEN IT'S DONE, CLOSE IT AND I'LL CHECK THE DONGLE AGAIN.",
        ("CHECK DONGLE AGAIN", CheckDongle), ("BACK TO THE DOCK", Home));

    private void PickSoftware()
    {
        using var dialog = new OpenFileDialog { Title = "Find " + FirmwareStore.OfficialExe, Filter = "8BitDo Ultimate Software V2|" + FirmwareStore.OfficialExe };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (!FirmwareStore.IsOfficialExe(dialog.FileName)) { Trouble("THAT'S NOT THE ONE", "PICK THE FILE CALLED 8BITDO ULTIMATE SOFTWARE V2.EXE."); return; }
        try { _store.Remember(dialog.FileName); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trouble("I COULDN'T SAVE THAT", "CHECK THAT YOUR PADDOCK FOLDER CAN BE WRITTEN TO."); return; }
        DongleUpdate();
    }

    private void Finished((string Title, string Text) done) => Show(Mood.Done, "win", done.Title, done.Text, ("BACK TO THE DOCK", Home));

    private void Show(Mood mood, string song, string heading, string text, params (string, Action)[] choices)
    {
        _scene.Mood = mood; _scene.Heading = heading; _scene.Lines = PixelFont.Wrap(text, 32); _shown = 0;
        _choices = [.. choices]; _scene.Menu = _choices.Select(c => c.Item1).ToList(); _scene.Selected = 0;
        _music.Play(song);
    }

    // ---- Jobs ----
    private void Run(Func<Dock, (string Title, string Text)> job, Action<(string Title, string Text)>? then = null)
    {
        if (_busy) return;
        if (!_demo && Blocker() is { } reason) { Trouble("HOLD ON A SECOND", reason); return; }
        _busy = true; _cancel = new CancellationTokenSource();
        _scene.Mood = Mood.Working; _scene.Progress = 0; Stage(1, 1, "WARMING UP", false); _music.Play("work");
        var cancel = _cancel.Token;
        Task.Factory.StartNew(() =>
        {
            SetThreadExecutionState(0x80000003);
            try
            {
                Directory.CreateDirectory(Path.Combine(_home, "logs"));
                _log = new StreamWriter(Path.Combine(_home, "logs", $"{DateTime.Now:yyyyMMdd-HHmmss}.log")) { AutoFlush = true };
                (string, string) done;
                if (_demo) { Rehearse(cancel); done = then is not null ? ("", "") : ("DEMO COMPLETE!", "THAT WAS ONLY A REHEARSAL. NO CONTROLLER WAS TOUCHED."); }
                else done = job(new Dock(new UsbPort(), _home, this, _store.Controller109, cancel));
                Ui(() => { Idle(); (then ?? Finished)(done); });
            }
            catch (NeedBackupException) { Ui(() => { Idle(); PickBackup(); }); }
            catch (OperationCanceledException) { Ui(() => { Idle(); Show(Mood.Shop, "shop", "STOPPED", "I STOPPED BEFORE ADDING THE MOD. IF THE LIGHT IS OFF, UNPLUG THE CONTROLLER AND PLUG IT BACK IN.", ("BACK TO THE DOCK", Home)); }); }
            catch (Exception e)
            {
                try { _log?.WriteLine(e); } catch (IOException) { }
                var text = e is DockException ? e.Message
                    : e is ProtocolException or PermissionDeniedException or ObjectDisposedException ? "I LOST CONTACT WITH THE CONTROLLER. CHECK THE CABLE."
                    : e is IOException or UnauthorizedAccessException ? "A FILE COULDN'T BE SAVED OR READ. SEE THE LOG IN YOUR PADDOCK FOLDER."
                    : "SOMETHING WENT WRONG. SEE THE LOG IN YOUR PADDOCK FOLDER.";
                bool wrote = e is DockException { Danger: Danger.KeepConnected } || (_writing && e is not DockException);
                Ui(() => { Idle(); Trouble(wrote ? "DON'T UNPLUG IT YET!" : "JOB STOPPED", text, wrote); });
            }
            finally { SetThreadExecutionState(0x80000000); _log?.Dispose(); _log = null; }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    private void Idle() { _busy = false; _writing = false; _scene.Menu = []; }

    private void Trouble(string heading, string text, bool wrote = false)
    {
        if (wrote) Show(Mood.Trouble, "shop", heading, text, ("RESTORE ORIGINAL", Restore), ("BACK TO THE DOCK", Home));
        else Show(Mood.Trouble, "shop", heading, text, ("BACK TO THE DOCK", Home));
    }

    private void PickBackup() => Show(Mood.Trouble, "shop", "WHERE'S THE BACKUP?",
        "I HAVE NO BACKUP FOR THIS CONTROLLER. IF YOU SAVED ONE EARLIER, SHOW ME THE FILE.",
        ("FIND BACKUP FILE", () =>
        {
            using var dialog = new OpenFileDialog { Title = "Choose this controller's original backup", Filter = "Controller backup (*.bin)|*.bin" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try { new BackupVault(_home).Import(dialog.FileName); AskRestore(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trouble("THAT WON'T FIT", e is DockException ? e.Message : "I COULDN'T READ THAT FILE."); }
        }), ("GO BACK", Home));

    // Other programs that talk to the controller could collide with a write.
    private static string? Blocker()
    {
        foreach (var process in Process.GetProcesses())
            using (process)
            {
                if (process.Id == Environment.ProcessId) continue; // our own name starts with 8Bitdo too
                var name = process.ProcessName;
                if (name.StartsWith("8BitDo", StringComparison.OrdinalIgnoreCase)) return "PLEASE CLOSE 8BITDO'S SOFTWARE FIRST. IT CAN GET IN MY WAY.";
                if (name.Equals("steam", StringComparison.OrdinalIgnoreCase)) return "PLEASE EXIT STEAM FIRST. IT CAN GET IN MY WAY.";
                if (name.StartsWith("GameSir", StringComparison.OrdinalIgnoreCase)) return "PLEASE CLOSE GAMESIR CONNECT FIRST. IT CAN GET IN MY WAY.";
            }
        return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline ? "YOUR LAPTOP IS ON BATTERY. PLUG IT IN BEFORE WE START." : null;
    }

    private void Rehearse(CancellationToken cancel)
    {
        string[] titles = ["CHECKING CONTROLLER", "UPDATING TO 1.09", "BACKING UP ORIGINAL", "INSTALLING MOD", "FINAL CHECK"];
        for (int i = 0; i < titles.Length; i++)
        {
            Stage(i + 1, titles.Length, titles[i], false);
            for (int p = 0; p <= 60; p++) { cancel.ThrowIfCancellationRequested(); Progress(p / 60.0); Thread.Sleep(35); }
        }
    }

    // ---- IReporter, called from the worker ----
    public void Stage(int number, int count, string title, bool writing)
    {
        _writing = writing; Log($"[{number}/{count}] {title}{(writing ? " (writing)" : "")}");
        Ui(() =>
        {
            _scene.Stage = $"STAGE {number}-{count}"; _scene.Progress = 0; _scene.Heading = title;
            _scene.Lines = PixelFont.Wrap(writing ? "WRITING NOW. DON'T UNPLUG IT, DON'T TOUCH IT, AND KEEP THE PC ON!" : "KEEP IT PLUGGED IN. THE WHOLE JOB TAKES A FEW MINUTES. PRESS ESC TO CANCEL.", 32);
            _shown = 0; _choices = []; _scene.Menu = []; // Esc cancels, until writing starts
        });
    }
    void IReporter.Progress(double fraction) => Progress(fraction);
    private void Progress(double fraction) => _scene.Progress = fraction;
    public void AskForRecovery(bool needed)
    {
        if (needed) Ui(() => { _scene.Heading = "I NEED A HAND"; _scene.Lines = PixelFont.Wrap("UNPLUG IT. HOLD LB + RB, PLUG IT BACK IN WHILE HOLDING THEM, THEN LET GO. THE LIGHT MAY STAY OFF.", 32); _shown = 0; });
        else Ui(() => { _scene.Heading = "GOT IT!"; _scene.Lines = ["THANKS. KEEP IT PLUGGED IN NOW."]; _shown = 0; });
    }
    public void Log(string line) => _log?.WriteLine($"{DateTime.Now:HH:mm:ss} {line}");
    private void Ui(Action action) { if (IsHandleCreated) BeginInvoke(action); else action(); }

    // ---- Window ----
    private void Step()
    {
        int total = _scene.Lines.Sum(l => l.Length);
        _shown = Math.Min(total, _shown + 0.9);
        _scene.Visible = (int)_shown; _scene.Talking = _shown < total; _scene.Muted = _music.Muted; _scene.Frame++;
        _scene.Draw(); Invalidate();
    }

    private Rectangle Screen()
    {
        double scale = Math.Min((double)ClientSize.Width / Scene.Width, (double)ClientSize.Height / Scene.Height);
        if (scale >= 1) scale = Math.Floor(scale);
        int w = (int)(Scene.Width * scale), h = (int)(Scene.Height * scale);
        return new Rectangle((ClientSize.Width - w) / 2, (ClientSize.Height - h) / 2, w, h);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor; e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
        e.Graphics.DrawImage(_scene.Canvas, Screen());
    }

    private int Row(Point p)
    {
        var s = Screen(); if (s.Width == 0 || !s.Contains(p)) return -1;
        var q = new Point((p.X - s.X) * Scene.Width / s.Width, (p.Y - s.Y) * Scene.Height / s.Height);
        return Enumerable.Range(0, _scene.Menu.Count).FirstOrDefault(i => _scene.MenuRow(i).Contains(q), -1);
    }
    private Point _mouse;
    // Windows repeats this event for a resting mouse; ignoring that keeps the arrow keys in charge.
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Location == _mouse) return; _mouse = e.Location; int row = Row(e.Location); if (row >= 0) _scene.Selected = row; Cursor = row >= 0 ? Cursors.Hand : Cursors.Default; }
    protected override void OnMouseClick(MouseEventArgs e) { int row = Row(e.Location); if (row >= 0) Choose(row); }
    private void Choose(int row) { if (row < _scene.Menu.Count) _choices[row].Run(); }

    protected override bool IsInputKey(Keys keyData) => true; // arrows and Enter come to us, not to dialog navigation

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int n = _scene.Menu.Count;
        switch (e.KeyCode)
        {
            case Keys.Up when n > 0: _scene.Selected = (_scene.Selected + n - 1) % n; break;
            case Keys.Down when n > 0: _scene.Selected = (_scene.Selected + 1) % n; break;
            case Keys.Enter or Keys.Z or Keys.Space when n > 0: Choose(_scene.Selected); break;
            case Keys.Escape or Keys.X: if (_busy) { if (!_writing) _cancel?.Cancel(); } else if (n > 1 && _scene.Mood != Mood.Done && _choices[^1].Label != "LEAVE THE DOCK") Choose(n - 1); break;
            case Keys.M: _music.ToggleMute(); break;
            default: return;
        }
        e.Handled = e.SuppressKeyPress = true;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_busy && _writing) { e.Cancel = true; return; } // never abandon a write
        _cancel?.Cancel();
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing) { if (disposing) { _timer.Dispose(); _music.Dispose(); _scene.Dispose(); } base.Dispose(disposing); }

    private bool Open(string target, string arguments = "")
    {
        try
        {
            Process.Start(new ProcessStartInfo(target, arguments) { UseShellExecute = true, WorkingDirectory = File.Exists(target) ? Path.GetDirectoryName(target)! : "" })?.Dispose();
            return true;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException)
        {
            Trouble("WINDOWS WOULDN'T OPEN IT", target == FirmwareStore.OfficialPage ? "GO TO APP.8BITDO.COM IN YOUR BROWSER AND GET ULTIMATE SOFTWARE V2." : "TRY OPENING IT YOURSELF FROM ITS FOLDER.");
            return false;
        }
    }
    [DllImport("kernel32.dll")] private static extern uint SetThreadExecutionState(uint flags);
}
