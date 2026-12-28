using DaocUiForge.Core.Diagnostics;

namespace DaocUiForge.Core.Ingest;

/// <summary>
/// A folder an archive is unpacked into, for as long as its package is open.
/// The files are numbered: no path of the archive ever reaches the disk, so
/// none can lead out of the folder or be a name the system refuses.
///
/// <para>A lock file is held open meanwhile. That is how <see cref="DeleteAbandoned"/>
/// tells the leftovers of a crash from the cache of a second program.</para>
/// </summary>
internal sealed class PackageCache : IDisposable
{
    private const string LockName = "lock";

    private readonly string _dir;
    private readonly FileStream _lock;
    private int _count;

    /// <summary>
    /// On Linux not the temporary folder: /tmp is often kept in memory, which
    /// is what this is meant to save.
    /// </summary>
    public static string Root
    {
        get
        {
            if (OperatingSystem.IsWindows()) return Path.Combine(Path.GetTempPath(), "daoc-ui-forge");
            string? xdg = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
            return Path.Combine(
                string.IsNullOrEmpty(xdg)
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache")
                    : xdg,
                "daoc-ui-forge");
        }
    }

    public PackageCache()
    {
        _dir = Path.Combine(Root, "package-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _lock = new FileStream(Path.Combine(_dir, LockName), FileMode.CreateNew, FileAccess.Write, FileShare.None);
    }

    /// <summary>Write one file.</summary>
    /// <returns>Where it is now.</returns>
    public string Add(Stream content)
    {
        string path = Path.Combine(_dir, (_count++).ToString());
        using var fs = File.Create(path);
        content.CopyTo(fs);
        return path;
    }

    public void Dispose()
    {
        _lock.Dispose();
        Delete(_dir);
    }

    /// <summary>Delete what a program that did not end properly left behind.</summary>
    public static void DeleteAbandoned()
    {
        if (!Directory.Exists(Root)) return;
        foreach (string dir in Directory.GetDirectories(Root, "package-*"))
        {
            try
            {
                using (new FileStream(Path.Combine(dir, LockName), FileMode.Open, FileAccess.Write, FileShare.None)) { }
            }
            catch (FileNotFoundException)
            {
                // Only just created by another program, or half deleted. The
                // age tells the two apart.
                if (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(dir) < TimeSpan.FromMinutes(1)) continue;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                continue; // in use
            }
            Delete(dir);
        }
    }

    private static void Delete(string dir)
    {
        try
        {
            Directory.Delete(dir, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The next start tries again.
            Log.Default.Warn("Cache", $"{dir} could not be deleted: {e.Message}");
        }
    }
}
