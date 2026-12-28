// SPDX-License-Identifier: GPL-3.0-or-later
namespace PadDock;

/// <summary>Verified original backups. Files are only ever added, never changed or deleted.</summary>
internal sealed class BackupVault(string home)
{
    private const int FactoryPage = 0x76000, FactorySize = 0x1000; // per-unit data that no update touches
    public string Folder { get; } = Path.Combine(home, "backups");

    public static string UnitTag(ReadOnlySpan<byte> factory) => FlashImage.Hash(factory)[..12];
    public static string TagOf(byte[] flash) => UnitTag(flash.AsSpan(FactoryPage, FactorySize));
    public static byte[] ReadFactory(Func<int, int, byte[]> read) => read(FactoryPage, FactorySize);

    public string Save(byte[] flash, string kind)
    {
        Directory.CreateDirectory(Folder);
        var name = $"{kind}-{TagOf(flash)}-{FlashImage.Hash(flash)[..12]}.bin";
        var path = Path.Combine(Folder, name);
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(flash)) return path;
        var partial = path + "." + Guid.NewGuid().ToString("N") + ".partial";
        using (var file = new FileStream(partial, FileMode.CreateNew, FileAccess.Write))
        {
            file.Write(flash);
            file.Flush(flushToDisk: true);
        }
        if (!File.ReadAllBytes(partial).AsSpan().SequenceEqual(flash))
            throw new DockException("THE BACKUP COULD NOT BE SAVED CORRECTLY.");
        File.Move(partial, path, overwrite: false);
        return path;
    }

    /// <summary>The newest verified stock backup made from this exact controller.</summary>
    public byte[]? FindOriginal(string tag)
    {
        if (!Directory.Exists(Folder)) return null;
        foreach (var path in Directory.EnumerateFiles(Folder, $"original-{tag}-*.bin").OrderByDescending(File.GetLastWriteTimeUtc))
        {
            var flash = File.ReadAllBytes(path);
            try { FlashImage.CheckBackup(flash); } catch (IOException) { continue; }
            if (TagOf(flash) == tag) return flash;
        }
        return null;
    }

    public void Import(string path)
    {
        if (new FileInfo(path).Length != FlashImage.Size) throw new DockException("THAT FILE IS NOT A CONTROLLER BACKUP.");
        var flash = File.ReadAllBytes(path);
        try { FlashImage.CheckBackup(flash); }
        catch (IOException) { throw new DockException("THAT FILE IS NOT AN ORIGINAL 1.09 BACKUP."); }
        Save(flash, "original");
    }
}
