using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using DpsInServerBar.Combat;
using DpsInServerBar.Display;
using DpsInServerBar.Native;
using DpsInServerBar.Tracking;
using DpsInServerBar.UI;
using DpsInServerBar.Ultimates;

namespace DpsInServerBar.Windows;

/// <summary>The History tab: filters, the pull list.</summary>
public sealed partial class MainWindow
{
    private (int Revision, ContentCategory Categories, string Filter, int Phase) historyListKey;
    private List<PullRecord>? historyInCategories;
    private List<PullRecord>? historyOfFight;
    private List<PullRecord>? historyVisible;

    private void DrawHistory()
    {
        var pulls = plugin.History.Shown;
        if (pulls.Count == 0)
        {
            Theme.Hint(Loc.T("No pull recorded yet."));
            Theme.Hint(plugin.Configuration.RecordOnlyInDuties
                           ? Loc.T("Pulls are recorded inside duties only (see Settings > Pulls history).")
                           : Loc.T("Pulls shorter than the minimum duration are ignored."));
            fitHeight = ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y + ImGui.GetStyle().WindowPadding.Y;
            return;
        }

        var categories = ShowProgression ? plugin.Configuration.ProgressionCategories & ContentCategory.Progression : plugin.Configuration.HistoryCategories;
        // The phase picked belongs to the ultimate it was picked in.
        if (!historyPhaseFight.Equals(historyFilter, StringComparison.OrdinalIgnoreCase))
        {
            historyPhase = 0;
            historyPhaseFight = historyFilter;
        }

        // The filtered lists only change with the history or the filters: not built again on every frame.
        var listKey = (plugin.History.Revision, categories, historyFilter, historyPhase);
        if (listKey != historyListKey || historyInCategories is null || historyOfFight is null || historyVisible is null)
        {
            historyListKey = listKey;
            historyInCategories = pulls.Where(p => (plugin.ContentCategories.Of(p.TerritoryId) & categories) != 0).ToList();
            historyOfFight = historyInCategories
                .Where(p => historyFilter.Length == 0 || Progression.Encounter(p).Equals(historyFilter, StringComparison.OrdinalIgnoreCase))
                .ToList();
            historyVisible = historyOfFight.Where(p => historyPhase == 0 || Progression.Phase(p) == historyPhase).ToList();
        }

        var inCategories = historyInCategories;

        // The filters, with a little room around and between them.
        ImGui.Dummy(new Vector2(0, Theme.Px(5)));
        DrawCategoryFilter(pulls);
        ImGui.Dummy(new Vector2(0, Theme.Px(2)));
        DrawHistoryFilter(inCategories);
        DrawPhaseFilter(historyOfFight);
        ImGui.Dummy(new Vector2(0, Theme.Px(3)));

        if (ShowProgression)
        {
            DrawProgression(inCategories);
            return;
        }

        var visible = historyVisible;

        var selected = pulls.FirstOrDefault(p => p.Id == selectedId);

        // Pull list: room for the headers and at least 3 pulls, even in a small window. Without a selected pull it
        // takes all the room left (the details would be empty), with one it leaves most of the room to the details.
        var style = ImGui.GetStyle();
        float ListHeight(int rows) => ImGui.GetTextLineHeight() + style.CellPadding.Y * 2
                                      + rows * (ImGui.GetFrameHeight() + style.CellPadding.Y * 2)
                                      + style.ScrollbarSize + style.WindowPadding.Y * 2 + Theme.Px(2);
        var minHeight = ListHeight(3);
        var fullHeight = Math.Max(minHeight, ListHeight(visible.Count)); // every pull shown: no taller than that
        var avail = ImGui.GetContentRegionAvail().Y;
        var listHeight = selected is null
            ? Math.Max(avail - ImGui.GetTextLineHeightWithSpacing() - style.ItemSpacing.Y, minHeight)
            : Math.Max(minHeight, avail - detailsHeight - style.ItemSpacing.Y);
        // With a pull selected, the list stays at its smallest until all the details below fit; past that, all the
        // extra room goes to the list (the details keep their size, the graph its smallest height).
        pullListExtra = Math.Min(pullListExtra, Math.Max(0, fullHeight - listHeight));
        var shown = Math.Min(listHeight + pullListExtra, fullHeight);
        // During a screenshot the list keeps the height it had when it was asked for, while the window grows.
        var frozen = shot.Holding && shotPullListHeight is not null;
        if (frozen)
            shown = shotPullListHeight!.Value;
        else
            (pullListHeight, pullListFullHeight) = (shown, fullHeight);

        Ambience.OccludeNext(new Vector2(-1, shown));
        using (var child = ImRaii.Child("##pulllist", new Vector2(-1, shown), true))
        {
            if (child)
                DrawPullTable(visible);
        }

        DrawPullListGrip();

        // Where what follows the list would start with every pull shown: the window needs no more than that.
        var afterFullList = ImGui.GetCursorPosY() + (frozen ? 0 : fullHeight - shown);
        if (selected is null)
        {
            Theme.Hint(Loc.T("Select a pull to see its details. Tick \"vs\" on another one to compare."));
            fitHeight = afterFullList + ImGui.GetTextLineHeight() + style.WindowPadding.Y;
            return;
        }

        var compare = pulls.FirstOrDefault(p => p.Id == compareId && p.Id != selectedId);
        DrawPullDetails(selected, compare);
        fitHeight = afterFullList + detailsHeight + style.WindowPadding.Y;
    }

    /// <summary>
    /// One chip per kind of content, with the number of pulls in each: one kind at a time, or All. The Progression tab
    /// has its own choice, among the content with a real progression only.
    /// </summary>
    private void DrawCategoryFilter(IReadOnlyList<PullRecord> pulls)
    {
        var config = plugin.Configuration;
        var offered = ShowProgression ? ContentCategory.Progression : ContentCategory.All;
        var selected = ShowProgression ? config.ProgressionCategories : config.HistoryCategories;
        void Set(ContentCategory value)
        {
            if (ShowProgression)
                config.ProgressionCategories = value;
            else
                config.HistoryCategories = value;
            config.Save();
        }

        var counts = pulls.GroupBy(p => plugin.ContentCategories.Of(p.TerritoryId)).ToDictionary(g => g.Key, g => g.Count());

        var all = (selected & offered) == offered;
        var first = true;
        foreach (var (category, label) in ContentCategories.Labels.Where(l => (offered & l.Category) != 0))
        {
            // Wrap to the next line when the chip would not fit.
            var text = $"{label} ({counts.GetValueOrDefault(category)})";
            var width = ImGui.CalcTextSize(text).X + Theme.Px(20);
            if (!first)
            {
                ImGui.SameLine(0, Theme.Px(4));
                if (ImGui.GetContentRegionAvail().X < width)
                    ImGui.NewLine();
            }

            first = false;
            // Clicking a kind shows it alone.
            if (Theme.Chip(text, !all && (selected & category) != 0))
                Set(category);
        }

        ImGui.SameLine(0, Theme.Px(4));
        if (Theme.Chip($"{Loc.T("All")} ({pulls.Count(p => (plugin.ContentCategories.Of(p.TerritoryId) & offered) != 0)})##kinds", all))
            Set(offered);
    }

    /// <summary>
    /// With an ultimate picked, one chip per phase reached, with the number of pulls that ended in it: one phase at a
    /// time, or All.
    /// </summary>
    private void DrawPhaseFilter(IReadOnlyList<PullRecord> pulls)
    {
        if (historyFilter.Length == 0 || pulls.Count == 0 || !Progression.IsUltimate(pulls[0].TerritoryId))
            return;

        var territory = pulls[0].TerritoryId;
        var counts = pulls.GroupBy(Progression.Phase).ToDictionary(g => g.Key, g => g.Count());
        var phases = Math.Max(counts.Keys.Max(), UltimateTracker.FightFor(territory)?.Phases.Count ?? 0);

        ImGui.Dummy(new Vector2(0, Theme.Px(2)));
        var first = true;
        for (var n = 1; n <= phases; n++)
        {
            var text = $"{UltimateDefinitions.Label(territory, n)} ({counts.GetValueOrDefault(n)})";
            var width = ImGui.CalcTextSize(text).X + Theme.Px(20);
            if (!first)
            {
                ImGui.SameLine(0, Theme.Px(4));
                if (ImGui.GetContentRegionAvail().X < width)
                    ImGui.NewLine();
            }

            first = false;
            if (Theme.Chip($"{text}##phase{n}", historyPhase == n))
                historyPhase = n;
        }

        ImGui.SameLine(0, Theme.Px(4));
        if (Theme.Chip($"{Loc.T("All")} ({pulls.Count})##phases", historyPhase == 0))
            historyPhase = 0;
    }

    /// <summary>A button by the search of the fights: the expansions to show in the list, to tick.</summary>
    private void DrawExpansionFilter(IReadOnlyList<PullRecord> pulls)
    {
        var config = plugin.Configuration;
        var filtered = config.HiddenExpansions.Count > 0;
        if (Theme.IconButton("expansions", FontAwesomeIcon.Filter, Loc.T("Expansions shown"), filtered ? Theme.Gold : null))
            ImGui.OpenPopup("##expansions");

        using var popup = ImRaii.Popup("##expansions");
        if (!popup)
            return;

        ImGui.TextColored(Theme.TextMuted, Loc.T("Expansions shown"));
        var counts = pulls.GroupBy(p => plugin.ContentCategories.ReleaseOf(p.TerritoryId).Expansion).ToDictionary(g => g.Key, g => g.Count());
        foreach (var (id, name) in plugin.ContentCategories.Expansions().Reverse())
        {
            var shown = !config.HiddenExpansions.Contains(id);
            if (Theme.Checkbox($"{name} ({counts.GetValueOrDefault(id)})##ex{id}", ref shown))
            {
                if (shown)
                    config.HiddenExpansions.Remove(id);
                else
                    config.HiddenExpansions.Add(id);
                config.Save();
            }
        }

        if (filtered && ImGui.Button(Loc.T("Show them all")))
        {
            config.HiddenExpansions.Clear();
            config.Save();
        }
    }

    private void DrawHistoryFilter(IReadOnlyList<PullRecord> pulls)
    {
        // The fights go by their instance (with the fight's name when the instance has two, e.g. a door boss); an
        // ultimate by its own name (its instance has a meaningless name, e.g. "Liminal Space").
        var firstTerritory = pulls.Where(p => Progression.Encounter(p).Length > 0)
                                  .GroupBy(Progression.Encounter, StringComparer.OrdinalIgnoreCase)
                                  .ToDictionary(g => g.Key, g => g.First().TerritoryId, StringComparer.OrdinalIgnoreCase);
        var zoneOf = pulls.Where(p => Progression.Encounter(p).Length > 0)
                          .GroupBy(Progression.Encounter, StringComparer.OrdinalIgnoreCase)
                          .ToDictionary(g => g.Key,
                                        g => Progression.IsUltimate(g.First().TerritoryId)
                                                 ? g.Key
                                                 : g.Select(p => p.Zone).FirstOrDefault(z => z.Length > 0) ?? g.Key,
                                        StringComparer.OrdinalIgnoreCase);
        string Label(string title)
        {
            // Unreal, extreme, savage and ultimate fights by their own name ("The Unmaking EX (Enuo)", "... (M12S)").
            if (firstTerritory.TryGetValue(title, out var territory) && plugin.ContentCategories.DisplayName(territory, title) is { } shown)
                return shown;
            if (!zoneOf.TryGetValue(title, out var zone))
                return title;
            zone = char.ToUpperInvariant(zone[0]) + zone[1..];
            return zoneOf.Values.Count(z => z.Equals(zoneOf[title], StringComparison.OrdinalIgnoreCase)) > 1 ? $"{zone} ({title})" : zone;
        }

        // By kind of content (hardest first, as the filters), the latest released first, in the expansions shown.
        var config = plugin.Configuration;
        var territoryOf = pulls.Where(p => Progression.Encounter(p).Length > 0)
                               .GroupBy(Progression.Encounter, StringComparer.OrdinalIgnoreCase)
                               .ToDictionary(g => g.Key, g => g.First().TerritoryId, StringComparer.OrdinalIgnoreCase);
        var pullCounts = pulls.Where(p => Progression.Encounter(p).Length > 0)
                              .GroupBy(Progression.Encounter, StringComparer.OrdinalIgnoreCase)
                              .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var titles = zoneOf.Keys
                           .Select(t => (Title: t, Territory: territoryOf[t], Category: plugin.ContentCategories.Of(territoryOf[t]),
                                         Release: plugin.ContentCategories.ReleaseOf(territoryOf[t])))
                           .Where(t => !config.HiddenExpansions.Contains(t.Release.Expansion))
                           .OrderBy(t => ContentCategories.Order(t.Category))
                           .ThenByDescending(t => t.Release.Expansion).ThenByDescending(t => t.Release.Release)
                           .ThenBy(t => Label(t.Title))
                           .ToList();

        ImGui.SetNextItemWidth(Theme.Px(260));
        using (var combo = ImRaii.Combo(Loc.T("Instance"), historyFilter.Length == 0 ? Loc.T("All") : Label(historyFilter),
                                        ImGuiComboFlags.HeightLarge))
        {
            if (combo)
            {
                // Type to filter the fights.
                if (ImGui.IsWindowAppearing())
                {
                    encounterSearch = string.Empty;
                    ImGui.SetKeyboardFocusHere();
                }

                // A fixed width: the list sizes itself to its content, a width taken from it would grow it at each frame.
                ImGui.SetNextItemWidth(Theme.Px(260) - ImGui.GetFrameHeight() - ImGui.GetStyle().ItemSpacing.X);
                Theme.InputTextWithHint("##encountersearch", Loc.T("Search a fight"), ref encounterSearch, 64);
                ImGui.SameLine();
                DrawExpansionFilter(pulls);

                encounterFlow.Begin(encounterSearch);
                if (encounterSearch.Length == 0 && ImGui.Selectable($"{Loc.T("All")} ({pulls.Count})", historyFilter.Length == 0))
                    historyFilter = string.Empty;
                var category = ContentCategory.None;
                foreach (var (title, _, kind, _) in titles)
                {
                    if (encounterSearch.Length > 0 && !Label(title).Contains(encounterSearch, StringComparison.OrdinalIgnoreCase)
                        && !title.Contains(encounterSearch, StringComparison.OrdinalIgnoreCase))
                        continue;

                    // A title above the fights of each kind of content.
                    if (kind != category)
                    {
                        category = kind;
                        var header = $"— {ContentCategories.Labels.FirstOrDefault(l => l.Category == kind).Label ?? Loc.T("Other")} —";
                        encounterFlow.Row(header);
                        ImGui.TextColored(Theme.Gold, header);
                    }

                    var entry = $"  {Label(title)} ({pullCounts.GetValueOrDefault(title)})";
                    encounterFlow.Row(entry);
                    if (ImGui.Selectable($"{entry}##{title}", title.Equals(historyFilter, StringComparison.OrdinalIgnoreCase)))
                        historyFilter = title;
                }

                encounterFlow.End();
                if (titles.Count == 0 && zoneOf.Count > 0)
                    ImGui.TextDisabled(Loc.T("No fight in the expansions shown."));
            }
        }

        // Only the pulls the filters show; everything when nothing is filtered out.
        var shown = historyVisible ?? [];
        var everything = shown.Count >= plugin.History.Shown.Count;
        var label = everything ? Loc.T("Clear all") : Loc.F("Clear shown ({0})", shown.Count);
        ImGui.SameLine(ImGui.GetWindowContentRegionMax().X - ImGui.CalcTextSize(label).X - Theme.Px(20));
        using (ImRaii.Disabled(!ImGui.GetIO().KeyCtrl || shown.Count == 0))
        {
            if (Theme.GhostButton(label))
            {
                if (everything)
                    plugin.History.Clear();
                else
                {
                    // The hidden trash of the same dungeon runs goes with their bosses.
                    var runs = shown.Select(p => p.InstanceRun).OfType<Guid>().ToHashSet();
                    plugin.History.Remove(shown.Select(p => p.Id)
                                               .Concat(plugin.History.Pulls.Where(p => p.Trash && p.InstanceRun is { } run && runs.Contains(run)).Select(p => p.Id))
                                               .ToHashSet());
                }
                selectedId = compareId = null;
            }
        }

        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Theme.Tooltip(everything
                              ? Loc.T("Hold Ctrl to delete the whole history.")
                              : Loc.T("Hold Ctrl to delete the pulls shown by the filters (the others are kept)."));
    }

    private readonly SearchFlow encounterFlow = new();

    /// <summary>A grip under the pull list: drag it down to make the list taller, double-click to bring it back.</summary>
    private void DrawPullListGrip()
    {
        var spacing = ImGui.GetStyle().ItemSpacing.Y;
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() - spacing); // right under the list
        var pos = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var height = Theme.Px(8);
        ImGui.InvisibleButton("##pulllistgrip", new Vector2(width, height));
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        if (hovered || active)
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeNs);
        if (active)
            pullListExtra = Math.Max(0, pullListExtra + ImGui.GetIO().MouseDelta.Y);
        if (hovered && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
            pullListExtra = 0;
        if (hovered)
            Theme.Tooltip(Loc.T("Drag to make the list taller, double-click to reset it."));

        var mid = new Vector2(pos.X + width / 2, pos.Y + height / 2);
        var color = Theme.U32(active ? Theme.Gold : hovered ? Theme.TextMuted : Theme.Line);
        for (var i = -1; i <= 1; i += 2)
        {
            var y = mid.Y + i * Theme.Px(1.5f);
            ImGui.GetWindowDrawList().AddLine(new Vector2(mid.X - Theme.Px(18), y), new Vector2(mid.X + Theme.Px(18), y), color, Theme.Px(1));
        }
    }

    private int bestPullsRevision = -1;
    private HashSet<Guid> bestPulls = [];

    /// <summary>The pulls in the order of the header clicked (the table's sort), the newest first by default.</summary>
    private unsafe List<PullRecord> SortPulls(List<PullRecord> pulls)
    {
        var specs = ImGui.TableGetSortSpecs();
        if (specs.Handle == null || specs.SpecsCount == 0)
            return pulls;

        var spec = specs.Specs;
        var ascending = spec.SortDirection == ImGuiSortDirection.Ascending;
        Func<PullRecord, IComparable> key = spec.ColumnIndex switch
        {
            1 => p => FightName(p),
            2 => p => p.PhaseSeconds ?? p.DurationSeconds,
            3 => p => (int)p.Outcome,
            4 => p => p.Outcome == PullOutcome.Kill ? -1 : p.BossHpLeft ?? 2,
            5 => p => p.Job,
            6 => p => p.YourDps,
            7 => p => p.YourRdps ?? -1,
            8 => p => p.PartyDps,
            9 => p => p.PartySize > 1 && p.Rank > 0 ? p.Rank : int.MaxValue,
            _ => p => p.StartUtc,
        };
        return ascending ? pulls.OrderBy(key).ThenBy(p => p.StartUtc).ToList() : pulls.OrderByDescending(key).ThenByDescending(p => p.StartUtc).ToList();
    }

    // The texts of the pull table's cells, shared by the rows and the columns' widths.
    private string EncounterText(PullRecord p) =>
        Progression.IsUltimate(p.TerritoryId) ? $"{FightName(p)} · {UltimateDefinitions.Label(p.TerritoryId, Progression.Phase(p))}" : FightName(p);

    private static string TimeText(PullRecord p) => NumberFormat.Duration(TimeSpan.FromSeconds(p.PhaseSeconds ?? p.DurationSeconds));

    private static string HpText(PullRecord p) =>
        p.Outcome == PullOutcome.Kill ? Loc.T("Kill") : p.BossHpLeft is { } hpLeft ? $"{hpLeft:0.0%}" : "-";

    private static string RdpsText(PullRecord p) => p.YourRdps is { } rd ? NumberFormat.Format(rd, NumberStyle.Grouped) : "-";

    private static string RankText(PullRecord p) => p.PartySize > 1 && p.Rank > 0 ? $"{p.Rank}/{p.PartySize}" : "-";

    // Width of the content of each sortable column: its header (with the sort arrow) and its widest cell.
    private float[] ColumnWidths(List<PullRecord> pulls, string[] headers)
    {
        var arrow = ImGui.GetFontSize() + ImGui.GetStyle().ItemInnerSpacing.X;
        var widths = headers.Select(h => ImGui.CalcTextSize(h).X + arrow).ToArray();
        float Width(string text) => ImGui.CalcTextSize(text).X;
        var badge = Theme.Px(14);
        var star = Theme.Px(16);
        var iconSize = ImGui.GetTextLineHeight();
        widths[0] = Math.Max(widths[0], Width("00/00 00:00"));
        widths[3] = Math.Max(widths[3], Math.Max(Width(Loc.T("Kill")), Width(Loc.T("Wipe"))) + badge);
        foreach (var p in pulls)
        {
            widths[1] = Math.Max(widths[1], Width(EncounterText(p)));
            widths[2] = Math.Max(widths[2], Width(TimeText(p)));
            widths[4] = Math.Max(widths[4], Width(HpText(p)));
            widths[5] = Math.Max(widths[5], JobInfo.PlayerIconWidth(p.Job, iconSize) + Theme.Px(4) + Width(p.Job));
            widths[6] = Math.Max(widths[6], Width(NumberFormat.Format(p.YourDps, NumberStyle.Grouped)) + (bestPulls.Contains(p.Id) ? star : 0));
            widths[7] = Math.Max(widths[7], Width(RdpsText(p)));
            widths[8] = Math.Max(widths[8], Width(NumberFormat.Format(p.PartyDps, NumberStyle.Grouped)));
            widths[9] = Math.Max(widths[9], Width(RankText(p)));
        }

        return widths;
    }

    private void DrawPullTable(List<PullRecord> pulls)
    {
        // Scrolls sideways in a narrow window rather than squashing the columns. A click on a header sorts by it.
        const ImGuiTableFlags flags = ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.ScrollX
                                      | ImGuiTableFlags.ScrollY | ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.PadOuterX
                                      | ImGuiTableFlags.Sortable;
        // Every column at least as wide as its header and its widest value: the spare room is shared between them in
        // proportion, and only when they do not all fit does the table scroll sideways.
        var headers = new[]
        {
            Loc.T("When"), Loc.T("Encounter"), Loc.T("Time"), Loc.T("Result"), Loc.T("Boss HP"), Loc.T("Job"), Loc.T("DPS"),
            Loc.T("rDPS"), Loc.T("pDPS"), Loc.T("Rank"),
        };
        var widths = ColumnWidths(pulls, headers);
        var style = ImGui.GetStyle();
        var vsWidth = Math.Max(ImGui.GetFrameHeight(), ImGui.CalcTextSize(Loc.T("vs")).X);
        var deleteWidth = Theme.IconButtonWidth(FontAwesomeIcon.TrashAlt);
        var needed = widths.Sum() + vsWidth + deleteWidth + style.CellPadding.X * 2 * 12 + Theme.Px(2);
        var fits = ImGui.GetContentRegionAvail().X - style.ScrollbarSize - style.FrameBorderSize * 2;
        using var table = Theme.Table("##pulls", 12, flags, new Vector2(-1, -1), needed > fits ? needed : 0);
        if (!table)
            return;

        ImGui.TableSetupScrollFreeze(1, 1); // the date and the headers stay visible while scrolling
        for (var i = 0; i < headers.Length; i++)
        {
            var columnFlags = ImGuiTableColumnFlags.WidthStretch;
            if (i == 0)
                columnFlags |= ImGuiTableColumnFlags.DefaultSort | ImGuiTableColumnFlags.PreferSortDescending;
            ImGui.TableSetupColumn(headers[i], columnFlags, widths[i]);
        }

        ImGui.TableSetupColumn(Loc.T("vs"), ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoSort, vsWidth);
        ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoSort, deleteWidth);
        ImGui.TableHeadersRow();
        pulls = SortPulls(pulls);

        // Rows as tall as the checkbox and the delete button, everything else centered on that height.
        var rowHeight = ImGui.GetFrameHeight();
        var iconSize = ImGui.GetTextLineHeight();
        var framePadding = ImGui.GetStyle().FramePadding.Y;
        using var selectableAlign = ImRaii.PushStyle(ImGuiStyleVar.SelectableTextAlign, new Vector2(0, 0.5f));

        void Text(string text, Vector4? color = null)
        {
            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(color ?? Theme.Text, text);
        }

        // The best pull (your DPS) of each fight, starred; the rows arriving one after the other when the list opens.
        if (bestPullsRevision != plugin.History.Revision)
        {
            bestPullsRevision = plugin.History.Revision;
            bestPulls = plugin.History.Shown.Where(p => p.Outcome == PullOutcome.Kill && p.YourDps > 0)
                              .GroupBy(p => p.Title, StringComparer.OrdinalIgnoreCase)
                              .Select(g => g.MaxBy(p => p.YourDps)!.Id).ToHashSet();
        }

        Guid? toDelete = null;
        foreach (var p in pulls)
        {
            using var id = ImRaii.PushId(p.Id.ToString());
            ImGui.TableNextRow(ImGuiTableRowFlags.None, rowHeight);

            ImGui.TableNextColumn();
            if (ImGui.Selectable(p.StartUtc.ToLocalTime().ToString("dd/MM HH:mm"), p.Id == selectedId,
                                 ImGuiSelectableFlags.SpanAllColumns | ImGuiSelectableFlags.AllowItemOverlap, new Vector2(0, rowHeight)))
            {
                selectedId = p.Id;
            }

            Text(EncounterText(p));
            // In an ultimate, the time in the phase reached (the whole pull on hover).
            Text(TimeText(p), Theme.TextMuted);
            if (p.PhaseSeconds is not null && ImGui.IsItemHovered())
                Theme.Tooltip(Loc.F("Time in {0}. Whole pull: {1}", UltimateDefinitions.Label(p.TerritoryId, Progression.Phase(p)),
                                       NumberFormat.Duration(TimeSpan.FromSeconds(p.DurationSeconds))));
            ImGui.TableNextColumn();
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() + framePadding - Theme.Px(1));
            switch (p.Outcome)
            {
                case PullOutcome.Kill:
                    Theme.Badge(Loc.T("Kill"), Theme.Good);
                    break;
                case PullOutcome.Wipe:
                    Theme.Badge(Loc.T("Wipe"), Theme.Bad);
                    break;
                default:
                    ImGui.SetCursorPosY(ImGui.GetCursorPosY() + Theme.Px(1));
                    ImGui.TextColored(Theme.TextFaint, "-");
                    break;
            }

            // Boss HP left when the pull ended (of the phase reached, in an ultimate), or Kill.
            Text(HpText(p), p.Outcome == PullOutcome.Kill ? Theme.Good : p.BossHpLeft is not null ? Theme.TextMuted : Theme.TextFaint);

            // The icon is drawn by hand next to text aligned like the other cells (the row's text baseline also
            // applies to anything placed after an image, which pushed the text down).
            ImGui.TableNextColumn();
            var cell = ImGui.GetCursorScreenPos();
            var iconWidth = JobInfo.DrawPlayerIconAt(p.Job, cell with { Y = cell.Y + framePadding }, iconSize);
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + iconWidth + Theme.Px(4));
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(p.Job);
            Text(NumberFormat.Format(p.YourDps, NumberStyle.Grouped));
            if (bestPulls.Contains(p.Id))
            {
                ImGui.SameLine(0, Theme.Px(6));
                var at = ImGui.GetCursorScreenPos() + new Vector2(Theme.Px(5), rowHeight / 2);
                Shapes.Star(ImGui.GetWindowDrawList(), at, Theme.Px(5), Theme.GoldBright, p.Id.GetHashCode() % 7);
                ImGui.Dummy(new Vector2(Theme.Px(10), 0));
                if (ImGui.IsItemHovered())
                    Theme.Tooltip(Loc.T("Your best pull on this fight"));
            }

            Text(RdpsText(p));
            Text(NumberFormat.Format(p.PartyDps, NumberStyle.Grouped));
            Text(RankText(p), Theme.TextMuted);

            ImGui.TableNextColumn();
            var isCompare = compareId == p.Id;
            if (Theme.Checkbox("##cmp", ref isCompare))
                compareId = isCompare ? p.Id : null;
            if (ImGui.IsItemHovered())
                Theme.Tooltip(Loc.T("Compare the selected pull with this one."));

            ImGui.TableNextColumn();
            var deleteClicked = Theme.IconButton("del", FontAwesomeIcon.TrashAlt, Loc.T("Delete this pull (hold Ctrl)"), Theme.TextFaint);
            if (deleteClicked && ImGui.GetIO().KeyCtrl)
                toDelete = p.Id;
        }

        if (toDelete is { } del)
        {
            plugin.History.Remove(del);
            if (selectedId == del)
                selectedId = null;
            if (compareId == del)
                compareId = null;
        }
    }
}
