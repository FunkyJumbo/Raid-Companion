using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using DpsInServerBar.Tracking;
using DpsInServerBar.UI;

namespace DpsInServerBar.Windows;

/// <summary>
/// The popup picking the fight of a new mitigation plan: every ultimate, savage, extreme and criterion fight of the
/// game, pulled or not, filtered like the History (kind, expansions, search).
/// </summary>
public sealed class FightPicker
{
    private sealed record Fight(uint Territory, string Encounter, string Label, ContentCategory Kind, uint Expansion, uint Release);

    private readonly Plugin plugin;
    private readonly SearchFlow flow = new();
    private List<Fight> fights = [];
    private string search = string.Empty;
    private string builtFor = string.Empty;

    public FightPicker(Plugin plugin) => this.plugin = plugin;

    private Configuration Config => plugin.Configuration;

    /// <summary>Draws the popup <paramref name="id"/> when open; <paramref name="picked"/> gets the territory, the fight's
    /// name and your pulls of it (empty when never pulled).</summary>
    public void Draw(string id, string title, Action<uint, string, List<PullRecord>> picked)
    {
        using var popup = ImRaii.Popup(id);
        if (!popup)
            return;

        if (ImGui.IsWindowAppearing())
        {
            search = string.Empty;
            Build();
            ImGui.SetKeyboardFocusHere();
        }

        var pulls = plugin.History.Shown.GroupBy(p => p.TerritoryId).ToDictionary(g => g.Key, g => g.ToList());
        var width = Theme.Px(440);

        ImGui.TextColored(Theme.TextMuted, title);
        ImGui.SetNextItemWidth(width - ImGui.GetFrameHeight() - ImGui.GetStyle().ItemSpacing.X);
        Theme.InputTextWithHint("##fightsearch", Loc.T("Search a fight"), ref search, 64);
        ImGui.SameLine();
        DrawExpansionFilter();

        var shown = fights.Where(f => !Config.PlanHiddenExpansions.Contains(f.Expansion)).ToList();
        DrawKindFilter(shown, width);

        var selected = Config.PlanFightKinds;
        var list = shown.Where(f => (selected & f.Kind) != 0
                                    && (search.Length == 0 || f.Label.Contains(search, StringComparison.OrdinalIgnoreCase)
                                        || f.Encounter.Contains(search, StringComparison.OrdinalIgnoreCase)))
                        .ToList();

        using var child = ImRaii.Child("##fightlist", new System.Numerics.Vector2(width, Theme.Px(380)));
        if (!child)
            return;

        flow.Begin(search);
        var kind = ContentCategory.None;
        foreach (var fight in list)
        {
            // A title above the fights of each kind of content.
            if (fight.Kind != kind)
            {
                kind = fight.Kind;
                var header = $"— {ContentCategories.Labels.First(l => l.Category == kind).Label} —";
                flow.Row(header);
                ImGui.TextColored(Theme.Gold, header);
            }

            var count = pulls.TryGetValue(fight.Territory, out var mine) ? mine.Count : 0;
            var entry = count > 0 ? $"  {fight.Label} ({count})" : $"  {fight.Label}";
            flow.Row(entry);
            if (ImGui.Selectable($"{entry}##{fight.Territory}"))
            {
                picked(fight.Territory, fight.Encounter, mine ?? []);
                ImGui.CloseCurrentPopup();
            }
        }

        flow.End();
        if (list.Count == 0)
            ImGui.TextDisabled(Loc.T("No fight matches these filters."));
    }

    // Every duty of the four kinds, once per territory: by kind (hardest first), the latest released first.
    private void Build()
    {
        if (builtFor == Loc.Code && fights.Count > 0)
            return;

        builtFor = Loc.Code;
        var duties = Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.ContentFinderCondition>(Loc.GameLanguage);
        var seen = new HashSet<uint>();
        var found = new List<Fight>();
        foreach (var duty in duties)
        {
            var territory = duty.TerritoryType.RowId;
            var name = duty.Name.ExtractText();
            if (territory == 0 || name.Length == 0 || !seen.Add(territory))
                continue;

            var kind = plugin.ContentCategories.Of(territory);
            if ((ContentCategory.Progression & kind) == 0)
                continue;

            name = char.ToUpperInvariant(name[0]) + name[1..];
            // The name the History gives the fight: the ultimate's (else its duty's: several bosses), the boss elsewhere.
            var boss = Ultimates.UltimateTracker.FightFor(territory)?.Name
                       ?? (kind == ContentCategory.Ultimate
                               ? null
                               : FightDefaults.All.LastOrDefault(d => d.TerritoryId == territory)?.Boss
                                 ?? FightTimeline.For(territory)?.Boss
                                 ?? plugin.History.Pulls.LastOrDefault(p => p.TerritoryId == territory)?.Title);
            var label = plugin.ContentCategories.DisplayName(territory, boss ?? string.Empty) ?? name;
            var (expansion, release) = plugin.ContentCategories.ReleaseOf(territory);
            found.Add(new Fight(territory, boss is { Length: > 0 } ? boss : name, label, kind, expansion, release));
        }

        fights = found.OrderBy(f => ContentCategories.Order(f.Kind))
                      .ThenByDescending(f => f.Expansion).ThenByDescending(f => f.Release)
                      .ThenBy(f => f.Label)
                      .ToList();
    }

    // One chip per kind, with its number of fights: one kind at a time, or All.
    private void DrawKindFilter(IReadOnlyList<Fight> shown, float width)
    {
        void Set(ContentCategory value)
        {
            Config.PlanFightKinds = value;
            Config.Save();
        }

        var counts = shown.GroupBy(f => f.Kind).ToDictionary(g => g.Key, g => g.Count());
        var all = (Config.PlanFightKinds & ContentCategory.Progression) == ContentCategory.Progression;
        var right = ImGui.GetCursorScreenPos().X + width;
        var first = true;

        // Wrap to the next line when the chip would not fit.
        void Place(string text)
        {
            if (!first)
            {
                ImGui.SameLine(0, Theme.Px(4));
                if (ImGui.GetCursorScreenPos().X + ImGui.CalcTextSize(text).X + Theme.Px(20) > right)
                    ImGui.NewLine();
            }

            first = false;
        }

        foreach (var (category, label) in ContentCategories.Labels.Where(l => (ContentCategory.Progression & l.Category) != 0))
        {
            var text = $"{label} ({counts.GetValueOrDefault(category)})";
            Place(text);
            if (Theme.Chip($"{text}##kind{(int)category}", !all && (Config.PlanFightKinds & category) != 0))
                Set(category);
        }

        var everything = $"{Loc.T("All")} ({shown.Count})";
        Place(everything);
        if (Theme.Chip($"{everything}##allkinds", all))
            Set(ContentCategory.Progression);
    }

    // A button by the search: the expansions to show, to tick.
    private void DrawExpansionFilter()
    {
        var hidden = Config.PlanHiddenExpansions;
        var filtered = hidden.Count > 0;
        if (Theme.IconButton("planexpansions", FontAwesomeIcon.Filter, Loc.T("Expansions shown"), filtered ? Theme.Gold : null))
            ImGui.OpenPopup("##planexpansions");

        using var popup = ImRaii.Popup("##planexpansions");
        if (!popup)
            return;

        ImGui.TextColored(Theme.TextMuted, Loc.T("Expansions shown"));
        var counts = fights.GroupBy(f => f.Expansion).ToDictionary(g => g.Key, g => g.Count());
        foreach (var (id, name) in plugin.ContentCategories.Expansions().Reverse())
        {
            var shown = !hidden.Contains(id);
            if (Theme.Checkbox($"{name} ({counts.GetValueOrDefault(id)})##planex{id}", ref shown))
            {
                if (shown)
                    hidden.Remove(id);
                else
                    hidden.Add(id);
                Config.Save();
            }
        }

        if (filtered && ImGui.Button(Loc.T("Show them all")))
        {
            hidden.Clear();
            Config.Save();
        }
    }
}
