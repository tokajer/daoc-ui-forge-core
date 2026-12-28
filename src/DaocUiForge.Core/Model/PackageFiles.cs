using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace DaocUiForge.Core.Model;

/// <summary>
/// The files of a package: normalised path → bytes. Unpacked a package is
/// hundreds of megabytes, nearly all of it textures of which a window needs a
/// handful, so a file can stay on disk and is read when somebody asks for it.
///
/// <para>Going through the pairs reads every file. Whoever only needs names or
/// sizes takes <see cref="Keys"/> and <see cref="SizeOf"/>.</para>
/// </summary>
public sealed class PackageFiles : IReadOnlyDictionary<string, byte[]>
{
    /// <summary>Either the bytes themselves or where they are on disk.</summary>
    private readonly record struct Entry(byte[]? Bytes, string? Path, long Size);

    private readonly Dictionary<string, Entry> _files = new(StringComparer.Ordinal);

    public byte[] this[string key]
    {
        get
        {
            var e = _files[key];
            return e.Bytes ?? File.ReadAllBytes(e.Path!);
        }
        set => _files[key] = new Entry(value, null, value.Length);
    }

    /// <summary>Take a file up without reading it.</summary>
    internal void AddOnDisk(string key, string path) =>
        _files[key] = new Entry(null, path, new FileInfo(path).Length);

    public long SizeOf(string key) => _files[key].Size;

    public bool Remove(string key) => _files.Remove(key);

    public int Count => _files.Count;
    public IEnumerable<string> Keys => _files.Keys;
    public IEnumerable<byte[]> Values => _files.Keys.Select(k => this[k]);
    public bool ContainsKey(string key) => _files.ContainsKey(key);

    public bool TryGetValue(string key, [MaybeNullWhen(false)] out byte[] value)
    {
        value = _files.ContainsKey(key) ? this[key] : null;
        return value is not null;
    }

    public IEnumerator<KeyValuePair<string, byte[]>> GetEnumerator() =>
        _files.Keys.Select(k => KeyValuePair.Create(k, this[k])).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
