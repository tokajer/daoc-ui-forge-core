using System.Globalization;

namespace DaocUiForge.Core.Reference;

/// <summary>
/// Values that move as if someone were playing: run to the next opponent, fight it
/// with styles and spells, rest. It goes round and round, always in the same way for
/// the same <paramref name="seed"/>. What it sets goes over the sample values and
/// below the test values.
/// </summary>
public sealed class Simulation(ReferenceData baseline, int seed = 1)
{
    private const string Hits = "summary_player_hits", Power = "summary_player_power", End = "summary_player_end",
        Target = "summary_target_hits", Pet = "mini_pet_life";

    /// <summary>In the set returned by <see cref="Step"/>: the spell effects are different.</summary>
    public const string EffectsChanged = "spelleffect";

    /// <summary>In the set returned by <see cref="Step"/>: something was added to the combat tab.</summary>
    public const string LogChanged = "combat";

    private static readonly SpellEffect Sprint = new("1602", 0, "Sprint", Array.Empty<string>(), "");

    /// <summary>Lines of the combat tab that are kept.</summary>
    private const int LogLines = 100;

    private const double Run = 10, Fight = 30, Rest = 45;

    private const int DebuffLasts = 60;

    private readonly Random _random = new(seed);
    private readonly Dictionary<string, double> _bars = new();
    private readonly Dictionary<string, string> _numbers = new(), _texts = new(), _colors = new();
    private List<SpellEffect> _effects = baseline.Effects.ToList();
    private readonly List<string> _log = baseline.Buffers[LogChanged].ToList();

    private double _time, _second, _hit, _cast;
    private bool _debuffed = true;

    /// <summary>The sample values with those of this moment.</summary>
    public ReferenceData Apply() => baseline.With(_numbers, null, _texts, _colors, _effects,
        new Dictionary<string, IReadOnlyList<string>> { [LogChanged] = _log.ToArray() });

    private string Opponent => baseline.Texts.GetValueOrDefault("summary_target") ?? "";

    /// <summary>Go on by this much. Returns the adapters that have another value now.</summary>
    public IReadOnlySet<string> Step(double seconds)
    {
        var changed = new HashSet<string>();
        double before = _time % Rest;
        _time += seconds;
        double at = _time % Rest;
        bool running = at < Run, fighting = at is >= Run and < Fight;

        // The next opponent.
        if (at < before) Bar(Target, 100, changed);
        if (before < Run && at >= Run) Log(HitColor, $"You enter combat mode and target [{Opponent}]", changed);
        if (before < Run && at >= Run && !_debuffed)
        {
            _debuffed = true;
            _effects.Add(baseline.Effects[^1] with { Seconds = DebuffLasts });
            Log(SpellColor, "Your strength is suppressed!", changed);
            Strength(changed);
        }

        if (running) Move(End, -5 * seconds, changed);
        else Move(End, (fighting ? 1 : 5) * seconds, changed);
        Move(Hits, (fighting ? 0.4 : 3) * seconds, changed);
        Move(Power, (fighting ? 0.5 : 3) * seconds, changed);
        Move(Pet, (fighting ? 0 : 3) * seconds, changed);
        if (!fighting) ForGroup((i, live) => { if (live) foreach (var bar in GroupBars) Move(bar + i, 2.5 * seconds, changed); });

        if (fighting && (_hit -= seconds) <= 0)
        {
            _hit = 1.2 + _random.NextDouble();
            int hit = 5 + _random.Next(9);
            Move(Target, -hit, changed);
            Log(HitColor, $"You attack {Opponent} with your sword and hit for {hit * 11} damage!", changed);
            if (hit > 11) Log(HitColor, $"You critical hit {Opponent} for an additional {hit * 3} damage! (10%)", changed);
            Move(End, -4, changed);
            int taken = 2 + _random.Next(9);
            Move(Hits, -taken, changed);
            Log(DamageColor, $"{Opponent} hits you for {taken * 9} damage!", changed);
            Move(Pet, -_random.Next(7), changed);
            ForGroup((i, live) =>
            {
                if (!live || _random.Next(2) == 0) return;
                // Nobody dies of it: a dead member stays dead until the samples are back.
                Move("group_health" + i, -_random.Next(12), changed, least: 8);
                Move("group_endurance" + i, -_random.Next(6), changed);
                Move("group_power" + i, -_random.Next(8), changed);
            });
        }
        if (fighting && (_cast -= seconds) <= 0 && At(Power) >= 10)
        {
            _cast = 3 + 2 * _random.NextDouble();
            Move(Power, -7, changed);
            Log(SpellColor, "You begin casting a Major Regrowth spell!", changed);
            if (At(Hits) < 65) Move(Hits, 22, changed);
            else ForGroup((i, live) => { if (live && At("group_health" + i) < 50) Move("group_health" + i, 25, changed); });
        }
        // The opponent is dead: experience.
        if (before < Fight && at >= Fight)
        {
            Bar(Target, 0, changed);
            Log(SystemColor, "You get 1,048,576 experience points.", changed);
            double fine = At("realm_exp_fine") + 7;
            Bar("realm_exp_fine", fine % 100, changed);
            if (fine >= 100) Bar("realm_exp_coarse", (At("realm_exp_coarse") + 1) % 10, changed);
        }

        bool sprints = _effects.Contains(Sprint);
        if (running != sprints)
        {
            if (running) _effects.Add(Sprint);
            else _effects.Remove(Sprint);
            Log(SystemColor, running ? "You prepare to sprint!" : "You are no longer ready to sprint.", changed);
            changed.Add(EffectsChanged);
        }

        for (_second += seconds; _second >= 1; _second--) Tick(changed);
        return changed;
    }

    /// <summary>What goes by the second: remaining times and the two clocks.</summary>
    private void Tick(HashSet<string> changed)
    {
        if (_effects.Any(e => e.Seconds > 0)) changed.Add(EffectsChanged);
        bool ends = _debuffed && _effects.Any(e => e.Icon == baseline.Effects[^1].Icon && e.Seconds == 1);
        _effects = _effects.Where(e => e.Seconds != 1).Select(e => e with { Seconds = Math.Max(0, e.Seconds - 1) }).ToList();
        if (ends)
        {
            _debuffed = false;
            Log(ExpiresColor, "Your strength returns.", changed);
            Strength(changed);
        }

        Clock("time_of_day", "MMM d  h:mm:ss tt", 1, changed);
        Clock("game_time", "h:mm tt", 24, changed);
        foreach (string bar in new[] { "timer_time", "siege_timer", "release_timer_time" })
            Bar(bar, At(bar) >= 1 ? At(bar) - 1 : Num(baseline.Max.GetValueOrDefault(bar), 40), changed);
    }

    /// <summary>The colours the chat settings give to these messages, by number.</summary>
    private const int SystemColor = 0, DamageColor = 1, SpellColor = 3, ExpiresColor = 9, HitColor = 17;

    private void Log(int color, string text, HashSet<string> changed)
    {
        _log.Add($"~{baseline.Colors[$"index_color_{color}"]}{text}");
        if (_log.Count > LogLines) _log.RemoveAt(0);
        changed.Add(LogChanged);
    }

    /// <summary>The time in the sample text, <paramref name="speed"/> times as fast as ours.</summary>
    private void Clock(string adapter, string format, int speed, HashSet<string> changed)
    {
        if (!DateTime.TryParseExact(baseline.Texts.GetValueOrDefault(adapter), format,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)) return;
        string now = start.AddSeconds(_time * speed).ToString(format, CultureInfo.InvariantCulture);
        if (_texts.GetValueOrDefault(adapter) == now) return;
        _texts[adapter] = now;
        changed.Add(adapter);
    }

    /// <summary>Strength with the debuff or without it.</summary>
    private void Strength(HashSet<string> changed)
    {
        const string adapter = "stats_strength", color = adapter + "_color";
        _numbers.Remove(adapter);
        _colors.Remove(color);
        if (!_debuffed)
        {
            _numbers[adapter] = (Num(baseline.Current.GetValueOrDefault(adapter), 0) - baseline.Effects[^1].Amount).ToString(CultureInfo.InvariantCulture);
            _colors[color] = "FFFFFF";
        }
        changed.UnionWith(new[] { adapter, EffectsChanged });
    }

    private static readonly string[] GroupBars = { "group_health", "group_endurance", "group_power" };

    private void ForGroup(Action<int, bool> act)
    {
        for (int i = 0; i < 8; i++) act(i, At("group_health" + i) > 0);
    }

    private double At(string bar) =>
        _bars.TryGetValue(bar, out double v) ? v : Num(baseline.Current.GetValueOrDefault(bar), 0);

    private void Move(string bar, double by, HashSet<string> changed, double least = 0)
    {
        double at = At(bar);
        // Classes without power stay without it.
        if (at == 0 && bar.StartsWith("group_power", StringComparison.Ordinal)) return;
        Bar(bar, Math.Clamp(at + by, Math.Min(at, least), 100), changed);
    }

    private void Bar(string bar, double value, HashSet<string> changed)
    {
        _bars[bar] = value;
        string shown = Math.Round(value).ToString(CultureInfo.InvariantCulture);
        if ((_numbers.GetValueOrDefault(bar) ?? baseline.Current.GetValueOrDefault(bar)) == shown) return;
        _numbers[bar] = shown;
        changed.Add(bar);
    }

    private static double Num(string? text, double other) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : other;
}
