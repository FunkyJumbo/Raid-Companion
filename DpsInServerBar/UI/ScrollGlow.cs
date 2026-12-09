using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace DpsInServerBar.UI;

/// <summary>
/// The scrollbar scrolled with the mouse wheel lights up in gold, then fades: only that one, not every scrollbar of the
/// window. Drawn over its grab once per frame, after the windows.
/// </summary>
public static class ScrollGlow
{
    private static unsafe ImGuiWindow* scrolled;
    private static uint scrolledId;
    private static float scrolledAt = -100f;

    public static unsafe void Draw()
    {
        if (!Fx.Enabled)
            return;

        // The wheel scrolls the window under the mouse, or the first of its parents that can scroll.
        if (ImGui.GetIO().MouseWheel != 0)
        {
            var window = ImGui.GetCurrentContext().HoveredWindow;
            while (window.Handle != null && !CanScroll(window))
                window = window.ParentWindow;
            if (window.Handle != null && IsOurs(window))
            {
                scrolled = window.Handle;
                scrolledId = window.ID;
                scrolledAt = Fx.Now;
            }
        }

        var k = 1 - Fx.Clamp01((Fx.Now - scrolledAt - 0.4f) / 0.6f);
        if (k <= 0 || scrolled == null)
            return;

        // The window may be gone: only drawn if it is still the one that was scrolled, and was drawn this frame.
        var target = new ImGuiWindowPtr(scrolled);
        if (target.ID != scrolledId || !target.WasActive || !target.ScrollbarY)
            return;

        var (min, max) = GrabRect(target);
        var dl = target.DrawList;
        dl.PushClipRect(target.OuterRectClipped.Min, target.OuterRectClipped.Max);
        dl.AddRectFilled(min, max, Theme.U32(Theme.Gold, 0.75f * k), ImGui.GetStyle().ScrollbarRounding);
        dl.PopClipRect();
    }

    // Only the plugin's windows (their ids end with ###DpsInServerBar...): other plugins share the ImGui context.
    private static unsafe bool IsOurs(ImGuiWindowPtr window)
    {
        var root = window.RootWindow;
        return root.Handle != null
               && Dalamud.Memory.MemoryHelper.ReadStringNullTerminated((nint)root.Name).Contains("###DpsInServerBar", StringComparison.Ordinal);
    }

    private static bool CanScroll(ImGuiWindowPtr window) =>
        window.ScrollbarY && window.ScrollMax.Y > 0 && (window.Flags & ImGuiWindowFlags.NoScrollWithMouse) == 0;

    // Where ImGui draws the vertical scrollbar's grab (as in ImGui::ScrollbarEx).
    private static (Vector2 Min, Vector2 Max) GrabRect(ImGuiWindowPtr window)
    {
        var frame = ImGuiP.GetWindowScrollbarRect(window, ImGuiAxis.Y);
        var padX = Math.Clamp(MathF.Floor((frame.Max.X - frame.Min.X - 2) * 0.5f), 0, 3);
        var padY = Math.Clamp(MathF.Floor((frame.Max.Y - frame.Min.Y - 2) * 0.5f), 0, 3);
        var min = new Vector2(frame.Min.X + padX, frame.Min.Y + padY);
        var max = new Vector2(frame.Max.X - padX, frame.Max.Y - padY);

        var size = max.Y - min.Y;
        var visible = window.InnerRect.Max.Y - window.InnerRect.Min.Y;
        var contents = window.ContentSize.Y + window.WindowPadding.Y * 2;
        var grab = Math.Clamp(size * (visible / Math.Max(contents, visible)), ImGui.GetStyle().GrabMinSize, size);
        var scrollMax = Math.Max(1, contents - visible);
        var ratio = Fx.Clamp01(window.Scroll.Y / scrollMax);
        var top = min.Y + ratio * (size - grab);
        return (new Vector2(min.X, top), new Vector2(max.X, top + grab));
    }
}
