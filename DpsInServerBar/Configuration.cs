using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Configuration;
using Newtonsoft.Json;
using DpsInServerBar.Combat;
using DpsInServerBar.Tracking;
using DpsInServerBar.UI;

namespace DpsInServerBar;

public enum DisplayMetric
{
    Personal,
    Party,

    /// <summary>Your raid-contributed DPS (FFLogs-style rDPS).</summary>
    Raid,
}

public enum NumberStyle
{
    /// <summary>12345</summary>
    Plain,

    /// <summary>12,345</summary>
    Grouped,

    /// <summary>12.3k</summary>
    Compact,
}

[Serializable]
public sealed class PartyDpsThreshold
{
    /// <summary>0 = any zone.</summary>
    public uint TerritoryId { get; set; }

    /// <summary>Optional: only applies when the encounter title contains this text.</summary>
    public string EncounterName { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    /// <summary>Manual minimum, used when the boss HP or the enrage time is not set.</summary>
    public double MinPartyDps { get; set; }

    /// <summary>Total HP to burn before enrage (0 = not set). Can be read from the game.</summary>
    public double BossHp { get; set; }

    /// <summary>Time from pull to enrage, in seconds (0 = not set). Not available in game data.</summary>
    public double EnrageSeconds { get; set; }

    /// <summary>A built-in check (<see cref="FightDefaults"/>), not one the player saved.</summary>
    [JsonIgnore]
    public bool IsBuiltIn { get; init; }

    public bool UsesBossHp => BossHp > 0 && EnrageSeconds > 0;

    /// <summary>The minimum party DPS: HP / enrage time when both are known, the manual value otherwise.</summary>
    public double EffectiveMinPartyDps => UsesBossHp ? BossHp / EnrageSeconds : MinPartyDps;
}

/// <summary>A piece of the server bar text.</summary>
public enum BarElement
{
    /// <summary>Removed (saved as numbers: kept so the other values do not move).</summary>
    FinalMarker,
    /// <summary>Removed.</summary>
    JobIcon,
    /// <summary>Removed.</summary>
    JobName,
    /// <summary>Your rank in the party, or in your role with the gap (<see cref="Configuration.RankInRole"/>).</summary>
    Rank,
    /// <summary>Removed (merged into Rank).</summary>
    RoleGap,
    Value,
    Pace,
    /// <summary>Removed.</summary>
    BossHp,
    /// <summary>Removed.</summary>
    KillTime,
    EnrageTimer,
    Phase,
    PhaseDps,
    Uptime,
    /// <summary>Removed (FFLogs percentile).</summary>
    Percentile,

    /// <summary>Time since the pull.</summary>
    Duration,

    /// <summary>Uptime of your DoTs on the boss, for the jobs that have one.</summary>
    DotUptime,
}

/// <summary>Values that can appear in the chat summary after each pull.</summary>
[Flags]
public enum SummaryElement
{
    None = 0,
    Job = 1,
    Dps = 2,
    Rdps = 4,

    /// <summary>Removed (FFLogs percentile).</summary>
    Percentile = 8,
    Uptime = 16,
    PartyDps = 32,
    Deaths = 64,

    /// <summary>On a wipe, the ability that killed you.</summary>
    KilledBy = 128,

    /// <summary>Mechanics you failed (penalty debuffs), and the party's count.</summary>
    Mistakes = 256,
    All = Job | Dps | Rdps | Uptime | PartyDps | Deaths | KilledBy | Mistakes,
}

/// <summary>The lines of the Personal section (Live and History) the player wants to see.</summary>
[Flags]
public enum PersonalElement
{
    None = 0,
    Gcd = 1,
    Rotation = 2,
    DamageLoss = 4,
    Gauge = 8,
    Positionals = 16,
    RotationErrors = 32,
    MitigationPlan = 64,
    Dots = 128,
    Overheal = 256,
    Mitigation = 512,
    TankSwaps = 1024,
    All = Gcd | Rotation | DamageLoss | Gauge | Positionals | RotationErrors | MitigationPlan | Dots | Overheal | Mitigation | TankSwaps,
}

/// <summary>Optional columns of the compact meter.</summary>
[Flags]
public enum CompactColumn
{
    None = 0,
    Share = 1,
    Crit = 2,
    DirectHit = 4,
    Deaths = 8,

    /// <summary>Share of hits both critical and direct.</summary>
    CritDirectHit = 16,

    /// <summary>Failed mechanics of each player in the pull.</summary>
    Fails = 32,

    /// <summary>Not a column: a last row adding up the others.</summary>
    Total = 64,
}

/// <summary>Figure cards at the top of Live and of a pull in History.</summary>
[Flags]
public enum MainCard
{
    None = 0,
    Dps = 1,
    Rdps = 2,
    PartyDps = 4,

    /// <summary>Boss HP: left in Live (with the projected kill), when the pull ended in History.</summary>
    BossHp = 8,

    /// <summary>Live only: damage so far against your best pull.</summary>
    Pace = 16,

    /// <summary>History only.</summary>
    Duration = 32,

    /// <summary>Your GCD uptime (off by default).</summary>
    Gcd = 64,
}

[Serializable]
public sealed class BarElementSetting
{
    public BarElement Element { get; set; }
    public bool Enabled { get; set; } = true;
}

/// <summary>A group saved under a name for the progression view: its pulls are those sharing half of their players with it.</summary>
[Serializable]
public sealed class SavedGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;

    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<string> Players { get; set; } = [];
}

/// <summary>A named server bar setup (value, format and elements), switchable with /raidcompanion preset N.</summary>
[Serializable]
public sealed class BarPreset
{
    public string Name { get; set; } = string.Empty;
    public DisplayMetric Metric { get; set; }
    public NumberStyle NumberStyle { get; set; } = NumberStyle.Grouped;
    public string Separator { get; set; } = " ";
    public bool RankInRole { get; set; }

    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<BarElementSetting> Layout { get; set; } = [];

    /// <summary>Copies the current display settings into this preset.</summary>
    public void CaptureFrom(Configuration c)
    {
        Metric = c.Metric;
        NumberStyle = c.NumberStyle;
        Separator = c.BarSeparator;
        RankInRole = c.RankInRole;
        Layout = CopyLayout(c.BarLayout);
    }

    /// <summary>Applies this preset to the current display settings.</summary>
    public void ApplyTo(Configuration c)
    {
        c.Metric = Metric;
        c.NumberStyle = NumberStyle;
        c.BarSeparator = Separator;
        c.RankInRole = RankInRole;
        c.BarLayout = CopyLayout(Layout);
        c.Migrate(); // elements added since the preset was saved show up, hidden
    }

    /// <summary>True when the current display settings are the ones saved in this preset.</summary>
    public bool Matches(Configuration c) =>
        Metric == c.Metric
        && NumberStyle == c.NumberStyle
        && Separator == c.BarSeparator
        && RankInRole == c.RankInRole
        && Layout.Select(e => (e.Element, e.Enabled)).SequenceEqual(c.BarLayout.Select(e => (e.Element, e.Enabled)));

    private static List<BarElementSetting> CopyLayout(IEnumerable<BarElementSetting> layout) =>
        layout.Select(e => new BarElementSetting { Element = e.Element, Enabled = e.Enabled }).ToList();
}

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 14;

    /// <summary>Order and visibility of the elements of the server bar text.</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<BarElementSetting> BarLayout { get; set; } = DefaultLayout();

    // Display
    public DisplayMetric Metric { get; set; } = DisplayMetric.Personal;
    public NumberStyle NumberStyle { get; set; } = NumberStyle.Grouped;
    /// <summary>Text placed between the elements of the server bar (a space by default, e.g. " | ").</summary>
    public string BarSeparator { get; set; } = " ";

    /// <summary>The Rank element shows your rank among the players of your role, with the gap, instead of your rank in the party.</summary>
    public bool RankInRole { get; set; }

    /// <summary>Saved server bar setups, numbered from 1 for /raidcompanion preset N.</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<BarPreset> BarPresets { get; set; } = [];

    /// <summary>The preset last applied, -1 for none. Changes go into it only when saved explicitly.</summary>
    public int ActiveBarPreset { get; set; } = -1;

    [JsonIgnore]
    public BarPreset? CurrentBarPreset =>
        ActiveBarPreset >= 0 && ActiveBarPreset < BarPresets.Count ? BarPresets[ActiveBarPreset] : null;

    /// <summary>Show the DPS graphs in the main window.</summary>
    /// <summary>Replaced by the Hide button of the Graph sections (see HiddenSections): only read once.</summary>
    public bool ShowGraph { get; set; } = true;

    /// <summary>Sections of the main window hidden with their Hide button (their keys: "live.graph", "pull.party"...).</summary>
    public HashSet<string> HiddenSections { get; set; } = [];

    /// <summary>The lines shown in the Personal section of Live and History.</summary>
    public PersonalElement PersonalElements { get; set; } = PersonalElement.All;

    /// <summary>What the History timeline shows: deaths, tank swaps, failed mechanics, mitigation (one lane per player).</summary>
    public bool TimelineDeaths { get; set; } = true;

    public bool TimelineTankSwaps { get; set; } = true;

    public bool TimelineMistakes { get; set; } = true;

    public bool TimelineMitigation { get; set; } = true;

    /// <summary>History timeline: the enemies' attacks (casts and instant attacks), on a lane at the top.</summary>
    public bool TimelineBossAttacks { get; set; } = true;

    /// <summary>Expansions left out of the list of fights in History and Progression (expansion ids).</summary>
    public HashSet<uint> HiddenExpansions { get; set; } = [];

    /// <summary>Kinds of content shown when picking the fight of a new mitigation plan, and the expansions left out.</summary>
    public ContentCategory PlanFightKinds { get; set; } = ContentCategory.Progression;

    public HashSet<uint> PlanHiddenExpansions { get; set; } = [];

    /// <summary>History timeline: the skills of your column of the mitigation plan not used in time.</summary>
    public bool TimelinePlanMisses { get; set; } = true;

    /// <summary>Kinds of content shown in the History tab (several can be selected).</summary>
    public ContentCategory HistoryCategories { get; set; } = ContentCategory.All;

    /// <summary>Kinds of content shown in the Progression tab (among extremes, savage, criterion and ultimates).</summary>
    public ContentCategory ProgressionCategories { get; set; } = ContentCategory.Progression;

    /// <summary>Order the player tables of the main window by rDPS instead of DPS.</summary>
    public bool SortByRdps { get; set; } = false;

    /// <summary>Live tab: only the party's DPS meter (value, share, deaths).</summary>
    public bool LiveCompact { get; set; } = false;

    /// <summary>Made-up player names in the windows, for screenshots.</summary>
    public bool HideNames { get; set; }

    /// <summary>Accessibility: a role tag (Tank, Healer, DPS, in color) before the players' job icons in Live and History.</summary>
    public bool ShowRoleTags { get; set; }

    /// <summary>Role tags shortened to T, H, D.</summary>
    public bool ShortRoleTags { get; set; }

    /// <summary>Language of the plugin: auto (Dalamud's), en, fr or de.</summary>
    public string Language { get; set; } = "auto";

    /// <summary>Easter egg: in Al Bhed, what you type in chat is sent in Al Bhed (the others read it ciphered).</summary>
    public bool AlBhedSendChat { get; set; } = true;

    /// <summary>Opener practice: countdown before the pull when pressing Start, in seconds (5 to 16).</summary>
    public int OpenerCountdown
    {
        get => openerCountdown;
        set => openerCountdown = Math.Clamp(value, 5, 16);
    }

    private int openerCountdown = 5;

    /// <summary>Opener practice: Start launches the in-game /countdown (out of combat), so the pull is the game's.</summary>
    public bool OpenerGameCountdown { get; set; } = true;

    /// <summary>Opener practice: the compact pop-up is shown instead of the full window.</summary>
    public bool OpenerCompact { get; set; }

    /// <summary>Opener practice: opacity of the windows' background only, 0 (see-through) to 1.</summary>
    public float OpenerOpacity { get; set; } = 1f;

    /// <summary>Mitigation plan pop-up: your position only (its column, and the rows where it has something).</summary>
    public bool MitigationOnlyMine { get; set; }

    /// <summary>Background opacity of the mitigation plan pop-up (0-1).</summary>
    public float MitigationOpacity { get; set; } = 1f;

    /// <summary>Opener practice: size of the compact pop-up (icons, text and buttons), 0.5 to 1.5.</summary>
    public float OpenerCompactScale { get; set; } = 1f;

    /// <summary>Size of the opener's actions in the full opener practice window (0.5-1.5).</summary>
    public float OpenerScale { get; set; } = 1f;

    /// <summary>Opener practice: close the window once the opener is done, or this long after its first action.</summary>
    public bool OpenerAutoClose { get; set; }

    /// <summary>Opener practice: open the window again after a wipe, if it was open during the pull.</summary>
    public bool OpenerAutoReopen { get; set; }

    /// <summary>Opener practice: seconds after the first action before the window closes by itself.</summary>
    public int OpenerAutoCloseSeconds { get; set; } = 40;

    /// <summary>Opener practice: include the pre-pull actions.</summary>
    public bool OpenerPrepull { get; set; } = true;

    /// <summary>Opener practice: include the tincture.</summary>
    public bool OpenerPotion { get; set; } = true;

    /// <summary>Opener practice: opener chosen for each job (job abbreviation to opener id).</summary>
    public Dictionary<string, string> OpenerSelected { get; set; } = new();

    /// <summary>Openers made in the opener editor (new, copied or imported).</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<Opener.CustomOpener> CustomOpeners { get; set; } = [];

    /// <summary>Mitigation plans, for every fight.</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<Tracking.MitigationPlan> MitigationPlans { get; set; } = [];

    /// <summary>Best in slot gear sets, every job.</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<Gear.GearSet> GearSets { get; set; } = [];

    /// <summary>The gear set tracked for each job (English abbreviation to set id).</summary>
    public Dictionary<string, string> GearTracked { get; set; } = new();

    /// <summary>Frame the items of the tracked gear sets in the game's windows (inventory, shops, loot).</summary>
    public bool GearHighlight { get; set; } = true;

    /// <summary>Name the gear sets holding an item in the game's item tooltip.</summary>
    public bool GearTooltip { get; set; } = true;

    /// <summary>Mitigation plan shown for each fight (territory id to plan id).</summary>
    public Dictionary<uint, string> MitigationPlanSelected { get; set; } = new();

    /// <summary>Mitigation plan your mitigations are checked against, for each fight (territory id to plan id).</summary>
    public Dictionary<uint, string> MitigationActive { get; set; } = new();

    /// <summary>Your column in each mitigation plan (plan id to column index).</summary>
    public Dictionary<string, int> MitigationMyColumn { get; set; } = new();

    /// <summary>Name of the column you last chose (MT, H1...): your column in plans where you chose none.</summary>
    public string MitigationMySlot { get; set; } = string.Empty;

    /// <summary>
    /// Job played in each column of a mitigation plan, chosen by this group ("planId:column" to the job abbreviation).
    /// Kept out of the plan: a shared plan carries no job, each group picks its own.
    /// </summary>
    public Dictionary<string, string> MitigationColumnJobs { get; set; } = new();

    /// <summary>Columns of the compact meter shown after the player and the DPS / rDPS.</summary>
    public CompactColumn CompactColumns { get; set; } = CompactColumn.Share | CompactColumn.Deaths;

    /// <summary>Figure cards shown at the top of Live and of a pull in History.</summary>
    public MainCard MainCards { get; set; } = MainCard.Dps | MainCard.Rdps | MainCard.PartyDps | MainCard.BossHp | MainCard.Pace | MainCard.Duration;

    /// <summary>Opacity of the compact meter's background, 0 (see-through) to 1.</summary>
    public float CompactOpacity { get; set; } = 1f;

    /// <summary>Shows the compact meter's header row (Player, DPS / rDPS, columns).</summary>
    public bool CompactShowHeader { get; set; } = true;

    /// <summary>Replaced by CompactOpacity: only read once.</summary>
    public bool? CompactTransparent { get; set; }
    public bool IncludeLimitBreakInParty { get; set; } = true;


    /// <summary>Hide the entry this many seconds after the encounter ends (0 = always visible).</summary>
    public int HideAfterSeconds { get; set; } = 0;

    /// <summary>Hide the entry while no source can provide data.</summary>
    public bool HideWhenDisconnected { get; set; } = false;

    /// <summary>An icon always at the start of the entry, kept even when the rest is hidden: always something to click.</summary>
    public bool BarPermanentIcon { get; set; } = false;

    // Appearance of the plugin's windows
    public ThemePreset ThemePreset { get; set; } = ThemePreset.Midnight;

    /// <summary>Colors of the custom theme (ThemePreset.Custom).</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public ThemePalette CustomTheme { get; set; } = ThemePalette.For(ThemePreset.Midnight);

    /// <summary>Groups saved under a name (History > Progression).</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<SavedGroup> SavedGroups { get; set; } = [];

    /// <summary>Group shown in History > Progression ("saved:<id>", an automatic group's key, or empty for all pulls).</summary>
    public string ProgressionGroup { get; set; } = string.Empty;

    /// <summary>Custom themes saved under a name (Appearance settings).</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<SavedTheme> SavedThemes { get; set; } = [];

    /// <summary>The saved theme in use, -1 for a preset or the unsaved custom theme.</summary>
    public int SavedThemeIndex { get; set; } = -1;

    /// <summary>The colors in use: a saved theme, the custom theme or a preset.</summary>
    [JsonIgnore]
    public ThemePalette ActivePalette =>
        SavedThemeIndex >= 0 && SavedThemeIndex < SavedThemes.Count ? SavedThemes[SavedThemeIndex].Palette
        : ThemePreset == ThemePreset.Custom ? CustomTheme
        : ThemePalette.For(ThemePreset);

    /// <summary>Opacity of the windows' background, 0.2 to 1.</summary>
    public float BackgroundOpacity { get; set; } = 1f;

    /// <summary>
    /// Glass effect on the theme in use: see-through frosted windows, the game blurred behind them. On for a new
    /// install; settings from before it existed keep their solid look (see Migrate).
    /// </summary>
    public bool GlassEffect { get; set; } = true;

    /// <summary>Glass effect: strength of the blur of the game behind the windows (0: none).</summary>
    public float GlassBlur { get; set; } = 10f;

    /// <summary>Glass effect: how much the game behind the windows is darkened, 0 to 0.9.</summary>
    public float GlassDarken { get; set; } = 0.18f;

    /// <summary>Glass effect: a dark outline around the text, readable over a bright game behind the windows.</summary>
    public bool TextOutline { get; set; }

    /// <summary>The plugin's animations: motes and stars of the welcome window, the Live tab's bars, sparks and pull ring.</summary>
    public bool Animations { get; set; } = true;

    /// <summary>The theme's ambience behind the windows (snow, embers, fireflies...), with the animations on.</summary>
    public bool ThemeAmbience { get; set; }

    /// <summary>The ambience follows the game: rain or snow after the zone's weather.</summary>
    public bool GameAmbience { get; set; }

    /// <summary>A faint moving background behind some views (Progression, Mitigation plans, BiS sets).</summary>
    public bool ViewBackdrops { get; set; } = true;

    /// <summary>The welcome window was shown once (it opens by itself the first time).</summary>
    public bool WelcomeShown { get; set; }

    // Colors (RGBA, 0-1)
    public bool UseColors { get; set; } = true;
    public Vector4 FinalColor { get; set; } = new(0.65f, 0.65f, 0.65f, 1f);
    public Vector4 BelowThresholdColor { get; set; } = new(1f, 0.35f, 0.35f, 1f);
    public Vector4 AboveThresholdColor { get; set; } = new(0.45f, 0.9f, 0.45f, 1f);

    // Pulls / history
    public bool ChatSummary { get; set; } = true;
    public bool ChatSummaryInDungeons { get; set; } = true;

    /// <summary>In ultimates, also a summary at the end of each phase.</summary>
    public bool ChatSummaryPhases { get; set; } = true;

    /// <summary>Each party member's death printed in chat as it happens, with its cause.</summary>
    public bool ChatDeaths { get; set; }

    /// <summary>With <see cref="ChatDeaths"/>: the overkill (damage beyond the HP that was left) after the killing hit.</summary>
    public bool ChatDeathsOverkill { get; set; }

    /// <summary>Values shown in the chat summary.</summary>
    public SummaryElement ChatSummaryElements { get; set; } = SummaryElement.All;

    /// <summary>After DPS, rDPS, GCD and pDPS: "NEW BEST" or the gap to your best kill of the fight.</summary>
    public bool ChatSummaryCompareBest { get; set; } = true;
    public bool RecordOnlyInDuties { get; set; } = true;

    /// <summary>Kinds of content whose pulls are saved in the history (the others still get their chat summary).</summary>
    public ContentCategory RecordedCategories { get; set; } = ContentCategory.All;

    /// <summary>Failed mechanics: ignore a vulnerability put on a tank by a tankbuster.</summary>
    public bool MistakesIgnoreTankbusters { get; set; } = true;
    public int MinPullSeconds { get; set; } = 20;
    public int MaxHistory { get; set; } = 300;
    public int GraphWindowSeconds { get; set; } = 10;

    // Party DPS checks. Replace (not merge into) the defaults when loading, or they would be duplicated.
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public List<PartyDpsThreshold> Thresholds { get; set; } =
    [
        new() { TerritoryId = 1321, Label = "AAC Heavyweight M1 (Savage)", MinPartyDps = 182800 },
        new() { TerritoryId = 1323, Label = "AAC Heavyweight M2 (Savage)", MinPartyDps = 192000 },
    ];

    // Ultimates: per-phase tracking (boss HP, timer, enrage) in the supported ultimates.
    public bool UltimateMode { get; set; } = true;

    /// <summary>Enrage time of each ultimate phase, in seconds from the phase start, keyed by phase key (e.g. "TEA:P1").</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public Dictionary<string, double> UltimateEnrageSeconds { get; set; } = new();

    /// <summary>Enrage of an ultimate phase: entered by hand, else the built-in one, else null (unknown).</summary>
    public double? PhaseEnrage(Ultimates.UltimatePhase phase) =>
        UltimateEnrageSeconds.GetValueOrDefault(phase.Key) is > 0 and var entered ? entered : phase.BuiltInEnrage;

    /// <summary>Combined max HP of each phase's bosses, as last read from the game (all bosses of the phase must die).</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public Dictionary<string, double> UltimatePhaseHpDetected { get; set; } = new();

    /// <summary>Phase HP entered by hand, overriding the detected one (0 or absent = use the detected HP).</summary>
    [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
    public Dictionary<string, double> UltimatePhaseHp { get; set; } = new();

    /// <summary>HP used for a phase's DPS check: entered by hand, else the larger of the live and detected HP.</summary>
    public double PhaseCheckHp(Ultimates.UltimatePhase phase, double liveHp) =>
        phase.CheckShare * (UltimatePhaseHp.GetValueOrDefault(phase.Key) is > 0 and var manual
                                ? manual
                                : Math.Max(liveHp, UltimatePhaseHpDetected.GetValueOrDefault(phase.Key)));

    // Pre-v3 display toggles, only read once to build BarLayout.
    public bool? ShowJob { get; set; }
    public bool? ShowJobIcon { get; set; }
    public bool? ShowRank { get; set; }
    public bool? ShowFinalMarker { get; set; }
    public bool? ShowPaceVsBest { get; set; }

    public bool IsShown(BarElement element) => BarLayout.Any(e => e.Element == element && e.Enabled);

    /// <summary>Upgrades older configurations and repairs the layout. Returns true if something changed.</summary>
    public bool Migrate()
    {
        var changed = false;

        // "Rank in your role" was an element of its own: it is now a mode of Rank. Read before the older steps below,
        // which drop the removed elements from the layouts.
        if (Version < 12)
        {
            RankInRole = MergeRoleRank(BarLayout);
            foreach (var preset in BarPresets)
                preset.RankInRole = MergeRoleRank(preset.Layout);
        }

        if (CompactTransparent is { } transparent)
        {
            CompactOpacity = transparent ? 0f : 1f;
            CompactTransparent = null;
            changed = true;
        }

        if (Version < 3)
        {
            BarLayout = DefaultLayout();
            SetShown(BarElement.JobName, ShowJob ?? true);
            SetShown(BarElement.JobIcon, ShowJobIcon ?? true);
            SetShown(BarElement.Rank, ShowRank ?? true);
            SetShown(BarElement.FinalMarker, ShowFinalMarker ?? true);
            SetShown(BarElement.Pace, ShowPaceVsBest ?? false);
            ShowJob = ShowJobIcon = ShowRank = ShowFinalMarker = ShowPaceVsBest = null;

            // Older versions appended the default checks to the saved ones on every load.
            Thresholds = Thresholds
                .GroupBy(t => (t.TerritoryId, t.EncounterName, t.Label, t.MinPartyDps))
                .Select(g => g.First())
                .ToList();

            Version = 3;
            changed = true;
        }

        if (Version < 4)
        {
            // The default AAC checks pointed at the Abyssos zones (1087/1088) instead of AAC Heavyweight M1/M2 Savage.
            foreach (var t in Thresholds)
            {
                if (t.TerritoryId == 1087 && t.Label == "AAC Heavyweight M1 (Savage)")
                    t.TerritoryId = 1321;
                else if (t.TerritoryId == 1088 && t.Label == "AAC Heavyweight M2 (Savage)")
                    t.TerritoryId = 1323;
            }

            Version = 4;
            changed = true;
        }

        if (Version < 5)
        {
            // "Killed by" was added to the chat summary: turn it on for those who had every value on.
            if (ChatSummaryElements == (SummaryElement.All & ~SummaryElement.KilledBy))
                ChatSummaryElements = SummaryElement.All;
            Version = 5;
            changed = true;
        }

        if (Version < 6)
        {
            // "Killed by" is now wanted everywhere: turn it on for everyone.
            ChatSummaryElements |= SummaryElement.KilledBy;
            Version = 6;
            changed = true;
        }

        if (Version < 7)
        {
            // The end-of-fight marker and the projected kill time were removed from the bar.
            BarLayout.RemoveAll(e => RemovedElements.Contains(e.Element));
            Version = 7;
            changed = true;
        }

        if (Version < 8)
        {
            // Failed mechanics were added to the chat summary: on for everyone.
            ChatSummaryElements |= SummaryElement.Mistakes;
            Version = 8;
            changed = true;
        }

        if (Version < 9)
        {
            // Criterion dungeons were counted as dungeons: they keep showing with them.
            if ((HistoryCategories & ContentCategory.Dungeon) != 0)
                HistoryCategories |= ContentCategory.Criterion;
            Version = 9;
            changed = true;
        }

        if (Version < 10)
        {
            // Job icon, job name and boss HP were removed from the bar, presets included.
            BarLayout.RemoveAll(e => RemovedElements.Contains(e.Element));
            foreach (var preset in BarPresets)
                preset.Layout.RemoveAll(e => RemovedElements.Contains(e.Element));
            Version = 10;
            changed = true;
        }

        if (Version < 11)
        {
            // The FFLogs percentile was removed (bar, presets and chat summary).
            BarLayout.RemoveAll(e => RemovedElements.Contains(e.Element));
            foreach (var preset in BarPresets)
                preset.Layout.RemoveAll(e => RemovedElements.Contains(e.Element));
            ChatSummaryElements &= ~SummaryElement.Percentile;
            Version = 11;
            changed = true;
        }

        if (Version < 12)
        {
            BarLayout.RemoveAll(e => RemovedElements.Contains(e.Element));
            foreach (var preset in BarPresets)
                preset.Layout.RemoveAll(e => RemovedElements.Contains(e.Element));
            Version = 12;
            changed = true;
        }

        // Mitigation plans read before the fix of their columns: the default columns were added in front at each read.
        // Once: from then on the columns are replaced when read.
        if (Version < 13)
        {
            foreach (var plan in MitigationPlans)
                plan.RemoveRepeatedDefaultColumns();
            Version = 13;
            changed = true;
        }

        // Settings from before the glass effect keep their solid look (it is on for new installs only); the Glass theme
        // of a test build (number 6, now Frost) became the Frost colors with the glass effect.
        if (Version < 14)
        {
            GlassEffect = ThemePreset == ThemePreset.Frost;
            Version = 14;
            changed = true;
        }

        if (!Enum.IsDefined(ThemePreset))
        {
            ThemePreset = ThemePreset.Midnight;
            changed = true;
        }

        // Two openers of yours with one id could not be told apart: the second gets one of its own.
        var openerIds = new HashSet<string>();
        foreach (var opener in CustomOpeners)
        {
            if (!openerIds.Add(opener.Id))
            {
                opener.Id = Opener.CustomOpeners.NewId();
                openerIds.Add(opener.Id);
                changed = true;
            }
        }

        // The graph setting became the Hide button of the Graph sections.
        if (!ShowGraph)
        {
            HiddenSections.Add("live.graph");
            HiddenSections.Add("pull.graph");
            ShowGraph = true;
            changed = true;
        }

        // Elements added in later versions show up, hidden, at the end.
        foreach (var element in Enum.GetValues<BarElement>().Except(RemovedElements))
        {
            if (BarLayout.All(e => e.Element != element))
            {
                BarLayout.Add(new BarElementSetting { Element = element, Enabled = false });
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>Bar elements that no longer exist.</summary>
    public static readonly BarElement[] RemovedElements =
        [BarElement.FinalMarker, BarElement.KillTime, BarElement.JobIcon, BarElement.JobName, BarElement.BossHp, BarElement.Percentile, BarElement.RoleGap];

    /// <summary>True when the old "rank in your role" element was shown: Rank then takes its place (and is shown).</summary>
    private static bool MergeRoleRank(List<BarElementSetting> layout)
    {
        if (!layout.Any(e => e.Element == BarElement.RoleGap && e.Enabled))
            return false;

        foreach (var e in layout.Where(e => e.Element == BarElement.Rank))
            e.Enabled = true;
        return true;
    }

    private void SetShown(BarElement element, bool shown)
    {
        foreach (var e in BarLayout.Where(e => e.Element == element))
            e.Enabled = shown;
    }

    private static List<BarElementSetting> DefaultLayout() =>
    [
        new() { Element = BarElement.Rank },
        new() { Element = BarElement.Value },
        new() { Element = BarElement.Pace, Enabled = false },
        new() { Element = BarElement.EnrageTimer, Enabled = false },
        new() { Element = BarElement.Phase, Enabled = false },
        new() { Element = BarElement.PhaseDps, Enabled = false },
        new() { Element = BarElement.Uptime, Enabled = false },
    ];

    /// <summary>
    /// The most specific check for this zone and encounter: an entry naming the encounter wins over a zone-wide one.
    /// Without one, the built-in check of the fight (boss HP and enrage), if known.
    /// </summary>
    /// <param name="bossBaseId">BNpcBase id of the boss being fought, when known: picks between the two built-in fights of a zone.</param>
    public PartyDpsThreshold? FindThreshold(uint territory, string encounterTitle, uint bossBaseId = 0)
    {
        var candidates = Thresholds
            .Where(t => t.TerritoryId == 0 || t.TerritoryId == territory)
            .Where(t => t.EncounterName.Length == 0
                        || encounterTitle.Contains(t.EncounterName, StringComparison.OrdinalIgnoreCase))
            .Where(t => t.TerritoryId != 0 || t.EncounterName.Length > 0);

        return candidates
            .OrderByDescending(t => t.EncounterName.Length > 0)
            .ThenByDescending(t => t.TerritoryId != 0)
            .FirstOrDefault()
            ?? FightDefaults.Threshold(territory, encounterTitle, bossBaseId);
    }

    /// <summary>
    /// Sets the enrage time of the check matching this fight, creating an encounter check if there is none.
    /// Typically fed with the duration of a pull that wiped to the enrage.
    /// </summary>
    /// <param name="fightName">Name of the fight when it is listed in the DPS check tab: its zone-wide check is created.</param>
    public PartyDpsThreshold SetEnrage(uint territory, string encounterTitle, double seconds, string? fightName = null)
    {
        var threshold = FindThreshold(territory, encounterTitle);
        if (threshold is null || threshold.IsBuiltIn)
        {
            // A built-in check becomes the player's own, keeping its boss HP.
            var hp = threshold?.BossHp ?? 0;
            threshold = fightName is not null
                            ? new PartyDpsThreshold { TerritoryId = territory, Label = fightName, BossHp = hp }
                            : new PartyDpsThreshold { TerritoryId = territory, EncounterName = encounterTitle, Label = encounterTitle, BossHp = hp };
            Thresholds.Add(threshold);
        }

        threshold.EnrageSeconds = Math.Round(seconds);
        return threshold;
    }

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
