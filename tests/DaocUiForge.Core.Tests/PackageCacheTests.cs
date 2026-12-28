using DaocUiForge.Core.Ingest;
using Xunit;

namespace DaocUiForge.Tests;

/// <summary>7z packages, and what an unpacked archive leaves on disk.</summary>
public sealed class PackageCacheTests : IDisposable
{
    /// <summary>
    /// custom/windows.xml, custom/Art/a.tga ("first") and custom/Art/b.tga
    /// ("second") in one solid block, written by 7-Zip.
    /// </summary>
    private const string SevenZip =
        "N3q8ryccAAQngNRH3wAAAAAAAAAiAAAAAAAAAMenRkPgAEcAOl0AMxpKrAx1iDm7gBY9RFRMq8jdimiZMp4pKzoFtX" +
        "SJiaPsyYoHP+o+ggJ4ijVidhGupMzH4xXtsd3vAAAAAIEzB64P0gzKfUDAkNL/fWlNhRbPU381/rBFFauraamHtYcr" +
        "6VmRsxeSFhhzCNGmX+1VYwXbLiV2Jkflz9MIANIQTWY5JB6JzUXSjBVKal7TMJpgxUPBmbSA/c4u3DR76QmAG90/3I" +
        "3314SNtmYCFQ02VjA97iQgvjcRwA1I4wSO75cwTy5DsmEdJ07PEjlDh3Sy+A6lxw90AAAAFwZCAQmAnQAHCwEAASMD" +
        "AQEFXQAQAAAMgRoKAQgphd4AAA==";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "forge-" + Guid.NewGuid().ToString("N"));
    private readonly string? _xdg = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
    private readonly string? _tmp = Environment.GetEnvironmentVariable("TMP");

    public PackageCacheTests()
    {
        // The cache root of either system, away from the real one.
        Directory.CreateDirectory(_dir);
        Environment.SetEnvironmentVariable("XDG_CACHE_HOME", _dir);
        Environment.SetEnvironmentVariable("TMP", _dir);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("XDG_CACHE_HOME", _xdg);
        Environment.SetEnvironmentVariable("TMP", _tmp);
        Directory.Delete(_dir, recursive: true);
    }

    private string Root => Path.Combine(_dir, "daoc-ui-forge");
    private string[] Caches() => Directory.Exists(Root) ? Directory.GetDirectories(Root) : [];

    private string Archive()
    {
        // The wrong extension on purpose: the content decides.
        string path = Path.Combine(_dir, "package.zip");
        File.WriteAllBytes(path, Convert.FromBase64String(SevenZip));
        return path;
    }

    [Fact]
    public void A7z_LoadsWithItsFiles()
    {
        using var pkg = PackageLoader.LoadFromArchive(Archive());

        Assert.Contains(pkg.Windows, w => w.Id == "real_win");
        Assert.Equal("first"u8.ToArray(), pkg.Files["custom/art/a.tga"]);
        Assert.Equal("second"u8.ToArray(), pkg.Files["custom/art/b.tga"]);
        Assert.Equal(6, pkg.Files.SizeOf("custom/art/b.tga"));
        Assert.Equal("custom/Art/a.tga", pkg.PathOf("custom/art/a.tga"));
    }

    [Fact]
    public void TheCache_GoesWithItsPackage_AndOnlyThatOne()
    {
        string archive = Archive();
        var old = PackageLoader.LoadFromArchive(archive);
        using var current = PackageLoader.LoadFromArchive(archive);
        Assert.Equal(2, Caches().Length);

        old.Dispose();

        Assert.Single(Caches());
        Assert.Equal("first"u8.ToArray(), current.Files["custom/art/a.tga"]);
    }

    [Fact]
    public void AnArchiveThatWillNotLoad_LeavesNothingBehind()
    {
        string path = Archive();
        byte[] bytes = File.ReadAllBytes(path);
        bytes[32] = 0x03; // the first control byte of the packed data, now an invalid one
        File.WriteAllBytes(path, bytes);

        Assert.ThrowsAny<Exception>(() => PackageLoader.LoadFromArchive(path));
        Assert.Empty(Caches());
    }

    [Fact]
    public void CleanCache_DeletesTheLeftoversOfACrash_NotAnOpenPackage()
    {
        using var open = PackageLoader.LoadFromArchive(Archive());
        string crashed = Path.Combine(Root, "package-crashed");
        Directory.CreateDirectory(crashed);
        File.WriteAllText(Path.Combine(crashed, "lock"), "");

        PackageLoader.CleanCache();

        Assert.False(Directory.Exists(crashed));
        Assert.Equal("first"u8.ToArray(), open.Files["custom/art/a.tga"]);
    }

    [Fact]
    public void AFolder_IsReadInPlace_AndSurvivesItsPackage()
    {
        string dir = Path.Combine(_dir, "custom");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "windows.xml"), "<R/>");
        File.WriteAllText(Path.Combine(dir, "a.tga"), "first");

        var pkg = PackageLoader.LoadFromDirectory(dir);
        Assert.Equal("first"u8.ToArray(), pkg.Files["a.tga"]);
        Assert.Empty(Caches());

        pkg.Dispose();
        Assert.True(File.Exists(Path.Combine(dir, "a.tga")));
    }
}
