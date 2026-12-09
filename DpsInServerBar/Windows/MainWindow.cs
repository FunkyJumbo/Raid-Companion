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

/// <summary>Live encounter breakdown and pull history, opened with right click on the bar entry or /raidcompanion.</summary>
public sealed partial class MainWindow : Window
{
    private readonly Plugin plugin;
    private readonly DpsGraph graph = new();

    private int selectedTab;
    // The fight picked, and with an ultimate the phase reached to show (0 for all) and the fight it was picked for:
    // History and Progression each keep their own (0 History, 1 Progression).
    private readonly string[] fightFilters = [string.Empty, string.Empty];
    private readonly int[] phaseFilters = new int[2];
    private readonly string[] phaseFilterFights = [string.Empty, string.Empty];
    private int FilterView => ShowProgression ? 1 : 0;

    private string historyFilter
    {
        get => fightFilters[FilterView];
        set => fightFilters[FilterView] = value;
    }

    private int historyPhase
    {
        get => phaseFilters[FilterView];
        set => phaseFilters[FilterView] = value;
    }

    private string historyPhaseFight
    {
        get => phaseFilterFights[FilterView];
        set => phaseFilterFights[FilterView] = value;
    }
    private Guid? selectedId;
    private Guid? compareId;
    // The Progression tab: the History's filters, then the progression of the chosen encounter.
    private bool ShowProgression => selectedTab == 2;
    private string groupSearch = string.Empty;
    private string encounterSearch = string.Empty;
    private bool progressionByTime;

    // History: the table of enemy casts and party debuffs under the timeline.
    private bool showFightLog;
    private bool fightLogCasts = true;
    private bool fightLogDebuffs = true;
    private string fightLogSearch = string.Empty;
    private Guid? lastTickedPull; // anchor of a Shift+click range in the Pulls pop-up
    private string groupName = string.Empty;

    /// <summary>Height the selected pull's details need to be fully visible (graph at its smallest), from the last frame.</summary>
    private float detailsHeight;

    /// <summary>Height added to the pull list by dragging its grip.</summary>
    private float pullListExtra;

    // Height the window needs to show everything, from the last frame (pixels); null when a part grows with the
    // window (a graph): the window then has no height limit.
    private float? fitHeight;
    private IDisposable? themeScope;

    public MainWindow(Plugin plugin) : base(Loc.T("Raid Companion###DpsInServerBarMain"))
    {
        Loc.Changed += () => WindowName = Loc.T("Raid Companion###DpsInServerBarMain");
        this.plugin = plugin;
        AllowBackgroundBlur = false;
        // The tabs stay at the top: only the view under them scrolls (its own child).
        Flags |= ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
        Size = new Vector2(760, 640);
        SizeCondition = ImGuiCond.FirstUseEver;
        shot = new WindowShot(this);
        TitleBarButtons.Add(shot.TitleBarButton(() => TabNames[selectedTab], ShotHeight, OnScreenshotStart));
        TitleBarButtons.Add(shot.TallButton());
    }

    /// <summary>History tab with this pull selected (when it is still recorded).</summary>
    public void ShowPull(Guid pullId)
    {
        ShowHistory();
        if (plugin.History.Pulls.FirstOrDefault(p => p.Id == pullId) is not { } pull)
            return;

        selectedId = pullId;
        // Another encounter picked in the filter: show them all, so the pull shows in the list.
        if (historyFilter.Length > 0 && !Progression.Encounter(pull).Equals(historyFilter, StringComparison.OrdinalIgnoreCase))
            historyFilter = string.Empty;
        if (historyPhase > 0 && Progression.Phase(pull) != historyPhase)
            historyPhase = 0;
    }

    /// <summary>
    /// A pull's fight as the windows show it: "The Unmaking EX (Enuo)", "AAC Heavyweight M4 (M12S)", "The Epic of
    /// Alexander (TEA)"; the other kinds of content by their boss (or zone).
    /// </summary>
    private string FightName(PullRecord pull) =>
        plugin.ContentCategories.DisplayName(pull.TerritoryId, Progression.Encounter(pull))
        ?? (pull.Title.Length > 0 ? pull.Title : pull.Zone);

    public void ShowHistory()
    {
        IsOpen = true;
        selectedTab = 1;
    }

    // The tools, each in its own tab after Live, History and Progression.
    public const int OpenerTab = 3, GearTab = 4, MitigationTab = 5;

    /// <summary>The tab shown (Live 0, History 1, Progression 2, then the tools).</summary>
    public int Tab => selectedTab;

    /// <summary>Opens the window on this tab.</summary>
    public void ShowTab(int tab)
    {
        IsOpen = true;
        selectedTab = tab;
        BringToFront();
    }

    /// <summary>Opens the window on this tab, or closes it when it already shows it.</summary>
    public void ToggleTab(int tab)
    {
        if (IsOpen && selectedTab == tab)
            IsOpen = false;
        else
            ShowTab(tab);
    }

    public override void PreDraw()
    {
        themeScope = Theme.Push(WindowName);

        // Back to a view: the height it had when it was left. A section shown again: the window grows back for it.
        if (growHeight is { } grow)
        {
            Size = new Vector2(windowSize.X, grow) / ImGuiHelpers.GlobalScale;
            SizeCondition = ImGuiCond.Always;
            growHeight = null;
        }
        else if (restoreHeight is { } restore)
        {
            Size = new Vector2(windowSize.X, restore) / ImGuiHelpers.GlobalScale;
            SizeCondition = ImGuiCond.Always;
            restoreHeight = null;
            fitHeight = null; // the limit of the view left does not apply
        }
        else if (SizeCondition == ImGuiCond.Always)
        {
            Size = null;
            SizeCondition = ImGuiCond.FirstUseEver;
        }

        // No taller than the content: no empty space at the bottom.
        var maxHeight = fitHeight is { } fit ? Math.Max(MinHeight, fit / ImGuiHelpers.GlobalScale) : float.MaxValue;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(Math.Max(MinWidth, neededWidth), MinHeight), MaximumSize = new Vector2(float.MaxValue, maxHeight) };
        shot.PreDraw();
    }

    private const float MinHeight = 380;
    private const float MinWidth = 640; // the six tabs and the settings button on one line
    private float tabsEnd, neededWidth;

    // Height of each view (Live, History, Progression) when it was last shown, to give it back when coming back.
    private readonly Dictionary<int, float> viewHeights = new();
    private int lastView;
    private Vector2 windowSize;
    private float? restoreHeight;
    private float? growHeight;
    private int growFrames;

    private int CurrentView => selectedTab;

    // Screenshot of the view shown (camera in the title bar): the window grows to its whole content,
    // is captured and saved, then gets its size and place back.
    private readonly WindowShot shot;
    private static string[] TabNames =>
        [Loc.T("Live"), Loc.T("History"), Loc.T("Progression"), Loc.T("Opener practice"), Loc.T("BiS gearsets"), Loc.T("Mitigation plans")];

    // History's pull list: its height last drawn, and the one kept during a screenshot (the window grows, not the list).
    private float pullListHeight, pullListFullHeight;
    private float? shotPullListHeight;
    private float shotListDelta;

    // The pull list keeps its height while the window grows: the first content height read is corrected for it.
    private void OnScreenshotStart()
    {
        shotPullListHeight = selectedTab == 1 && pullListHeight > 0 ? pullListHeight : null;
        shotListDelta = shotPullListHeight is null ? 0 : pullListFullHeight - pullListHeight;
    }

    // Height of the whole view: everything shown.
    private float ContentHeight() => fitHeight ?? windowSize.Y;

    // The first reading still counts the pull list at its full height: the list keeps the one it has.
    private float? ShotHeight()
    {
        var height = ContentHeight() - shotListDelta;
        shotListDelta = 0;
        return height;
    }

    public override void PostDraw()
    {
        themeScope?.Dispose();
        themeScope = null;
    }

    public override void Draw()
    {
        shot.Step();
        personalShown = plugin.Configuration.PersonalElements;
        Theme.BlurBehind();
        Ambience.Draw();
        if (selectedTab == 0)
            Backdrop.Draw(Backdrop.Kind.CornerGlow);
        else if (ShowProgression)
            Backdrop.Draw(Backdrop.Kind.Corridor); // History has none
        else if (selectedTab >= OpenerTab)
            Backdrop.Draw(Backdrop.Kind.Hive); // the tools, as in their own windows before
        Theme.TabStrip("main", ref selectedTab,
                       (FontAwesomeIcon.Bolt, Loc.T("Live")), (FontAwesomeIcon.History, Loc.T("History")), (FontAwesomeIcon.ChartLine, Loc.T("Progression")),
                       (FontAwesomeIcon.Stopwatch, Loc.T("Opener")), (FontAwesomeIcon.Tshirt, Loc.T("BiS")), (FontAwesomeIcon.ShieldAlt, Loc.T("Mitigation")));
        tabsEnd = ImGui.GetItemRectMax().X - ImGui.GetWindowPos().X;
        DrawSourceAndSettings();
        Theme.Rule(2);

        // The view scrolls under the tabs, which stay in place (each view keeps its own scroll). Its heights are read
        // inside it: the window's are the same plus where it starts.
        var lastFit = fitHeight;
        var opened = Theme.SectionsOpened;
        var growRequests = Theme.GrowRequests;
        fitHeight = null;
        var viewTop = ImGui.GetCursorPosY();
        // The tools' tables can be wider than the window: they scroll sideways.
        var viewFlags = ImGuiWindowFlags.NoBackground | (selectedTab >= OpenerTab ? ImGuiWindowFlags.HorizontalScrollbar : ImGuiWindowFlags.None);
        using (var viewChild = ImRaii.Child($"##view{selectedTab}", Vector2.Zero, false, viewFlags))
        {
            if (viewChild)
                DrawView();
        }

        if (fitHeight is { } viewHeight)
            fitHeight = viewTop + viewHeight;

        // The opener's controls stay whole: Compact never goes out of the window.
        // BiS: its buttons and the Light up box stay side by side.
        if (selectedTab == GearTab && plugin.GearToolbarWidth > 0)
            neededWidth = Math.Max(neededWidth, (plugin.GearToolbarWidth + ImGui.GetStyle().WindowPadding.X * 2
                                                 + ImGui.GetStyle().ScrollbarSize) / ImGuiHelpers.GlobalScale);
        if (selectedTab == OpenerTab && plugin.OpenerToolbarWidth > 0)
            neededWidth = Math.Max(neededWidth, (plugin.OpenerToolbarWidth + ImGui.GetStyle().WindowPadding.X * 2
                                                 + ImGui.GetStyle().ScrollbarSize) / ImGuiHelpers.GlobalScale);

        // A section shown again in a window fitted to its content: the window grows back for it (its content appears
        // on the next frames), down to the bottom of the screen at most.
        if (Theme.GrowRequests != growRequests)
            growFrames = 3;
        else if (Theme.SectionsOpened != opened)
            growFrames = lastFit is { } fit && ImGui.GetWindowSize().Y >= fit - 2 ? 3 : 0;
        else if (growFrames > 0)
            growFrames--;
        if (growFrames > 0 && fitHeight is { } grown && grown > ImGui.GetWindowSize().Y + 1)
        {
            var bottom = ImGui.GetMainViewport().WorkPos.Y + ImGui.GetMainViewport().WorkSize.Y - ImGui.GetWindowPos().Y;
            var height = Math.Min(grown, bottom);
            if (height > ImGui.GetWindowSize().Y + 1)
                growHeight = height;
        }

        // Another view now: remember this one's height, and give the new one its own.
        windowSize = ImGui.GetWindowSize();

        var view = CurrentView;
        if (view != lastView)
        {
            viewHeights[lastView] = windowSize.Y;
            if (viewHeights.TryGetValue(view, out var height))
                restoreHeight = height;
            lastView = view;
        }
    }

    private void DrawView()
    {
        if (selectedTab == 0)
        {
            DrawLive();
            fitHeight = ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y + ImGui.GetStyle().WindowPadding.Y;
            return;
        }

        if (selectedTab is OpenerTab or GearTab)
        {
            if (selectedTab == OpenerTab)
                plugin.DrawOpenerTab();
            else
                plugin.DrawGearTab();
            fitHeight = ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y + ImGui.GetStyle().WindowPadding.Y;
            return;
        }

        if (selectedTab == MitigationTab)
        {
            plugin.DrawMitigationTab(); // its editor's table grows with the window
            return;
        }

        // History: its sections a little further apart.
        Theme.SectionSpacing = Theme.Px(15);
        try
        {
            DrawHistory();
        }
        finally
        {
            Theme.SectionSpacing = 0;
        }
    }

    /// <summary>
    /// At the right of the tabs: the settings button (the title bar already names the plugin), and only when fights
    /// cannot be recorded, a badge saying why.
    /// </summary>
    private void DrawSourceAndSettings()
    {
        var source = plugin.Tracker;
        var status = source.IsReady ? null : $"{source.Name}: {source.StatusText}";
        var badgeWidth = status is null ? 0 : ImGui.CalcTextSize(status).X + Theme.Px(14) + ImGui.GetStyle().ItemSpacing.X;
        var buttonWidth = Theme.IconButtonWidth(FontAwesomeIcon.Cog);
        // The window no narrower than the tabs, the badge and the settings button side by side (the tabs' width
        // changes with the language).
        neededWidth = (tabsEnd + Theme.Px(12) + badgeWidth + buttonWidth + ImGui.GetStyle().WindowPadding.X) / ImGuiHelpers.GlobalScale;
        ImGui.SameLine(Math.Max(tabsEnd + Theme.Px(12), ImGui.GetWindowContentRegionMax().X - badgeWidth - buttonWidth));

        // Centered on the height of the tabs.
        var y = ImGui.GetCursorPosY();
        if (status is not null)
        {
            ImGui.SetCursorPosY(y + Theme.Px(5));
            Theme.Badge(status, Theme.Bad);
            ImGui.SameLine();
        }

        ImGui.SetCursorPosY(y + Theme.Px(1));
        if (Theme.IconButton("settings", FontAwesomeIcon.Cog, Loc.T("Settings")))
            plugin.ToggleConfigUi();
    }
}
