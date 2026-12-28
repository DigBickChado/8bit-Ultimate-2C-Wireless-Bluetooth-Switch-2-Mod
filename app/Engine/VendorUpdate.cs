// SPDX-License-Identifier: GPL-3.0-or-later
// Stream layout documented by jgus-org/8bitdo-2c-re-flake and GalaxyXYZ888/8bitdo-ultimate-2c-battery (MIT).
using System.Buffers.Binary;
using Pad8Lab.Core.Hid;
using Pad8Lab.Core.Protocol;
namespace PadDock;

/// <summary>8BitDo's normal-mode update to controller firmware 1.09, report for report as their own software sends it.</summary>
internal static class VendorUpdate
{
    private const int Sector = 0x1000;

    public static List<byte[]> Build(byte[] payload)
    {
        if (FlashImage.Hash(payload) != FirmwareStore.ControllerPayloadHash)
            throw new DockException("THE 1.09 FILE IS NOT 8BITDO'S ORIGINAL.");
        var stream = new List<byte[]>();
        void Session() { stream.Add(Plain(0x00, 0x21, 0x01)); stream.Add(Plain(0xC1)); }
        for (int i = 0; i < 4; i++) Session();
        for (int a = 0; a < payload.Length; a += Sector)
        {
            int length = Math.Min(Sector, payload.Length - a);
            stream.Add(Range(a, length));
            var begin = Plain(0x04);
            BinaryPrimitives.WriteInt32LittleEndian(begin.AsSpan(14), a);
            stream.Add(begin);
            for (int o = 0; o < length; o += BootProtocol.Chunk)
                stream.Add(Data(0x03, payload.AsSpan(a + o, Math.Min(BootProtocol.Chunk, length - o)), a + o));
        }
        for (int a = 0; a < payload.Length; a += Sector)
            stream.Add(Range(a, Math.Min(Sector, payload.Length - a)));
        var total = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(total, payload.Length);
        BinaryPrimitives.WriteInt32LittleEndian(total.AsSpan(4), 109);
        stream.Add(Data(0xC4, total, 0));
        var reset = Data(0x07, new byte[8], 0);
        reset[8] = reset[9] = 0;
        stream.Add(reset);
        for (int i = 0; i < 2; i++) Session();
        return stream;
    }

    /// <summary>Sends the update. Until the finalize command goes out, the controller keeps its old firmware.</summary>
    public static void Send(IChannel channel, byte[] payload, Action<double> progress)
    {
        var stream = Build(payload);
        int finalize = stream.FindIndex(r => r[2] == 0xC4);
        for (int i = 0; i <= finalize; i++)
        {
            var report = stream[i];
            bool session = report[2] is 0x00 or 0xC1;
            byte[]? reply = null;
            // Only the handshake may be repeated. Erase and data commands are never sent twice.
            for (int attempt = 0; attempt < (session ? 5 : 1) && reply is null; attempt++)
                reply = channel.Xfer(report, session ? 0.8 : 3.2, r => Accepts(report, r));
            if (reply is null)
                throw i < finalize
                    ? new DockException("THE UPDATE STOPPED EARLY. YOUR OLD FIRMWARE IS STILL ACTIVE.", Danger.OldFirmwareStillActive)
                    : new DockException("NO ANSWER AT THE LAST UPDATE STEP. WAIT A MINUTE, THEN START THE JOB AGAIN.", Danger.KeepConnected);
            progress((i + 1.0) / (finalize + 1));
        }
        channel.Xfer(stream[finalize + 1], 0.3); // restart, no reply expected
    }

    private static bool Accepts(byte[] sent, byte[] r)
    {
        if (r.Length < 18 || r[0] != 2) return false;
        if (sent[2] is 0x00 or 0xC1) return r[1] is 0x05 or 0x22;
        if (r[1] != 5 || r[4] != sent[2]) return false;
        return sent[2] != 0x03 || (r[2] == 0 && r.AsSpan(6, 2).SequenceEqual(sent.AsSpan(6, 2)) &&
                                   r.AsSpan(14, 4).SequenceEqual(sent.AsSpan(14, 4)));
    }

    private static byte[] Plain(byte command, params byte[] rest)
    {
        var r = new byte[64];
        r[0] = 0x81; r[1] = 0x05; r[2] = command;
        rest.CopyTo(r, 3);
        return r;
    }

    private static byte[] Data(byte command, ReadOnlySpan<byte> data, int address)
    {
        var r = Plain(command);
        BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(6), (ushort)data.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(r.AsSpan(8), BootProtocol.Crc16(data));
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(10), data.Length);
        BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(14), address);
        data.CopyTo(r.AsSpan(18));
        return r;
    }

    private static byte[] Range(int address, int length)
    {
        var data = new byte[12];
        BinaryPrimitives.WriteInt32LittleEndian(data, address);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), length);
        data.AsSpan(8).Fill(0xCC);
        var r = Data(0xC3, data, 0);
        r.AsSpan(10, 4).Clear();
        return r;
    }
}
