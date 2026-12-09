using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using DpsInServerBar.Opener;
using DpsInServerBar.UI;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Lumina.Excel.Sheets;
using Action = Lumina.Excel.Sheets.Action;

namespace DpsInServerBar.Windows;

/// <summary>
/// Opener practice: pick an opener of your current job, press Start (or just use its first action), then each action
/// used in the right order greys its box out. Big boxes on the track are GCDs, small ones above are oGCDs.
/// </summary>
public sealed class OpenerWindow : Window
{
    private readonly Plugin plugin;
    private readonly Dictionary<uint, (uint Icon, string Name)> actions = new();
    private readonly Dictionary<string, (uint ItemId, uint Icon, string Name)> potions = new();
    private IDisposable? themeScope;
    private OpenerRun? run;
    private bool countdownWasActive;
    private float countdownLeft;

    public OpenerWindow(Plugin plugin)
        : base(Loc.T("Opener practice###DpsInServerBarOpener"), ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        Loc.Changed += () =>
        {
            WindowName = Loc.T("Opener practice###DpsInServerBarOpener");
            actions.Clear(); // names in the new language
            potions.Clear();
        };
        this.plugin = plugin;
        Size = new Vector2(760, 300);
        SizeCondition = ImGuiCond.FirstUseEver;
        AllowBackgroundBlur = false;
        plugin.OpenerTracker.ActionUsed += OnActionUsed;
        shot = new WindowShot(this);
        TitleBarButtons.Add(shot.TitleBarButton(() => Loc.T("Opener practice")));
    }

    private readonly WindowShot shot;

    /// <summary>Height the content took on the last frame: the window fits it, only its width can be changed.</summary>
    private float contentHeight = 300;

    /// <summary>Width of the whole opener on a single row, from the last frame: the widest the window may get.</summary>
    private float timelineWidth;

    private float lastMaxWidth;
    private float windowWidth;

    public override void OnOpen() => plugin.UpdateOpenerTracking();

    public override void OnClose() => plugin.UpdateOpenerTracking();

    /// <summary>Drops the current try, once neither the window nor its compact view is open.</summary>
    public void ResetRun() => run = null;

    public override void PreDraw()
    {
        themeScope = Theme.Push(WindowName);
        fadeScope = SuccessAlpha < 1 ? ImRaii.PushStyle(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * SuccessAlpha) : null;
        BgAlpha = Theme.WindowAlpha(plugin.Configuration.OpenerOpacity); // the background only, not the icons and text

        // Stretch it sideways to fit a long opener on fewer rows (at most the whole opener on one row); its height
        // always follows the content.
        var scale = ImGuiHelpers.GlobalScale;
        var height = contentHeight / scale;
        var maxWidth = timelineWidth > 0 ? Math.Max(800, (timelineWidth + ImGui.GetStyle().WindowPadding.X * 2) / scale) : 4000;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(800, height),
            MaximumSize = new Vector2(maxWidth, height),
        };

        // At its widest when the opener grows (pre-pull or tincture turned on): follow it, so it stays on one row.
        if (maxWidth > lastMaxWidth + 0.5f && lastMaxWidth > 0 && windowWidth / scale >= lastMaxWidth - 1)
        {
            Size = new Vector2(maxWidth, height);
            SizeCondition = ImGuiCond.Always;
        }
        else if (SizeCondition == ImGuiCond.Always)
        {
            Size = null;
            SizeCondition = ImGuiCond.FirstUseEver;
        }

        lastMaxWidth = maxWidth;
        shot.PreDraw();
    }

    public override void PostDraw()
    {
        fadeScope?.Dispose();
        fadeScope = null;
        themeScope?.Dispose();
        themeScope = null;
    }

    private IDisposable? fadeScope;

    private void OnActionUsed(byte type, uint id) => run?.OnAction(type, id);

    public override void Draw()
    {
        shot.Step();
        Theme.BlurBehind(plugin.Configuration.OpenerOpacity > 0.05f);
        if (plugin.Configuration.OpenerOpacity > 0.05f)
            Backdrop.Draw(Backdrop.Kind.Hive); // not on a window made see-through
        DrawContent();
        DrawSuccess();
        windowWidth = ImGui.GetWindowWidth();
        contentHeight = ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y + ImGui.GetStyle().WindowPadding.Y;
    }

    /// <summary>The full opener practice, in the main window's Opener tab (its blur and backdrop are the main window's).</summary>
    /// <summary>Width of the controls' line in the main window's tab (content coordinates), Compact included.</summary>
    public float ToolbarWidth { get; private set; }

    public void DrawTab()
    {
        inTab = true;
        try
        {
            DrawContent();
        }
        finally
        {
            inTab = false;
        }
    }

    // Drawing in the main window's tab: the background opacity is the compact pop-up's only.
    private bool inTab;

    /// <summary>
    /// The opener selected for the current job, with its try ready (and following the game countdown). Null, after
    /// drawing why, when there is none.
    /// </summary>
    private OpenerDefinition? Prepare(out string job, out List<OpenerDefinition> openers)
    {
        var config = plugin.Configuration;
        job = CurrentJob();
        openers = CustomOpeners.ForJob(config, job);
        if (!plugin.OpenerTracker.Available)
        {
            Theme.Hint(Loc.T("Unavailable: the game hook could not be created (see /xllog)."));
            return null;
        }

        if (openers.Count == 0)
        {
            run = null;
            Theme.Hint(Loc.F("No opener for {0} yet. Available: ",(job.Length > 0 ? job : Loc.T("this job")))
                       + string.Join(", ", OpenerDefinitions.All.Select(o => o.Job).Distinct()) + ".");
            if (Theme.GhostButton(Loc.T("Make one in the opener editor")))
                plugin.OpenOpenerEditor(job);
            return null;
        }

        var selectedId = config.OpenerSelected.GetValueOrDefault(job);
        var opener = openers.FirstOrDefault(o => o.Id == selectedId) ?? openers[0];
        if (run is null || run.Opener != opener || run.Prepull != config.OpenerPrepull || run.Potion != config.OpenerPotion)
            run = NewRun(opener);
        FollowGameCountdown(opener);
        AutoClose();
        return opener;
    }

    /// <summary>
    /// Compact view (its own pop-up window): the opener's boxes on one row, Start / Reset and the way back to the
    /// full window.
    /// </summary>
    public void DrawCompact()
    {
        if (Prepare(out _, out _) is not { } opener)
        {
            if (Theme.Chip(Loc.T("Full view"), false))
                plugin.SetOpenerCompact(false);
            return;
        }

        var timelineLeft = ImGui.GetCursorPosX();
        DrawTimeline(run!, singleRow: true, Math.Clamp(plugin.Configuration.OpenerCompactScale, 0.5f, 1.5f));
        // Right edge of the boxes (the timeline ends with a spacer as wide as them).
        var timelineRight = timelineLeft + ImGui.GetItemRectSize().X;

        var transparent = plugin.Configuration.OpenerOpacity < 0.5f;
        if (Theme.Chip(run!.Started ? Loc.T("Reset") : Loc.T("Start"), true, transparent))
        {
            if (run.Started)
                run = NewRun(opener);
            else
                StartRun(opener);
        }

        ImGui.SameLine();
        if (Theme.Chip(Loc.T("Full view"), false, transparent))
            plugin.SetOpenerCompact(false);

        // Size: a small pop-up with the usual steps.
        var config = plugin.Configuration;
        ImGui.SameLine();
        if (Theme.Chip($"{Math.Round(config.OpenerCompactScale * 100)}%", false, transparent))
            ImGui.OpenPopup("##openercompactsize");
        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Size of this window"));

        // The same options as in the full window: changing one starts a new try.
        ImGui.SameLine();
        if (Theme.Chip(Loc.T("Pre-pull"), config.OpenerPrepull, transparent))
        {
            config.OpenerPrepull = !config.OpenerPrepull;
            config.Save();
        }

        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Include the actions used before the pull. Off: the run starts with the first action after the pull."));

        ImGui.SameLine();
        if (Theme.Chip(Loc.T("Tincture"), config.OpenerPotion, transparent))
        {
            config.OpenerPotion = !config.OpenerPotion;
            config.Save();
        }

        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Include the tincture. Off: using an item is ignored."));

        ImGui.SameLine();
        // Countdown: a small pop-up with its length, and whether Start uses the in-game /countdown (gold when it does).
        if (Theme.Chip(Loc.F("Countdown {0} s", config.OpenerCountdown), config.OpenerGameCountdown, transparent))
            ImGui.OpenPopup("##openercompactcountdown");

        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Start launches the in-game /countdown (seen by your party), for a real pull on a striking dummy.\nIn combat the game refuses it: the countdown then runs in this window only.\nA /countdown started by you or anyone in the party also starts a run."));

        using (var countdownPopup = ImRaii.Popup("##openercompactcountdown"))
        {
            if (countdownPopup)
            {
                ImGui.SetWindowFontScale(1f);
                var countdown = Math.Clamp(config.OpenerCountdown, 5, 16);
                ImGui.SetNextItemWidth(Theme.Px(160));
                if (Theme.SliderInt("##openercountdown", ref countdown, 5, 16, Loc.T("Countdown %d s")))
                    config.OpenerCountdown = countdown;
                if (ImGui.IsItemDeactivatedAfterEdit())
                    config.Save();

                var useGame = config.OpenerGameCountdown;
                if (Theme.Checkbox(Loc.T("Use /countdown"), ref useGame))
                {
                    config.OpenerGameCountdown = useGame;
                    config.Save();
                }
            }
        }

        ImGui.SameLine();
        if (Theme.Chip(Loc.T("Auto close"), config.OpenerAutoClose, transparent))
        {
            config.OpenerAutoClose = !config.OpenerAutoClose;
            config.Save();
        }

        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.F("Closes the compact view by itself once the opener is done, or {0} s after its first action.",config.OpenerAutoCloseSeconds)
                             + Loc.T("\nRight click the window to change the delay."));

        ImGui.SameLine();
        if (Theme.Chip(Loc.T("Auto reopen"), config.OpenerAutoReopen, transparent))
        {
            config.OpenerAutoReopen = !config.OpenerAutoReopen;
            config.Save();
        }

        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Opens the compact view again by itself after a wipe, ready for the next pull (if it was open during the pull)."));

        // Background opacity: a small pop-up with a slider.
        ImGui.SameLine();
        if (Theme.Chip(Loc.F("Background {0:0}%", config.OpenerOpacity * 100), false, transparent))
            ImGui.OpenPopup("##openercompactbg");

        using (var bgPopup = ImRaii.Popup("##openercompactbg"))
        {
            if (bgPopup)
            {
                ImGui.SetWindowFontScale(1f);
                var percent = (int)Math.Round(config.OpenerOpacity * 100);
                ImGui.SetNextItemWidth(Theme.Px(160));
                if (Theme.SliderInt("##openerbg", ref percent, 0, 100, "%d%%"))
                    config.OpenerOpacity = percent / 100f;
                if (ImGui.IsItemDeactivatedAfterEdit())
                    config.Save();
            }
        }

        // Close, under the end of the boxes. Not at the window's right edge: the window sizes itself to its content,
        // so it could never get narrower again after a smaller size.
        ImGui.SameLine();
        var closeX = timelineRight - (ImGui.CalcTextSize(Loc.T("Close")).X + Theme.Px(20));
        if (closeX > ImGui.GetCursorPosX())
            ImGui.SetCursorPosX(closeX);
        if (Theme.Chip(Loc.T("Close"), false, transparent))
            plugin.CloseOpener();

        using var popup = ImRaii.Popup("##openercompactsize");
        if (!popup)
            return;

        ImGui.SetWindowFontScale(1f);
        foreach (var percent in new[] { 50, 75, 100, 125, 150 })
        {
            if (ImGui.Selectable($"{percent}%", Math.Abs(config.OpenerCompactScale * 100 - percent) < 0.5f))
            {
                config.OpenerCompactScale = percent / 100f;
                config.Save();
            }
        }
    }

    /// <summary>Start: the in-game /countdown when the game allows it, else a countdown in the window.</summary>
    private void StartRun(OpenerDefinition opener)
    {
        var config = plugin.Configuration;
        var gameCountdown = UseGameCountdown(config);
        run = NewRun(opener);
        if (gameCountdown)
            SendChatCommand($"/countdown {Math.Clamp(config.OpenerCountdown, 5, 16)}"); // picked up by FollowGameCountdown
        else
            run.Start(Math.Clamp(config.OpenerCountdown, 5, 16));
    }

    private void DrawContent()
    {
        var config = plugin.Configuration;
        if (Prepare(out var job, out var openers) is not { } opener || run is null)
            return;

        DrawControls(config, job, openers, opener);
        ImGui.Dummy(Theme.Px(new Vector2(0, 4)));
        DrawTimeline(run, scale: Math.Clamp(config.OpenerScale, 0.5f, 1.5f));
        ImGui.Dummy(Theme.Px(new Vector2(0, 2)));
        DrawStatus(run);
        if (!run.Started || run.Clock < 0)
            DrawReadiness(run);
        DrawNotes(opener);
    }

    // The size of the opener's boxes in this window: a chip opening the usual steps.
    private static void DrawSizeChip(Configuration config)
    {
        if (Theme.Chip($"{Math.Round(config.OpenerScale * 100)}%##openersize", false))
            ImGui.OpenPopup("##openersize");
        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Size of the opener's actions"));

        using var popup = ImRaii.Popup("##openersize");
        if (!popup)
            return;
        foreach (var percent in new[] { 50, 75, 100, 125, 150 })
        {
            if (ImGui.Selectable($"{percent}%", Math.Abs(config.OpenerScale * 100 - percent) < 0.5f))
            {
                config.OpenerScale = percent / 100f;
                config.Save();
            }
        }
    }

    private void DrawControls(Configuration config, string job, List<OpenerDefinition> openers, OpenerDefinition opener)
    {
        JobInfo.DrawIcon(job, ImGui.GetFrameHeight());
        ImGui.SameLine();
        ImGui.SetNextItemWidth(Theme.Px(240));
        using (var combo = ImRaii.Combo("##opener", Loc.T(opener.Name)))
        {
            if (combo)
            {
                foreach (var o in openers)
                {
                    if (ImGui.Selectable($"{Loc.T(o.Name)}##{o.Id}", o == opener))
                    {
                        config.OpenerSelected[job] = o.Id;
                        config.Save();
                    }
                }
            }
        }

        ImGui.SameLine();
        DrawSizeChip(config);

        if (ImGui.IsItemHovered())
            Theme.Tooltip(opener.Source);

        ImGui.SameLine();
        if (Theme.IconButton("openereditor", FontAwesomeIcon.PencilAlt, Loc.T("Opener editor: make your own openers, change a copy of this one, share them with a code")))
            plugin.OpenOpenerEditor(job, opener.Id);

        ImGui.SameLine();
        var gameCountdown = UseGameCountdown(config);
        if (Theme.PrimaryButton(run!.Started ? Loc.T("Restart") : Loc.T("Start")))
            StartRun(opener);

        if (ImGui.IsItemHovered())
        {
            var how = gameCountdown
                ? Loc.F("Starts the in-game /countdown {0}.",config.OpenerCountdown)
                : Loc.F("Starts a {0} s countdown in this window",config.OpenerCountdown)
                  + (config.OpenerGameCountdown ? Loc.T(" (in combat or during a countdown, the game refuses /countdown).") : ".");
            Theme.Tooltip(how + Loc.T("\nYou can also just use the first action: the run starts with it."));
        }

        ImGui.SameLine();
        if (Theme.GhostButton(Loc.T("Reset")))
            run = NewRun(opener);

        ImGui.SameLine();
        var countdown = config.OpenerCountdown;
        ImGui.SetNextItemWidth(Theme.Px(130));
        if (Theme.SliderInt("##countdown", ref countdown, 5, 16, Loc.T("Countdown %d s")))
            config.OpenerCountdown = countdown;
        if (ImGui.IsItemDeactivatedAfterEdit())
            config.Save();

        // Right-aligned: background opacity (not in the main window's tab), then Compact at the far right.
        ImGui.SameLine();
        var style = ImGui.GetStyle();
        var sliderWidth = inTab ? -style.ItemSpacing.X : Theme.Px(150);
        var compactWidth = ImGui.CalcTextSize(Loc.T("Compact")).X + Theme.Px(20);
        // The whole line, Compact included: the main window is kept at least this wide.
        if (inTab)
            ToolbarWidth = ImGui.GetCursorPosX() + compactWidth;
        var right = ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - sliderWidth - style.ItemSpacing.X - compactWidth;
        if (right > ImGui.GetCursorPosX())
            ImGui.SetCursorPosX(right);

        if (!inTab)
        {
            var opacity = (int)Math.Round(config.OpenerOpacity * 100);
            ImGui.SetNextItemWidth(sliderWidth);
            if (Theme.SliderInt("##openeropacity", ref opacity, 0, 100, Loc.T("Background %d%%")))
                config.OpenerOpacity = opacity / 100f;
            if (ImGui.IsItemDeactivatedAfterEdit())
                config.Save();
            if (ImGui.IsItemHovered())
                Theme.Tooltip(Loc.T("Opacity of the window's background only: icons and text stay fully visible."));
            ImGui.SameLine();
        }

        // A toggle: lit while the compact view is open, a click opens or closes it.
        if (Theme.Chip(Loc.T("Compact") + "##openercompact", plugin.OpenerCompactOpen))
            plugin.SetOpenerCompact(!plugin.OpenerCompactOpen);
        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Only the opener's icons, Start / Reset and a way back, in a small pop-up window."));

        var prepull = config.OpenerPrepull;
        if (Theme.Checkbox(Loc.T("Pre-pull"), ref prepull))
        {
            config.OpenerPrepull = prepull;
            config.Save();
        }

        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Include the actions used before the pull. Off: the run starts with the first action after the pull."));

        ImGui.SameLine(0, Theme.Px(14));
        var potion = config.OpenerPotion;
        if (Theme.Checkbox(Loc.T("Tincture"), ref potion))
        {
            config.OpenerPotion = potion;
            config.Save();
        }

        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Include the tincture. Off: using an item is ignored."));

        ImGui.SameLine(0, Theme.Px(14));
        var useGame = config.OpenerGameCountdown;
        if (Theme.Checkbox(Loc.T("Use /countdown"), ref useGame))
        {
            config.OpenerGameCountdown = useGame;
            config.Save();
        }

        if (ImGui.IsItemHovered())
        {
            Theme.Tooltip(Loc.T("Start launches the in-game /countdown (seen by your party), for a real pull on a striking dummy.\nIn combat the game refuses it: the countdown then runs in this window only.\nA /countdown started by you or anyone in the party also starts a run."));
        }

        ImGui.SameLine(0, Theme.Px(14));
        var autoClose = config.OpenerAutoClose;
        if (Theme.Checkbox(Loc.T("Auto close"), ref autoClose))
        {
            config.OpenerAutoClose = autoClose;
            config.Save();
        }

        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.F("Closes the compact view by itself once the opener is done, or {0} s after its first action.",config.OpenerAutoCloseSeconds));

        using (ImRaii.Disabled(!config.OpenerAutoClose))
        {
            ImGui.SameLine();
            var seconds = config.OpenerAutoCloseSeconds;
            ImGui.SetNextItemWidth(Theme.Px(120));
            if (Theme.SliderInt("##autoclose", ref seconds, 10, 120, Loc.T("after %d s")))
                config.OpenerAutoCloseSeconds = seconds;
            if (ImGui.IsItemDeactivatedAfterEdit())
                config.Save();
        }

        ImGui.SameLine(0, Theme.Px(14));
        var autoReopen = config.OpenerAutoReopen;
        if (Theme.Checkbox(Loc.T("Auto reopen"), ref autoReopen))
        {
            config.OpenerAutoReopen = autoReopen;
            config.Save();
        }

        if (ImGui.IsItemHovered())
            Theme.Tooltip(Loc.T("Opens the compact view again by itself after a wipe, ready for the next pull (if it was open during the pull)."));
    }

    /// <summary>
    /// Auto close (option): a few seconds after the opener is done (to see the result), or the chosen time after its
    /// first action.
    /// </summary>
    private void AutoClose()
    {
        var config = plugin.Configuration;
        if (!config.OpenerAutoClose || run is null || !plugin.OpenerCompactOpen)
            return; // only the compact pop-up closes by itself, not the main window's tab

        var now = DateTime.UtcNow;
        // A success plays its light, flash and fade first.
        var done = run.FinishedUtc is { } finished
                   && (now - finished).TotalSeconds >= (SuccessAge is not null ? EdgeBeam.Run + EdgeBeam.Flash + FadeOut : 3);
        var timedOut = run.FirstActionUtc is { } first && (now - first).TotalSeconds >= config.OpenerAutoCloseSeconds;
        if (done || timedOut)
            plugin.CloseOpener();
    }

    // ---- Success: the opener done with no mistake and nothing missed.

    private const float FadeOut = 0.7f;

    /// <summary>Seconds since the opener was done without a mistake (null otherwise, or with the animations off).</summary>
    private float? SuccessAge =>
        Fx.Enabled && run is { FinishedUtc: { } finished, Mistakes: 0 } done && done.Missed == 0
            ? (float)(DateTime.UtcNow - finished).TotalSeconds
            : null;

    /// <summary>The window's alpha: fading out after a success when it closes by itself.</summary>
    public float SuccessAlpha =>
        plugin.Configuration.OpenerAutoClose && SuccessAge is { } age && age > EdgeBeam.Run + EdgeBeam.Flash
            ? 1 - Fx.Clamp01((age - EdgeBeam.Run - EdgeBeam.Flash) / FadeOut)
            : 1;

    /// <summary>The light running around the window (full or compact) and its flash, after a success.</summary>
    public void DrawSuccess()
    {
        if (SuccessAge is { } age)
            EdgeBeam.Draw(age);
    }

    /// <summary>The game only accepts /countdown out of combat, and not while one is running.</summary>
    private bool UseGameCountdown(Configuration config) =>
        config.OpenerGameCountdown && !Plugin.Condition[ConditionFlag.InCombat] && !countdownWasActive;

    private static unsafe void SendChatCommand(string command)
    {
        var message = Utf8String.FromString(command);
        try
        {
            UIModule.Instance()->ProcessChatBoxEntry(message);
        }
        finally
        {
            message->Dtor(true);
        }
    }


    /// <summary>
    /// Before the pull: whether everything is ready (out of combat, full MP, the opener's cooldowns and charges back
    /// up, the tincture's recast over), or what is still missing.
    /// </summary>
    private unsafe void DrawReadiness(OpenerRun current)
    {
        var problems = new List<string>();
        if (Plugin.Condition[ConditionFlag.InCombat])
            problems.Add(Loc.T("in combat"));

        if (Plugin.ObjectTable.LocalPlayer is { } player && player.MaxMp > 0 && player.CurrentMp < player.MaxMp)
            problems.Add(Loc.F("MP {0:N0} / {1:N0}",player.CurrentMp,player.MaxMp));

        var manager = ActionManager.Instance();
        if (manager != null)
        {
            var level = Plugin.ObjectTable.LocalPlayer?.Level ?? 100;
            foreach (var group in current.Steps.Where(s => s.Kind != StepKind.Potion).GroupBy(s => ActionNames.Find(s.Names[0])))
            {
                var id = group.Key;
                if (id == 0)
                    continue;

                var left = manager->GetRecastTime(ActionType.Action, id) - manager->GetRecastTimeElapsed(ActionType.Action, id);
                var maxCharges = ActionManager.GetMaxCharges(id, level);
                if (maxCharges > 1)
                {
                    // Charges: the opener needs as many as it uses (e.g. both Shadowbringers).
                    var needed = Math.Min(group.Count(), (int)maxCharges);
                    var charges = manager->GetCurrentCharges(id);
                    if (charges < needed)
                        problems.Add($"{ActionInfo(id).Name} {charges}/{maxCharges} ({left / Math.Max(1, maxCharges - charges):0}s)");
                }
                else if (group.First().Kind == StepKind.Ogcd && !manager->IsActionOffCooldown(ActionType.Action, id))
                {
                    problems.Add($"{ActionInfo(id).Name} {left:0}s");
                }
                else if (group.First().IsGcd && left > 3)
                {
                    // A GCD with its own cooldown (Air Anchor, Gnashing Fang...): more than the GCD itself left.
                    problems.Add($"{ActionInfo(id).Name} {left:0}s");
                }
            }

            if (current.Potion && current.Steps.FirstOrDefault(s => s.Kind == StepKind.Potion) is { } pot)
            {
                var itemId = PotionInfo(pot.Stat).ItemId;
                if (itemId != 0 && manager->IsRecastTimerActive(ActionType.Item, itemId))
                {
                    var left = manager->GetRecastTime(ActionType.Item, itemId) - manager->GetRecastTimeElapsed(ActionType.Item, itemId);
                    problems.Add(Loc.F("Tincture {0:0}s",left));
                }
            }
        }

        if (problems.Count == 0)
        {
            Theme.Icon(FontAwesomeIcon.CheckCircle, Theme.Good);
            ImGui.SameLine();
            ImGui.TextColored(Theme.Good, Loc.T("Ready: cooldowns up, full MP."));
            return;
        }

        Theme.Icon(FontAwesomeIcon.ExclamationTriangle, Theme.Warn);
        ImGui.SameLine();
        ImGui.TextColored(Theme.Warn, Loc.T("Not ready:"));
        ImGui.SameLine();
        ImGui.TextWrapped(string.Join(", ", problems));
    }

    /// <summary>The opener's notes from its guide, folded by default.</summary>
    private static void DrawNotes(OpenerDefinition opener)
    {
        if (opener.Notes.Count == 0)
        {
            Theme.Hint(Loc.F("Source: {0}.",opener.Source));
            return;
        }

        var notesOpen = ImGui.CollapsingHeader(Loc.F("Notes ({0})###openernotes",opener.Notes.Count));
        // Opened: the window grows to show them, no need to stretch it by hand.
        if (notesOpen && ImGui.IsItemToggledOpen())
            Theme.RequestGrow();
        if (!notesOpen)
            return;

        using var wrap = ImRaii.TextWrapPos(ImGui.GetCursorPosX() + Theme.Px(820));
        foreach (var note in opener.Notes)
        {
            ImGui.Bullet();
            ImGui.TextColored(Theme.TextMuted, Loc.T(note));
        }

        Theme.Hint(Loc.F("Source: {0}.",opener.Source));
    }

    private OpenerRun NewRun(OpenerDefinition opener) =>
        new(opener, plugin.Configuration.OpenerPrepull, plugin.Configuration.OpenerPotion);

    /// <summary>
    /// The game's /countdown starts a new run and sets its pull to zero; a cancelled countdown resets the run.
    /// </summary>
    private unsafe void FollowGameCountdown(OpenerDefinition opener)
    {
        var agent = AgentCountDownSettingDialog.Instance();
        var active = agent != null && agent->Active && agent->TimeRemaining > 0;
        if (active)
        {
            var remaining = agent->TimeRemaining;
            if (!countdownWasActive)
                run = NewRun(opener);
            if (run is { Finished: false })
                run.SyncPull(remaining);
            countdownLeft = remaining;
        }
        else if (countdownWasActive && countdownLeft > 0.5f)
        {
            run = NewRun(opener); // cancelled
        }

        countdownWasActive = active;
    }

    /// <summary>The boxes: GCDs on the track, oGCDs above, on several rows when the opener is long.</summary>
    private void DrawTimeline(OpenerRun current, bool singleRow = false, float scale = 1f)
    {
        var steps = current.Steps;
        var gcdSize = Theme.Px(44) * scale;
        var ogcdSize = Theme.Px(32) * scale;
        var gap = Theme.Px(6) * scale;
        var labelHeight = ImGui.GetTextLineHeight();
        var maxWidth = singleRow ? float.MaxValue : Math.Max(ImGui.GetContentRegionAvail().X, Theme.Px(200)); // follows the window width
        var rowHeight = labelHeight + Theme.Px(4) + ogcdSize + Theme.Px(6) + gcdSize + Theme.Px(4) + labelHeight + Theme.Px(8);

        var fullWidth = steps.Sum(s => (s.IsGcd ? gcdSize : ogcdSize) + gap) + gap * 3;
        if (!singleRow)
            timelineWidth = fullWidth;

        // Layout: row and x of each box, and of the pull marker.
        var positions = new (int Row, float X)[steps.Count];
        var pullAt = (Row: 0, X: -1f);
        var rowWidths = new List<float> { 0 };
        var x = 0f;
        var row = 0;
        for (var i = 0; i < steps.Count; i++)
        {
            var size = steps[i].IsGcd ? gcdSize : ogcdSize;
            var marker = pullAt.X < 0 && steps[i].Prepull is null;
            var needed = size + (marker ? gap * 2 : 0);
            if (x > 0 && x + needed > maxWidth)
            {
                rowWidths[row] = x;
                rowWidths.Add(0);
                row++;
                x = 0;
            }

            if (marker)
            {
                pullAt = (row, x + gap);
                x += gap * 2;
            }

            positions[i] = (row, x);
            x += size + gap;
        }

        rowWidths[row] = x;
        var width = rowWidths.Max() + gap;
        var origin = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new Vector2(width, rowHeight * rowWidths.Count));

        var draw = ImGui.GetWindowDrawList();
        float OgcdY(int r) => origin.Y + r * rowHeight + labelHeight + Theme.Px(4);
        float GcdY(int r) => OgcdY(r) + ogcdSize + Theme.Px(6);

        // GCD track of each row.
        var trackHeight = Theme.Px(10);
        for (var r = 0; r < rowWidths.Count; r++)
        {
            draw.AddRectFilled(new Vector2(origin.X, GcdY(r) + (gcdSize - trackHeight) / 2),
                               new Vector2(origin.X + rowWidths[r], GcdY(r) + (gcdSize + trackHeight) / 2),
                               Theme.U32(Theme.Surface), Theme.Px(3));
        }

        if (pullAt.X >= 0)
        {
            var px = origin.X + pullAt.X;
            draw.AddLine(new Vector2(px, OgcdY(pullAt.Row) - Theme.Px(2)), new Vector2(px, GcdY(pullAt.Row) + gcdSize),
                         Theme.U32(Theme.Gold, 0.8f), Theme.Px(2));
            draw.AddText(new Vector2(px + Theme.Px(4), origin.Y + pullAt.Row * rowHeight), Theme.U32(Theme.Gold), Loc.T("Pull"));
        }

        // The chain between the steps done in a row, each link drawn when its step is done; sparks on a step done.
        if (!ReferenceEquals(chainRun, current) || chainDone.Length != steps.Count)
        {
            chainRun = current;
            chainDone = new float[steps.Count];
            for (var i = 0; i < steps.Count; i++)
                chainDone[i] = current.States[i] == StepState.Done ? -100f : float.NaN;
        }

        Vector2 Center(int i) => new(origin.X + positions[i].X + (steps[i].IsGcd ? gcdSize : ogcdSize) / 2,
                                     (steps[i].IsGcd ? GcdY(positions[i].Row) + gcdSize / 2 : OgcdY(positions[i].Row) + ogcdSize / 2));
        for (var i = 0; i < steps.Count; i++)
        {
            if (current.States[i] != StepState.Done)
            {
                chainDone[i] = float.NaN;
                continue;
            }

            if (float.IsNaN(chainDone[i]))
            {
                chainDone[i] = Fx.Now;
                chainSparks.Burst(Center(i), Theme.Good, 14, 0.8f);
            }

            if (!Fx.Enabled || i == 0 || current.States[i - 1] != StepState.Done || positions[i].Row != positions[i - 1].Row)
                continue;
            var k = Fx.EaseOut((Fx.Now - chainDone[i]) / 0.3f);
            var from = Center(i - 1);
            draw.AddLine(from, from + (Center(i) - from) * k, Theme.U32(Theme.Good, 0.55f), Theme.Px(2) * scale);
        }

        var next = current.Next;
        var wrongFlash = current.LastWrong is { } w && (DateTime.UtcNow - w.When).TotalSeconds < 0.6 ? w.Step : -1;
        var wrongAge = current.LastWrong is { } lastWrong ? (float)(DateTime.UtcNow - lastWrong.When).TotalSeconds : 100f;
        var gcdNumber = 0;
        var mouse = ImGui.GetMousePos();
        var hovered = ImGui.IsWindowHovered();

        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            var size = step.IsGcd ? gcdSize : ogcdSize;
            var (r, bx) = positions[i];
            var pos = new Vector2(origin.X + bx, step.IsGcd ? GcdY(r) : OgcdY(r));
            // A wrong press: the step expected shakes.
            if (Fx.Enabled && i == wrongFlash && wrongAge < 0.4f)
                pos.X += MathF.Sin(wrongAge * 70) * Theme.Px(4) * (1 - wrongAge / 0.4f) * scale;
            var max = pos + new Vector2(size, size);

            // The step expected next breathes, a halo around it.
            if (Fx.Enabled && i == next && current.States[i] == StepState.Pending && i != wrongFlash)
            {
                var breath = 0.5f + 0.5f * MathF.Sin(Fx.Now * 4f);
                var grow = new Vector2(Theme.Px(2 + 3 * breath) * scale);
                draw.AddRect(pos - grow, max + grow, Theme.U32(Theme.GoldBright, (0.25f + 0.45f * breath)), Theme.Px(7),
                             ImDrawFlags.None, Theme.Px(2));
                Fx.Glow(draw, pos + new Vector2(size / 2), size * 0.18f, Theme.Gold, 0.12f * breath);
            }

            var state = current.States[i];
            var (icon, name) = Info(step);

            // Pending: full color. Done or missed: greyed out.
            var tint = state == StepState.Pending ? Vector4.One : new Vector4(0.32f, 0.32f, 0.32f, 0.85f);
            if (icon != 0 && Plugin.TextureProvider.GetFromGameIcon(new GameIconLookup(icon)).GetWrapOrDefault() is { } wrap)
                draw.AddImageRounded(wrap.Handle, pos, max, Vector2.Zero, Vector2.One, ImGui.GetColorU32(tint), Theme.Px(5));
            else
                draw.AddRectFilled(pos, max, Theme.U32(Theme.SurfaceActive), Theme.Px(5));

            // Border: gold on the next one (red right after a wrong press), green when done, red when missed.
            var (border, thickness) = state switch
            {
                StepState.Done => (Theme.U32(Theme.Good, 0.8f), Theme.Px(1.5f)),
                StepState.Missed => (Theme.U32(Theme.Bad), Theme.Px(2)),
                _ when i == wrongFlash => (Theme.U32(Theme.Bad), Theme.Px(3)),
                _ when i == next && current.Started => (Theme.U32(Theme.GoldBright), Theme.Px(3)),
                _ when i == next => (Theme.U32(Theme.Gold, 0.7f), Theme.Px(2)),
                _ => (Theme.U32(Theme.Line), Theme.Px(1)),
            };
            draw.AddRect(pos, max, border, Theme.Px(5), ImDrawFlags.None, thickness);

            if (state == StepState.Done)
            {
                DrawMark(draw, pos, size, FontAwesomeIcon.Check, Theme.Good);
                // Just done: a halo opening around it.
                var age = Fx.Now - chainDone[i];
                if (Fx.Enabled && age is >= 0 and < 0.6f)
                {
                    var grow = new Vector2(Theme.Px(10) * Fx.EaseOut(age / 0.6f));
                    draw.AddRect(pos - grow, max + grow, Theme.U32(Theme.Good, 1 - age / 0.6f), Theme.Px(6), ImDrawFlags.None, Theme.Px(2));
                }
            }
            else if (state == StepState.Missed)
                DrawMark(draw, pos, size, FontAwesomeIcon.Times, Theme.Bad);

            // A wrong press: a red cross slammed on the step expected, fading.
            if (Fx.Enabled && i == wrongFlash && wrongAge < 0.6f)
            {
                var slam = Fx.Clamp01(wrongAge / 0.12f);
                var arm = size * (0.32f + 0.35f * (1 - slam));
                var center = pos + new Vector2(size / 2);
                var cross = Theme.U32(Theme.Bad, (1 - wrongAge / 0.6f));
                draw.AddLine(center - new Vector2(arm), center + new Vector2(arm), cross, Theme.Px(4) * scale);
                draw.AddLine(center + new Vector2(arm, -arm), center + new Vector2(-arm, arm), cross, Theme.Px(4) * scale);
            }

            // Above a pre-pull step: its planned time. Below a GCD: its number, then the time it was used.
            if (step.Prepull is { } prepull)
                draw.AddText(new Vector2(pos.X, origin.Y + r * rowHeight), Theme.U32(Theme.TextMuted), $"-{prepull:0.##}");

            if (step.IsGcd && step.Prepull is null)
            {
                gcdNumber++;
                var label = current.Times[i] is { } t ? $"{t:0.0}" : gcdNumber.ToString();
                var labelWidth = ImGui.CalcTextSize(label).X;
                draw.AddText(new Vector2(pos.X + (size - labelWidth) / 2, GcdY(r) + gcdSize + Theme.Px(4)),
                             Theme.U32(current.Times[i] is null ? Theme.TextFaint : Theme.TextMuted), label);
            }

            if (hovered && mouse.X >= pos.X && mouse.Y >= pos.Y && mouse.X < max.X && mouse.Y < max.Y)
            {
                var kind = step.Kind switch { StepKind.Gcd => Loc.T("GCD"), StepKind.Ogcd => Loc.T("oGCD"), _ => Loc.T("Tincture (any item counts)") };
                var others = step.Names.Count > 1
                    ? Loc.T("\nOr: ") + string.Join(", ", step.Names.Skip(1).Select(DisplayName))
                    : string.Empty;
                var planned = step.Prepull is { } p ? $", -{p:0.##} s" : string.Empty;
                var used = current.Times[i] is { } u ? Loc.F("\nUsed at {0:0.0} s",u) : string.Empty;
                var missed = state == StepState.Missed ? Loc.T("\nMissed") : string.Empty;
                Theme.Tooltip($"{name}{others}\n{kind}{planned}{used}{missed}");
            }
        }

        chainSparks.Draw(draw);
    }

    private OpenerRun? chainRun;
    private float[] chainDone = [];
    private readonly Sparks chainSparks = new();

    private static void DrawMark(ImDrawListPtr draw, Vector2 pos, float size, FontAwesomeIcon icon, Vector4 color)
    {
        using var font = ImRaii.PushFont(UiBuilder.IconFont);
        var text = icon.ToIconString();
        var textSize = ImGui.CalcTextSize(text);
        draw.AddText(pos + new Vector2(size - textSize.X - Theme.Px(3), size - textSize.Y - Theme.Px(2)), Theme.U32(color), text);
    }

    private void DrawStatus(OpenerRun current)
    {
        var clock = current.Clock;
        var clockText = current.Started ? clock < 0 ? $"{clock:0.0}" : $"{clock:0.0} s" : "--";
        ImGui.TextColored(current.Finished ? Theme.Good : clock < 0 ? Theme.Warn : Theme.Crystal, clockText);
        ImGui.SameLine(0, Theme.Px(16));

        if (current.Finished)
        {
            var clean = current.Mistakes == 0 && current.Missed == 0;
            ImGui.TextColored(clean ? Theme.Good : Theme.Text,
                              Loc.F("Done in {0:0.0} s. Mistakes: {1}, missed: {2}.",current.FinishedAt,current.Mistakes,current.Missed)
                              + (clean ? Loc.T(" Clean!") : string.Empty));
            return;
        }

        var next = current.Next;
        if (next >= 0)
        {
            var step = current.Steps[next];
            ImGui.TextColored(Theme.TextMuted, Loc.T("Next:"));
            ImGui.SameLine();
            ImGui.TextColored(Theme.GoldBright, Info(step).Name);
            ImGui.SameLine();
            ImGui.TextColored(Theme.TextFaint, step.IsGcd ? Loc.T("(GCD)") : Loc.T("(oGCD)"));
        }

        if (current.LastWrong is { } wrong)
        {
            ImGui.SameLine(0, Theme.Px(16));
            ImGui.TextColored(Theme.Bad, Loc.F("Wrong: {0}",(wrong.Type == 2 ? "item" : ActionInfo(wrong.Id).Name)));
        }

        if (current.Mistakes > 0 || current.Missed > 0)
        {
            ImGui.SameLine(0, Theme.Px(16));
            ImGui.TextColored(Theme.TextMuted, Loc.F("Mistakes: {0}, missed: {1}",current.Mistakes,current.Missed));
        }

        if (!current.Started)
            Theme.Hint(Loc.T("Press Start for a countdown, or use the first action to start right away. Big boxes: GCDs, small ones: oGCDs."));
    }

    /// <summary>Icon and name (in the plugin language) of a step: its first action, or the tincture.</summary>
    private (uint Icon, string Name) Info(OpenerStep step)
    {
        if (step.Kind == StepKind.Potion)
        {
            var potionInfo = PotionInfo(step.Stat);
            return (potionInfo.Icon, potionInfo.Name);
        }

        var id = ActionNames.Find(step.Names[0]);
        return id != 0 ? ActionInfo(id) : (0u, step.Names[0]);
    }

    private string DisplayName(string englishName)
    {
        var id = ActionNames.Find(englishName);
        return id != 0 ? ActionInfo(id).Name : englishName;
    }

    private (uint Icon, string Name) ActionInfo(uint id)
    {
        if (actions.TryGetValue(id, out var info))
            return info;

        info = Plugin.DataManager.GetExcelSheet<Action>(Loc.GameLanguage).TryGetRow(id, out var row)
            ? (row.Icon, Loc.Game(row.Name.ExtractText()))
            : (0u, Loc.F("Action {0}",id));
        actions[id] = info;
        return info;
    }

    /// <summary>The best Gemdraught of the stat (item, icon, name), shown for the tincture step.</summary>
    private (uint ItemId, uint Icon, string Name) PotionInfo(string? stat)
    {
        stat ??= "Strength";
        if (potions.TryGetValue(stat, out var cached))
            return cached;

        var best = Plugin.DataManager.GetExcelSheet<Item>(ClientLanguage.English)
                         .Where(i => i.Name.ExtractText().Contains($"Gemdraught of {stat}", StringComparison.OrdinalIgnoreCase))
                         .Select(i => i.RowId)
                         .DefaultIfEmpty(0u)
                         .Max();
        (uint, uint, string) result = best != 0 && Plugin.DataManager.GetExcelSheet<Item>(Loc.GameLanguage).TryGetRow(best, out var item)
            ? (best, item.Icon, Loc.Game(item.Name.ExtractText()))
            : (0u, 0u, Loc.T("Tincture"));
        potions[stat] = result;
        return result;
    }

    private static string CurrentJob()
    {
        var id = Plugin.ObjectTable.LocalPlayer?.ClassJob.RowId ?? 0;
        return id != 0 && Plugin.DataManager.GetExcelSheet<ClassJob>(ClientLanguage.English).TryGetRow(id, out var row)
            ? row.Abbreviation.ExtractText()
            : string.Empty;
    }
}
