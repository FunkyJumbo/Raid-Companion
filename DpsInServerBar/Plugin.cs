using System;
using System.Linq;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using DpsInServerBar.Combat;
using DpsInServerBar.Display;
using DpsInServerBar.Native;
using DpsInServerBar.Opener;
using DpsInServerBar.Tracking;
using DpsInServerBar.Ultimates;
using DpsInServerBar.Windows;

namespace DpsInServerBar;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/raidcompanion";
    private const string ShortCommand = "/rcomp";
    // Old name, kept (hidden from the help) so existing macros keep working.
    private const string LegacyCommand = "/dpsbar";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IDtrBar DtrBar { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider GameInterop { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static IPartyList PartyList { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IDutyState DutyState { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static ITextureReadbackProvider TextureReadback { get; private set; } = null!;
    [PluginService] internal static IJobGauges JobGauges { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IAddonLifecycle AddonLifecycle { get; private set; } = null!;

    private readonly WindowSystem windowSystem = new("DpsInServerBar");
    private readonly MainWindow mainWindow;
    private readonly ConfigWindow configWindow;
    private readonly CompactWindow compactWindow;
    private readonly OpenerWindow openerWindow;
    private readonly OpenerEditorWindow openerEditorWindow;
    private readonly MitigationWindow mitigationWindow;
    private readonly GearWindow gearWindow;
    private readonly WelcomeWindow welcomeWindow;
    private readonly Gear.GearHighlighter gearHighlighter;
    private readonly Gear.GearItemDetail gearItemDetail;
    private readonly UI.AlBhedChat alBhedChat;
    private readonly UI.AlBhedSender alBhedSender;
    private readonly OpenerCompactWindow openerCompactWindow;
    private readonly DtrController dtr;
    private readonly CombatClock combat;

    private DateTime nextRefresh = DateTime.MinValue;

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        if (Configuration.Migrate())
            Configuration.Save();
        ApplyConfiguration();

        DeleteLeftovers();
        combat = new CombatClock(Condition);
        var native = new NativeCombatTracker(GameInterop, ObjectTable, PartyList, Condition, ClientState, DataManager, PlayerState, Log);
        native.Mistakes.IgnoreTankbusters = Configuration.MistakesIgnoreTankbusters;
        Tracker = native;
        History = new PullHistory(PluginInterface.GetPluginConfigDirectory(), (e, message) => Log.Error(e, message));
        Chat = new ChatSummary(this, ChatGui);
        Pulls = new PullTracker(this, DutyState, Condition, Chat);
        alBhedChat = new UI.AlBhedChat(ChatGui);
        alBhedSender = new UI.AlBhedSender(GameInterop, Log);
        UpdateAlBhedChat();
        Boss = new BossTracker(ObjectTable, Condition, DataManager);
        FightLog = new FightLog(ObjectTable, PartyList, combat, DataManager);
        Ultimates = new UltimateTracker(Configuration, ObjectTable, Condition, ClientState, DataManager);
        Ultimates.PhaseEnded += OnPhaseEnded;
        ContentCategories = new ContentCategories(DataManager);
        Fights = new FightCatalog(DataManager);
        Uptime = new UptimeTracker(ObjectTable, combat, () => Ultimates.Current is { Started: true, InCombat: true } p ? p.Number : null);
        Gauges = new GaugeTracker(JobGauges, ObjectTable, combat, DataManager);
        native.LocalActionUsed += Gauges.OnActionUsed;
        native.LocalActionUsed += Uptime.OnActionUsed;
        Combos = new ComboTracker(ObjectTable, JobGauges, combat, DataManager);
        native.LocalActionUsed += Combos.OnActionUsed;
        native.LocalActionOn += Actions.OnActionUsed;
        native.LocalEffect += (type, id) =>
        {
            if (type == 2) // an item (a potion...)
                Actions.OnItemUsed(id);
        };
        PlanCheck = new PlanCheck(this);
        native.LocalDamage += Combos.OnDamage;
        native.LocalHit += Gauges.OnHit;
        native.EnemyHit += FightLog.OnEnemyHit;
        Positionals = new PositionalTracker(ObjectTable, combat, DataManager, Log);
        native.LocalDamage += Positionals.OnHit;
        Dots = new DotTracker(ObjectTable, combat, DataManager, () => Uptime.EnemyTargetable, () => Boss.Current?.EntityId ?? 0);
        native.TankSwaps.BossId = () => Boss.Current?.EntityId ?? 0;
        OpenerTracker = new OpenerTracker(native);
        dtr = new DtrController(this, DtrBar);

        mainWindow = new MainWindow(this);
        configWindow = new ConfigWindow(this);
        compactWindow = new CompactWindow(this) { IsOpen = Configuration.LiveCompact };
        windowSystem.AddWindow(mainWindow);
        windowSystem.AddWindow(configWindow);
        openerWindow = new OpenerWindow(this);
        openerCompactWindow = new OpenerCompactWindow(this, openerWindow);
        openerEditorWindow = new OpenerEditorWindow(this);
        windowSystem.AddWindow(compactWindow);
        windowSystem.AddWindow(openerWindow);
        windowSystem.AddWindow(openerEditorWindow);
        var mitigationPlanWindow = new MitigationPlanWindow(this);
        mitigationWindow = new MitigationWindow(this, mitigationPlanWindow);
        windowSystem.AddWindow(mitigationWindow);
        windowSystem.AddWindow(mitigationPlanWindow);
        windowSystem.AddWindow(openerCompactWindow);
        gearWindow = new GearWindow(this);
        windowSystem.AddWindow(gearWindow);
        welcomeWindow = new WelcomeWindow(this) { IsOpen = !Configuration.WelcomeShown };
        windowSystem.AddWindow(welcomeWindow);
        // The set tracked for the job you play is lit in the game's windows; every set is named in the item tooltip.
        gearHighlighter = new Gear.GearHighlighter(
            GameGui,
            () => Configuration.GearTracked.TryGetValue(Gear.GearCatalog.CurrentJob(), out var id)
                      ? Configuration.GearSets.Where(s => s.Id == id)
                      : [],
            () => Configuration.GearHighlight);
        gearItemDetail = new Gear.GearItemDetail(AddonLifecycle, GameGui, () => Configuration.GearSets, () => Configuration.GearTooltip);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = Loc.T("Open the main window. Subcommands: config, toggle, history, compact, opener [compact|full|edit], preset <number|name|next>."),
        });
        CommandManager.AddHandler(ShortCommand, new CommandInfo(OnCommand) { HelpMessage = Loc.F("Short for {0}.", CommandName) });
        CommandManager.AddHandler(LegacyCommand, new CommandInfo(OnCommand) { ShowInHelp = false });

        PluginInterface.UiBuilder.Draw += windowSystem.Draw;
        PluginInterface.UiBuilder.Draw += UI.ScrollGlow.Draw; // after the windows: over the scrollbar scrolled
        UI.CardFont.Init(PluginInterface.UiBuilder);
        PluginInterface.UiBuilder.Draw += UI.Toasts.Draw;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleConfigUi;
        PluginInterface.LanguageChanged += OnLanguageChanged;
        ClientState.TerritoryChanged += OnTerritoryChanged;
        Framework.Update += OnFrameworkUpdate;
        DutyState.DutyWiped += OnDutyWiped;

        Tracker.Start();
    }

    public Configuration Configuration { get; }
    /// <summary>The built-in damage meter and its logs (deaths, heals, mitigations, mistakes, tank swaps).</summary>
    public NativeCombatTracker Tracker { get; }
    public PullHistory History { get; }
    public PullTracker Pulls { get; }

    /// <summary>What the plugin prints in chat (recaps, deaths).</summary>
    public ChatSummary Chat { get; }
    public DtrController Bar => dtr;
    public BossTracker Boss { get; }
    public FightLog FightLog { get; }
    public UltimateTracker Ultimates { get; }
    public UptimeTracker Uptime { get; }

    public GaugeTracker Gauges { get; }
    public PositionalTracker Positionals { get; }
    public DotTracker Dots { get; }
    public ComboTracker Combos { get; }
    public PlanCheck PlanCheck { get; }

    /// <summary>Your recent actions: the rotation of a pull, and what the mitigation plan checks.</summary>
    public ActionLog Actions { get; } = new();
    public ContentCategories ContentCategories { get; }
    public FightCatalog Fights { get; }
    public OpenerTracker OpenerTracker { get; }
    public uint CurrentTerritory => ClientState.TerritoryType;

    /// <summary>Changes each time you enter a zone: the pulls of one entry into a duty share it.</summary>
    public Guid InstanceRun { get; private set; } = Guid.NewGuid();

    public void Dispose()
    {
        UI.RaidScene.Unload();
        Framework.Update -= OnFrameworkUpdate;
        DutyState.DutyWiped -= OnDutyWiped;
        PluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        PluginInterface.UiBuilder.Draw -= UI.ScrollGlow.Draw;
        UI.CardFont.Dispose();
        PluginInterface.UiBuilder.Draw -= UI.Toasts.Draw;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfigUi;
        PluginInterface.LanguageChanged -= OnLanguageChanged;
        ClientState.TerritoryChanged -= OnTerritoryChanged;
        CommandManager.RemoveHandler(CommandName);
        CommandManager.RemoveHandler(ShortCommand);
        CommandManager.RemoveHandler(LegacyCommand);

        windowSystem.RemoveAllWindows();
        dtr.Dispose();
        Ultimates.PhaseEnded -= OnPhaseEnded;
        Pulls.Dispose();
        Chat.Dispose();
        ChatGui.RemoveChatLinkHandler(); // the screenshots folder link too
        History.Flush();
        alBhedChat.Dispose();
        alBhedSender.Dispose();
        OpenerTracker.Dispose();
        gearItemDetail.Dispose();
        gearHighlighter.Dispose();
        Tracker.Dispose();
    }

    /// <summary>Files of features that no longer exist (the FFLogs percentile cache).</summary>
    private static void DeleteLeftovers()
    {
        try
        {
            foreach (var file in System.IO.Directory.GetFiles(PluginInterface.GetPluginConfigDirectory(), "fflogs-cache*.json"))
                System.IO.File.Delete(file);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Could not delete the old FFLogs cache");
        }
    }

    public void ToggleMainUi() => mainWindow.Toggle();
    public void ToggleConfigUi() => configWindow.Toggle();

    /// <summary>Opens the settings of the compact meter.</summary>
    public void OpenCompactSettings() => configWindow.OpenDisplay();

    public bool CompactOpen => compactWindow.IsOpen;

    // The opener practice in full: the Opener tab of the main window.
    private bool OpenerTabOpen => mainWindow.IsOpen && mainWindow.Tab == MainWindow.OpenerTab;

    public bool OpenerOpen => OpenerTabOpen || openerCompactWindow.IsOpen;

    /// <summary>Opens the opener practice (in the view last used) or closes it.</summary>
    public void ToggleOpener()
    {
        if (Configuration.OpenerCompact)
            openerCompactWindow.IsOpen = !openerCompactWindow.IsOpen;
        else
            mainWindow.ToggleTab(MainWindow.OpenerTab);
    }

    /// <summary>Opens the opener practice in the given view (or closes it when that view is already open).</summary>
    public void ToggleOpenerView(bool compact)
    {
        if (compact ? openerCompactWindow.IsOpen : OpenerTabOpen)
        {
            if (compact)
                CloseOpener();
            else
                mainWindow.IsOpen = false;
        }
        else
        {
            SetOpenerCompact(compact);
        }
    }

    /// <summary>Shows the opener practice in the view last used.</summary>
    public void OpenOpener()
    {
        if (Configuration.OpenerCompact)
            openerCompactWindow.IsOpen = true;
        else
            mainWindow.ShowTab(MainWindow.OpenerTab);
    }

    /// <summary>The Opener tab's content, drawn by the main window.</summary>
    public void DrawOpenerTab() => openerWindow.DrawTab();

    /// <summary>Width of the opener tab's controls, Compact included (0 before it was drawn).</summary>
    public float OpenerToolbarWidth => openerWindow.ToolbarWidth;

    /// <summary>The BiS tab's content, drawn by the main window.</summary>
    public void DrawGearTab() => gearWindow.DrawTab();

    /// <summary>Width of the BiS tab's buttons line, Light up box included (0 before it was drawn).</summary>
    public float GearToolbarWidth => gearWindow.ToolbarWidth;

    /// <summary>The Mitigation tab's content, drawn by the main window.</summary>
    public void DrawMitigationTab() => mitigationWindow.DrawTab();

    /// <summary>Opens the main window on one of its tabs.</summary>
    public void ShowTab(int tab) => mainWindow.ShowTab(tab);

    /// <summary>The compact opener practice is open (Auto close and Auto reopen act on it).</summary>
    public bool OpenerCompactOpen => openerCompactWindow.IsOpen;

    /// <summary>Opens the opener editor on a job and, if given, one of its openers.</summary>
    public void OpenOpenerEditor(string job = "", string? openerId = null) => openerEditorWindow.Open(job, openerId);

    /// <summary>Closes the compact opener practice (the Opener tab stays where it is).</summary>
    public void CloseOpener() => openerCompactWindow.IsOpen = false;

    /// <summary>Switches the opener practice between the Opener tab and its compact pop-up, keeping the try.</summary>
    public void SetOpenerCompact(bool compact)
    {
        Configuration.OpenerCompact = compact;
        Configuration.Save();
        openerCompactWindow.IsOpen = compact;
        if (!compact)
            mainWindow.ShowTab(MainWindow.OpenerTab);
    }

    // The opener practice was open at some point of the pull in progress (for Auto reopen).
    private bool openerOpenInPull;

    /// <summary>
    /// After a wipe the opener practice starts over (also if it stayed open), and with Auto reopen (option) it comes
    /// back for the next pull.
    /// </summary>
    private void OnDutyWiped(Dalamud.Game.DutyState.IDutyStateEventArgs args)
    {
        openerWindow.ResetRun();
        if (Configuration.OpenerAutoReopen && openerOpenInPull && !openerCompactWindow.IsOpen)
            openerCompactWindow.IsOpen = true;
        openerOpenInPull = false;
    }

    /// <summary>Your actions are only watched while one of the opener practice views is open, or the editor records.</summary>
    public void UpdateOpenerTracking()
    {
        var open = OpenerOpen;
        OpenerTracker.Enabled = open || openerEditorWindow.Recording;
        if (!open)
            openerWindow.ResetRun();
    }

    /// <summary>Opens or closes the compact meter (the full window closes when it opens).</summary>
    public void SetCompact(bool open)
    {
        compactWindow.IsOpen = open;
        Configuration.LiveCompact = open;
        Configuration.Save();
    }

    /// <summary>Opens the main window on a pull in History (chat summary link).</summary>
    public void ShowPull(Guid pullId) => mainWindow.ShowPull(pullId);

    public bool GearOpen => mainWindow.IsOpen && mainWindow.Tab == MainWindow.GearTab;

    /// <summary>Opens the welcome window on its first page.</summary>
    public void ShowWelcome() => welcomeWindow.Show();

    public void OpenSettings() => configWindow.IsOpen = true;

    public void ToggleGear()
    {
        if (GearOpen)
            mainWindow.IsOpen = false;
        else
            gearWindow.Show();
    }

    public bool MitigationOpen => mainWindow.IsOpen && mainWindow.Tab == MainWindow.MitigationTab;

    public void ToggleMitigation()
    {
        if (MitigationOpen)
            mainWindow.IsOpen = false;
        else
            mitigationWindow.Show();
    }

    /// <summary>A new mitigation plan for the fight of this pull, made from its casts.</summary>
    public void NewMitigationPlan(Tracking.PullRecord pull) => mitigationWindow.NewFromPull(pull);

    /// <summary>Opens the main window from the compact meter (which stays open).</summary>
    public void ShowMainWindow(bool history = false)
    {
        if (history)
            mainWindow.ShowHistory();
        else
            mainWindow.IsOpen = true;
    }

    public void ToggleMetric()
    {
        Configuration.Metric = Configuration.Metric switch
        {
            DisplayMetric.Personal => DisplayMetric.Party,
            DisplayMetric.Party => DisplayMetric.Raid,
            _ => DisplayMetric.Personal,
        };
        OnConfigChanged();
    }

    private void OnLanguageChanged(string language)
    {
        Loc.Set(Configuration.Language, language);
        UpdateAlBhedChat();
    }

    /// <summary>Sending chat in Al Bhed: only in Al Bhed with the option on. Then your messages are not ciphered again on display.</summary>
    private void UpdateAlBhedChat()
    {
        var send = Loc.Code == "al" && Configuration.AlBhedSendChat;
        alBhedSender.Enabled = send;
        alBhedChat.SentInAlBhed = send;
    }

    private void OnTerritoryChanged(uint territory) => InstanceRun = Guid.NewGuid();

    public void OnConfigChanged()
    {
        Configuration.Save();
        ApplyConfiguration();
        UpdateAlBhedChat();
        dtr.Invalidate();
        Tracker.Mistakes.IgnoreTankbusters = Configuration.MistakesIgnoreTankbusters;
    }

    /// <summary>The settings read by static helpers: theme, made-up names, language.</summary>
    private void ApplyConfiguration()
    {
        UI.Theme.Configure(Configuration);
        UI.Names.Anonymize = Configuration.HideNames;
        UI.JobInfo.ShowRoles = Configuration.ShowRoleTags;
        UI.JobInfo.ShortRoles = Configuration.ShortRoleTags;
        Loc.Set(Configuration.Language, PluginInterface.UiLanguage);
    }

    private void OnPhaseEnded(PhaseResult result)
    {
        if (Configuration.ChatSummary && Configuration.ChatSummaryPhases)
            Chat.PrintPhaseSummary(result);
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        combat.Update();
        if (openerCompactWindow.IsOpen && Condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat])
            openerOpenInPull = true;
        UpdateOpenerTracking(); // the Opener tab opens and closes with the main window and its tabs
        if (combat.Ended)
            Actions.OnCombatEnded();
        Tracker.Tick();
        Uptime.Update();
        Gauges.Update();
        Positionals.Update();
        Dots.Update();
        Combos.Update();
        FightLog.Update();
        gearHighlighter.Update();

        // The bar only needs a few refreshes per second; the tracker publishes roughly once per second.
        var now = DateTime.UtcNow;
        if (now < nextRefresh)
            return;
        nextRefresh = now.AddMilliseconds(250);

        Boss.Update();
        Ultimates.Update();

        Pulls.Update(Tracker.Latest);
        History.Update();
        dtr.Update();
    }

    /// <summary>Switches the server bar to a saved preset (0-based index).</summary>
    public void ApplyBarPreset(int index)
    {
        if (index < 0 || index >= Configuration.BarPresets.Count)
            return;

        Configuration.BarPresets[index].ApplyTo(Configuration);
        Configuration.ActiveBarPreset = index;
        OnConfigChanged();
    }

    // "/raidcompanion preset 2", "/raidcompanion preset Raid", "/raidcompanion preset next".
    private void OnPresetCommand(string arg)
    {
        var presets = Configuration.BarPresets;
        if (presets.Count == 0)
        {
            ChatGui.PrintError(Loc.T("[Raid Companion] No preset saved yet: create one in the settings, Display section."));
            return;
        }

        int index;
        if (arg.Length == 0 || arg.Equals("next", StringComparison.OrdinalIgnoreCase))
            index = (Configuration.ActiveBarPreset + 1) % presets.Count;
        else if (int.TryParse(arg, out var number))
            index = number - 1;
        else
            index = presets.FindIndex(p => p.Name.Equals(arg, StringComparison.OrdinalIgnoreCase));

        if (index < 0 || index >= presets.Count)
        {
            ChatGui.PrintError(Loc.F("[Raid Companion] Unknown preset \"{0}\". Use a number from 1 to {1} or a preset name.",arg,presets.Count));
            return;
        }

        ApplyBarPreset(index);
        ChatGui.Print(Loc.F("[Raid Companion] Preset {0}: {1}",index + 1,presets[index].Name));
    }

    private void OnCommand(string command, string args)
    {
        var trimmed = args.Trim();
        if (trimmed.StartsWith("preset", StringComparison.OrdinalIgnoreCase)
            && (trimmed.Length == 6 || char.IsWhiteSpace(trimmed[6])))
        {
            OnPresetCommand(trimmed[6..].Trim());
            return;
        }

        switch (trimmed.ToLowerInvariant())
        {
            case "config":
            case "settings":
                ToggleConfigUi();
                break;
            case "toggle":
                ToggleMetric();
                break;
            case "history":
                mainWindow.ShowHistory();
                break;
            case "compact":
                SetCompact(!compactWindow.IsOpen);
                break;
            case "opener":
                ToggleOpener();
                break;
            case "opener compact":
                ToggleOpenerView(compact: true);
                break;
            case "opener full":
                ToggleOpenerView(compact: false);
                break;
            case "bis":
            case "gear":
                ToggleGear();
                break;
            case "welcome":
            case "intro":
                ShowWelcome();
                break;
            case "opener edit":
            case "opener editor":
                OpenOpenerEditor();
                break;
            default:
                ToggleMainUi();
                break;
        }
    }
}
