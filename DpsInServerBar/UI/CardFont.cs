using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.FontIdentifier;
using Dalamud.Interface.ManagedFontAtlas;

namespace DpsInServerBar.UI;

/// <summary>
/// The big figures of the cards: the default font built at their own size, so their digits are as sharp as the rest
/// (the default font drawn bigger is stretched, and blurred). Follows the font and size chosen in Dalamud.
/// </summary>
public static class CardFont
{
    /// <summary>Size of the figures, from the default font's.</summary>
    public const float Scale = 1.45f;

    private static IFontHandle? handle;
    private static IUiBuilder? uiBuilder;

    public static void Init(IUiBuilder ui)
    {
        uiBuilder = ui;
        Create();
        ui.DefaultFontChanged += Rebuild;
    }

    public static void Dispose()
    {
        if (uiBuilder is not null)
            uiBuilder.DefaultFontChanged -= Rebuild;
        handle?.Dispose();
        handle = null;
    }

    /// <summary>Pushes the figures' font, or nothing (null) while it is not built yet.</summary>
    public static IDisposable? Push() => handle is { Available: true } ? handle.Push() : null;

    private static void Rebuild()
    {
        handle?.Dispose();
        Create();
    }

    private static void Create()
    {
        if (uiBuilder is not { } ui)
            return;
        handle = ui.DefaultFontSpec is SingleFontSpec spec
                     ? (spec with { SizePx = spec.SizePx * Scale }).CreateFontHandle(ui.FontAtlas, _ => { })
                     : ui.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk => tk.AddDalamudDefaultFont(ui.FontDefaultSizePx * Scale)));
    }
}
