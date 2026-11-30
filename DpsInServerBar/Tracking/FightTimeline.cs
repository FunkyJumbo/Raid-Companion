using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace DpsInServerBar.Tracking;

/// <summary>One attack of a fight's script.</summary>
/// <param name="At">When it lands, seconds from the pull (when its cast starts if <paramref name="Starts"/>).</param>
/// <param name="Label">Its name in the timeline (English).</param>
/// <param name="Ids">The action ids it can be (one of them is used).</param>
/// <param name="Source">The enemy using it, empty when the timeline does not say.</param>
/// <param name="Bars">The other ids of the same name, often its cast bar.</param>
public sealed record TimelineCast(double At, string Label, uint[] Ids, string? Source = null, uint[]? Bars = null, bool Starts = false);

/// <summary>
/// The scripted casts of a fight, known before ever pulling it (converted from cactbot's timelines by
/// tools/convert_timeline.py). Pure logic, no game access.
/// </summary>
/// <param name="Aliases">Other action ids of an attack, to the one it is counted as.</param>
public sealed record FightTimeline(uint Territory, string Boss, Dictionary<string, uint> Aliases, List<TimelineCast> Casts)
{
    // Like the fight log, which keeps one entry for the same attack within this time (several hits, several casters).
    private const double SameAttackSeconds = 3;

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static readonly Lazy<Dictionary<uint, FightTimeline>> Embedded = new(() =>
    {
        var assembly = typeof(FightTimeline).Assembly;
        var all = new Dictionary<uint, FightTimeline>();
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith("DpsInServerBar.Timelines.", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            var timeline = JsonSerializer.Deserialize<FightTimeline>(stream, Json)!;
            all[timeline.Territory] = timeline;
        }

        return all;
    });

    /// <summary>The built-in timelines, by territory.</summary>
    public static IReadOnlyDictionary<uint, FightTimeline> All => Embedded.Value;

    public static FightTimeline? For(uint territory) => All.GetValueOrDefault(territory);

    /// <summary>The id an action is counted as in this fight (itself when the timeline says nothing of it).</summary>
    public uint Canonical(uint actionId) => Aliases.TryGetValue(actionId.ToString(), out var id) ? id : actionId;

    /// <summary>
    /// Casts (of a pull, or of the timeline) as the plans count them: each attack under one id, and one entry for the
    /// several ids or casters of one attack.
    /// </summary>
    public List<BossCast> Normalize(IEnumerable<BossCast> casts)
    {
        var known = Casts.SelectMany(c => c.Ids).Select(Canonical).ToHashSet();
        var last = new Dictionary<uint, double>();
        var result = new List<BossCast>();
        foreach (var cast in casts.OrderBy(c => c.AtSeconds))
        {
            var id = Canonical(cast.ActionId);
            if (known.Contains(id))
            {
                if (last.TryGetValue(id, out var at) && cast.AtSeconds - at < SameAttackSeconds)
                    continue;
                last[id] = cast.AtSeconds;
            }

            result.Add(cast with { ActionId = id });
        }

        return result;
    }

    /// <summary>The timeline as the casts of a pull would be: timed at the start of their cast bar.</summary>
    /// <param name="nameOf">An action's name.</param>
    /// <param name="castSecondsOf">An action's cast time, 0 when instant.</param>
    public List<BossCast> AsCasts(Func<uint, string> nameOf, Func<uint, float> castSecondsOf)
    {
        var casts = Casts.Where(c => c.Ids.Length > 0).Select(c =>
        {
            var seconds = c.Ids.Max(castSecondsOf);
            if (seconds <= 0 && c.Bars is { Length: > 0 } bars)
                seconds = bars.Max(castSecondsOf);
            // One of several attacks (at random from pull to pull): all their names. An action the game does not name
            // (or only in Japanese, never translated) keeps the timeline's.
            var name = string.Join(" / ", c.Ids.Select(nameOf).Where(n => n.Length > 0 && !IsKana(n)).Distinct());
            if (name.Length == 0)
                name = c.Label;
            return new BossCast(Math.Max(0, c.Starts ? c.At : c.At - seconds), c.Source ?? Boss, c.Ids[0], name, seconds);
        });
        return Normalize(casts);
    }

    private static bool IsKana(string name) => name.Any(ch => ch is >= '\u3040' and <= '\u30FF');
}
