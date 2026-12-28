// SPDX-License-Identifier: GPL-3.0-or-later
using Pad8Lab.Core.Hid;
namespace PadDock;

/// <summary>The USB side of the engine, so tests can swap in a simulated controller.</summary>
internal interface IPort
{
    IReadOnlyList<DeviceInfo> List();
    IChannel Open(DeviceInfo device, int reportId);
    void Sleep(int milliseconds);
}

internal sealed class UsbPort : IPort
{
    public IReadOnlyList<DeviceInfo> List() => HidTransport.ListDevices();
    public IChannel Open(DeviceInfo device, int reportId) => HidTransport.OpenChannel(device, reportId);
    public void Sleep(int milliseconds) => Thread.Sleep(milliseconds);
}

/// <summary>Counts exchanges so long operations can show steady progress.</summary>
internal sealed class CountingChannel(IChannel inner, Action tick) : IChannel
{
    public byte[]? Xfer(byte[] report, double timeoutSeconds = 0.5, Func<byte[], bool>? accept = null)
    {
        var reply = inner.Xfer(report, timeoutSeconds, accept);
        tick();
        return reply;
    }
    public void Dispose() => inner.Dispose();
}

internal enum Danger { NothingWritten, OldFirmwareStillActive, ReplugAndRetry, KeepConnected }

/// <summary>A stop with a message for the owner and the state the controller was left in.</summary>
internal sealed class DockException(string message, Danger danger = Danger.NothingWritten) : IOException(message)
{
    public Danger Danger { get; } = danger;
}

/// <summary>No saved backup belongs to the connected controller.</summary>
internal sealed class NeedBackupException() : IOException("NO BACKUP FOR THIS CONTROLLER WAS FOUND.");
