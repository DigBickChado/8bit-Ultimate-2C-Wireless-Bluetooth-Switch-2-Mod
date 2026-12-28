// SPDX-License-Identifier: GPL-3.0-or-later
// Usage: PadDockTests <verified stock backup> <8BitDo 1.09 .dat> [captured vendor stream]. No USB device is opened.
using System.Buffers.Binary;
using Pad8Lab.Core.Hid;
using Pad8Lab.Core.Protocol;
using PadDock;

var original = File.ReadAllBytes(args[0]);
var payload = File.ReadAllBytes(args[1])[28..];
FlashImage.CheckBackup(original);
int passed = 0;
var root = Directory.CreateTempSubdirectory("paddock-tests-").FullName;
void Check(bool ok, string what) { if (!ok) throw new Exception("FAILED: " + what); passed++; }
T Throws<T>(Action a, string what) where T : Exception { try { a(); } catch (T e) { passed++; return e; } throw new Exception("FAILED, no refusal: " + what); }
string Home() => Directory.CreateDirectory(Path.Combine(root, Guid.NewGuid().ToString("N"))).FullName;
Dock Make(FakePad pad, string home, Quiet? ui = null, CancellationToken cancel = default) => new(pad, home, ui ?? new Quiet(), () => payload, cancel);
byte[] Old() { var f = (byte[])original.Clone(); f[0x9000] ^= 0x55; f[0x43000] ^= 0x55; return f; }
var target = FlashImage.Full(original);
bool Modded(FakePad p) => p.Flash.AsSpan(FlashImage.Base, target.Length).SequenceEqual(target);

try
{
    if (args.Length > 2)
    {
        var captured = File.ReadAllLines(args[2]).Where(l => l.Length > 0).Select(Convert.FromHexString).ToArray();
        var built = VendorUpdate.Build(payload);
        Check(captured.Length == built.Count && captured.Zip(built).All(p => p.First.AsSpan().SequenceEqual(p.Second)), "stream equals 8BitDo's captured update");
        Console.WriteLine($"Vendor stream: {built.Count} of {captured.Length} reports identical");
    }
    // One click from 1.06: update, backup, mod, then all the way back.
    var home = Home(); var pad = new FakePad(Old(), 106);
    Check(Make(pad, home).InstallMod() == ModResult.Installed && Modded(pad), "1.06 to mod");
    Check(pad.Flash.AsSpan(0, 0x6000).SequenceEqual(original.AsSpan(0, 0x6000)) && pad.Flash.AsSpan(0x3f000).SequenceEqual(original.AsSpan(0x3f000)), "protected areas untouched");
    int writes = pad.Writes;
    Check(Make(pad, home).InstallMod() == ModResult.AlreadyInstalled && pad.Writes == writes, "second click writes nothing");
    pad.Flash[FlashImage.BondBase] = 0;
    Make(pad, home).RestoreOriginal();
    Check(pad.Flash.AsSpan().SequenceEqual(original), "restore is byte exact");
    Check(Make(pad, home).InstallMod() == ModResult.Installed && Modded(pad), "mod again after restore");

    // Automatic recovery entry fails, so the owner does it by hand.
    var ui = new Quiet(); pad = new FakePad((byte[])original.Clone(), 109) { IgnoreRecoveryCommand = true };
    ui.OnAsk = () => pad.Mode = 1;
    Check(Make(pad, Home(), ui).InstallMod() == ModResult.Installed && ui.Asked, "manual LB+RB path");

    // Lose USB at many points of the official update: before finalize the old firmware must still run.
    foreach (int cut in new[] { 1, 9, 200, 900, 1690 })
    {
        home = Home(); pad = new FakePad(Old(), 106) { DieAfterVendorReports = cut };
        var before = pad.Flash.AsSpan(0, 0x40000).ToArray();
        var e = Throws<DockException>(() => Make(pad, home).InstallMod(), "vendor cut " + cut);
        Check(e.Danger == Danger.OldFirmwareStillActive && pad.Flash.AsSpan(0, 0x40000).SequenceEqual(before) && pad.Version == 106, "old firmware kept, cut " + cut);
        pad.DieAfterVendorReports = int.MaxValue;
        Check(Make(pad, home).InstallMod() == ModResult.Installed && Modded(pad), "retry after cut " + cut);
    }
    // No answer to the finalize command itself: the result is unknown, so it must not claim the old firmware is active.
    home = Home(); pad = new FakePad(Old(), 106) { DieAfterVendorReports = 1700 };
    Check(Throws<DockException>(() => Make(pad, home).InstallMod(), "finalize cut").Danger == Danger.KeepConnected, "finalize is treated as unknown");
    pad.DieAfterVendorReports = int.MaxValue; Check(Make(pad, home).InstallMod() == ModResult.Installed, "retry after finalize cut");
    // Lose USB while the mod is written: both ways out must work.
    pad = new FakePad((byte[])original.Clone(), 109); Make(pad, Home()).InstallMod(); int last = pad.Writes;
    foreach (int cut in new[] { 1, 2, 300, 700, last - 1, last })
        foreach (bool restore in new[] { true, false })
        {
            home = Home(); pad = new FakePad((byte[])original.Clone(), 109) { DieAfterBootWrites = cut };
            var e = Throws<DockException>(() => Make(pad, home).InstallMod(), "mod cut " + cut);
            Check(e.Danger == Danger.KeepConnected, "says keep connected");
            pad.DieAfterBootWrites = int.MaxValue;
            if (restore) { Make(pad, home).RestoreOriginal(); Check(pad.Flash.AsSpan().SequenceEqual(original), "restore after cut " + cut); }
        }
    // Refusals that must not write.
    void Refuses(FakePad p, string what, string? h = null) { Throws<IOException>(() => Make(p, h ?? Home()).InstallMod(), what); Check(p.Writes == 0 && p.VendorReports == 0, what + " wrote nothing"); }
    Refuses(new FakePad((byte[])original.Clone(), 109) { Model = 0x301a }, "wrong model");
    Refuses(new FakePad((byte[])original.Clone(), 110), "newer firmware");
    Refuses(new FakePad((byte[])original.Clone(), 109) { Mode = 2 }, "no device");
    var dongleLike = (byte[])original.Clone(); dongleLike.AsSpan(0x10000, 16).Fill(255); Refuses(new FakePad(dongleLike, 109), "dongle posing as controller");
    var strange = (byte[])original.Clone(); strange[0x6100] ^= 1; Refuses(new FakePad(strange, 109), "unknown firmware");
    var banks = (byte[])original.Clone(); banks[0x41000] ^= 1; Refuses(new FakePad(banks, 109), "banks differ");
    var pending = (byte[])original.Clone(); pending[0x3f018] = 1; Refuses(new FakePad(pending, 109), "pending update");
    Refuses(new FakePad((byte[])original.Clone(), 109) { NoisyRead = 0x50000 }, "unstable reads");
    // Another unit's backup must never be used.
    home = Home(); var other = (byte[])original.Clone(); other[0x76000] ^= 1;
    new BackupVault(home).Save(other, "original"); pad = new FakePad((byte[])original.Clone(), 109) { Mode = 1 };
    Throws<NeedBackupException>(() => Make(pad, home).RestoreOriginal(), "other unit's backup"); Check(pad.Writes == 0, "other unit wrote nothing");
    var file = Path.Combine(home, "import.bin"); File.WriteAllBytes(file, original); new BackupVault(home).Import(file);
    Make(pad, home).RestoreOriginal(); Check(pad.Flash.AsSpan().SequenceEqual(original), "imported backup restores");
    File.WriteAllBytes(file, new byte[FlashImage.Size]); Throws<DockException>(() => new BackupVault(home).Import(file), "bad import");
    // Cancel is honoured up to the first erase.
    var stop = new CancellationTokenSource(); ui = new Quiet { OnStage = (n, _) => { if (n == 4) stop.Cancel(); } };
    pad = new FakePad((byte[])original.Clone(), 109);
    Throws<OperationCanceledException>(() => Make(pad, Home(), ui, stop.Token).InstallMod(), "cancel"); Check(pad.Writes == 0, "cancel wrote nothing");
    Throws<DockException>(() => VendorUpdate.Build(new byte[0x12400]), "tampered 1.09 file");
    // Finding 8BitDo's software: nothing there, still zipped, unpacked, and picked by hand.
    var pc = Home(); var downloads = Path.Combine(pc, "Downloads"); Directory.CreateDirectory(downloads);
    var finder = new FirmwareStore(Path.Combine(pc, "PadDock"), [downloads, Path.Combine(pc, "missing-folder")]);
    Check(finder.OfficialSoftware() is null && finder.OfficialZip() is null, "clean PC finds nothing");
    File.WriteAllText(Path.Combine(downloads, "8BitDo_Ultimate_Software_V2_Windows_V1.40.zip"), "");
    Check(finder.OfficialSoftware() is null && finder.OfficialZip() is not null, "zip is recognised");
    var unpacked = Path.Combine(downloads, "a", "b"); Directory.CreateDirectory(unpacked);
    File.WriteAllText(Path.Combine(unpacked, FirmwareStore.OfficialExe), "");
    Check(finder.OfficialSoftware() == Path.Combine(unpacked, FirmwareStore.OfficialExe), "unpacked copy is found");
    var elsewhere = Path.Combine(pc, "Tools"); Directory.CreateDirectory(elsewhere); var picked = Path.Combine(elsewhere, FirmwareStore.OfficialExe);
    File.WriteAllText(picked, ""); finder.Remember(picked);
    Check(finder.OfficialSoftware() == picked, "picked copy is remembered");
    File.Delete(picked); Check(finder.OfficialSoftware() == Path.Combine(unpacked, FirmwareStore.OfficialExe), "deleted pick is ignored");
    Check(!FirmwareStore.IsOfficialExe(Path.Combine(downloads, "other.exe")), "other programs are refused");
    if (args.Contains("--online"))
        Check(FlashImage.Hash(new FirmwareStore(Home(), []).Controller109()) == FirmwareStore.ControllerPayloadHash, "1.09 downloads without 8BitDo's software");
    Console.WriteLine($"PASS: {passed} checks. No real device accessed.");
    return 0;
}
finally { Directory.Delete(root, true); }

internal sealed class Quiet : IReporter
{
    public bool Asked; public Action? OnAsk; public Action<int, bool>? OnStage;
    public void Stage(int number, int count, string title, bool writing) => OnStage?.Invoke(number, writing);
    public void Progress(double fraction) { if (fraction is < 0 or > 1.0001) throw new Exception("progress out of range"); }
    public void AskForRecovery(bool needed) { if (needed) { Asked = true; OnAsk?.Invoke(); } }
    public void Log(string line) { }
}

/// <summary>A controller made of memory: normal mode with a staging bank, recovery mode with NOR flash rules.</summary>
internal sealed class FakePad(byte[] flash, int version) : IPort
{
    public byte[] Flash = flash; public int Version = version, Model = 0x301b, Mode, Writes, VendorReports, NoisyRead = -1;
    public int DieAfterVendorReports = int.MaxValue, DieAfterBootWrites = int.MaxValue; public bool IgnoreRecoveryCommand;
    private bool _staged; private int _noise;
    public IReadOnlyList<DeviceInfo> List() => Mode switch
    {
        0 => [new(0x2dc8, 0x310a, 0xff7a, "usb", "fake", "vid_2dc8&pid_310a&mi_02", 0x114)],
        1 => [new(0x2dc8, 0x3208, 0, "usb", "fake", "vid_2dc8&pid_3208", 1)],
        _ => []
    };
    public void Sleep(int milliseconds) { }
    public IChannel Open(DeviceInfo device, int reportId) => new Channel(this, reportId == 0);
    private sealed class Channel(FakePad p, bool boot) : IChannel
    {
        public void Dispose() { }
        public byte[]? Xfer(byte[] q, double timeoutSeconds = 0.5, Func<byte[], bool>? accept = null)
        {
            if (q.Length < 64) Array.Resize(ref q, 64); // the USB transport pads short reports too
            if (p.Mode != (boot ? 1 : 0)) throw new ObjectDisposedException("channel");
            var r = boot ? p.Boot(q) : p.Normal(q);
            return r is null || (accept is not null && !accept(r)) ? null : r;
        }
    }
    private byte[]? Normal(byte[] q)
    {
        int a = BinaryPrimitives.ReadInt32LittleEndian(q.AsSpan(14)), n = BinaryPrimitives.ReadUInt16LittleEndian(q.AsSpan(6));
        var r = new byte[64]; r[0] = 2; r[1] = 5; r[4] = q[2]; q.AsSpan(6, 12).CopyTo(r.AsSpan(6));
        if (q[2] is 0xC3 or 0x04 or 0x03 or 0xC4 && ++VendorReports > DieAfterVendorReports) return null;
        switch (q[2])
        {
            case 0x00 when q[3] == 0x51: if (!IgnoreRecoveryCommand) Mode = 1; return null;
            case 0x00: r[1] = 0x22; r[2] = (byte)Version; r[6] = (byte)Model; r[7] = (byte)(Model >> 8); return r;
            case 0xC1: return r;
            case 0x05: Flash.AsSpan(a, n).CopyTo(r.AsSpan(18)); if (NoisyRead >= a && NoisyRead < a + n) r[18] ^= (byte)++_noise; return r;
            case 0xC3: return r;
            case 0x04: Flash.AsSpan(0x40000 + a, 0x1000).Fill(255); return r;
            case 0x03:
                if (BootProtocol.Crc16(q.AsSpan(18, n)) != BinaryPrimitives.ReadUInt16LittleEndian(q.AsSpan(8))) { r[2] = 1; return r; }
                for (int i = 0; i < n; i++) Flash[0x40000 + a + i] &= q[18 + i];
                return r;
            case 0xC4: _staged = true; return r;
            case 0x07: if (_staged) { Flash.AsSpan(0x40000, 0x12400).CopyTo(Flash.AsSpan(0x6000)); Version = 109; _staged = false; } return null;
            default: throw new Exception("unexpected normal-mode command");
        }
    }
    private byte[]? Boot(byte[] q)
    {
        int a = BinaryPrimitives.ReadInt32LittleEndian(q.AsSpan(13)), n = BinaryPrimitives.ReadUInt16LittleEndian(q.AsSpan(5)), size = BinaryPrimitives.ReadInt32LittleEndian(q.AsSpan(9));
        var r = new byte[64]; r[1] = 5; r[4] = q[1]; q.AsSpan(13, 4).CopyTo(r.AsSpan(14));
        if (q[1] is 3 or 4 && ++Writes >= DieAfterBootWrites) return null;
        switch (q[1])
        {
            case 8: r[6] = 2; r[18] = (byte)Model; r[19] = (byte)(Model >> 8); return r;
            case 5: Flash.AsSpan(a, n).CopyTo(r.AsSpan(18)); return r;
            case 4: Guard(a, size); Flash.AsSpan(a, size).Fill(255); return r;
            case 3: Guard(a, n); for (int i = 0; i < n; i++) Flash[a + i] &= q[17 + i]; return r;
            case 7: Mode = 0; return null;
            default: throw new Exception("unexpected recovery command");
        }
    }
    private static void Guard(int a, int n)
    {
        if (!((a >= 0x6000 && a + n <= FlashImage.End) || (a >= FlashImage.BondBase && a + n <= FlashImage.BondEnd))) throw new Exception("protected area written");
    }
}
