using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace DpsInServerBar.UI;

/// <summary>
/// A horizontal scrollbar for a zoomed graph or timeline: its thumb is the part shown. Drag the thumb to move along,
/// click the track to jump there.
/// </summary>
public static class PanBar
{
    public static float Height => Theme.Px(8);

    // Where the thumb was grabbed, from its left edge, while it is dragged.
    private static readonly Dictionary<string, float> Grabbed = new();

    /// <summary>Draws the bar at a screen position (the cursor goes under it) and returns the start of the part shown.</summary>
    /// <param name="total">Length of the whole (seconds).</param>
    /// <param name="start">Start of the part shown.</param>
    /// <param name="span">Length of the part shown.</param>
    public static double Draw(string id, Vector2 pos, float width, double total, double start, double span)
    {
        ImGui.SetCursorScreenPos(pos);
        ImGui.InvisibleButton(id, new Vector2(width, Height));
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();

        var maxStart = Math.Max(0, total - span);
        var thumbWidth = Math.Clamp(width * (float)(span / Math.Max(total, 1e-6)), Theme.Px(16), width);
        var travel = width - thumbWidth;
        var thumbX = pos.X + (maxStart > 0 ? (float)(start / maxStart) * travel : 0);

        var mouse = ImGui.GetMousePos().X;
        if (ImGui.IsItemActivated())
            Grabbed[id] = mouse >= thumbX && mouse <= thumbX + thumbWidth ? mouse - thumbX : thumbWidth / 2; // a click on the track: centered there
        if (active && Grabbed.TryGetValue(id, out var grab) && travel > 0)
        {
            start = Math.Clamp((mouse - grab - pos.X) / travel, 0, 1) * maxStart;
            thumbX = pos.X + (float)(maxStart > 0 ? start / maxStart : 0) * travel;
        }
        else if (!active)
        {
            Grabbed.Remove(id);
        }

        var dl = ImGui.GetWindowDrawList();
        var rounding = Height / 2;
        dl.AddRectFilled(pos, pos + new Vector2(width, Height), Theme.U32(Theme.Line, 0.35f), rounding);
        var lit = active ? 1f : hovered ? 0.85f : 0.65f;
        dl.AddRectFilled(new Vector2(thumbX, pos.Y), new Vector2(thumbX + thumbWidth, pos.Y + Height), Theme.U32(Theme.Gold, lit), rounding);
        if (hovered || active)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        return start;
    }
}
