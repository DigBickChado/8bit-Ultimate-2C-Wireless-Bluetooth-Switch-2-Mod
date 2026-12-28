// SPDX-License-Identifier: GPL-3.0-or-later
namespace PadDock;

/// <summary>Finds 8BitDo's own 1.09 file. It is never shipped with this app; every copy must match the pinned hash.</summary>
internal sealed class FirmwareStore(string home)
{
    public const string ControllerFileHash = "87349E603BB92D6AE9FF6DEFB6F32B10DE2F2D3252FE4E442FA7993F982F2A5A";
    public const string ControllerPayloadHash = "DFD443C77F831008AA453EE2C1C9CB6871C36F8947C548E61D4387FBA0A9DA70";
    public const string DonglePayloadHash = "15CAAA7C705629C768DC7C22417ABF047CB06B499376C5C8B8FE14C0F606028C";
    private const string Url = "http://dl.8bitdo.com:8080/firmwareFile/upload/3652c29e-7b6c-4521-9426-abf153e7298b.dat";
    public const string OfficialPage = "https://app.8bitdo.com/Ultimate-Software-V2";
    private const string OfficialExe = "8BitDo Ultimate Software V2.exe";

    public byte[] Controller109()
    {
        var cached = Path.Combine(home, "firmware", "controller-109.dat");
        if (Good(cached) is { } saved) return saved;
        byte[]? file = null;
        if (OfficialSoftware() is { } exe)
        {
            var folder = Path.Combine(Path.GetDirectoryName(exe)!, "Config", "updateFile");
            if (Directory.Exists(folder))
                file = Directory.EnumerateFiles(folder, "*.dat").Select(Good).FirstOrDefault(b => b is not null);
        }
        file ??= Download();
        Directory.CreateDirectory(Path.GetDirectoryName(cached)!);
        File.WriteAllBytes(cached, [.. new byte[28], .. file]);
        return file;
    }

    /// <summary>8BitDo's own updater, if it is unpacked in Downloads.</summary>
    public static string? OfficialSoftware()
    {
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (!Directory.Exists(downloads)) return null;
        try
        {
            return Directory.EnumerateFiles(downloads, OfficialExe, new EnumerationOptions
                { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true })
                .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        }
        catch (IOException) { return null; }
    }

    // The hash covers the firmware itself, which is everything after the 28-byte file header.
    private static byte[]? Good(string path)
    {
        if (!File.Exists(path) || new FileInfo(path).Length != 74780) return null;
        var payload = File.ReadAllBytes(path)[28..];
        return FlashImage.Hash(payload) == ControllerPayloadHash ? payload : null;
    }

    private static byte[] Download()
    {
        byte[] file;
        try
        {
            using var web = new HttpClient { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = 1 << 20 };
            file = web.GetByteArrayAsync(Url).GetAwaiter().GetResult();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new DockException("COULD NOT DOWNLOAD 1.09 FROM 8BITDO. CHECK YOUR INTERNET.");
        }
        if (FlashImage.Hash(file) != ControllerFileHash)
            throw new DockException("8BITDO'S SERVER SENT A DIFFERENT FILE. STOPPED TO BE SAFE.");
        return file[28..];
    }
}
