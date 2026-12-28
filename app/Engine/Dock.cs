// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;
using Pad8Lab.Core.Hid;
using Pad8Lab.Core.Protocol;
namespace PadDock;

internal interface IReporter
{
    void Stage(int number, int count, string title, bool writing);
    void Progress(double fraction);
    /// <summary>The controller did not enter recovery mode by itself; null clears the request.</summary>
    void AskForRecovery(bool needed);
    void Log(string line);
}

internal enum ModResult { Installed, AlreadyInstalled }
internal enum DongleState { Current, NeedsUpdate }

/// <summary>Update, back up, mod and restore. All writes to the mod's area go through the project's reviewed FlashWriter.</summary>
internal sealed class Dock(IPort port, string home, IReporter ui, Func<byte[]> firmware109, CancellationToken cancel = default)
{
    private const ushort Vendor = 0x2dc8;
    public BackupVault Vault { get; } = new(home);

    public ModResult InstallMod()
    {
        ui.Stage(1, 5, "CHECKING CONTROLLER", false);
        if (Boot() is not null) return InstallFromRecovery();
        byte[] original;
        using (var pad = OpenPad(out int version))
        {
            if (version > 109) throw new DockException($"FIRMWARE {version / 100}.{version % 100:D2} IS NEWER THAN THE MOD SUPPORTS.");
            if (version == 109 && ReadApplication(pad) is { } hash && hash == FlashImage.TargetHash) return ModResult.AlreadyInstalled;
            if (version < 109)
            {
                var payload = firmware109();
                ui.Stage(2, 5, "SAVING A SNAPSHOT", false);
                Vault.Save(Dump(pad, 1), $"before-update-{version}");
                ui.Stage(2, 5, "UPDATING TO 1.09", true);
                ui.Log($"Official update {version} -> 109");
                VendorUpdate.Send(pad, payload, ui.Progress);
            }
        }
        // Always reopen: an updated controller has restarted, and this also confirms the version it came back with.
        using (var pad = WaitForPad())
        {
            ui.Stage(3, 5, "BACKING UP ORIGINAL", false);
            if (ReadApplication(pad) == FirmwareStore.ControllerPayloadHash + "+") original = Dump(pad, 2);
            else original = Vault.FindOriginal(Tag(pad)) ?? throw new DockException("THIS CONTROLLER HAS UNKNOWN FIRMWARE. RESTORE IT FIRST.");
        }
        CheckOriginal(original);
        ui.Log("Backup " + FlashImage.Hash(original) + " saved to " + Vault.Save(original, "original"));
        ui.Stage(4, 5, "INSTALLING MOD", false);
        Write(original, restoring: false);
        ui.Stage(5, 5, "FINAL CHECK", false);
        Confirm(FlashImage.TargetHash);
        return ModResult.Installed;
    }

    // Resume after an interruption: only with this unit's own verified backup.
    private ModResult InstallFromRecovery()
    {
        var original = OriginalInRecovery();
        ui.Stage(4, 5, "INSTALLING MOD", false);
        Write(original, restoring: false);
        ui.Stage(5, 5, "FINAL CHECK", false);
        Confirm(FlashImage.TargetHash);
        return ModResult.Installed;
    }

    public void RestoreOriginal()
    {
        ui.Stage(1, 3, "FINDING YOUR BACKUP", false);
        byte[] original;
        if (Boot() is not null) original = OriginalInRecovery();
        else using (var pad = OpenPad(out _)) original = Vault.FindOriginal(Tag(pad)) ?? throw new NeedBackupException();
        ui.Stage(2, 3, "RESTORING ORIGINAL", false);
        Write(original, restoring: true);
        ui.Stage(3, 3, "FINAL CHECK", false);
        Confirm(FlashImage.Hash(original.AsSpan(FlashImage.Base, FlashImage.End - FlashImage.Base)));
    }

    /// <summary>Read-only. Dongle updates are left to 8BitDo's own software.</summary>
    public DongleState CheckDongle()
    {
        ui.Stage(1, 1, "CHECKING DONGLE", false);
        var found = port.List().Where(d => d.Vendor == Vendor && d.Product == 0x301c && d.UsagePage == 0xffa0).ToArray();
        if (found.Length != 1)
            throw new DockException("PLUG IN ONLY THE DONGLE, AND TURN THE CONTROLLER OFF.");
        using var dongle = port.Open(found[0], 0x81);
        var application = ReadApp(dongle, 0x6000, 0xA000, 0, 1);
        return FlashImage.Hash(application) == FirmwareStore.DonglePayloadHash ? DongleState.Current : DongleState.NeedsUpdate;
    }

    private void Write(byte[] original, bool restoring)
    {
        var boot = Boot() ?? EnterRecovery();
        cancel.ThrowIfCancellationRequested();
        bool saved = false;
        int size = FlashImage.End - FlashImage.Base;
        double expected = 2.0 * FlashImage.Size / BootProtocol.Chunk + 2.0 * size / BootProtocol.Chunk, done = 0;
        var target = restoring ? original[FlashImage.Base..FlashImage.End] : FlashImage.Full(original);
        try
        {
            using var channel = new CountingChannel(port.Open(boot, 0), () => ui.Progress(Math.Min(1, ++done / expected)));
            FlashWriter.Write(channel, original, target, restoring, ui.Log, live =>
            {
                cancel.ThrowIfCancellationRequested(); // last chance to stop before the first erase
                Vault.Save(live, restoring ? "before-restore" : "before-mod");
                ui.Stage(restoring ? 2 : 4, restoring ? 3 : 5, restoring ? "RESTORING ORIGINAL" : "INSTALLING MOD", true);
                saved = true;
            });
            channel.Xfer(BootProtocol.Request(7), 0.5);
        }
        catch (Exception e) when (e is IOException or ProtocolException or ObjectDisposedException)
        {
            ui.Log("STOPPED: " + e.Message);
            throw saved
                ? new DockException("WRITING STOPPED PARTWAY. LEAVE IT PLUGGED IN AND CHOOSE RESTORE.", Danger.KeepConnected)
                : new DockException("STOPPED BEFORE WRITING: " + e.Message.ToUpperInvariant());
        }
    }

    private void Confirm(string applicationHash)
    {
        using var pad = WaitForPad();
        var live = FlashImage.Hash(ReadApp(pad, FlashImage.Base, FlashImage.End - FlashImage.Base, 0, 1));
        if (live != applicationHash) throw new DockException("THE FINAL CHECK DID NOT MATCH. CHOOSE RESTORE.", Danger.KeepConnected);
        ui.Log("Final check matched " + live);
    }

    private static void CheckOriginal(byte[] flash)
    {
        try { FlashImage.CheckBackup(flash); }
        catch (IOException) { throw new DockException("THIS CONTROLLER IS NOT CLEAN STOCK 1.09, SO IT WAS LEFT ALONE."); }
    }

    // "<hash>+" marks the stock application followed by erased space, the only state a first backup may be taken from.
    private string ReadApplication(IChannel pad)
    {
        var app = ReadApp(pad, FlashImage.Base, FlashImage.End - FlashImage.Base, 0, 1);
        int stock = FlashImage.StockEnd - FlashImage.Base;
        return app.AsSpan(stock).IndexOfAnyExcept((byte)255) < 0 ? FlashImage.Hash(app.AsSpan(0, stock)) + "+" : FlashImage.Hash(app);
    }

    private byte[] Dump(IChannel pad, int passes)
    {
        var first = ReadApp(pad, 0, FlashImage.Size, 0, passes);
        for (int pass = 1; pass < passes; pass++)
            if (!ReadApp(pad, 0, FlashImage.Size, pass, passes).AsSpan().SequenceEqual(first))
                throw new DockException("TWO BACKUP READS DID NOT MATCH. TRY ANOTHER CABLE OR PORT.");
        return first;
    }

    private byte[] ReadApp(IChannel pad, int address, int count, int pass, int passes)
    {
        var data = new byte[count];
        for (int o = 0; o < count; o += BootProtocol.Chunk)
        {
            cancel.ThrowIfCancellationRequested();
            var part = AppProtocol.Read(pad, address + o, Math.Min(BootProtocol.Chunk, count - o))
                ?? throw new DockException("LOST CONTACT WHILE READING. TRY ANOTHER CABLE OR PORT.");
            part.CopyTo(data, o);
            ui.Progress((pass + (double)(o + part.Length) / count) / passes);
        }
        return data;
    }

    private string Tag(IChannel pad) => BackupVault.UnitTag(BackupVault.ReadFactory((a, n) => ReadApp(pad, a, n, 0, 1)));

    private byte[] OriginalInRecovery()
    {
        using var channel = port.Open(Boot()!, 0);
        if (BootProtocol.Identify(channel) != BootProtocol.ControllerId) throw new DockException("THE DEVICE IN RECOVERY MODE IS NOT THIS CONTROLLER MODEL.");
        var tag = BackupVault.UnitTag(BackupVault.ReadFactory((a, n) => BootProtocol.Read(channel, a, n)));
        return Vault.FindOriginal(tag) ?? throw new NeedBackupException();
    }

    private DeviceInfo? Boot()
    {
        var found = port.List().Where(d => d.Vendor == Vendor && d.Product == 0x3208).ToArray();
        return found.Length <= 1 ? found.FirstOrDefault() : throw new DockException("PLUG IN ONLY ONE 8BITDO DEVICE.");
    }

    private DeviceInfo[] Pads() => port.List().Where(d => d.Vendor == Vendor && d.Product == 0x310a &&
        d.UsagePage == 0xff7a && d.Path.Contains("mi_02", StringComparison.OrdinalIgnoreCase)).ToArray();

    private IChannel OpenPad(out int version)
    {
        var pads = Pads();
        if (pads.Length == 0) throw new DockException("NO CONTROLLER FOUND. PLUG IT IN WITH A USB CABLE.");
        if (pads.Length > 1) throw new DockException("PLUG IN ONLY ONE CONTROLLER.");
        var pad = port.Open(pads[0], 0x81);
        try
        {
            var id = pad.Xfer([0x81, 0x05, 0x00, 0x21, 0x01], 2, r => r.Length >= 8 && r[0] == 2 && r[1] == 0x22)
                ?? throw new DockException("THE CONTROLLER DID NOT ANSWER. UNPLUG IT AND TRY AGAIN.");
            version = id[2];
            if (BinaryPrimitives.ReadUInt16LittleEndian(id.AsSpan(6, 2)) != 0x301b)
                throw new DockException("THIS IS NOT AN ULTIMATE 2C WIRELESS (301B).");
            AppProtocol.OpenSession(pad);
            var middle = AppProtocol.Read(pad, 0x10000, 16) ?? throw new DockException("THE CONTROLLER WOULD NOT LET ME READ IT. USE 8BITDO'S SOFTWARE TO UPDATE FIRST.");
            // A dongle with a controller linked looks the same on USB, but this area is blank on a dongle.
            if (middle.All(b => b == 255)) throw new DockException("THAT IS THE DONGLE. PLUG THE CONTROLLER IN BY CABLE.");
            return pad;
        }
        catch { pad.Dispose(); throw; }
    }

    private IChannel WaitForPad()
    {
        for (int i = 0; i < 80; i++)
        {
            port.Sleep(500);
            if (Pads().Length != 1) continue;
            try
            {
                var pad = OpenPad(out int version);
                if (version == 109) return pad;
                pad.Dispose();
            }
            catch (Exception e) when (e is DockException or PermissionDeniedException) { } // still starting up
        }
        throw new DockException("THE CONTROLLER DID NOT COME BACK ON 1.09. UNPLUG IT, PLUG IT IN AND TRY AGAIN.", Danger.ReplugAndRetry);
    }

    private DeviceInfo EnterRecovery()
    {
        using (var pad = OpenPad(out _)) AppProtocol.EnterUpdateMode(pad);
        if (Poll(20) is { } automatic) return automatic;
        ui.AskForRecovery(true);
        try { return Poll(600) ?? throw new DockException("RECOVERY MODE DID NOT START. NOTHING WAS CHANGED."); }
        finally { ui.AskForRecovery(false); }

        DeviceInfo? Poll(int tries)
        {
            for (int i = 0; i < tries; i++)
            {
                cancel.ThrowIfCancellationRequested();
                port.Sleep(500);
                if (Boot() is { } boot) return boot;
            }
            return null;
        }
    }
}
