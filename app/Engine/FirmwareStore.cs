// SPDX-License-Identifier: GPL-3.0-or-later
namespace PadDock;

/// <summary>Finds 8BitDo's own 1.09 file. It is never shipped with this app; every copy must match the pinned hash.</summary>
internal sealed class FirmwareStore(string home, string[]? places = null)
{
    public const string ControllerFileHash = "87349E603BB92D6AE9FF6DEFB6F32B10DE2F2D3252FE4E442FA7993F982F2A5A";
    public const string ControllerPayloadHash = "DFD443C77F831008AA453EE2C1C9CB6871C36F8947C548E61D4387FBA0A9DA70";
    public const string DonglePayloadHash = "15CAAA7C705629C768DC7C22417ABF047CB06B499376C5C8B8FE14C0F606028C";
    private const string Url = "http://dl.8bitdo.com:8080/firmwareFile/upload/3652c29e-7b6c-4521-9426-abf153e7298b.dat";
    public const string OfficialPage = "https://app.8bitdo.com/Ultimate-Software-V2";
    public const string OfficialExe = "8BitDo Ultimate Software V2.exe";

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

    private static string[] UsualPlaces()
    {
        string Special(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
        return [Path.Combine(Special(Environment.SpecialFolder.UserProfile), "Downloads"), Special(Environment.SpecialFolder.DesktopDirectory),
            Special(Environment.SpecialFolder.MyDocuments), Special(Environment.SpecialFolder.ProgramFiles), Special(Environment.SpecialFolder.ProgramFilesX86),
            Path.Combine(Special(Environment.SpecialFolder.LocalApplicationData), "Programs")];
    }

    private string Remembered => Path.Combine(home, "software-location.txt");

    /// <summary>8BitDo's own updater: where the owner pointed us before, or the newest copy in the usual places.</summary>
    public string? OfficialSoftware()
    {
        try
        {
            if (File.Exists(Remembered) && File.ReadAllText(Remembered).Trim() is var saved && IsOfficialExe(saved)) return saved;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return Newest(OfficialExe, 3);
    }

    /// <summary>A download that has not been unpacked yet; the program cannot run from inside it.</summary>
    public string? OfficialZip() => Newest("8BitDo*Ultimate*Software*V2*.zip", 1);

    public static bool IsOfficialExe(string path) =>
        Path.GetFileName(path).Equals(OfficialExe, StringComparison.OrdinalIgnoreCase) && File.Exists(path);

    public void Remember(string exe)
    {
        Directory.CreateDirectory(home);
        File.WriteAllText(Remembered, exe);
    }

    private string? Newest(string pattern, int depth)
    {
        var found = new List<string>();
        foreach (var place in (places ?? UsualPlaces()).Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                found.AddRange(Directory.EnumerateFiles(place, pattern, new EnumerationOptions
                    { RecurseSubdirectories = true, MaxRecursionDepth = depth, IgnoreInaccessible = true }));
            }
            catch (IOException) { } // a folder that vanished or is offline
        }
        return found.OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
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
            throw new DockException("COULD NOT DOWNLOAD 1.09 FROM 8BITDO. CHECK YOUR INTERNET AND TRY AGAIN. NOTHING WAS CHANGED.");
        }
        if (FlashImage.Hash(file) != ControllerFileHash)
            throw new DockException("8BITDO'S SERVER SENT A DIFFERENT FILE. STOPPED TO BE SAFE.");
        return file[28..];
    }
}
