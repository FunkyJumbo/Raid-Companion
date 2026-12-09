using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Bindings.ImPlot;
using DpsInServerBar.Display;
using DpsInServerBar.Tracking;
using DpsInServerBar.UI;

namespace DpsInServerBar.Windows;

/// <summary>Draws DPS curves (one point per second) with ImPlot, plus the settings shared by every graph.</summary>
public sealed class DpsGraph
{
    public readonly record struct Series(string Label, float[] Values);

    // Below this the graph is unreadable: the window scrolls instead.
    public const float MinHeight = 150;

    /// <summary>Height of the DPS and uptime graphs: always the same, so they stay readable.</summary>
    public static float Height => Theme.Px(250);

    // The legend's line above each plot (outside it, so it hides no point): added to the plot's height.
    private static float LegendRoom => ImGui.GetTextLineHeightWithSpacing() + Theme.Px(4);

    private static void SetupLegendAbove() => ImPlot.SetupLegend(ImPlotLocation.North, ImPlotLegendFlags.Outside | ImPlotLegendFlags.Horizontal);

    // Graphs zoomed into (mouse wheel, drag) and graphs under the mouse last frame, by plot id.
    private static readonly HashSet<string> Zoomed = [];
    private static readonly HashSet<string> Hovered = [];

    // Window of the uptime curve, in seconds: short enough to see when uptime was lost.
    private const int UptimeWindow = 3;

    public bool ShowUptime { get; set; }
    public bool ShowParty { get; set; }
    public bool ShowRolling { get; set; } = true;
    public bool ShowAverage { get; set; } = true;

    /// <summary>The rDPS curves next to the DPS ones (when the pull has them).</summary>
    public bool ShowRdps { get; set; }

    public void DrawOptions(int window)
    {
        var kind = ShowUptime ? 1 : 0;
        ImGui.SetNextItemWidth(90);
        if (ImGui.Combo("##graphkind", ref kind, Loc.T("DPS\0Uptime\0")))
            ShowUptime = kind == 1;

        if (ShowUptime)
        {
            ZoomHelp();
            return;
        }

        ImGui.SameLine();
        var party = ShowParty ? 1 : 0;
        ImGui.SetNextItemWidth(110);
        if (ImGui.Combo("##graphmetric", ref party, Loc.T("Personal\0Party\0")))
            ShowParty = party == 1;

        ImGui.SameLine();
        var rolling = ShowRolling;
        if (Theme.Checkbox(Loc.F("Rolling ({0}s)",window), ref rolling))
            ShowRolling = rolling;

        ImGui.SameLine();
        var average = ShowAverage;
        if (Theme.Checkbox(Loc.T("Encounter average"), ref average))
            ShowAverage = average;

        ImGui.SameLine();
        var rdps = ShowRdps;
        if (Theme.Checkbox(Loc.T("rDPS"), ref rdps))
            ShowRdps = rdps;
        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("The rDPS curves too, for the pulls recorded with it."));

        ZoomHelp();
    }

    private static void ZoomHelp()
    {
        ImGui.SameLine();
        Theme.HelpMarker(Loc.T("Mouse wheel on the graph to zoom in on a moment, drag to move along the fight, double click to see the whole fight again."));
    }

    // The axes' labels are not buttons: no light when hovered, no menu, no dragging them to the other side. The values
    // axis cannot be dragged either (it fits the curves by itself).
    private const ImPlotAxisFlags QuietAxis = ImPlotAxisFlags.NoHighlight | ImPlotAxisFlags.NoSideSwitch | ImPlotAxisFlags.NoMenus;
    private const ImPlotAxisFlags FixedAxis = QuietAxis | ImPlotAxisFlags.Lock;

    /// <summary>
    /// The time axis: the whole fight, unless the graph was zoomed into (mouse wheel or drag while hovered); a double
    /// click goes back to the whole fight. Never past the start or the end of the fight.
    /// </summary>
    private static void SetupTimeAxis(string id, double length)
    {
        length = Math.Max(length, 1);
        if (Hovered.Contains(id))
        {
            if (ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left))
                Zoomed.Remove(id);
            else if (ImGui.GetIO().MouseWheel != 0 || ImGui.IsMouseDragging(ImGuiMouseButton.Left))
                Zoomed.Add(id);
        }

        Lengths[id] = length;
        if (!Zoomed.Contains(id))
            ImPlot.SetupAxisLimits(ImAxis.X1, 0, length, ImPlotCond.Always);
        else if (Panned.Remove(id, out var to))
            ImPlot.SetupAxisLimits(ImAxis.X1, to.Min, to.Max, ImPlotCond.Always); // moved with the scrollbar under it
        ImPlot.SetupAxisLimitsConstraints(ImAxis.X1, 0, length);
    }

    // Per zoomable graph: the whole fight's length, the part shown (last frame), and where its scrollbar moved it.
    private static readonly Dictionary<string, double> Lengths = new();
    private static readonly Dictionary<string, (double Min, double Max)> Shown = new();
    private static readonly Dictionary<string, (double Min, double Max)> Panned = new();

    /// <summary>Zoomed in: a scrollbar under the graph (call after EndPlot), its thumb the part of the fight shown.</summary>
    private static void DrawPan(string id)
    {
        if (!Zoomed.Contains(id) || !Lengths.TryGetValue(id, out var length) || !Shown.TryGetValue(id, out var shown))
            return;
        var span = shown.Max - shown.Min;
        if (span >= length - 1e-6)
            return;

        var pos = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var start = PanBar.Draw($"{id}pan", pos, width, length, shown.Min, span);
        if (Math.Abs(start - shown.Min) > 1e-9)
            Panned[id] = (start, start + span);
    }

    /// <summary>Remembers whether the mouse is over the plot, for <see cref="SetupTimeAxis"/> next frame (call before EndPlot).</summary>
    private static void TrackHover(string id)
    {
        var limits = ImPlot.GetPlotLimits();
        Shown[id] = (limits.X.Min, limits.X.Max);
        if (ImPlot.IsPlotHovered())
            Hovered.Add(id);
        else
            Hovered.Remove(id);
    }

    /// <summary>The DPS curves of a cumulative timeline, and the rDPS ones when asked and given.</summary>
    public void AddCurves(List<Series> series, string prefix, double[] cumulative, int window, double[]? rdpsCumulative)
    {
        AddCurves(series, prefix, cumulative, window);
        if (ShowRdps && rdpsCumulative is { Length: > 1 })
            AddCurves(series, $"{prefix} {Loc.T("rDPS")}", rdpsCumulative, window);
    }

    /// <summary>Adds the curves of one cumulative-damage timeline according to the current options.</summary>
    public void AddCurves(List<Series> series, string prefix, double[] cumulative, int window)
    {
        if (cumulative.Length < 2)
            return;
        if (ShowRolling)
            series.Add(new Series(Loc.F("{0} rolling",prefix), Timeline.Rolling(cumulative, window)));
        if (ShowAverage)
            series.Add(new Series(Loc.F("{0} average",prefix), Timeline.Average(cumulative)));
    }

    /// <summary>
    /// GCD uptime over time: one curve per pull (gaps where nothing was targetable), plus the downtime of the first
    /// pull shaded, so that drops outside the shaded areas are real uptime losses.
    /// </summary>
    public static void DrawUptime(
        string id, IReadOnlyList<(string Label, float[] Available, float[] Active)> pulls, float height,
        IReadOnlyList<GcdGap>? gaps = null, IReadOnlyList<PartyDeath>? deaths = null, IReadOnlyList<PhaseMark>? phases = null)
    {
        if (pulls.Count == 0 || pulls[0].Available.Length < 2)
        {
            ImGui.TextDisabled(Loc.T("No uptime data for this fight."));
            return;
        }

        using var style = PushStyle();
        Ambience.OccludeNext(new Vector2(-1, height + LegendRoom));
        if (!ImPlot.BeginPlot(id, new Vector2(-1, height + LegendRoom), ImPlotFlags.NoMenus | ImPlotFlags.NoBoxSelect))
            return;

        // No vertical axis title: ImPlot draws it with glyphs the game font does not have. The ticks say "%".
        ImPlot.SetupAxes(Loc.T("Time (s)"), string.Empty, QuietAxis, ImPlotAxisFlags.NoLabel | FixedAxis);
        SetupLegendAbove();
        SetupTimeAxis(id, pulls.Max(p => p.Available.Length) - 1);
        // A little below 0, so that a curve at 0 is not hidden by the frame.
        ImPlot.SetupAxisLimits(ImAxis.Y1, -4, 105, ImPlotCond.Always);
        ImPlot.SetupAxisFormat(ImAxis.Y1, "%g%%");

        var downtime = Timeline.Downtime(pulls[0].Available);
        ImPlot.SetNextFillStyle(Theme.Alpha(Theme.TextFaint, 0.35f));
        ImPlot.PlotShaded(Loc.T("No target"), ref downtime[0], downtime.Length, 0, 1, 0, ImPlotShadedFlags.None, 0, sizeof(float));

        var index = 0;
        foreach (var (label, available, active) in pulls)
        {
            ImPlot.SetNextLineStyle(Theme.Series[index++ % Theme.Series.Length], 2f);
            var curve = Timeline.Uptime(available, active, UptimeWindow);
            if (curve.Length > 0)
                ImPlot.PlotLine(label, ref curve[0], curve.Length, 1, 0, ImPlotLineFlags.SkipNaN, 0, sizeof(float));
        }

        if (gaps is { Count: > 0 })
            DrawGaps(gaps);

        DrawDeaths(deaths);
        DrawPhaseMarks(phases);

        TrackHover(id);
        ImPlot.EndPlot();
        DrawPan(id);
    }

    /// <summary>The phases reached in an ultimate pull, as marks on its graphs (already in place, no drop-in); null elsewhere.</summary>
    public static List<PhaseMark>? PhaseMarksOf(PullRecord pull) =>
        pull.PhaseStarts.Count == 0
            ? null
            : pull.PhaseStarts.Select(p => new PhaseMark(p.AtSeconds, Ultimates.UltimateDefinitions.Label(pull.TerritoryId, p.Number), -100f))
                  .ToList();

    // Height of the GCD gap marks, near the bottom of the uptime graph.
    private const float GapLevel = 4;

    /// <summary>
    /// The GCD gaps of the first pull, as thick marks at the bottom of the uptime graph (one legend entry per cause,
    /// so each can be hidden), with the gap under the mouse in a tooltip.
    /// </summary>
    private static void DrawGaps(IReadOnlyList<GcdGap> gaps)
    {
        // Late presses are shown with the missed GCDs: one cause for players.
        foreach (var (clipping, label, color) in new[] { (false, Loc.T("No GCD"), Theme.Bad), (true, Loc.T("Clipping"), Theme.Warn) })
        {
            var ofKind = gaps.Where(g => (g.Kind == GcdGapKind.Clipping) == clipping).ToList();
            if (ofKind.Count == 0)
                continue;

            // Each gap is a segment from its start to its end; a short gap still gets a visible width.
            var xs = new float[ofKind.Count * 2];
            var ys = new float[ofKind.Count * 2];
            for (var i = 0; i < ofKind.Count; i++)
            {
                xs[i * 2] = (float)ofKind[i].AtSeconds;
                xs[i * 2 + 1] = (float)(ofKind[i].AtSeconds + Math.Max(ofKind[i].Seconds, 0.6));
                ys[i * 2] = ys[i * 2 + 1] = GapLevel;
            }

            ImPlot.SetNextLineStyle(color, 7f);
            ImPlot.PlotLine(label, ref xs[0], ref ys[0], xs.Length, ImPlotLineFlags.Segments, 0, sizeof(float));
        }

        if (!ImPlot.IsPlotHovered())
            return;

        var mouse = ImPlot.GetPlotMousePos();
        if (mouse.Y > 15)
            return;

        var hovered = gaps.Where(g => mouse.X >= g.AtSeconds - 1 && mouse.X <= g.AtSeconds + Math.Max(g.Seconds, 0.6) + 1)
                          .OrderByDescending(g => g.Seconds)
                          .FirstOrDefault();
        if (hovered is not null)
            Theme.Tooltip($"{NumberFormat.Duration(TimeSpan.FromSeconds(hovered.AtSeconds))}  {GapLabel(hovered.Kind)} {hovered.Seconds:0.0}s");
    }

    /// <summary>A vertical red line at each death (one legend entry, so they can be hidden), named in a tooltip on hover.</summary>
    private static void DrawDeaths(IReadOnlyList<PartyDeath>? deaths)
    {
        if (deaths is not { Count: > 0 })
            return;

        var xs = deaths.Select(d => (float)d.AtSeconds).ToArray();
        ImPlot.SetNextLineStyle(Theme.Alpha(Theme.Bad, 0.8f), 1.5f);
        ImPlot.PlotInfLines(Loc.T("Deaths"), ref xs[0], xs.Length, ImPlotInfLinesFlags.None, 0, sizeof(float));

        if (!ImPlot.IsPlotHovered())
            return;

        var mouse = ImPlot.GetPlotMousePos();
        var near = deaths.Where(d => Math.Abs(d.AtSeconds - mouse.X) <= 1.5).ToList();
        if (near.Count > 0)
            Theme.Tooltip(string.Join("\n", near.Select(d => Loc.F("{0}  {1} died: {2}",NumberFormat.Duration(TimeSpan.FromSeconds(d.AtSeconds)),Names.Show(d.Player),d.CauseText))));
    }

    /// <summary>
    /// How far each pull got (one point per pull, kills in green) and the best so far, against the pull number or the
    /// time spent in the instance; in an ultimate, one band per phase with its name. Returns the pull clicked, if any.
    /// </summary>
    // At most this many ticks along the X axis.
    private const int MaxTicks = 12;

    /// <summary>Ticks on whole pulls: every pull, or every 2, 5, 10... when there are many.</summary>
    private static (double[] Values, string[] Labels) PullTicks(double max)
    {
        var step = NiceStep(max / MaxTicks, [1, 2, 5, 10, 20, 25, 50, 100, 200, 250, 500, 1000]);
        var values = new List<double>();
        for (var v = 0.0; v <= max + 1e-9; v += step)
            values.Add(v);
        return (values.ToArray(), values.Select(v => ((int)v).ToString()).ToArray());
    }

    /// <summary>Ticks on round times in the instance (5 min, 15 min, 1 h...), labelled "45m", "1h", "1h30".</summary>
    private static (double[] Values, string[] Labels) HourTicks(double maxHours)
    {
        var stepMinutes = NiceStep(maxHours * 60 / MaxTicks, [1, 2, 5, 10, 15, 30, 60, 120, 180, 240, 360, 480, 720, 1440]);
        var values = new List<double>();
        for (var m = 0.0; m <= maxHours * 60 + 1e-9; m += stepMinutes)
            values.Add(m / 60);
        return (values.ToArray(), values.Select(h => HoursLabel(h * 60)).ToArray());
    }

    private static string HoursLabel(double minutes)
    {
        var total = (int)Math.Round(minutes);
        var (h, m) = (total / 60, total % 60);
        return h == 0 ? $"{m}m" : m == 0 ? $"{h}h" : $"{h}h{m:00}";
    }

    // The smallest step from the list at least as large as wanted (the largest one past the end).
    private static double NiceStep(double wanted, double[] steps) => steps.FirstOrDefault(s => s >= wanted, steps[^1]);

    public static int? DrawProgression(
        string id, IReadOnlyList<double> xs, string xLabel, IReadOnlyList<double?> scores, IReadOnlyList<bool> kills,
        double max, IReadOnlyList<string>? phases, float height, Func<int, string> describe, float reveal = 1f, PulseStar? mark = null)
    {
        if (scores.Count == 0)
            return null;

        using var style = PushStyle();
        Ambience.OccludeNext(new Vector2(-1, Math.Max(height, MinHeight) + LegendRoom));
        if (!ImPlot.BeginPlot(id, new Vector2(-1, Math.Max(height, MinHeight) + LegendRoom), ImPlotFlags.NoMenus | ImPlotFlags.NoBoxSelect | ImPlotFlags.NoMouseText))
            return null;

        var ultimate = phases is { Count: > 0 };
        ImPlot.SetupAxes(xLabel, ultimate ? Loc.T("Phase (boss HP taken)") : Loc.T("Boss HP taken %"), FixedAxis,
                         ImPlotAxisFlags.NoLabel | FixedAxis | (ultimate ? ImPlotAxisFlags.NoTickLabels : ImPlotAxisFlags.None));
        SetupLegendAbove();
        var xMin = 0.0; // the graph starts from nothing done, at 0
        var xMax = Math.Max(xs.Max(), xMin + 1);
        var margin = (xMax - xMin) * 0.02 + (xLabel == Loc.T("Pull") ? 0.3 : 0);
        ImPlot.SetupAxisLimits(ImAxis.X1, xMin, xMax + margin, ImPlotCond.Always);
        ImPlot.SetupAxisLimits(ImAxis.Y1, 0, max * 1.05, ImPlotCond.Always);

        // Readable ticks: whole pulls, or hours and minutes (not fractions of an hour).
        var (tickValues, tickLabels) = xLabel == Loc.T("Pull") ? PullTicks(xMax) : HourTicks(xMax);
        ImPlot.SetupAxisTicks(ImAxis.X1, ref tickValues[0], tickValues.Length, tickLabels);

        // Ultimate: phases in alternating bands, a line between them, each phase named in its band.
        if (ultimate)
        {
            for (var i = 0; i < phases!.Count; i++)
            {
                var top = new[] { i + 1f, i + 1f };
                ImPlot.SetNextFillStyle(Theme.Alpha(Theme.TextFaint, i % 2 == 0 ? 0.12f : 0.04f));
                ImPlot.PlotShaded($"##band{i}", ref top[0], 2, i, xMax + margin - xMin, xMin, ImPlotShadedFlags.None, 0, sizeof(float));
            }

            var bounds = Enumerable.Range(1, phases!.Count - 1).Select(i => (float)i).ToArray();
            if (bounds.Length > 0)
            {
                ImPlot.SetNextLineStyle(Theme.Alpha(Theme.Line, 0.9f), 1f);
                ImPlot.PlotInfLines("##phases", ref bounds[0], bounds.Length, ImPlotInfLinesFlags.Horizontal, 0, sizeof(float));
            }

            ImPlot.PushStyleColor(ImPlotCol.InlayText, Theme.TextMuted);
                for (var i = 0; i < phases.Count; i++)
                    ImPlot.PlotText(phases[i], xMin, i + 0.5, new Vector2(ImGui.CalcTextSize(phases[i]).X / 2 + 6, 0));
            ImPlot.PopStyleColor();
        }

        // Drawn as far as revealed: the curve traces itself when the view opens.
        var shown = Math.Clamp((int)MathF.Ceiling(scores.Count * Fx.Clamp01(reveal)), 1, scores.Count);
        var x = xs.Take(shown).Select(v => (float)v).ToArray();
        var ys = scores.Take(shown).Select(s => s is { } v ? (float)v : float.NaN).ToArray();
        var bestSoFar = new float[ys.Length];
        var best = float.NaN;
        for (var i = 0; i < ys.Length; i++)
        {
            if (!float.IsNaN(ys[i]) && (float.IsNaN(best) || ys[i] > best))
                best = ys[i];
            bestSoFar[i] = best;
        }

        // The first pull starts from 0 (no marker there): a segment from the origin to it.
        var first = Array.FindIndex(ys, y => !float.IsNaN(y));
        if (first >= 0)
        {
            var startX = new[] { 0f, x[first] };
            var startY = new[] { 0f, ys[first] };
            ImPlot.SetNextLineStyle(Theme.Series[0], 2f);
            ImPlot.PlotLine(Loc.T("Pull"), ref startX[0], ref startY[0], 2, ImPlotLineFlags.None, 0, sizeof(float));
        }

        ImPlot.SetNextLineStyle(Theme.Alpha(Theme.Good, 0.7f), 1.5f);
        ImPlot.PlotLine(Loc.T("Best so far"), ref x[0], ref bestSoFar[0], x.Length, ImPlotLineFlags.SkipNaN, 0, sizeof(float));

        ImPlot.SetNextLineStyle(Theme.Series[0], 2f);
        ImPlot.SetNextMarkerStyle(ImPlotMarker.Circle, 4f);
        ImPlot.PlotLine(Loc.T("Pull"), ref x[0], ref ys[0], x.Length, ImPlotLineFlags.SkipNaN, 0, sizeof(float));

        var killXs = x.Where((_, i) => kills[i] && !float.IsNaN(ys[i])).ToArray();
        var killYs = ys.Where((y, i) => kills[i] && !float.IsNaN(y)).ToArray();
        if (killXs.Length > 0)
        {
            ImPlot.SetNextMarkerStyle(ImPlotMarker.Diamond, 7f, Theme.Good, 1f, Theme.Good);
            ImPlot.PlotScatter(Loc.T("Kill"), ref killXs[0], ref killYs[0], killXs.Length, ImPlotScatterFlags.None, 0, sizeof(float));
        }

        // The tracing's head, and the star above the furthest pull once traced.
        var plotDl = ImPlot.GetPlotDrawList();
        ImPlot.PushPlotClipRect();
        if (reveal < 1 && Array.FindLastIndex(ys, y => !float.IsNaN(y)) is var head and >= 0)
            Fx.Glow(plotDl, ImPlot.PlotToPixels(x[head], ys[head]), Theme.Px(3), Theme.GoldBright, 1f);
        if (mark is not null && reveal >= 1 && !float.IsNaN(best) && Array.FindIndex(ys, y => !float.IsNaN(y) && y >= best) is var furthest and >= 0)
            mark.Draw(plotDl, ImPlot.PlotToPixels(x[furthest], ys[furthest]), Theme.Px(22), Theme.GoldBright, (furthest, best));
        ImPlot.PopPlotClipRect();

        int? clicked = null;
        if (ImPlot.IsPlotHovered())
        {
            // The pull nearest to the mouse, within a few pixels.
            var mouse = ImPlot.GetPlotMousePos().X;
            var index = Enumerable.Range(0, x.Length).MinBy(i => Math.Abs(x[i] - mouse));
            var perPixel = (xMax - xMin + margin) / Math.Max(ImPlot.GetPlotSize().X, 1);
            if (Math.Abs(x[index] - mouse) <= Math.Max(perPixel * 12, xLabel == Loc.T("Pull") ? 0.5 : 0))
            {
                Theme.Tooltip(describe(index));
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                    clicked = index;
            }
        }

        ImPlot.EndPlot();
        return clicked;
    }

    // Each phase's start: a gold line with the phase's name, dropping from above when it is new, a glint as it lands.
    private static void DrawPhaseMarks(IReadOnlyList<PhaseMark>? marks)
    {
        if (marks is not { Count: > 0 })
            return;
        var dl = ImPlot.GetPlotDrawList();
        var pos = ImPlot.GetPlotPos();
        var size = ImPlot.GetPlotSize();
        ImPlot.PushPlotClipRect();
        foreach (var mark in marks)
        {
            var x = ImPlot.PlotToPixels(mark.Seconds, 0).X;
            if (x < pos.X || x > pos.X + size.X)
                continue;
            var age = Fx.Enabled ? Fx.Now - mark.At : 10f;
            var k = Fx.EaseOut(age / 0.45f);
            var top = pos.Y + Theme.Px(2) - (1 - k) * Theme.Px(40);
            var alpha = 0.3f + 0.7f * k;
            dl.AddLine(new Vector2(x, top), new Vector2(x, pos.Y + size.Y), Theme.U32(Theme.Gold, 0.55f * alpha), Theme.Px(1.5f));
            dl.AddTriangleFilled(new Vector2(x - Theme.Px(5), top), new Vector2(x + Theme.Px(5), top), new Vector2(x, top + Theme.Px(7)),
                                 Theme.U32(Theme.GoldBright, alpha));
            dl.AddText(new Vector2(x + Theme.Px(6), top + Theme.Px(1)), Theme.U32(Theme.GoldBright, alpha), mark.Label);
            if (age is > 0.35f and < 1f)
                Fx.Glow(dl, new Vector2(x, top + Theme.Px(3)), Theme.Px(4), Theme.GoldBright, 1 - (age - 0.35f) / 0.65f);
        }

        ImPlot.PopPlotClipRect();
    }

    public static string GapLabel(GcdGapKind kind) => kind switch
    {
        GcdGapKind.Clipping => Loc.T("clipping"),
        _ => Loc.T("no GCD"),
    };

    /// <summary>Plot colors matching the theme: dark frame, muted grid and text.</summary>
    private static IDisposable PushStyle()
    {
        ImPlot.PushStyleColor(ImPlotCol.FrameBg, Theme.Alpha(Theme.Panel, 0.8f));
        ImPlot.PushStyleColor(ImPlotCol.LegendBg, Theme.Alpha(Theme.Panel, 0.9f));
        ImPlot.PushStyleColor(ImPlotCol.LegendBorder, Theme.Line);
        ImPlot.PushStyleColor(ImPlotCol.AxisGrid, Theme.Alpha(Theme.Line, 0.8f));
        ImPlot.PushStyleColor(ImPlotCol.AxisText, Theme.TextMuted);
        return new PopStyle(5);
    }

    private sealed class PopStyle(int count) : IDisposable
    {
        public void Dispose() => ImPlot.PopStyleColor(count);
    }

    /// <summary>A phase of an ultimate starting at this second of the pull, marked on the graph (dropping in when new).</summary>
    public sealed record PhaseMark(double Seconds, string Label, float At);

    public static void Draw(
        string id, IReadOnlyList<Series> series, float height, double? threshold = null, IReadOnlyList<PartyDeath>? deaths = null,
        IReadOnlyList<PhaseMark>? phases = null)
    {
        var longest = series.Select(s => s.Values.Length).DefaultIfEmpty(0).Max();
        using var style = PushStyle();
        // Some room under 0, so that a curve at 0 (before your first hit) is not hidden by the frame.
        ImPlot.PushStyleVar(ImPlotStyleVar.FitPadding, new Vector2(0, 0.06f));
        try
        {
            Ambience.OccludeNext(new Vector2(-1, height + LegendRoom));
            if (!ImPlot.BeginPlot(id, new Vector2(-1, height + LegendRoom), ImPlotFlags.NoMenus | ImPlotFlags.NoBoxSelect))
                return;

            // No vertical axis title: ImPlot draws it with glyphs the game font does not have. The vertical axis fits
            // the part of the fight shown, so it follows a zoom.
            ImPlot.SetupAxes(Loc.T("Time (s)"), string.Empty, QuietAxis,
                             ImPlotAxisFlags.NoLabel | QuietAxis | ImPlotAxisFlags.AutoFit | ImPlotAxisFlags.RangeFit);
            SetupLegendAbove();
            SetupTimeAxis(id, longest - 1);
            DrawSeries(series, longest, threshold, deaths);
            DrawPhaseMarks(phases);
            TrackHover(id);
            ImPlot.EndPlot();
            DrawPan(id);
        }
        finally
        {
            ImPlot.PopStyleVar();
        }
    }

    private static void DrawSeries(IReadOnlyList<Series> series, int longest, double? threshold, IReadOnlyList<PartyDeath>? deaths)
    {
        var index = 0;
        foreach (var s in series)
        {
            if (s.Values.Length == 0)
                continue;
            ImPlot.SetNextLineStyle(Theme.Series[index++ % Theme.Series.Length], 2f);
            ImPlot.PlotLine(s.Label, ref s.Values[0], s.Values.Length, 1, 0, ImPlotLineFlags.None, 0, sizeof(float));
        }

        if (threshold is { } t && longest > 1)
        {
            var line = new[] { (float)t, (float)t };
            ImPlot.SetNextLineStyle(Theme.Bad, 1.5f);
            ImPlot.PlotLine(Loc.T("Check"), ref line[0], 2, longest - 1, 0, ImPlotLineFlags.None, 0, sizeof(float));
        }

        DrawDeaths(deaths);
    }
}
