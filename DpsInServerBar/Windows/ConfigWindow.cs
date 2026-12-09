using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using DpsInServerBar.Combat;
using DpsInServerBar.Display;
using DpsInServerBar.Tracking;
using DpsInServerBar.UI;
using DpsInServerBar.Ultimates;
using Lumina.Excel.Sheets;

namespace DpsInServerBar.Windows;

public sealed class ConfigWindow : Window
{
    private readonly Plugin plugin;

    private bool editingCustomSeparator;
    private string fightFilter = string.Empty;
    private int renamingTheme = -1;
    private int renamingPreset = -1;
    private bool focusRename;
    private string renameBuffer = string.Empty;

    public ConfigWindow(Plugin plugin) : base(Loc.T("Raid Companion - Settings###DpsInServerBarConfig"))
    {
        Loc.Changed += () => WindowName = Loc.T("Raid Companion - Settings###DpsInServerBarConfig");
        this.plugin = plugin;
        AllowBackgroundBlur = false;
        Size = new Vector2(860, 600);
        SizeCondition = ImGuiCond.FirstUseEver;
        shot = new WindowShot(this);
        TitleBarButtons.Add(shot.TitleBarButton(() => $"{Loc.T("Settings")} {Sections[selectedSection].Label}", () => fitHeight));
        TitleBarButtons.Add(shot.TallButton());
    }

    private readonly WindowShot shot;

    /// <param name="Wip">Still being worked on: marked in the menu, with a warning on the page.</param>
    private sealed record Section(FontAwesomeIcon Icon, string Label, string Description, System.Action Draw, bool Wip = false);

    private Section[] Sections =>
    [
        new(FontAwesomeIcon.Desktop, Loc.T("Display"), Loc.T("The compact meter and the main window."), DrawDisplayTab),
        new(FontAwesomeIcon.Server, Loc.T("DPS in server bar"), Loc.T("What the server bar shows, in which order, and how."), DrawServerBarTab),
        new(FontAwesomeIcon.CommentDots, Loc.T("Chat summary"), Loc.T("The recap printed in chat after each pull and each ultimate phase."), DrawChatSummaryTab),
        new(FontAwesomeIcon.Palette, Loc.T("Appearance"), Loc.T("Theme, colors and transparency of the plugin's windows."), DrawAppearanceTab),
        new(FontAwesomeIcon.History, Loc.T("Pulls history"), Loc.T("Which pulls are recorded and kept."), DrawPullsTab),
        new(FontAwesomeIcon.Crosshairs, Loc.T("DPS check"), Loc.T("Boss HP and enrage of each fight: the party DPS needed to clear it."), DrawDpsCheckTab, Wip: true),
    ];

    private int selectedSection;

    /// <summary>Opens the settings on the Display page (where the compact meter is set up), brought to the front.</summary>
    public void OpenDisplay()
    {
        selectedSection = Array.FindIndex(Sections, s => s.Draw == (System.Action)DrawDisplayTab);
        IsOpen = true;
        BringToFront();
    }
    private IDisposable? themeScope;

    // Height the window needs to show the whole page, from the last frame (pixels), for the screenshot; null for a page
    // that fills the window.
    private float? fitHeight;

    public override void PreDraw()
    {
        themeScope = Theme.Push(WindowName);

        // One size for every page, chosen by the player: a page shorter than the window leaves room at the bottom.
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(680, 420), MaximumSize = new Vector2(float.MaxValue, float.MaxValue) };
        shot.PreDraw();
    }

    public override void PostDraw()
    {
        themeScope?.Dispose();
        themeScope = null;
    }

    public override void Draw()
    {
        shot.Step();
        Theme.BlurBehind();
        Ambience.Draw();
        Backdrop.Draw(Backdrop.Kind.EdgeGrid);
        // As wide as the longest title in the language shown: none is cut.
        static string? Mark(Section s) => s.Wip ? Loc.T("WIP") : null;
        var sidebarWidth = Math.Max(Theme.Px(170), Sections.Max(s => Theme.NavItemWidth(s.Label, Mark(s))) + ImGui.GetStyle().WindowPadding.X * 2);
        var contentTop = ImGui.GetCursorPosY();
        var navHeight = 0f;
        using (var nav = ImRaii.Child("##nav", new Vector2(sidebarWidth, -1)))
        {
            if (nav)
            {
                for (var i = 0; i < Sections.Length; i++)
                {
                    if (Theme.NavItem($"##nav{i}", Sections[i].Icon, Sections[i].Label, i == selectedSection, Mark(Sections[i])))
                        selectedSection = i;
                    if (Sections[i].Wip && ImGui.IsItemHovered())
                        Theme.Tooltip(Loc.T("Still a work in progress."));
                }

                navHeight = ImGui.GetCursorPosY() + ImGui.GetTextLineHeight();

                // Version at the bottom of the menu.
                var version = $"v{Plugin.PluginInterface.Manifest.AssemblyVersion}";
                ImGui.SetCursorPosY(Math.Max(ImGui.GetCursorPosY(), ImGui.GetWindowHeight() - ImGui.GetTextLineHeightWithSpacing()));
                ImGui.SetCursorPosX(Theme.Px(12));
                ImGui.TextColored(Theme.TextFaint, version);
            }
        }

        // Thin vertical rule between the menu and the page.
        ImGui.SameLine();
        var top = ImGui.GetCursorScreenPos();
        var height = ImGui.GetContentRegionAvail().Y;
        ImGui.GetWindowDrawList().AddLine(top, top with { Y = top.Y + height }, Theme.U32(Theme.Line));
        ImGui.Dummy(new Vector2(Theme.Px(6), 0));
        ImGui.SameLine();

        var section = Sections[selectedSection];
        using var page = ImRaii.Child("##page", new Vector2(-1, -1));
        if (!page)
            return;

        Theme.Icon(section.Icon, Theme.Gold);
        ImGui.SameLine();
        ImGui.TextColored(Theme.GoldBright, section.Label);
        if (section.Wip)
        {
            ImGui.SameLine();
            Theme.Badge(Loc.T("WIP"), Theme.Warn);
        }

        Theme.Hint(section.Description);
        if (section.Wip)
        {
            ImGui.Spacing();
            Theme.Icon(FontAwesomeIcon.ExclamationTriangle, Theme.Warn);
            ImGui.SameLine();
            using (ImRaii.PushColor(ImGuiCol.Text, Theme.Warn))
                ImGui.TextWrapped(Loc.T("This section is still a work in progress: the current values may be incomplete, or even wrong, for the time being."));
        }

        Theme.Rule();

        // Pages opening on a group title: the same gap above it as above the next titles (the rule pads 4px itself).
        if (section.Draw != (System.Action)DrawDpsCheckTab)
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() - Theme.Px(4));

        // A little room at the end of each group of settings (before the next title, and after the last one).
        Theme.SectionSpacing = Theme.Px(12);
        Theme.SectionTitleGap = Theme.Px(8);
        try
        {
            section.Draw();
        }
        finally
        {
            Theme.SectionSpacing = 0;
            Theme.SectionTitleGap = null;
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(12)));

        // The DPS check page lists its fights in a box filling the window: no limit there.
        fitHeight = section.Draw == (System.Action)DrawDpsCheckTab
                        ? null
                        // Rounded up, with a pixel more: the page must not be a hair too short (a scrollbar for nothing).
                        : MathF.Ceiling(contentTop + Math.Max(navHeight, ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y)
                                        + ImGui.GetStyle().WindowPadding.Y) + 2;
    }

    private void DrawServerBarTab()
    {
        var c = plugin.Configuration;
        var changed = false;

        DrawBarPresets(c);

        Theme.SectionHeader(Loc.T("Value"));
        var metric = (int)c.Metric;
        ImGui.SetNextItemWidth(Theme.Px(240));
        if (ImGui.Combo(Loc.T("Metric"), ref metric, Loc.T("Personal DPS\0Party DPS (pDPS)\0Raid-contributed DPS (rDPS)\0")))
        {
            c.Metric = (DisplayMetric)metric;
            changed = true;
        }

        var style = (int)c.NumberStyle;
        ImGui.SetNextItemWidth(Theme.Px(240));
        if (ImGui.Combo(Loc.T("Number format"), ref style, "12345\012,345\012.3k\0"))
        {
            c.NumberStyle = (NumberStyle)style;
            changed = true;
        }

        Theme.SectionHeader(Loc.T("Server bar elements"));
        Theme.Hint(Loc.T("Tick what to show and use the arrows to change the order."));
        changed |= DrawBarLayout(c);
        changed |= DrawSeparator(c);
        ImGui.Dummy(new Vector2(0, Theme.Px(3)));
        DrawBarPreviewButton();

        Theme.SectionHeader(Loc.T("Behavior"));
        changed |= Checkbox(Loc.T("Hide while no data source is available"), c.HideWhenDisconnected, v => c.HideWhenDisconnected = v);
        changed |= Checkbox(Loc.T("Permanent icon"), c.BarPermanentIcon, v => c.BarPermanentIcon = v);
        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("An icon always at the start of the entry, even when the rest is hidden: always something to right click to open the plugin."));

        var hide = c.HideAfterSeconds;
        ImGui.SetNextItemWidth(120);
        if (ImGui.InputInt(Loc.T("Hide N seconds after combat (0 = never)"), ref hide))
        {
            c.HideAfterSeconds = Math.Clamp(hide, 0, 3600);
            changed = true;
        }

        Theme.SectionHeader(Loc.T("Colors"));
        changed |= Checkbox(Loc.T("Use colors"), c.UseColors, v => c.UseColors = v);
        using (ImRaii.Disabled(!c.UseColors))
        {
            changed |= ColorEdit(Loc.T("Final value"), c.FinalColor, v => c.FinalColor = v);
            changed |= ColorEdit(Loc.T("pDPS below check"), c.BelowThresholdColor, v => c.BelowThresholdColor = v);
            changed |= ColorEdit(Loc.T("pDPS above check"), c.AboveThresholdColor, v => c.AboveThresholdColor = v);
        }

        if (changed)
            plugin.OnConfigChanged();
    }

    private void DrawDisplayTab()
    {
        var c = plugin.Configuration;
        var changed = false;

        Theme.SectionHeader(Loc.T("Language"));
        var languages = Loc.Languages.Select(l => l.Code == "auto" ? Loc.T(l.Name) : l.Name).ToArray();
        var language = Math.Max(0, Array.FindIndex(Loc.Languages, l => l.Code == c.Language));
        ImGui.SetNextItemWidth(Theme.Px(260));
        if (ImGui.Combo(Loc.T("Language of the plugin"), ref language, languages, languages.Length))
        {
            c.Language = Loc.Languages[language].Code;
            changed = true;
        }
        Help(Loc.T("Auto follows the language chosen in Dalamud's settings. Game data (actions, bosses, debuffs) stays in the game client's language."));
        if (c.Language == "al")
        {
            changed |= Checkbox(Loc.T("Send my chat messages in Al Bhed"), c.AlBhedSendChat, v => c.AlBhedSendChat = v);
            Help(Loc.T("What you type in chat (current channel, /p, /s, /tell...) is sent in Al Bhed: the other players read it ciphered. Other commands, <t>-style placeholders, item links and auto-translate phrases are left as they are. Off: your messages only show in Al Bhed in your own chat window."));
        }

        Theme.SectionHeader(Loc.T("Compact meter"));
        Theme.Hint(Loc.T("The small pop-up meter (/raidcompanion compact): player and DPS / rDPS, then the columns ticked here."));
        using (var columns = TwoColumns("##compactcolumns"))
        foreach (var (column, label) in new[]
                 {
                     (CompactColumn.Share, Loc.T("% of the party")), (CompactColumn.Crit, Loc.T("Crit rate")),
                     (CompactColumn.DirectHit, Loc.T("Direct hit rate")),
                     (CompactColumn.CritDirectHit, Loc.T("Critical direct hit rate")), (CompactColumn.Deaths, Loc.T("Deaths")),
                     (CompactColumn.Fails, Loc.T("Failed mechanics")), (CompactColumn.Total, Loc.T("Total row")),
                 })
        {
            ImGui.TableNextColumn();
            var on = c.CompactColumns.HasFlag(column);
            if (Theme.Checkbox(label, ref on))
            {
                c.CompactColumns = on ? c.CompactColumns | column : c.CompactColumns & ~column;
                changed = true;
            }
        }

        changed |= Checkbox(Loc.T("Show the header"), c.CompactShowHeader, v => c.CompactShowHeader = v);
        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Without it, switch DPS / rDPS from the right click menu."));

        var compactPercent = (int)Math.Round(c.CompactOpacity * 100);
        ImGui.SetNextItemWidth(Theme.Px(240));
        if (Theme.SliderInt(Loc.T("Background opacity##compact"), ref compactPercent, 0, 100, "%d%%"))
        {
            c.CompactOpacity = compactPercent / 100f;
            changed = true;
        }

        if (Theme.GhostButton(plugin.CompactOpen ? Loc.T("Close the compact meter") : Loc.T("Open the compact meter")))
            plugin.SetCompact(!plugin.CompactOpen);

        Theme.SectionHeader(Loc.T("Personal"));
        Theme.Hint(Loc.T("The lines of the Personal section, in Live and in History."));
        using (var columns = TwoColumns("##personalcolumns"))
        foreach (var (element, label) in PersonalLabels)
        {
            ImGui.TableNextColumn();
            var on = c.PersonalElements.HasFlag(element);
            if (Theme.Checkbox($"{label}##personal", ref on))
            {
                c.PersonalElements = on ? c.PersonalElements | element : c.PersonalElements & ~element;
                changed = true;
            }
        }

        Theme.SectionHeader(Loc.T("Main window"));

        var window = c.GraphWindowSeconds;
        ImGui.SetNextItemWidth(Theme.Px(120));
        if (Theme.SliderInt(Loc.T("Rolling DPS window (s)"), ref window, 3, 60))
        {
            c.GraphWindowSeconds = window;
            changed = true;
        }

        Help(Loc.T("The \"Rolling\" curve of the DPS graphs shows, at each second, your DPS over the last seconds only (this many), instead of the average since the pull. Short: every burst and dip shows, but the curve is jagged. Long: a smoother curve, the trend rather than the detail. Changes nothing else (figures, cards, recorded pulls)."));
        changed |= Checkbox(Loc.T("Include Limit Break in party DPS"), c.IncludeLimitBreakInParty, v => c.IncludeLimitBreakInParty = v);

        // The figure cards at the top of Live and of a pull in History, two per line.
        ImGui.TextColored(Theme.TextMuted, Loc.T("Cards shown in Live and History"));
        var cards = new[]
        {
            (MainCard.Dps, Loc.T("DPS"), (string?)null),
            (MainCard.Rdps, Loc.T("rDPS"), null),
            (MainCard.Gcd, Loc.T("GCD uptime"), null),
            (MainCard.PartyDps, Loc.T("Party DPS"), null),
            (MainCard.BossHp, Loc.T("Boss HP"), null),
            (MainCard.Pace, Loc.T("Pace vs best"), Loc.T("Live only.")),
            (MainCard.Duration, Loc.T("Duration"), Loc.T("History only.")),
        };
        for (var i = 0; i < cards.Length; i++)
        {
            var (card, label, help) = cards[i];
            if (i % 2 == 1)
                ImGui.SameLine(Theme.Px(200));
            var on = c.MainCards.HasFlag(card);
            if (Theme.Checkbox($"{label}##card{(int)card}", ref on))
            {
                c.MainCards = on ? c.MainCards | card : c.MainCards & ~card;
                changed = true;
            }

            if (help is not null && ImGui.IsItemHovered())
                Theme.Tooltip(help);
        }

        Theme.SectionHeader(Loc.T("Screenshots"));
        changed |= Checkbox(Loc.T("Hide player names"), c.HideNames, v => { c.HideNames = v; Names.Anonymize = v; });
        Help(Loc.T("Every player name in the windows (you included) is replaced by a made-up one, always the same for a given player: handy for screenshots. Recorded pulls keep the real names."));

        Theme.SectionHeader(Loc.T("Accessibility"));
        changed |= Checkbox(Loc.T("Show roles"), c.ShowRoleTags, v => { c.ShowRoleTags = v; JobInfo.ShowRoles = v; });
        Help(Loc.T("A tag with the role (Tank, Healer, DPS, in its color) before each player's job icon in Live and History: the role does not rest on the color alone."));
        using (ImRaii.Disabled(!c.ShowRoleTags))
            changed |= Checkbox(Loc.T("Short roles (T, H, D)"), c.ShortRoleTags, v => { c.ShortRoleTags = v; JobInfo.ShortRoles = v; });
        Help(Loc.T("A narrower tag: T for the tanks, H for the healers, D for the DPS."));

        if (changed)
            plugin.OnConfigChanged();
    }

    /// <summary>The saved server bar setups: apply, rename, delete, and the command that switches to each.</summary>
    private void DrawBarPresets(Configuration c)
    {
        var changed = false;
        var presets = c.BarPresets;

        Theme.SectionHeader(Loc.T("Presets"));
        var current = c.CurrentBarPreset;
        var modified = current is not null && !current.Matches(c);
        Theme.Hint(current is null
                       ? Loc.T("Save the setup below (value, format, elements and order) to switch to it with a command or a macro.")
                       : Loc.T("Selecting a preset loads its settings below. Change them, then save them into the preset."));

        int? toDelete = null;
        for (var i = 0; i < presets.Count; i++)
        {
            var preset = presets[i];
            using var id = ImRaii.PushId($"preset{i}");

            if (renamingPreset == i)
            {
                ImGui.SetNextItemWidth(Theme.Px(220));
                if (focusRename)
                {
                    ImGui.SetKeyboardFocusHere();
                    focusRename = false;
                }

                var done = Theme.InputText("##rename", ref renameBuffer, 64, ImGuiInputTextFlags.EnterReturnsTrue);
                if (done || ImGui.IsItemDeactivated())
                {
                    if (renameBuffer.Trim().Length > 0)
                        preset.Name = renameBuffer.Trim();
                    renamingPreset = -1;
                    changed = true;
                }
            }
            else
            {
                var selected = c.ActiveBarPreset == i;
                if (ImGui.RadioButton(preset.Name, selected) && !selected)
                    plugin.ApplyBarPreset(i);

                if (ImGui.IsItemHovered())
                {
                    var shown = preset.Layout.Where(e => e.Enabled).Select(e => Describe(e.Element, preset.RankInRole).Label).ToList();
                    var metric = preset.Metric switch
                    {
                        DisplayMetric.Party => Loc.T("Party DPS"),
                        DisplayMetric.Raid => Loc.T("rDPS"),
                        _ => Loc.T("Personal DPS"),
                    };
                    Theme.Tooltip($"{metric}\n{(shown.Count > 0 ? string.Join("\n", shown) : Loc.T("(nothing shown)"))}");
                }

                if (selected && modified)
                {
                    ImGui.SameLine();
                    ImGui.TextColored(Theme.Warn, Loc.T("(modified)"));
                }

                ImGui.SameLine();
                if (Theme.IconButton("rename", FontAwesomeIcon.Pen, Loc.T("Rename")))
                {
                    renamingPreset = i;
                    renameBuffer = preset.Name;
                    focusRename = true;
                }
            }

            ImGui.SameLine();
            var deleteClicked = Theme.IconButton("delete", FontAwesomeIcon.TrashAlt, Loc.T("Delete this preset (hold Ctrl)"), Theme.TextFaint);
            if (deleteClicked && ImGui.GetIO().KeyCtrl)
            {
                toDelete = i;
            }

            ImGui.SameLine();
            var command = $"/raidcompanion preset {i + 1}";
            ImGui.TextDisabled(command);
            if (ImGui.IsItemHovered())
                Theme.Tooltip(Loc.T("Click to copy the command, for a macro."));
            if (ImGui.IsItemClicked())
            {
                ImGui.SetClipboardText(command);
                Toasts.Show(Loc.T("Copied to the clipboard"), Dalamud.Interface.FontAwesomeIcon.Clipboard);
            }
        }

        if (toDelete is { } index)
        {
            presets.RemoveAt(index);
            if (c.ActiveBarPreset == index)
                c.ActiveBarPreset = -1;
            else if (c.ActiveBarPreset > index)
                c.ActiveBarPreset--;
            renamingPreset = -1;
            changed = true;
        }

        if (current is not null)
        {
            using (ImRaii.Disabled(!modified))
            {
                if (Theme.PrimaryButton(Loc.F("Save changes to \"{0}\"",current.Name)))
                {
                    current.CaptureFrom(c);
                    changed = true;
                }

                ImGui.SameLine();
                if (Theme.GhostButton(Loc.T("Revert")))
                    plugin.ApplyBarPreset(c.ActiveBarPreset);
            }

            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Theme.Tooltip(Loc.T("Reloads the settings saved in the preset."));

            ImGui.SameLine();
        }

        if (Theme.GhostButton(Loc.T("Save as a new preset")))
        {
            var preset = new BarPreset { Name = NewPresetName(c) };
            preset.CaptureFrom(c);
            presets.Add(preset);
            c.ActiveBarPreset = presets.Count - 1;
            changed = true;
        }

        if (presets.Count > 0)
            Help(Loc.T("In game or in a macro: /raidcompanion preset 2 (by number), /raidcompanion preset Raid (by name) or /raidcompanion preset next (the next one)."));

        if (changed)
            plugin.OnConfigChanged();
    }

    // "Preset 1", "Preset 2"... the first number not taken.
    private static string NewPresetName(Configuration c)
    {
        for (var n = 1; ; n++)
        {
            var name = Loc.F("Preset {0}",n);
            if (c.BarPresets.All(p => !p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                return name;
        }
    }

    private void DrawAppearanceTab()
    {
        var c = plugin.Configuration;
        var changed = false;
        var savedSelected = c.SavedThemeIndex >= 0 && c.SavedThemeIndex < c.SavedThemes.Count;

        Theme.SectionHeader(Loc.T("Theme"));
        // The custom theme last.
        foreach (var preset in Enum.GetValues<ThemePreset>().OrderBy(p => p == ThemePreset.Custom))
        {
            var colors = preset == ThemePreset.Custom ? c.CustomTheme : ThemePalette.For(preset);
            DrawSwatches(colors);
            ImGui.SameLine();
            var selected = !savedSelected && c.ThemePreset == preset;
            if (ImGui.RadioButton(ThemePalette.Name(preset), selected) && !selected)
            {
                c.ThemePreset = preset;
                c.SavedThemeIndex = -1;
                changed = true;
            }
        }

        changed |= DrawThemeSharing();
        changed |= DrawSavedThemes();

        Theme.SectionHeader(Loc.T("Background"));
        var percent = (int)Math.Round(c.BackgroundOpacity * 100);
        ImGui.SetNextItemWidth(Theme.Px(240));
        if (Theme.SliderInt(Loc.T("Background opacity"), ref percent, 20, 100, "%d%%"))
        {
            c.BackgroundOpacity = percent / 100f;
            changed = true;
        }

        Help(Loc.T("How much of the game shows through the plugin's windows. Text and fields stay opaque."));

        var glass = c.GlassEffect;
        if (Theme.Checkbox(Loc.T("Glass effect"), ref glass))
        {
            c.GlassEffect = glass;
            changed = true;
        }

        Help(Loc.T("Turns the theme in use, whichever it is, into frosted glass: see-through windows with the game blurred behind them, light rims and rounder corners."));

        var animations = c.Animations;
        if (Theme.Checkbox(Loc.T("Animations"), ref animations))
        {
            c.Animations = animations;
            changed = true;
        }

        Help(Loc.T("The plugin's animations: windows fading in, a light under the mouse on the buttons, the welcome window's motes and stars, the tabs gliding and the cards' figures rolling; in Live and the compact meter, the bars gliding, sparks on a pass and a death's red ring; the pull's ring, the ultimate phase banner and the GCD uptime ring; the opener's chain."));
        ImGui.SameLine();
        if (Theme.GhostButton(Loc.T("Show the welcome again")))
            plugin.ShowWelcome();

        using (ImRaii.Disabled(!c.Animations))
        {
            var ambience = c.ThemeAmbience;
            if (Theme.Checkbox(Loc.T("Theme ambience"), ref ambience))
            {
                c.ThemeAmbience = ambience;
                changed = true;
            }
        }

        Help(Loc.T("Faint particles behind the windows, after the theme: snow for Frost, embers for Crimson, fireflies for Emerald, wisps of aether for Aether, dust for Slate, golden motes otherwise."));

        using (ImRaii.Disabled(!c.Animations || !c.ThemeAmbience))
        {
            var game = c.GameAmbience;
            if (Theme.Checkbox(Loc.T("Weather of the game"), ref game))
            {
                c.GameAmbience = game;
                changed = true;
            }
        }

        Help(Loc.T("The ambience follows the game: fine rain or snow behind the windows when it rains or snows where you are."));

        using (ImRaii.Disabled(!c.Animations))
        {
            var backdrops = c.ViewBackdrops;
            if (Theme.Checkbox(Loc.T("Backgrounds of the views"), ref backdrops))
            {
                c.ViewBackdrops = backdrops;
                changed = true;
            }
        }

        Help(Loc.T("A faint moving background behind some views: a glow in a corner in Live, a corridor of grids in Progression, a hive in Mitigation plans, BiS gearsets, the opener editor and practice, a grid of hexagons fading from the right side in Settings."));

        if (c.GlassEffect)
        {
            var blur = c.GlassBlur;
            ImGui.SetNextItemWidth(Theme.Px(240));
            if (Theme.SliderFloat(Loc.T("Blur behind"), ref blur, 0f, 10f, "%.1f"))
            {
                c.GlassBlur = blur;
                changed = true;
            }

            Help(Loc.T("Glass effect: how blurred the game is behind the windows. 0 for none."));

            var darken = c.GlassDarken * 100f;
            ImGui.SetNextItemWidth(Theme.Px(240));
            if (Theme.SliderFloat(Loc.T("Darken behind"), ref darken, 0f, 90f, "%.0f%%"))
            {
                c.GlassDarken = darken / 100f;
                changed = true;
            }

            Help(Loc.T("Glass effect: how much the game is darkened behind the windows, for a window easier to read over a bright scene. 0 for none."));

            if (Theme.GhostButton(Loc.T("Default") + "##glassdefaults"))
            {
                c.GlassBlur = 10f;
                c.GlassDarken = 0.18f;
                changed = true;
            }

            Theme.Tooltip(Loc.T("Blur at its strongest (10) and darkening back to 18 %."));

            var outline = c.TextOutline;
            if (Theme.Checkbox(Loc.T("Text outline"), ref outline))
            {
                c.TextOutline = outline;
                changed = true;
            }

            Help(Loc.T("Glass effect: a dark outline around the grey text of the windows (details, hints, job names, times...), so that it stays readable over a bright game."));
        }

        // The colors edited: those of the saved theme in use, otherwise the custom theme.
        savedSelected = c.SavedThemeIndex >= 0 && c.SavedThemeIndex < c.SavedThemes.Count;
        var edited = savedSelected ? c.SavedThemes[c.SavedThemeIndex].Palette : c.CustomTheme;
        Theme.SectionHeader(savedSelected ? Loc.F("Colors of \"{0}\"",c.SavedThemes[c.SavedThemeIndex].Name) : Loc.T("Custom colors"));
        Theme.Hint(savedSelected
                       ? Loc.T("Changes are saved in this theme right away.")
                       : Loc.T("Pick your own colors. Changing one switches to the Custom theme; hover, border and muted text shades are derived from them."));

        using (ImRaii.Disabled(savedSelected || c.ThemePreset == ThemePreset.Custom))
        {
            if (Theme.GhostButton(Loc.T("Start from the selected theme")))
            {
                c.CustomTheme = ThemePalette.For(c.ThemePreset).Copy();
                c.ThemePreset = ThemePreset.Custom;
                changed = true;
            }
        }

        ImGui.SameLine();
        if (Theme.GhostButton(Loc.T("Save as a new theme")))
        {
            c.SavedThemes.Add(new SavedTheme { Name = NewThemeName(c), Palette = c.ActivePalette.Copy() });
            c.SavedThemeIndex = c.SavedThemes.Count - 1;
            changed = true;
        }

        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Saves the colors in use as a theme of its own, which you can rename."));

        if (!savedSelected)
        {
            ImGui.SameLine();
            if (Theme.GhostButton(Loc.T("Reset custom colors")))
            {
                c.CustomTheme = ThemePalette.For(ThemePreset.Midnight);
                changed = true;
            }
        }

        using (var table = Theme.Table("##customcolors", 2, ImGuiTableFlags.SizingStretchSame))
        {
            if (table)
            {
                foreach (var (label, get, set) in edited.Entries())
                {
                    ImGui.TableNextColumn();
                    var color = get();
                    if (ImGui.ColorEdit4(label, ref color, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoAlpha))
                    {
                        set(color);
                        if (!savedSelected)
                            c.ThemePreset = ThemePreset.Custom;
                        changed = true;
                    }
                }
            }
        }

        Theme.SectionHeader(Loc.T("Preview"));
        var width = Theme.CardWidth(3);
        Theme.StatCard(Loc.T("DPS"), "21,234", Theme.Gold, width, Loc.T("#2 of 8"));
        ImGui.SameLine();
        Theme.StatCard(Loc.T("Party DPS"), "182,345", Theme.Good, width, Loc.T("need 176,600 (+3.3%)"), Theme.Good);
        ImGui.SameLine();
        Theme.StatCard(Loc.T("GCD uptime"), "98.7%", Theme.Crystal, width, Loc.T("lost 1.2s"));
        Theme.Badge(Loc.T("Kill"), Theme.Good);
        ImGui.SameLine();
        Theme.Badge(Loc.T("Wipe"), Theme.Bad);
        ImGui.SameLine();
        Theme.Chip(Loc.T("Savage 12"), true);
        ImGui.SameLine();
        Theme.Chip(Loc.T("Dungeon 4"), false);
        ImGui.SameLine();
        Theme.PrimaryButton(Loc.T("Main action"));
        ImGui.SameLine();
        Theme.GhostButton(Loc.T("Other action"));

        if (changed)
            plugin.OnConfigChanged();
    }

    /// <summary>The saved themes, each selectable, renamable and deletable.</summary>
    private string themeMessage = string.Empty;
    private bool themeMessageIsError;

    // Share the theme in use with a code, or import one shared by another player (as a saved theme).
    private bool DrawThemeSharing()
    {
        var c = plugin.Configuration;
        var changed = false;
        if (ImGui.Button(Loc.T("Share the theme in use")))
        {
            var savedSelected = c.SavedThemeIndex >= 0 && c.SavedThemeIndex < c.SavedThemes.Count;
            var name = savedSelected ? c.SavedThemes[c.SavedThemeIndex].Name : ThemePalette.Name(c.ThemePreset);
            ImGui.SetClipboardText(c.ActivePalette.Export(name));
            Toasts.Show(Loc.T("Copied to the clipboard"));
            themeMessage = Loc.T("Theme code copied: paste it anywhere, the other player clicks \"Import a theme\".");
            themeMessageIsError = false;
        }

        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Copies a code holding the colors of the theme in use."));

        ImGui.SameLine();
        if (ImGui.Button(Loc.T("Import a theme")))
        {
            if (ThemePalette.Import(ImGui.GetClipboardText() ?? string.Empty) is { } theme)
            {
                // A name of its own among the saved themes.
                var name = theme.Name;
                for (var n = 2; c.SavedThemes.Any(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); n++)
                    name = $"{theme.Name} ({n})";
                theme.Name = name;
                c.SavedThemes.Add(theme);
                c.SavedThemeIndex = c.SavedThemes.Count - 1;
                themeMessage = Loc.F("Imported: {0}, now in use (Saved themes).", name);
                themeMessageIsError = false;
                changed = true;
            }
            else
            {
                themeMessage = Loc.T("The clipboard holds no theme code: copy the code first.");
                themeMessageIsError = true;
            }
        }

        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Adds the theme whose code is in the clipboard to your saved themes, and uses it."));

        if (themeMessage.Length > 0)
            ImGui.TextColored(themeMessageIsError ? Theme.Bad : Theme.Good, themeMessage);
        return changed;
    }

    private bool DrawSavedThemes()
    {
        var c = plugin.Configuration;
        var changed = false;
        if (c.SavedThemes.Count == 0)
            return false;

        Theme.SectionHeader(Loc.T("Saved themes"));
        int? toDelete = null;
        for (var i = 0; i < c.SavedThemes.Count; i++)
        {
            var saved = c.SavedThemes[i];
            using var id = ImRaii.PushId(i);
            DrawSwatches(saved.Palette);
            ImGui.SameLine();

            if (renamingTheme == i)
            {
                // Enter or leaving the field validates; an empty name keeps the old one.
                ImGui.SetNextItemWidth(Theme.Px(220));
                if (focusRename)
                {
                    ImGui.SetKeyboardFocusHere();
                    focusRename = false;
                }

                var done = Theme.InputText("##rename", ref renameBuffer, 64, ImGuiInputTextFlags.EnterReturnsTrue);
                if (done || ImGui.IsItemDeactivated())
                {
                    if (renameBuffer.Trim().Length > 0)
                        saved.Name = renameBuffer.Trim();
                    renamingTheme = -1;
                    changed = true;
                }
            }
            else
            {
                var selected = c.SavedThemeIndex == i;
                if (ImGui.RadioButton(saved.Name, selected) && !selected)
                {
                    c.SavedThemeIndex = i;
                    changed = true;
                }

                ImGui.SameLine();
                if (Theme.IconButton("rename", FontAwesomeIcon.Pen, Loc.T("Rename")))
                {
                    renamingTheme = i;
                    renameBuffer = saved.Name;
                    focusRename = true;
                }
            }

            ImGui.SameLine();
            var deleteClicked = Theme.IconButton("delete", FontAwesomeIcon.TrashAlt, Loc.T("Delete this theme (hold Ctrl)"), Theme.TextFaint);
            if (deleteClicked && ImGui.GetIO().KeyCtrl)
            {
                toDelete = i;
            }
        }

        if (toDelete is { } index)
        {
            c.SavedThemes.RemoveAt(index);
            if (c.SavedThemeIndex == index)
                c.SavedThemeIndex = -1;
            else if (c.SavedThemeIndex > index)
                c.SavedThemeIndex--;
            renamingTheme = -1;
            changed = true;
        }

        return changed;
    }

    // "Custom theme 1", "Custom theme 2"... the first number not taken.
    private static string NewThemeName(Configuration c)
    {
        for (var n = 1; ; n++)
        {
            var name = Loc.F("Custom theme {0}",n);
            if (c.SavedThemes.All(t => !t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                return name;
        }
    }

    /// <summary>Small squares showing a theme's background, surface and accents.</summary>
    private static void DrawSwatches(ThemePalette colors)
    {
        var size = ImGui.GetFrameHeight();
        var dl = ImGui.GetWindowDrawList();
        var pos = ImGui.GetCursorScreenPos();
        var square = size * 0.7f;
        var y = pos.Y + (size - square) / 2;
        Vector4[] shown = [colors.Background, colors.Surface, colors.Accent, colors.Secondary];
        for (var i = 0; i < shown.Length; i++)
        {
            var x = pos.X + i * (square + Theme.Px(3));
            dl.AddRectFilled(new Vector2(x, y), new Vector2(x + square, y + square), ImGui.GetColorU32(shown[i]), Theme.Px(3));
            dl.AddRect(new Vector2(x, y), new Vector2(x + square, y + square), Theme.U32(Theme.Line), Theme.Px(3));
        }

        ImGui.Dummy(new Vector2(shown.Length * (square + Theme.Px(3)), size));
    }

    // The example of a recap under the settings, with the values ticked only (and the comparison when it is on).
    private static string RecapExample(Configuration c)
    {
        var shown = c.ChatSummaryElements;
        var best = c.ChatSummaryCompareBest;
        var parts = new List<string>();
        if (shown.HasFlag(SummaryElement.Job))
            parts.Add("DRK");
        if (shown.HasFlag(SummaryElement.Dps))
            parts.Add("DPS 21,234 #2/8" + (best ? Loc.F(" NEW BEST ({0})", "+2.1%") : string.Empty));
        if (shown.HasFlag(SummaryElement.Rdps))
            parts.Add("rDPS 20,511 #3/8" + (best ? Loc.F(" (best {0})", "-1.2%") : string.Empty));
        if (shown.HasFlag(SummaryElement.Uptime))
            parts.Add("GCD 98.7%");
        if (shown.HasFlag(SummaryElement.PartyDps))
            parts.Add("pDPS 182,345");
        if (shown.HasFlag(SummaryElement.Deaths))
            parts.Add(Loc.F("Deaths {0}", 1));
        if (shown.HasFlag(SummaryElement.KilledBy))
            parts.Add(Loc.T("Killed by ") + Loc.T("Auto-attack (Preview Boss, 45,210)"));
        if (shown.HasFlag(SummaryElement.Mistakes))
            parts.Add(Loc.T("Mechanics: ") + Loc.T("Vulnerability Up") + " x2");
        var line = $"{Loc.T("[Recap] ")}Brute Bomber (4:32) {Loc.T("Kill")}";
        return Loc.T("e.g. ") + string.Join(" | ", parts.Prepend(line));
    }

    private static (PersonalElement Element, string Label)[] PersonalLabels =>
    [
        (PersonalElement.Gcd, Loc.T("GCD uptime")),
        (PersonalElement.Rotation, Loc.T("Rotation")),
        (PersonalElement.DamageLoss, Loc.T("DPS lost to Damage Down")),
        (PersonalElement.Gauge, Loc.T("Gauge overcap")),
        (PersonalElement.Positionals, Loc.T("Positionals")),
        (PersonalElement.RotationErrors, Loc.T("Rotation errors")),
        (PersonalElement.MitigationPlan, Loc.T("Mitigation plan")),
        (PersonalElement.Dots, Loc.T("DoT uptime")),
        (PersonalElement.Overheal, Loc.T("Overheal")),
        (PersonalElement.Mitigation, Loc.T("Mitigation")),
        (PersonalElement.TankSwaps, Loc.T("Tank swaps")),
    ];

    private static (SummaryElement Element, string Label)[] SummaryLabels =>
    [
        (SummaryElement.Job, Loc.T("Job")),
        (SummaryElement.Dps, Loc.T("DPS")),
        (SummaryElement.Rdps, Loc.T("rDPS")),
        (SummaryElement.Uptime, Loc.T("GCD")),
        (SummaryElement.PartyDps, Loc.T("pDPS")),
        (SummaryElement.Deaths, Loc.T("Deaths")),
        (SummaryElement.KilledBy, Loc.T("Killed by")),
        (SummaryElement.Mistakes, Loc.T("Mechanics")),
    ];

    private static (string Label, string Value)[] SeparatorPresets =>
    [
        (Loc.T("Space"), " "),
        ("|", " | "),
        ("/", " / "),
        ("-", " - "),
        (Loc.T("Double space"), "  "),
    ];

    private bool DrawSeparator(Configuration c)
    {
        var changed = false;
        var preset = Array.FindIndex(SeparatorPresets, p => p.Value == c.BarSeparator);
        var labels = SeparatorPresets.Select(p => p.Label).Append(Loc.T("Custom")).ToArray();
        var custom = labels.Length - 1;
        var selected = editingCustomSeparator || preset < 0 ? custom : preset;

        ImGui.SetNextItemWidth(130);
        if (ImGui.Combo(Loc.T("Separator between elements"), ref selected, labels, labels.Length))
        {
            // "Custom" keeps the current text as a starting point.
            editingCustomSeparator = selected == custom;
            if (selected < SeparatorPresets.Length)
            {
                c.BarSeparator = SeparatorPresets[selected].Value;
                changed = true;
            }
        }

        if (selected == custom)
        {
            var text = c.BarSeparator;
            ImGui.SetNextItemWidth(130);
            if (Theme.InputText(Loc.T("Custom separator"), ref text, 16))
            {
                c.BarSeparator = text;
                changed = true;
            }

            Help(Loc.T("Spaces count: \" | \" puts a space on each side. Some characters may not exist in the game font."));
        }

        return changed;
    }

    private void DrawBarPreviewButton()
    {
        var left = plugin.Bar.PreviewLeft;
        if (left > TimeSpan.Zero)
        {
            if (Theme.GhostButton(Loc.F("Stop the preview ({0:0}s)",Math.Ceiling(left.TotalSeconds))))
                plugin.Bar.StopPreview();
        }
        else if (Theme.PrimaryButton(Loc.T("Preview the server bar")))
        {
            plugin.Bar.StartPreview();
        }

        Help(Loc.T("Shows made-up values in the server bar for 10 seconds, for every element ticked above, in their order. Changes made meanwhile show up right away."));
    }

    private static bool DrawBarLayout(Configuration c)
    {
        var changed = false;
        var layout = c.BarLayout;

        using var table = Theme.Table("##barlayout", 3, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingFixedFit);
        if (!table)
            return false;

        ImGui.TableSetupColumn("##order", ImGuiTableColumnFlags.WidthFixed, 56);
        ImGui.TableSetupColumn("##element", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("##example", ImGuiTableColumnFlags.WidthFixed, Theme.Px(170));

        for (var i = 0; i < layout.Count; i++)
        {
            var item = layout[i];
            using var id = ImRaii.PushId(i);
            ImGui.TableNextRow();
            Theme.RowHover();

            ImGui.TableNextColumn();
            using (ImRaii.Disabled(i == 0))
            {
                if (ImGui.ArrowButton("##up", ImGuiDir.Up))
                {
                    (layout[i - 1], layout[i]) = (layout[i], layout[i - 1]);
                    changed = true;
                }
            }

            ImGui.SameLine(0, 2);
            using (ImRaii.Disabled(i == layout.Count - 1))
            {
                if (ImGui.ArrowButton("##down", ImGuiDir.Down))
                {
                    (layout[i + 1], layout[i]) = (layout[i], layout[i + 1]);
                    changed = true;
                }
            }

            ImGui.TableNextColumn();
            var (label, example, help) = Describe(item.Element, c.RankInRole);
            var enabled = item.Enabled;
            if (Theme.Checkbox(label, ref enabled))
            {
                item.Enabled = enabled;
                changed = true;
            }

            if (help is not null)
                Help(help);

            ImGui.TableNextColumn();
            if (item.Element == BarElement.Rank)
            {
                // The example is a button: rank in the party, or in your role with the gap.
                if (Theme.Chip(example, true))
                {
                    c.RankInRole = !c.RankInRole;
                    changed = true;
                }

                if (ImGui.IsItemHovered())
                    Theme.Tooltip(Loc.T("Click to switch between your rank in the party and your rank in your role."));
            }
            else
            {
                ImGui.TextDisabled(example);
            }
        }

        return changed;
    }

    private static (string Label, string Example, string? Help) Describe(BarElement element, bool rankInRole) => element switch
    {
        BarElement.Rank when !rankInRole => (Loc.T("Rank in the party"), "#2", Loc.T("Personal DPS and rDPS only, when in a party.")),
        BarElement.Rank => (Loc.T("Rank in your role and gap"), "#1 (+8%)",
                            Loc.T("Compared with players of your role only (tanks, healers or DPS): with the first one, or with the second one when you are first. Uses rDPS when the metric is rDPS.")),
        BarElement.Value => (Loc.T("Value"), Loc.T("21,234 DPS"), null),
        BarElement.Pace => (Loc.T("Pace vs your best pull"), Loc.T("Best +4%"),
                            Loc.T("Damage done so far compared with your best pull of the same encounter, at the same second.")),
        BarElement.Uptime => (Loc.T("GCD uptime"), Loc.T("GCD 98.7%"),
                              Loc.T("Share of the time an enemy was targetable during which your GCD was rolling or you were casting. Deaths count as lost time. In an ultimate, uptime of the current phase.")),
        BarElement.PhaseDps => (Loc.T("Ultimate phase boss DPS"), Loc.T("Boss 145,000 (+3.6%)"),
                                Loc.T("In an ultimate, DPS on the bosses of the current phase only, and its gap to the DPS needed for the phase enrage (DPS check tab). Green / red against that requirement.")),
        BarElement.Phase => (Loc.T("Ultimate phase"), "P1", Loc.T("Current phase number, in the supported ultimates (DPS check tab).")),
        BarElement.EnrageTimer => (Loc.T("Enrage timer"), Loc.T("Enrage 3:12"),
                                   Loc.T("Time left before the enrage entered for this fight in the DPS check tab. Red for the last 30 seconds.")),
        BarElement.DotUptime => (Loc.T("DoT uptime"), Loc.T("DoT 97.1%"),
                                 Loc.T("Jobs with a damage over time only: share of the time each of your DoTs was on the boss while it could be attacked. Several DoTs are shown one after the other.")),
        BarElement.Duration => (Loc.T("Fight duration"), "3:42", Loc.T("Time since the pull. Stays on the final time once the fight is over.")),
        _ => (element.ToString(), string.Empty, null),
    };

    private void DrawDpsCheckTab()
    {
        var changed = false;

        Theme.Hint(Loc.T("Min pDPS = boss HP / enrage time, or the value typed by hand when one of them is missing. It colors the pDPS value and the enrage timer."));

        var boss = plugin.Boss.Current;
        var territory = plugin.CurrentTerritory;
        ImGui.TextDisabled(boss is not null
                               ? Loc.F("Boss detected: {0} - {1:N0} HP",boss.Name,boss.MaxHp)
                               : Loc.T("Boss HP is read from the game during a fight (enemy with the most HP)."));
        ImGui.TextDisabled(Loc.F("Current zone: {0} ({1})",ZoneName(territory),territory));

        ImGui.SetNextItemWidth(220);
        Theme.InputTextWithHint("##fightfilter", Loc.T("Search a fight"), ref fightFilter, 64);
        ImGui.Spacing();

        using (var child = ImRaii.Child("##dpschecks", new Vector2(-1, -1)))
        {
            if (child)
            {
                changed |= DrawFightSection(FightCategory.Ultimate, Loc.T("Ultimate"), boss);
                changed |= DrawFightSection(FightCategory.Savage, Loc.T("Savage"), boss);
                changed |= DrawFightSection(FightCategory.Extreme, Loc.T("Extreme"), boss);
                changed |= DrawCustomChecks(boss);
            }
        }

        if (changed)
            plugin.OnConfigChanged();
    }

    /// <summary>One row per fight of the kind, most recent first. A check is only saved once something is entered.</summary>
    private bool DrawFightSection(FightCategory category, string label, BossInfo? boss)
    {
        var c = plugin.Configuration;
        var changed = false;
        var fights = plugin.Fights.Of(category)
                           .Where(f => fightFilter.Length == 0 || f.Name.Contains(fightFilter, StringComparison.OrdinalIgnoreCase))
                           .ToList();

        var flags = category == FightCategory.Ultimate || fightFilter.Length > 0 ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None;
        if (!ImGui.CollapsingHeader($"{label} ({fights.Count})###section{category}", flags))
            return false;

        if (category == FightCategory.Ultimate)
        {
            changed |= Checkbox(Loc.T("Track ultimate phases"), c.UltimateMode, v => c.UltimateMode = v);
            Help(Loc.T("In an ultimate the fight never stops between phases. Each supported phase gets its own timer, starting when its boss becomes targetable, and only its own bosses count for the DPS check (adds are ignored). Enrage timer and Ultimate phase boss DPS then follow the current phase. Each phase's enrage is measured from the phase start."));
        }

        // Then one group per expansion, the most recent first (and open).
        var first = true;
        foreach (var expansion in fights.GroupBy(f => f.ExpansionId).OrderByDescending(g => g.Key))
        {
            var open = first || fightFilter.Length > 0;
            first = false;
            var nodeFlags = open ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None;
            using var node = ImRaii.TreeNode($"{expansion.First().Expansion} ({expansion.Count()})###exp{category}{expansion.Key}", nodeFlags);
            if (!node)
                continue;

            // Ultimates: one more level, each ultimate with its phases.
            if (category == FightCategory.Ultimate)
            {
                foreach (var fight in expansion)
                    changed |= DrawUltimateFight(fight, boss);
            }
            else
            {
                changed |= DrawFightTable(category, $"{category}{expansion.Key}", expansion.ToList(), boss);
            }
        }

        return changed;
    }

    private bool DrawFightTable(FightCategory category, string id, List<FightEntry> fights, BossInfo? boss)
    {
        var c = plugin.Configuration;
        var changed = false;
        // The names are never cut: their column is as wide as the longest one, and the table scrolls when too narrow.
        var nameWidth = NameColumnWidth(Loc.T("Fight"), fights.Select(f => f.Name));
        var layout = CheckTable(fights.Count + (category == FightCategory.Savage ? fights.Count / 4 : 0), nameWidth + Theme.Px(CheckColumnsWidth));
        using var table = Theme.Table($"##fights{id}", 5, layout.Flags, layout.Size, layout.InnerWidth);
        if (!table)
            return false;

        ImGui.TableSetupColumn(Loc.T("Fight"), ImGuiTableColumnFlags.WidthFixed, nameWidth);
        ImGui.TableSetupColumn(Loc.T("Boss HP"), ImGuiTableColumnFlags.WidthFixed, Theme.Px(140));
        ImGui.TableSetupColumn(Loc.T("Enrage (m:s)"), ImGuiTableColumnFlags.WidthFixed, Theme.Px(90));
        ImGui.TableSetupColumn(Loc.T("Min pDPS"), ImGuiTableColumnFlags.WidthFixed, Theme.Px(90));
        ImGui.TableSetupColumn("##notes", ImGuiTableColumnFlags.WidthStretch, 1f);
        Theme.TableHeaders();

        // Savage raids come in tiers of four fights: a thin band between tiers (not while searching, the list is cut).
        var tierSeparators = category == FightCategory.Savage && fightFilter.Length == 0;
        for (var i = 0; i < fights.Count; i++)
        {
            var fight = fights[i];
            if (tierSeparators && i > 0 && i % 4 == 0)
            {
                ImGui.TableNextRow(ImGuiTableRowFlags.None, Theme.Px(3));
                ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, Theme.U32(Theme.Gold, 0.35f));
            }

            using var rowId = ImRaii.PushId((int)fight.TerritoryId);
            ImGui.TableNextRow();
            Theme.RowHover();
            var here = fight.TerritoryId == plugin.CurrentTerritory;
            var check = FightCheck(fight);
            // Without a check of the player, the built-in one is shown (greyed), and typing a value overrides it.
            var builtIn = check is null ? FightDefaults.Threshold(fight.TerritoryId, string.Empty) : null;
            var shown = check ?? builtIn;

            ImGui.TableNextColumn();
            if (here)
                ImGui.TextColored(c.AboveThresholdColor, fight.Name);
            else
                ImGui.TextUnformatted(fight.Name);
            if (ImGui.IsItemHovered())
                Theme.Tooltip(here ? Loc.F("You are here (zone {0}).",fight.TerritoryId) : Loc.F("Zone {0}",fight.TerritoryId));

            using (ImRaii.PushColor(ImGuiCol.Text, Theme.TextFaint, builtIn is not null))
            {
                ImGui.TableNextColumn();
                if (DrawHpInput(shown?.BossHp ?? 0, here ? boss : null, out var hp))
                    changed |= EditFightCheck(fight, t => t.BossHp = hp);

                ImGui.TableNextColumn();
                if (DrawEnrageInput(shown?.EnrageSeconds ?? 0, out var enrage))
                    changed |= EditFightCheck(fight, t => t.EnrageSeconds = enrage);
            }

            ImGui.TableNextColumn();
            if (shown is { UsesBossHp: true })
            {
                // Computed from HP and enrage: shown, not editable.
                if (builtIn is not null)
                    ImGui.TextColored(Theme.TextFaint, shown.EffectiveMinPartyDps.ToString("N0"));
                else
                    ImGui.TextUnformatted(shown.EffectiveMinPartyDps.ToString("N0"));
            }
            else
            {
                var min = check?.MinPartyDps ?? 0;
                ImGui.SetNextItemWidth(-1);
                if (ImGui.InputDouble("##minpdps", ref min, 0, 0, "%.0f"))
                    changed |= EditFightCheck(fight, t => t.MinPartyDps = Math.Max(0, min));
            }

            ImGui.TableNextColumn();
            if (builtIn is not null)
                DrawBuiltInNote(fight.TerritoryId);
        }

        return changed;
    }

    /// <summary>The phases of a supported ultimate, under its row: each with its own HP, enrage and required DPS.</summary>
    /// <summary>
    /// An ultimate as its own node: one block per phase (title, then the boss row with HP, enrage and required DPS),
    /// and the whole-fight check last. Ultimates whose phases are not supported yet only have the whole-fight check.
    /// </summary>
    private bool DrawUltimateFight(FightEntry fight, BossInfo? boss)
    {
        var here = fight.TerritoryId == plugin.CurrentTerritory;
        using var color = ImRaii.PushColor(ImGuiCol.Text, plugin.Configuration.AboveThresholdColor, here);
        using var node = ImRaii.TreeNode($"{fight.Name}###ult{fight.TerritoryId}");
        color.Dispose();
        if (!node)
            return false;

        var definition = UltimateDefinitions.All.FirstOrDefault(u => u.TerritoryId == fight.TerritoryId);
        if (definition is null)
        {
            Theme.Hint(Loc.T("Phases not supported yet: one check for the whole fight."));
            return DrawFightTable(FightCategory.Ultimate, $"ult{fight.TerritoryId}", [fight], boss);
        }

        // Transitions have no boss, so nothing to check: only the boss phases are listed.
        foreach (var phase in definition.Phases.Where(p => !p.IsTransition))
        {
            using var id = ImRaii.PushId(phase.Key);
            ImGui.TextColored(Theme.Gold, PhaseTitle(phase));
            DrawPhaseTable(phase);
        }

        ImGui.TextColored(Theme.Gold, Loc.T("Whole fight"));
        Help(Loc.T("Optional: a check on the party DPS of the whole pull, used for the pDPS value of the server bar."));
        return DrawFightTable(FightCategory.Ultimate, $"ultall{fight.TerritoryId}", [fight], boss);
    }

    // "P1" -> "Phase 1"; named steps ("Limit Cut") stay as they are.
    private static string PhaseTitle(UltimatePhase phase) =>
        phase.Label.Length > 1 && phase.Label[0] == 'P' && phase.Label[1..].All(char.IsDigit)
            ? Loc.F("Phase {0}",phase.Label[1..])
            : phase.Label;

    /// <summary>The boss row of an ultimate phase: combined HP, enrage, required DPS, timings from your pulls.</summary>
    private void DrawPhaseTable(UltimatePhase phase)
    {
        var c = plugin.Configuration;
        var tracker = plugin.Ultimates;

        var nameWidth = NameColumnWidth(Loc.T("Boss"), [phase.Name]);
        // The notes column holds the "Use last wipe" button: keep room for it too.
        var layout = CheckTable(1, nameWidth + Theme.Px(CheckColumnsWidth + 170));
        using var table = Theme.Table("##phase", 5, layout.Flags, layout.Size, layout.InnerWidth);
        if (!table)
            return;

        ImGui.TableSetupColumn(Loc.T("Boss"), ImGuiTableColumnFlags.WidthFixed, nameWidth);
        ImGui.TableSetupColumn(Loc.T("Boss HP (all)"), ImGuiTableColumnFlags.WidthFixed, Theme.Px(140));
        ImGui.TableSetupColumn(Loc.T("Enrage (m:s)"), ImGuiTableColumnFlags.WidthFixed, Theme.Px(90));
        ImGui.TableSetupColumn(Loc.T("Required DPS"), ImGuiTableColumnFlags.WidthFixed, Theme.Px(90));
        ImGui.TableSetupColumn("##notes", ImGuiTableColumnFlags.WidthStretch, 1f);
        Theme.TableHeaders();
        ImGui.TableNextRow();
        Theme.RowHover();

        ImGui.TableNextColumn();
        ImGui.TextUnformatted(phase.Name);
        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.F("Tracked: {0}",string.Join(", ", phase.TrackedBosses))
                          + (phase.EndAtHp is { } end ? Environment.NewLine + Loc.F("Pushed at {0}% HP: only the HP above it count for the check.",$"{end * 100:0}") : string.Empty));

        ImGui.TableNextColumn();
        DrawPhaseHp(phase);

        ImGui.TableNextColumn();
        // Without a value of the player, the built-in enrage is shown (greyed), and typing a value overrides it.
        var builtInEnrage = c.UltimateEnrageSeconds.GetValueOrDefault(phase.Key) <= 0 && phase.BuiltInEnrage is > 0;
        var enrage = c.PhaseEnrage(phase) ?? 0;
        using (ImRaii.PushColor(ImGuiCol.Text, Theme.TextFaint, builtInEnrage))
        {
            if (DrawEnrageInput(enrage, out var newEnrage))
                SetPhaseEnrage(phase.Key, newEnrage);
        }

        ImGui.TableNextColumn();
        var phaseHp = c.PhaseCheckHp(phase, 0);
        if (phaseHp > 0 && enrage > 0)
            ImGui.TextUnformatted(NumberFormat.Format(phaseHp / enrage, NumberStyle.Grouped));
        else
            ImGui.TextDisabled("-");

        ImGui.TableNextColumn();
        if (builtInEnrage)
        {
            ImGui.TextDisabled(Loc.T("built-in"));
            if (ImGui.IsItemHovered())
                Theme.Tooltip(Loc.T("Known enrage of this phase. Type a value to override it, clear the field to go back to it."));
            if (tracker.LastWipes.ContainsKey(phase.Key) || tracker.LastClears.ContainsKey(phase.Key))
                ImGui.SameLine();
        }

        if (tracker.LastWipes.TryGetValue(phase.Key, out var wipe))
        {
            if (ImGui.SmallButton(Loc.F("Use last wipe ({0})",NumberFormat.Duration(wipe))))
                SetPhaseEnrage(phase.Key, Math.Round(wipe.TotalSeconds));
            if (ImGui.IsItemHovered())
                Theme.Tooltip(Loc.T("Phase time when your last pull ended in this phase, e.g. a wipe to the enrage."));
        }

        if (tracker.LastClears.TryGetValue(phase.Key, out var clear))
        {
            if (tracker.LastWipes.ContainsKey(phase.Key))
                ImGui.SameLine();
            ImGui.TextDisabled(Loc.F("last clear {0}",NumberFormat.Duration(clear)));
        }
    }

    /// <summary>Checks that are not the zone-wide check of a listed fight: other zones, or a single encounter.</summary>
    private bool DrawCustomChecks(BossInfo? boss)
    {
        var c = plugin.Configuration;
        var changed = false;

        if (!ImGui.CollapsingHeader(Loc.T("Other / custom###sectionCustom")))
            return false;

        Theme.Hint(Loc.T("Any other zone, or a single encounter of a zone: an entry with an encounter name only applies to that fight and wins over a zone-wide one. Zone 0 = any zone."));

        var territory = plugin.CurrentTerritory;
        var zoneName = ZoneName(territory);
        var encounter = plugin.Tracker.Latest?.Encounter.Title ?? string.Empty;

        using (ImRaii.Disabled(territory == 0))
        {
            if (ImGui.Button(Loc.T("Add current zone")))
            {
                c.Thresholds.Add(new PartyDpsThreshold { TerritoryId = territory, Label = zoneName });
                changed = true;
            }
        }

        ImGui.SameLine();
        using (ImRaii.Disabled(encounter.Length == 0))
        {
            if (ImGui.Button(encounter.Length > 0 ? Loc.F("Add last encounter ({0})",encounter) : Loc.T("Add last encounter")))
            {
                c.Thresholds.Add(new PartyDpsThreshold
                {
                    TerritoryId = territory, EncounterName = encounter, Label = encounter, BossHp = boss?.MaxHp ?? 0,
                });
                changed = true;
            }
        }

        ImGui.SameLine();
        if (ImGui.Button(Loc.T("Add empty row")))
        {
            c.Thresholds.Add(new PartyDpsThreshold());
            changed = true;
        }

        var customRows = c.Thresholds.Count(t => !IsFightCheck(t));
        var layout = CheckTable(customRows, Theme.Px(60 + 2 * 160 + CheckColumnsWidth + 24));
        using var table = Theme.Table("##thresholds", 7, layout.Flags, layout.Size, layout.InnerWidth);
        if (!table)
            return changed;

        ImGui.TableSetupColumn(Loc.T("Zone ID"), ImGuiTableColumnFlags.WidthFixed, Theme.Px(60));
        ImGui.TableSetupColumn(Loc.T("Encounter (optional)"), ImGuiTableColumnFlags.WidthStretch, 1f);
        ImGui.TableSetupColumn(Loc.T("Label"), ImGuiTableColumnFlags.WidthStretch, 1f);
        ImGui.TableSetupColumn(Loc.T("Boss HP"), ImGuiTableColumnFlags.WidthFixed, Theme.Px(140));
        ImGui.TableSetupColumn(Loc.T("Enrage (m:s)"), ImGuiTableColumnFlags.WidthFixed, Theme.Px(90));
        ImGui.TableSetupColumn(Loc.T("Min pDPS"), ImGuiTableColumnFlags.WidthFixed, Theme.Px(90));
        ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed, Theme.Px(24));
        Theme.TableHeaders();

        for (var i = 0; i < c.Thresholds.Count; i++)
        {
            var t = c.Thresholds[i];
            if (IsFightCheck(t))
                continue;

            using var id = ImRaii.PushId(i);
            ImGui.TableNextRow();
            Theme.RowHover();

            ImGui.TableNextColumn();
            var tid = (int)t.TerritoryId;
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputInt("##tid", ref tid, 0))
            {
                t.TerritoryId = (uint)Math.Max(0, tid);
                changed = true;
            }

            ImGui.TableNextColumn();
            var name = t.EncounterName;
            ImGui.SetNextItemWidth(-1);
            if (Theme.InputText("##enc", ref name, 128))
            {
                t.EncounterName = name.Trim();
                changed = true;
            }

            ImGui.TableNextColumn();
            var label = t.Label;
            ImGui.SetNextItemWidth(-1);
            if (Theme.InputText("##label", ref label, 128))
            {
                t.Label = label;
                changed = true;
            }

            ImGui.TableNextColumn();
            if (DrawHpInput(t.BossHp, boss, out var hp))
            {
                t.BossHp = hp;
                changed = true;
            }

            ImGui.TableNextColumn();
            if (DrawEnrageInput(t.EnrageSeconds, out var enrage))
            {
                t.EnrageSeconds = enrage;
                changed = true;
            }

            ImGui.TableNextColumn();
            if (t.UsesBossHp)
            {
                ImGui.TextUnformatted(t.EffectiveMinPartyDps.ToString("N0"));
            }
            else
            {
                var min = t.MinPartyDps;
                ImGui.SetNextItemWidth(-1);
                if (ImGui.InputDouble("##minpdps", ref min, 0, 0, "%.0f"))
                {
                    t.MinPartyDps = Math.Max(0, min);
                    changed = true;
                }
            }

            ImGui.TableNextColumn();
            if (ImGui.Button("X"))
            {
                c.Thresholds.RemoveAt(i);
                changed = true;
                break;
            }
        }

        return changed;
    }

    // Boss HP, enrage and min / required DPS columns, with their cell padding.
    private const float CheckColumnsWidth = 400;

    /// <summary>Width of a name column: its longest entry (or header), never cut.</summary>
    private static float NameColumnWidth(string header, IEnumerable<string> names) =>
        names.Append(header).Max(n => ImGui.CalcTextSize(n).X) + Theme.Px(8);

    /// <summary>
    /// Layout of a DPS check table, sized to its rows. Narrower than <paramref name="minWidth"/>, it keeps that width and scrolls
    /// sideways instead of squashing its columns (a scrolling table needs an explicit height).
    /// </summary>
    private static (ImGuiTableFlags Flags, Vector2 Size, float InnerWidth) CheckTable(int rows, float minWidth)
    {
        var flags = ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.PadOuterX;
        var narrow = ImGui.GetContentRegionAvail().X < minWidth;
        var height = 0f;
        if (narrow)
        {
            flags |= ImGuiTableFlags.ScrollX;
            var cell = ImGui.GetStyle().CellPadding.Y * 2;
            height = ImGui.GetTextLineHeight() + cell + rows * (ImGui.GetFrameHeight() + cell)
                     + ImGui.GetStyle().ScrollbarSize + Theme.Px(4);
        }

        return (flags, new Vector2(-1, height), narrow ? minWidth : 0);
    }

    /// <summary>"built-in" with the values of each fight of the zone on hover.</summary>
    private static void DrawBuiltInNote(uint territory)
    {
        ImGui.TextDisabled(Loc.T("built-in"));
        if (!ImGui.IsItemHovered())
            return;

        var lines = FightDefaults.In(territory).Select(d =>
            Loc.F("{0}: {1} HP, enrage ",FightDefaults.LocalName(d.Boss),NumberFormat.Format(d.BossHp, NumberStyle.Grouped))
            + (d.EnrageSeconds > 0 ? NumberFormat.Duration(TimeSpan.FromSeconds(d.EnrageSeconds)) : Loc.T("unknown")));
        Theme.Tooltip(Loc.T("Read from FFLogs: boss HP from recent logs, enrage from the wipes to the enrage after release.\n")
                         + string.Join("\n", lines) + Loc.T("\nType a value to use your own instead."));
    }

    // A listed fight's own check: its whole zone, no encounter name.
    private bool IsFightCheck(PartyDpsThreshold t) => t.EncounterName.Length == 0 && plugin.Fights.Contains(t.TerritoryId);

    private PartyDpsThreshold? FightCheck(FightEntry fight) =>
        plugin.Configuration.Thresholds.FirstOrDefault(t => t.TerritoryId == fight.TerritoryId && t.EncounterName.Length == 0);

    /// <summary>Edits the fight's check, creating it on the first value and dropping it once everything is cleared.</summary>
    private bool EditFightCheck(FightEntry fight, System.Action<PartyDpsThreshold> edit)
    {
        var thresholds = plugin.Configuration.Thresholds;
        var check = FightCheck(fight);
        if (check is null)
        {
            check = new PartyDpsThreshold { TerritoryId = fight.TerritoryId, Label = fight.Name };
            // Start from the built-in values when the zone has a single fight (they would not fit both fights of a zone).
            if (FightDefaults.In(fight.TerritoryId).ToList() is [var single])
            {
                check.BossHp = single.BossHp;
                check.EnrageSeconds = single.EnrageSeconds;
            }

            thresholds.Add(check);
        }

        edit(check);
        if (check is { BossHp: 0, EnrageSeconds: 0, MinPartyDps: 0 })
            thresholds.Remove(check);
        return true;
    }

    /// <summary>HP field, with a button taking the max HP of the boss being fought.</summary>
    private static bool DrawHpInput(double value, BossInfo? boss, out double result)
    {
        result = value;
        var changed = false;
        ImGui.SetNextItemWidth(-40);
        if (ImGui.InputDouble("##hp", ref result, 0, 0, "%.0f"))
        {
            result = Math.Max(0, result);
            changed = true;
        }

        ImGui.SameLine(0, 2);
        using (ImRaii.Disabled(boss is null))
        {
            if (ImGui.SmallButton(Loc.T("Get")))
            {
                result = boss!.MaxHp;
                changed = true;
            }
        }

        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            Theme.Tooltip(Loc.T("Use the max HP of the boss of the current fight (only in this fight's zone).\nFor a fight with several bosses or HP pools, add them up by hand."));
        }

        return changed;
    }

    /// <summary>Minutes : seconds fields.</summary>
    private static bool DrawEnrageInput(double value, out double result)
    {
        var minutes = (int)(value / 60);
        var seconds = (int)(value % 60);
        ImGui.SetNextItemWidth(40);
        var changed = ImGui.InputInt("##min", ref minutes, 0);
        ImGui.SameLine(0, 2);
        ImGui.TextUnformatted(":");
        ImGui.SameLine(0, 2);
        ImGui.SetNextItemWidth(-1);
        changed |= ImGui.InputInt("##sec", ref seconds, 0);
        result = changed ? Math.Clamp(minutes, 0, 120) * 60 + Math.Clamp(seconds, 0, 59) : value;
        return changed;
    }

    private void DrawChatSummaryTab()
    {
        var c = plugin.Configuration;
        var changed = false;

        Theme.SectionHeader(Loc.T("When"));
        changed |= Checkbox(Loc.T("Print a summary in chat after each pull"), c.ChatSummary, v => c.ChatSummary = v);
        using (ImRaii.Disabled(!c.ChatSummary))
        {
            ImGui.Indent();
            changed |= Checkbox(Loc.T("Also in dungeons"), c.ChatSummaryInDungeons, v => c.ChatSummaryInDungeons = v);
            changed |= Checkbox(Loc.T("Also at the end of each ultimate phase"), c.ChatSummaryPhases, v => c.ChatSummaryPhases = v);
            ImGui.Unindent();
        }

        changed |= Checkbox(Loc.T("Print each party death in chat as it happens"), c.ChatDeaths, v => c.ChatDeaths = v);
        Help(Loc.T("During the fight, for every party member (you included): who died, when, and what killed them, e.g. [Death] 7:35 Cyra Frostvale (DNC): Memento Mori (Necron, 3,948,501). Stops once the party wipes (the recap tells the rest). Party members far from you may be missed."));
        using (ImRaii.Disabled(!c.ChatDeaths))
        {
            ImGui.Indent();
            changed |= Checkbox(Loc.T("Show the overkill"), c.ChatDeathsOverkill, v => c.ChatDeathsOverkill = v);
            Help(Loc.T("The damage of the killing hit beyond the HP that was left, e.g. ... (Necron, 3,948,501) overkill 3,812,240. Not shown for deaths without a hit (fall, debuff)."));
            ImGui.Unindent();
        }

        using (ImRaii.Disabled(!c.ChatSummary))
        {
            Theme.SectionHeader(Loc.T("Values shown"));
            foreach (var (element, label) in SummaryLabels)
            {
                // Same line as the previous checkbox when it fits.
                if (element != SummaryLabels[0].Element)
                {
                    ImGui.SameLine();
                    var width = ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize(label).X;
                    if (ImGui.GetContentRegionAvail().X < width)
                        ImGui.NewLine();
                }
                var on = c.ChatSummaryElements.HasFlag(element);
                if (Theme.Checkbox($"{label}##summary", ref on))
                {
                    c.ChatSummaryElements = on ? c.ChatSummaryElements | element : c.ChatSummaryElements & ~element;
                    changed = true;
                }
            }

            Theme.SectionHeader(Loc.T("Comparison"));
            changed |= Checkbox(Loc.T("Compare DPS, rDPS, GCD and pDPS with your best kill"), c.ChatSummaryCompareBest,
                                v => c.ChatSummaryCompareBest = v);
            Help(Loc.T("After each value: NEW BEST with the gain, or the gap to your best kill of the same fight. Wipes are never compared."));
            Theme.Hint(RecapExample(c));
        }

        Theme.SectionHeader(Loc.T("Preview"));
        if (Theme.PrimaryButton(Loc.T("Preview the chat summary")))
            plugin.Chat.PrintPreview();
        Help(Loc.T("Prints a summary with made-up values in your chat (only you see it), showing the values ticked above. With ultimate phase summaries on, a phase summary too."));

        if (changed)
            plugin.OnConfigChanged();
    }

    private void DrawPullsTab()
    {
        var c = plugin.Configuration;
        var changed = false;

        Theme.SectionHeader(Loc.T("Recording"));
        changed |= Checkbox(Loc.T("Only record pulls inside duties"), c.RecordOnlyInDuties, v => c.RecordOnlyInDuties = v);

        ImGui.TextUnformatted(Loc.T("Content recorded"));
        Help(Loc.T("Kinds of content whose pulls are saved in the history. The others are not kept (their chat summary is still printed). Pulls already recorded stay."));
        var categories = ContentCategories.Labels;
        for (var i = 0; i < categories.Length; i++)
        {
            var (category, label) = categories[i];
            if (i > 0)
            {
                // Same line as the previous checkbox when it fits.
                ImGui.SameLine();
                var width = ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize(label).X;
                if (ImGui.GetContentRegionAvail().X < width)
                    ImGui.NewLine();
            }

            var on = (c.RecordedCategories & category) != 0;
            changed |= Checkbox($"{label}##record{i}", on, v => c.RecordedCategories = v ? c.RecordedCategories | category : c.RecordedCategories & ~category);
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));

        var min = c.MinPullSeconds;
        ImGui.SetNextItemWidth(120);
        if (ImGui.InputInt(Loc.T("Ignore pulls shorter than (s)"), ref min))
        {
            c.MinPullSeconds = Math.Clamp(min, 0, 600);
            changed = true;
        }

        var max = c.MaxHistory;
        ImGui.SetNextItemWidth(120);
        if (ImGui.InputInt(Loc.T("Pulls kept in history"), ref max, 50))
        {
            c.MaxHistory = Math.Clamp(max, 10, 5000);
            changed = true;
        }

        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Number of pulls saved (10 to 5000, 300 by default). Past it, the oldest pulls are removed when a new one is recorded."));

        Theme.SectionHeader(Loc.T("Failed mechanics"));
        changed |= Checkbox(Loc.T("Ignore tankbuster vulnerabilities on tanks"), c.MistakesIgnoreTankbusters,
                            v => c.MistakesIgnoreTankbusters = v);
        Theme.HelpMarker(
            Loc.T("A failed mechanic is an enemy action putting a penalty debuff on a party member: Vulnerability Up (physical, magic), Damage Down, Down for the Count.\nTankbusters often put a vulnerability on the tanks on purpose: with this on, a vulnerability on a tank from an action hitting at most two players is not counted."));
        Theme.Icon(FontAwesomeIcon.ExclamationTriangle, Theme.Warn);
        ImGui.SameLine();
        using (ImRaii.PushColor(ImGuiCol.Text, Theme.Warn))
            ImGui.TextWrapped(Loc.T("Work in progress: this option is not perfect yet, some tankbusters may still be counted (or other hits ignored)."));

        Theme.SectionHeader(Loc.T("History"));
        Theme.Badge(Loc.F("{0} / {1} pulls",plugin.History.Pulls.Count,c.MaxHistory), plugin.History.Pulls.Count >= c.MaxHistory ? Theme.Warn : Theme.Gold);
        ImGui.SameLine();
        Theme.Hint(Loc.T("recorded. /raidcompanion history to browse them."));

        // How full the history is: the oldest pulls go once it is.
        var fill = c.MaxHistory > 0 ? Math.Clamp((float)plugin.History.Pulls.Count / c.MaxHistory, 0f, 1f) : 0f;
        var barPos = ImGui.GetCursorScreenPos();
        var barSize = new Vector2(Math.Min(ImGui.GetContentRegionAvail().X, Theme.Px(320)), Theme.Px(6));
        var barList = ImGui.GetWindowDrawList();
        barList.AddRectFilled(barPos, barPos + barSize, Theme.U32(Theme.Line, 0.35f), barSize.Y / 2);
        if (fill > 0)
            barList.AddRectFilled(barPos, barPos + new Vector2(Math.Max(barSize.X * fill, barSize.Y), barSize.Y),
                                  Theme.U32(fill >= 1 ? Theme.Warn : Theme.Gold, 0.85f), barSize.Y / 2);
        ImGui.Dummy(barSize);
        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Once full, each new pull replaces the oldest one."));

        if (changed)
            plugin.OnConfigChanged();
    }

    /// <summary>
    /// Combined HP of the phase's bosses: detected in game (all of them must die, so they add up), or entered by hand.
    /// </summary>
    private void DrawPhaseHp(UltimatePhase phase)
    {
        var c = plugin.Configuration;
        var detected = c.UltimatePhaseHpDetected.GetValueOrDefault(phase.Key);
        var manual = c.UltimatePhaseHp.GetValueOrDefault(phase.Key);

        ImGui.SetNextItemWidth(-1);
        var hint = detected > 0 ? NumberFormat.Format(detected, NumberStyle.Grouped) : Loc.T("not seen yet");
        var text = manual > 0 ? manual.ToString("0") : string.Empty;
        if (Theme.InputTextWithHint("##hp", hint, ref text, 16))
        {
            if (double.TryParse(text.Replace(",", string.Empty).Replace(" ", string.Empty), out var value) && value > 0)
                c.UltimatePhaseHp[phase.Key] = value;
            else
            {
                c.UltimatePhaseHp.Remove(phase.Key);
                if (text.Trim().Length > 0)
                    Theme.Refuse("##hp");
            }
            plugin.OnConfigChanged();
        }

        if (ImGui.IsItemHovered())
        {
            var bosses = phase.TrackedBosses.Count > 1 ? $" ({string.Join(" + ", phase.TrackedBosses)})" : string.Empty;
            Theme.Tooltip(Loc.F("Combined max HP of the phase's bosses{0}.\n",bosses)
                             + (detected > 0 ? Loc.F("Read in game: {0:N0}.\n",detected) : Loc.T("Read automatically the first time the phase is reached.\n"))
                             + Loc.T("Type a value to override it, clear the field to go back to the detected HP."));
        }
    }

    private void SetPhaseEnrage(string key, double seconds)
    {
        var c = plugin.Configuration;
        if (seconds > 0)
            c.UltimateEnrageSeconds[key] = seconds;
        else
            c.UltimateEnrageSeconds.Remove(key);
        plugin.OnConfigChanged();
    }

    private static void Help(string text) => Theme.HelpMarker(text);

    // Checkboxes on two columns of the same width (each TableNextColumn goes to the next cell).
    private static ImRaii.TableDisposable TwoColumns(string id)
    {
        var table = ImRaii.Table(id, 2, ImGuiTableFlags.SizingStretchSame);
        return table;
    }

    private static bool Checkbox(string label, bool value, System.Action<bool> set)
    {
        if (!Theme.Checkbox(label, ref value))
            return false;
        set(value);
        return true;
    }

    private static bool ColorEdit(string label, Vector4 value, System.Action<Vector4> set)
    {
        if (!ImGui.ColorEdit4(label, ref value, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoAlpha))
            return false;
        set(value);
        return true;
    }

    private static string ZoneName(uint territory) =>
        Plugin.DataManager.GetExcelSheet<TerritoryType>().TryGetRow(territory, out var row)
            ? row.PlaceName.Value.Name.ExtractText()
            : Loc.T("Unknown");
}
