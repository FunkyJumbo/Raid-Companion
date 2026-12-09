using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game;
using Dalamud.Interface.Textures;
using DpsInServerBar.Combat;
using Lumina.Excel.Sheets;

namespace DpsInServerBar.UI;

/// <summary>Job icon and role color from an English job abbreviation (e.g. "DRK").</summary>
public static class JobInfo
{
    // Framed job icons: 62100 + ClassJob row.
    private const uint IconBase = 62100;

    private static Dictionary<string, uint>? jobs;

    /// <summary>Damage bar color of a job: by role, grey for the Limit Break and unknown jobs.</summary>
    public static Vector4 RoleColor(string abbreviation) =>
        Find(abbreviation) is null
            ? Theme.TextMuted
            : JobRoles.Of(abbreviation) switch
            {
                JobRole.Tank => Theme.Tank,
                JobRole.Healer => Theme.Healer,
                _ => Theme.Dps,
            };

    /// <summary>Draws the job icon as a square of the given size; an empty space when the job is unknown.</summary>
    public static void DrawIcon(string abbreviation, float size)
    {
        if (Find(abbreviation) is { } id
            && Plugin.TextureProvider.GetFromGameIcon(new GameIconLookup(IconBase + id)).GetWrapOrDefault() is { } wrap)
        {
            ImGui.Image(wrap.Handle, new Vector2(size, size));
        }
        else
        {
            ImGui.Dummy(new Vector2(size, size));
        }
    }

    /// <summary>Accessibility option: a role tag (Tank, Healer, DPS, in the role's color) before the players' job icons.</summary>
    public static bool ShowRoles { get; set; }

    /// <summary>The short tags: T, H, D instead of the role's name.</summary>
    public static bool ShortRoles { get; set; }

    private static string? RoleLabel(string abbreviation) =>
        Find(abbreviation) is null
            ? null
            : JobRoles.Of(abbreviation) switch
            {
                JobRole.Tank => ShortRoles ? "T" : Loc.T("Tank"),
                JobRole.Healer => ShortRoles ? "H" : Loc.T("Healer"),
                _ => ShortRoles ? "D" : Loc.T("DPS"),
            };

    // The tags all as wide as the widest, so the names after them stay aligned.
    private static float TagWidth() =>
        ShortRoles
            ? Math.Max(ImGui.CalcTextSize("H").X, Math.Max(ImGui.CalcTextSize("T").X, ImGui.CalcTextSize("D").X)) + Theme.Px(10)
            : Math.Max(ImGui.CalcTextSize(Loc.T("Tank")).X, Math.Max(ImGui.CalcTextSize(Loc.T("Healer")).X, ImGui.CalcTextSize(Loc.T("DPS")).X))
        + Theme.Px(10);

    private static float TagGap => Theme.Px(3);

    /// <summary>Width of a player's icon (with its role tag when shown), for <see cref="DrawPlayerIconAt"/>.</summary>
    public static float PlayerIconWidth(string abbreviation, float size) =>
        size + (ShowRoles && RoleLabel(abbreviation) is not null ? TagWidth() + TagGap : 0);

    /// <summary>A player's job icon, after its role tag when the accessibility option is on.</summary>
    public static void DrawPlayerIcon(string abbreviation, float size)
    {
        if (ShowRoles && RoleLabel(abbreviation) is { } label)
        {
            var width = TagWidth();
            DrawTag(ImGui.GetCursorScreenPos(), label, RoleColor(abbreviation), width, size);
            ImGui.Dummy(new Vector2(width, size));
            ImGui.SameLine(0, TagGap);
        }

        DrawIcon(abbreviation, size);
    }

    /// <summary>A player's job icon (and role tag) at a screen position, without moving the cursor. Returns its width.</summary>
    public static float DrawPlayerIconAt(string abbreviation, Vector2 screenPos, float size)
    {
        var x = screenPos.X;
        if (ShowRoles && RoleLabel(abbreviation) is { } label)
        {
            var width = TagWidth();
            DrawTag(screenPos, label, RoleColor(abbreviation), width, size);
            x += width + TagGap;
        }

        DrawIconAt(abbreviation, screenPos with { X = x }, size);
        return x - screenPos.X + size;
    }

    // A rounded tag with the role's name, as tall as the icon.
    private static void DrawTag(Vector2 pos, string label, Vector4 color, float width, float height)
    {
        var dl = ImGui.GetWindowDrawList();
        var max = pos + new Vector2(width, height);
        dl.AddRectFilled(pos, max, Theme.U32(color, 0.2f), height / 2);
        dl.AddRect(pos, max, Theme.U32(color, 0.7f), height / 2);
        var text = ImGui.CalcTextSize(label);
        dl.AddText(pos + new Vector2((width - text.X) / 2, (height - text.Y) / 2), Theme.U32(color), label);
    }

    /// <summary>Draws the job icon at a screen position without moving the cursor (to place it next to aligned text).</summary>
    public static void DrawIconAt(string abbreviation, Vector2 screenPos, float size)
    {
        if (Find(abbreviation) is { } id
            && Plugin.TextureProvider.GetFromGameIcon(new GameIconLookup(IconBase + id)).GetWrapOrDefault() is { } wrap)
        {
            ImGui.GetWindowDrawList().AddImage(wrap.Handle, screenPos, screenPos + new Vector2(size, size));
        }
    }

    private static uint? Find(string abbreviation)
    {
        jobs ??= Load();
        return jobs.TryGetValue(abbreviation, out var id) ? id : null;
    }

    private static Dictionary<string, uint> Load()
    {
        var result = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in Plugin.DataManager.GetExcelSheet<ClassJob>(ClientLanguage.English))
        {
            var abbreviation = row.Abbreviation.ExtractText();
            if (abbreviation.Length == 0 || row.RowId == 0)
                continue;

            result.TryAdd(abbreviation, row.RowId);
        }

        return result;
    }
}
