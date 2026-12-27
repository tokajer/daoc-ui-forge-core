using System.Reflection;
using System.Text.Json;

namespace DaocUiForge.Core.Reference;

/// <summary>
/// Reference data from the original DAoCEd (Brad Townsend): sample values for
/// adapters, colour adapters, event descriptions and chat buffers. Shipped as
/// embedded JSON resources.
///
/// These tables take the place of guessed values: bars fill in their real
/// proportion (20/100, say), and text shows a realistic length. The XML is
/// never modified in the process.
/// </summary>
public sealed class ReferenceData
{
    /// <summary>Current values (A.s in the original): adapter name → value.</summary>
    public IReadOnlyDictionary<string, string> Current { get; }

    /// <summary>Maximum values (A.m): adapter name → value.</summary>
    public IReadOnlyDictionary<string, string> Max { get; }

    /// <summary>Sample text (A.t): adapter name → text.</summary>
    public IReadOnlyDictionary<string, string> Texts { get; }

    /// <summary>Colour adapters: name → hex without #.</summary>
    public IReadOnlyDictionary<string, string> Colors { get; }

    /// <summary>Event name → description (HTML, with &lt;br&gt;).</summary>
    public IReadOnlyDictionary<string, string> Events { get; }

    /// <summary>Chat buffers by BufferName ("chat", "system") or by the name of a chat tab.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Buffers { get; }

    /// <summary>
    /// Where the columns of a list start, by adapter, relative to its first one.
    /// The client gets them with the rows.
    /// </summary>
    public IReadOnlyDictionary<string, int[]> Columns { get; }

    /// <summary>The column captions of a list, by adapter, each with its place.</summary>
    public IReadOnlyDictionary<string, (string Caption, int X)[]> Headers { get; }

    /// <summary>
    /// What an icon shows, by adapter, or by window and ControlId
    /// (<c>mini_info/2000</c>). The codes are those of <see cref="Render.GameIcon"/>.
    /// </summary>
    public IReadOnlyDictionary<string, string> Icons { get; }

    /// <summary>The spell effects on the character. The last one is a debuff.</summary>
    public IReadOnlyList<SpellEffect> Effects { get; }

    /// <summary>What the effects add to the value of an adapter, or take from it.</summary>
    public int BuffOf(string adapter) => Effects.Where(e => e.Adapter == adapter).Sum(e => e.Amount);

    /// <summary>What items and realm abilities add to an attribute, by adapter, with the cap of the items.</summary>
    public IReadOnlyDictionary<string, (int Item, int Cap, int Realm)> Bonuses { get; private init; } =
        new Dictionary<string, (int, int, int)>();

    /// <summary>
    /// What the commands <c>/realm</c> and <c>/relic</c> print into the info window, title and
    /// text. <c>/bonuses</c> is what the window shows by itself.
    /// </summary>
    public IReadOnlyDictionary<string, string[]> Infos { get; private init; } = new Dictionary<string, string[]>();

    /// <summary>The icons on each quickbar, empty for an empty slot, ten to a page.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Quickbars { get; }

    private ReferenceData(
        IReadOnlyDictionary<string, string> current,
        IReadOnlyDictionary<string, string> max,
        IReadOnlyDictionary<string, string> texts,
        IReadOnlyDictionary<string, string> colors,
        IReadOnlyDictionary<string, string> events,
        IReadOnlyDictionary<string, IReadOnlyList<string>> buffers,
        IReadOnlyDictionary<string, int[]> columns,
        IReadOnlyDictionary<string, (string, int)[]> headers,
        IReadOnlyDictionary<string, string> icons,
        IReadOnlyList<SpellEffect> effects,
        IReadOnlyList<IReadOnlyList<string>> quickbars)
    {
        Current = current; Max = max; Texts = texts;
        Colors = colors; Events = events; Buffers = buffers;
        Columns = columns; Headers = headers; Icons = icons;
        Effects = effects; Quickbars = quickbars;
    }

    /// <summary>
    /// The same tables with some entries replaced — what a test value is
    /// (DAoCEd's <c>AdapterEditDialog</c>). A copy rather than a mutation:
    /// <see cref="Default"/> is shared by every render context there is, and a
    /// value typed for one preview must not leak into the inspection report
    /// running beside it.
    /// </summary>
    /// <param name="current">Adapter → value, for the bars.</param>
    /// <param name="max">Adapter → maximum. Left alone where nothing is given.</param>
    /// <param name="texts">Adapter → sample text.</param>
    /// <param name="colors">Colour adapter → hex without #.</param>
    /// <param name="effects">Takes the place of <see cref="Effects"/>.</param>
    /// <param name="buffers">Chat buffer → lines.</param>
    public ReferenceData With(
        IReadOnlyDictionary<string, string>? current = null,
        IReadOnlyDictionary<string, string>? max = null,
        IReadOnlyDictionary<string, string>? texts = null,
        IReadOnlyDictionary<string, string>? colors = null,
        IReadOnlyList<SpellEffect>? effects = null,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? buffers = null)
    {
        if ((current?.Count ?? 0) == 0 && (max?.Count ?? 0) == 0 && (texts?.Count ?? 0) == 0
            && (colors?.Count ?? 0) == 0 && effects is null && buffers is null)
            return this;

        return new ReferenceData(
            Merge(Current, current), Merge(Max, max), Merge(Texts, texts),
            Merge(Colors, colors), Events, Merge(Buffers, buffers, StringComparer.OrdinalIgnoreCase),
            Columns, Headers, Icons, effects ?? Effects, Quickbars) { Bonuses = Bonuses, Infos = Infos };
    }

    private static IReadOnlyDictionary<string, T> Merge<T>(IReadOnlyDictionary<string, T> baseline,
        IReadOnlyDictionary<string, T>? over, StringComparer? comparer = null)
    {
        if (over is null || over.Count == 0) return baseline;

        // Ordinal, because that is how the tables are read: RefValue asks for
        // the exact spelling first and the lower-cased one after, and a
        // case-insensitive copy here would answer a question nobody asked.
        var merged = new Dictionary<string, T>(baseline, comparer ?? StringComparer.Ordinal);
        foreach (var (k, v) in over) merged[k] = v;
        return merged;
    }

    private static readonly Lazy<ReferenceData> _default = new(Load);

    /// <summary>The shared instance, loaded once.</summary>
    public static ReferenceData Default => _default.Value;

    private static ReferenceData Load()
    {
        var asm = Assembly.GetExecutingAssembly();

        T Read<T>(string name)
        {
            // Resource name: DaocUiForge.Core.Reference.<name>
            string res = $"DaocUiForge.Core.Reference.{name}";
            using var s = asm.GetManifestResourceStream(res)
                ?? throw new InvalidOperationException($"Resource missing: {res}");
            return JsonSerializer.Deserialize<T>(s)
                ?? throw new InvalidOperationException($"Resource empty: {res}");
        }

        // a.json has the shape {"s":{...},"m":{...},"t":{...}}
        var a = Read<Dictionary<string, Dictionary<string, string>>>("a.json");
        var colors = Read<Dictionary<string, string>>("colors.json");
        var events = Read<Dictionary<string, string>>("events.json");
        var buffersRaw = Read<Dictionary<string, List<string>>>("buffers.json");

        var buffers = buffersRaw.ToDictionary(
            kv => kv.Key,
            kv => (IReadOnlyList<string>)kv.Value,
            StringComparer.OrdinalIgnoreCase);

        // The sample texts carry escapes: "\\n" for a line break, "\\!" for "!".
        var texts = (a.GetValueOrDefault("t") ?? new()).ToDictionary(
            kv => kv.Key, kv => kv.Value.Replace("\\n", "\n").Replace("\\!", "!"));
        var current = a.GetValueOrDefault("s") ?? new();

        // demo.json is one character as the game shows it, and goes over the
        // values of the original editor.
        var demo = Read<Demo>("demo.json");
        foreach (var (k, v) in demo.s) { current[k] = v; if (!demo.t.ContainsKey(k)) texts.Remove(k); }
        foreach (var (k, v) in demo.t) texts[k] = v;
        foreach (var (k, v) in demo.colors) colors[k] = v;

        return new ReferenceData(
            current,
            a.GetValueOrDefault("m") ?? new(),
            texts,
            colors, events, buffers,
            demo.columns,
            demo.headers.ToDictionary(kv => kv.Key,
                kv => kv.Value.Select(h => (h[0].GetString()!, h[1].GetInt32())).ToArray()),
            demo.icons,
            demo.effects.Select(e => new SpellEffect(e.icon, e.seconds, e.name, e.Facts(), e.text, e.adapter, e.amount)).ToArray(),
            demo.quickbars)
        {
            Bonuses = demo.bonuses.ToDictionary(kv => kv.Key, kv => (kv.Value[0], kv.Value[1], kv.Value[2])),
            Infos = demo.infos,
        };
    }

    /// <summary>
    /// The shape of demo.json. A list is a text: one line per row, tabs between the
    /// columns. <c>{adapter}</c> inside a text stands for that adapter's value. A row
    /// may start with <c>#icon|</c>: the space of an icon and which one, if any, with
    /// <c>!</c> in front for the highlighted text colour. In a tree the rows without
    /// it are the groups.
    /// </summary>
    private sealed record Demo(Dictionary<string, string> s, Dictionary<string, string> t, Dictionary<string, string> colors,
        Dictionary<string, int[]> columns, Dictionary<string, JsonElement[][]> headers,
        Dictionary<string, string> icons, DemoEffect[] effects, string[][] quickbars,
        Dictionary<string, int[]> bonuses, Dictionary<string, string[]> infos);

    private sealed record DemoEffect(string icon, string name, int level, string duration, string target, int range,
        string cast, string text, string? cost = null, int seconds = 0, string adapter = "", int amount = 0)
    {
        public string[] Facts() => new[] { $"Level: {level}", $"Duration: {duration}", cost, $"Target: {target}", $"Range: {range}", $"Casting time: {cast}" }
            .OfType<string>().ToArray();
    }
}

/// <summary>A spell on the character, with what its tooltip says.</summary>
/// <param name="Seconds">What is left of it, 0 for one that stays.</param>
/// <param name="Facts">Lines of the shape "name: value".</param>
/// <param name="Adapter">The value it changes by <paramref name="Amount"/>, or empty.</param>
public sealed record SpellEffect(string Icon, int Seconds, string Name, IReadOnlyList<string> Facts, string Text,
    string Adapter = "", int Amount = 0);
