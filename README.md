<p align="center">
  <img src="DpsInServerBar/icon.png" width="96" alt="Raid Companion icon">
</p>

<h1 align="center">Raid Companion</h1>

<p align="center">
  <b>Advanced Fight Tracker — Let's get gud!</b><br>
  A <a href="https://github.com/goatcorp/Dalamud">Dalamud</a> plugin for FFXIV. Works on its own, nothing else to install.
</p>

---

Meant to be your new high-end content buddy: Raid Companion is a set of tools that follow you along your raiding
journey. Every player looks for different answers, so use the tools you need and leave the others aside. In a nutshell:

- **Advanced DPS meter** — your DPS and rDPS, and your party's, shown the way you like it.
- **Gameplay tracker** — positionals, DoT and GCD uptime, rotation errors, mitigation, and more.
- **Fight recap** — deaths and what caused them, vulnerabilities and damage downs taken, and a
  [**chat summary**](#chat-summary) after each pull.
- **Progression tracker** — how far each pull got, your best pull and what wiped the party most.
- **[Mitigation plans](#mitigation-plans)** — who mitigates what, shown during the fight.
- **[BiS planner and tracker](#bis-gearsets)** — your best in slot sets, per job, and what is still missing.
- **[Opener practice](#opener-practice)** — learn your opener before the pull.

All in one clean, standalone plugin, so you get the info you need on the go, in the same place, inside the game. No more
logging, uploading and waiting for the end of the session to check: the answers are ready the moment it happens,
without alt-tabbing.

> We do not reinvent the wheel, we polish it!

<p align="center">
  <img src="docs/images/live.png" width="720" alt="The Live tab after a pull: your cards, personal section, party table, deaths and failed mechanics"><br>
  <sub>The Live tab after a pull.</sub>
</p>

<br>

## About

> [!IMPORTANT]
> Raid Companion was first developed in another repository, under the name *DPS In Server Bar*. The project has since
> grown well beyond the server bar and taken a new direction, so for a clean naming and a fresh start it moved to this
> brand new repository. The full development history is still available in the original one:
> [FunkyJumbo/DPS-In-Server-Bar](https://github.com/FunkyJumbo/DPS-In-Server-Bar).

<br>

## Installation

1. In game, open `/xlsettings` → **Experimental** → **Custom Plugin Repositories**.
2. Add:
   ```
   https://raw.githubusercontent.com/FunkyJumbo/Raid-Companion/main/pluginmaster.json
   ```
3. Save, then install **Raid Companion** from `/xlplugins`.

**Languages:** English, French and German (Settings > Display > Language; *Auto* follows Dalamud's language). And Al Bhed, for the brave.
Game data (actions, bosses, debuffs) stays in your game client's language.

**Commands:** `/raidcompanion` (or `/rcomp`) opens the main window; see [Commands](#commands) for the full list.

<br>

> [!TIP]
> **That's all you need.** Type `/raidcompanion` in game and go pull something: the plugin is made to be picked up
> without reading a manual. The rest of this page explains each feature in more detail, for when you want to dig in,
> or to check the [known limitations](#known-limitations).

<p align="center">
  <i>Raid Companion is still new and will keep growing, one update at a time. We hope you find it useful, and good luck
  with your clears!</i>
</p>

<br>
<br>

## Main window

`/raidcompanion` opens the main window, with three tabs:

- **[Live](#live)** — the fight in progress or just ended: DPS meter, your gameplay, the party, deaths and failed
  mechanics. Its buttons also open the [mitigation plans](#mitigation-plans) and the [BiS gearsets](#bis-gearsets).
- **[History](#history)** — every pull saved, to look back at it in detail.
- **[Progression](#progression)** — your prog on a fight: best pull, what wiped the party most, how far each pull got.

The camera in its title bar takes a [screenshot](#screenshots) of the view shown. Around it: the
[chat summary](#chat-summary) after each pull, the [opener practice](#opener-practice), the [commands](#commands) and
the [settings](#settings).

The first time, a **welcome window** goes through what the plugin does (`/raidcompanion welcome` shows it again).

<details>
<summary><b>Animations</b></summary>

The plugin is animated: the welcome window's points light up under the mouse and on its last page the motes gather into
the plugin's name, windows fade in and their sections appear one after the other, a light
follows the mouse on the buttons and a ripple leaves the point clicked, the selected tab glides, the cards' figures
roll, a new theme sweeps across the windows, tooltips unroll, a check is traced in its box, a slider leaves a trail, a
text field's underline spreads when you click in it, a refused entry shakes in red, a search makes the rows left out
slide away, a scrollbar lights up while you scroll, small messages slide in at the bottom right of the screen
("Copied", a new best pull), and faint particles after the theme float behind the windows (snow for Frost, embers for
Crimson, fireflies for Emerald...), behind the tables, graphs and lists, with fine rain or snow when it rains or snows
where you are; in Live and the compact meter, the damage bars glide to their values, a light passes on your own bar, which flashes
and throws sparks when you pass another player, a player who dies shakes with a red ring and their bar
goes grey and breaks until they are raised (a light then rises up their row as it gets its color back). The compact
meter's frame breathes in combat, its rows unfold when a pull starts, and at the end it freezes like glass while the
pull's summary slides up. In Live, a ring spreads from the timer when a pull
starts, a banner crosses the phase of an
ultimate when it changes (its start dropping as a mark on the graph), and a ring fills to your GCD uptime. In
History, an ultimate's pull fills its phases up to the one reached (in Progression, the best of the pulls chosen), your
best pull on each fight has a twinkling star; a wall of tiles lays out every pull of the fight one after the other (red the wipes, brighter the further they got,
green the kills), the progression curve traces itself, then a twinkling star marks the furthest pull, a ring leaving it now and then. In a mitigation plan
following a pull, a cast where your mitigation was missed cracks, a pull with the plan held sends a green wave down it, and a row moved in the editor lights up in
its new place; the opener practice makes the next action breathe, shakes the expected one with a red cross on a wrong
press, chains the actions done, and an opener done without a mistake sends a light around its window, which flashes
(and fades out when it closes by itself); a BiS set shows a gauge of its progress, a piece obtained drops into its
row, and the row under the mouse lifts.
The animations, the theme's ambience and the game's weather can each be turned off in Settings > Appearance.

</details>

### Live

See Live as a very detailed DPS meter. You can keep it open during the fight, but it takes room on screen: it is
just as handy to check it between pulls. Most of the information is here, and starting a new fight resets the page
(it is the screenshot at the top of this page).

During the fight, two minimalist displays keep your UI clean:

- **Compact meter** — your typical DPS meter, damage info only, in a small pop-up (`/raidcompanion compact`, or *Compact view*).
- **DPS in server bar** — the feature this plugin started with: many more values in the game's server info bar, for
  a fully integrated UI.

<p align="center">
  <img src="docs/images/bar.png" alt="The server info bar showing 12,468 rDPS, GCD 82.6% and the fight time, above the compact meter with the party's DPS"><br>
  <sub>The server bar (rDPS, GCD uptime, fight time) and the compact meter, during a fight.</sub>
</p>

<details>
<summary><b>What's in Live</b></summary>

- **Cards** — your DPS and rDPS with your rank, the party DPS with its gap to the enrage (when the fight has one),
  the boss HP with how long before (or after) the enrage the boss would die at this pace, and your pace against your
  best pull. Each card can be hidden, and a GCD uptime card added (Settings > Display). Then a DPS graph (rolling and
  average, personal or party, compared with your best kill), or the **Uptime** graph showing exactly when you lost GCD
  uptime. Zoom in with the mouse wheel, drag to move along the fight, double click to see it whole again.
- **Personal** — your own play, only what your job has: **GCD uptime**, **gauge overcap** (job gauge lost because it
  was too full when an action filled it), **positionals** (melee jobs, read from the bonus the game gave each hit;
  each positional action with how many landed, green until the first miss), **rotation errors** (wrong combo step, combo
  restarted, combo timer ran out, and job errors: Paladin and Warrior buffs that ran out unused, Warrior actions used without Surging Tempest, Dark Knight Delirium combo broken, Gunbreaker Gnashing Fang or Reign of Beasts combo broken or continuation lost, unbroken The Blackest Night, Paladin Royal Authority replacing an unfinished Atonement combo, Holy Spirit or Holy Circle spending a Requiescat charge from level 80, Warrior Infuriate over Nascent Chaos; Ninja buffs run out (Higi, Ten Chi Jin, Bunshin, Kassatsu, Shadow Walker, Meisui, Raiju Ready...), Rabbit Medium, Hyoton, a weak ninjutsu under Kassatsu, Aeolian Edge with no Kazematoi; Reaper hits without Death's Design, Soul Reaver or Executioner lost or overwritten, the Gibbet / Gallows not enhanced used or their enhancement run out, Arcane Circle without Immortal Sacrifice, Communio too early or missed; Monk Rumination and Perfect Balance run out, weaponskill of the wrong form, a GCD without damage under Perfect Balance or Riddle of Fire, Formless Fist overwritten, a Nadi opened twice, Celestial Revolution; Dragoon Draconian Fire lost, ready buffs run out, Life of the Dragon without Stardiver, Life Surge on a weak weaponskill or run out; Samurai, Viper, Dancer, Machinist, Bard, Black Mage, Summoner, Red Mage and Pictomancer procs and buffs run out or lost (Meikyo Shisui, the venoms, the Dancer procs, Reassembled, Hawk's Eye, Thunderhead, Verfire Ready, Hyperphantasia...) and their misuses (Meikyo Shisui on a combo starter, Devilment outside Technical Finish, Reassemble on a weak weaponskill, Verthunder with Verfire Ready up, a short spell under Dualcast, a portrait lost...); healer procs run out (Sacred Sight, Divine Grace, Impact Imminent, Zoe, Divining), Rhizomata with full Addersgall, Stellar Detonation too early, a card lost to a new draw; Swiftcast run out (casters and healers); True North with no positional, Second Wind at full HP), **DoT uptime**, **overheal** (healers) and **tank swaps** (tanks: who had the
  boss, and why the swap happened).
- **Party** — every player's DPS, rDPS, damage %, crit, direct hit, crit direct hit and deaths, sortable by DPS or rDPS. Hover an rDPS
  value to see what the player gave to / received from buffs. Under the table, the share of the DPS and rDPS of each role
  (tanks, healers, DPS, and the Limit Break).
- **Deaths** — every death of the party with its cause (the hit that took the last HP, a debuff running out, a fall
  from the arena); hover a death for the last hits taken before it, the vulnerabilities on the player and the mitigation up (on the party, and on the player).
- **Failed mechanics** — each penalty debuff an enemy action put on a party member (Vulnerability Up, Damage Down,
  Down for the Count), per player, with when and from which attack. Tankbuster vulnerabilities on tanks can be
  ignored (Settings > Pulls history; still a work in progress).

</details>

<details>
<summary><b>The server bar entry</b></summary>

A single compact entry, for example `#1 (+8%) 21,234 rDPS ~92`. Every piece is optional
and can be **reordered**, with the separator of your choice between them (space, `|`, `/`, `-` or custom):

<p align="center">
  <img src="docs/images/settings-bar.png" width="480" alt="The DPS in server bar settings: presets, metric and number format, the bar elements to tick and reorder, separator, behavior and colors"><br>
  <sub>Settings > DPS in server bar: presets, value, elements and their order, behavior and colors.</sub>
</p>

| Element | Example | What it shows |
|---|---|---|
| Rank | `#2` or `#1 (+8%)` | Your rank in the party; click the example in the settings to show instead your rank among tanks, healers or DPS only, with the gap to #1 (or to #2 when you are first) |
| Value | `21,234 DPS` | Personal DPS, party DPS (pDPS) or rDPS |
| Pace | `Best +4%` | Damage so far vs. your best **kill** of this fight, at the same second |
| Enrage timer | `Enrage 3:12` | Time left before the enrage entered for this fight — red for the last 30 seconds |
| Ultimate phase | `P1` | Current phase in a supported ultimate |
| Ultimate phase boss DPS | `Boss 145,000 (+3.6%)` | DPS on the current phase's bosses only, and its gap to the DPS needed for the phase enrage |
| GCD uptime | `GCD 98.7%` | Share of the time an enemy was targetable during which your GCD was rolling — per phase in an ultimate |
| DoT uptime | `DoT 97.1%` | Jobs with a damage over time only: share of the time each of your DoTs was on the boss while it could be attacked |
| Fight duration | `3:42` | Time since the pull |

- **Left click** cycles DPS → pDPS → rDPS. **Right click** opens the main window.
- **Presets**: save several setups (value, format, elements and order), rename them, and switch with
  `/raidcompanion preset 2`, handy in a macro.
- Once the fight is over, every element keeps its last value until the next fight.
- **Hover** for a summary: encounter, rDPS, rank in your role, crit/DH/crit DH rates, party DPS check, boss HP, projected kill, time to enrage, GCD uptime (per phase in an ultimate), DoT uptime, best kill.
- Colors: with a DPS check for the fight, only the pDPS value turns green/red, with its gap to the required DPS
  (`182,345 pDPS (+3.2%)`); everything turns grey once the fight is over.

</details>

<details>
<summary><b>The compact meter</b></summary>

A small rounded pop-up without a title bar: only the party meter (DPS or rDPS, share, deaths, ranked by the chosen
metric), sized to its content. Drag it by its background; click the metric header to switch DPS / rDPS; right click
for the menu (background opacity, main window, history, settings, close). Its columns (%, crit, direct hit, crit direct hit, deaths),
header and background opacity are set in Settings > Display.

<p align="center">
  <img src="docs/images/compact-full.png" height="150" alt="The compact meter with its header and every column: DPS, %, crit, direct hit and deaths">
  &nbsp;&nbsp;
  <img src="docs/images/compact-minimal.png" height="150" alt="The compact meter with no header and only the rDPS column"><br>
  <sub>Every column with the header, or just the bare minimum.</sub>
</p>

</details>

### History

<p align="center">
  <img src="docs/images/history.webp" width="560" alt="The History tab: the pull list of an instance, then the selected pull in detail"><br>
  <sub>A pull opened in History: personal section, party, deaths, mitigation, failed mechanics, timeline and casts &amp; debuffs.</sub>
</p>

History stores your fights in a personal database on your computer. Check them whenever you like: each pull holds
even more than Live, such as the detailed uptime, the mitigation used, a timeline of the fight, and more, and you
can compare your damage stats between two pulls. In the settings you choose the kinds of content kept in the history
(ultimates, savage, extremes, criterion, raids, trials, dungeons, other) and how many pulls are kept (up to 5000).

<details>
<summary><b>What's in History</b></summary>

- **Pull list** — result (Kill / Wipe), boss HP left (of the phase reached in an ultimate), duration, job, DPS, rDPS, pDPS and rank. Filter by kind of content (one at a
  time, or All: ultimate, savage, extreme, criterion, raids, trials, dungeons, other) and by instance. The list of instances
  follows the same order, the latest released first in each kind; type in it to search a fight, and its filter button
  chooses the expansions shown. With an ultimate picked, a chip per phase shows the pulls that ended in it. Each filter gives its number of pulls in parentheses. Drag the grip under the list to make it taller
  (double-click to reset). Tick **vs** on another pull to **compare** it with the selected one.
- **Cards** — your DPS and rDPS, the party DPS, the duration and the boss HP left (or Kill), each with its gap to the
  compared pull when one is ticked. In an ultimate, the duration is the time in the phase reached (also in the pull
  list), the whole pull below it.
- **Personal** — the same lines as Live, each foldable for its detail: GCD uptime (uptime per ultimate phase, GCD
  analysis splitting the lost time into clipping, no GCD and dead, clipping timeline with the oGCD behind each
  clip, and a table of the clips: the GCD before, the oGCDs woven, the GCD that came late and the time between the
  two), gauge overcap (the actions that overcapped each gauge), positionals and rotation errors (each miss with its time),
  DoT uptime (each time a DoT stayed off the boss), overheal (per heal action and HoT), tank swaps and your mitigation.
  Every section of Live and History folds with a click on the **dash** before its title (a **plus** shows it again; the graph included).
  History also shows your **rotation**: a timeline of your GCDs and oGCDs (and potions) in the pull, the 30 s before it included
  (shaded), scrolled with the wheel and zoomed with Ctrl + wheel; hover an icon for its action, time and target (who or what it landed on, and how many more). Under it, an **Additional report** lists the resources
  left unused when the pull ended (gauge, charges of the actions you used, procs still up, cooldowns of 20 s or more ready).
  History also shows the **DPS lost to Damage Down and to Weakness / Brink of Death** after a raise (*experimental*, estimated from
  your damage while each debuff was on, with each one listed).
- **Mitigation** — for each party member, every mitigation and defensive buff used, with the time of each use
  (GCD shields left out).
- **Timeline** — along the pull, one lane each for what you tick: deaths, tank swaps, failed mechanics and mitigation
  (one lane per player, by the icon of each action). Hover a mark for its detail. **Zoom** with Ctrl + wheel or the
  buttons under it; zoomed in, the wheel or a drag moves along the pull. In an ultimate, a line marks where each phase
  starts, with its name at the bottom (fainter for a transition). The full screen button under it opens it as wide as
  the screen, in a window as tall as its lanes, with bigger icons (Esc closes it).
- **Casts & debuffs** — next to the timeline, a table of every cast started by the enemies and every debuff put on a
  party member: when it was applied, on whom, by whom, when it ran out and how long it lasted. The enemies' attacks with
  no cast bar that hurt the party (an instant raidwide, adds fed to the boss...) are in it too, marked *instant*;
  auto-attacks are left out. Filter casts or debuffs, or search an action, a debuff or a player.
- Also the uptime graph, the party deaths with their cause and the failed mechanics, as in Live.

</details>

### Progression

<p align="center">
  <img src="docs/images/progression.png" width="720" alt="The Progression tab for Another Mount Rokkon (Shishio): best pull, what wiped the party and the progression graph"><br>
  <sub>Following a prog: best pull, what wiped the party most, and how far each pull got.</sub>
</p>

The Progression tab follows your progression on a fight: how far you went, how you performed on a given prog session
or overall, and how you improve over time. Save a party as a **group** under a name to see only the pulls made with
your static, and tick the **pulls** that matter to leave the others out. In an ultimate, a chip per phase keeps the pulls that ended in it, as in History.

<details>
<summary><b>What's in Progression</b></summary>

- For extremes, savage raids, criterion and ultimates. Pick an instance to see how far each pull got: boss HP taken, or
  phase and HP in an ultimate.
- **Cards** — number of pulls and kills, best pull, best of the last 10, time in the fight and in the instance, and the
  furthest mechanic seen ("Kill" once cleared, else the last enemy cast of the furthest wipe).
- **Wiped by** — the main cause of death at the end of each wipe, the most frequent first. In an ultimate, the wipes per phase.
- **Pull after pull** — the graph per pull or per time spent in the instance, with the best so far (one band per phase
  in an ultimate). Click a pull on the graph to open it in History.
- **Groups** — found from the players of each pull and searchable by name or player; **Save group** gives one a name
  (renamed or forgotten later), and saved groups come first. Untick pulls in **Pulls** to leave some out (a night with
  another group, a test pull). They are grouped by entry into the duty, whose box ticks or unticks all its pulls at
  once (e.g. only the two runs of tonight); Shift+click ticks or unticks a whole range.

</details>

### Screenshots

Click the camera in the main window's title bar: the view shown (Live, History or Progression) is saved whole as a PNG in
`Pictures\Raid Companion`, even when the window is smaller than its content or taller than your screen (it is then
captured in slices put back together). Pair it with **Hide player names** (Settings > Display) to share it without
real names: every player gets a made-up name, always the same one.

The other windows too: the same camera in the title bar of the settings (the whole page), the opener practice
and the opener editor, or **Screenshot** in the right click menu of the compact DPS meter and of the compact opener practice.

<br>

## Chat summary

The plugin can also tell you what happened right in the chat, without opening any window. Each kind of line is turned
on or off in Settings > Chat summary, and **Preview in chat** shows what they look like.

<p align="center">
  <img src="docs/images/chat.png" width="760" alt="Chat summaries in game: a pull recap with DPS, rDPS, GCD, pDPS, deaths and what killed you, then two ultimate phase summaries"><br>
  <sub>A pull summary, then the summaries of two ultimate phases (from <b>Preview in chat</b>).</sub>
</p>

**After each pull** — one line with the values you pick (job, DPS, rDPS, GCD uptime, pDPS, deaths, what
killed you, failed mechanics):

```
[Recap] Brute Bomber (4:32) Kill | DRK | DPS 21,234 #2/8 NEW BEST (+2.1%) | rDPS 20,511 #3/8 (best -1.2%) | GCD 98.7% (best -0.4 pts) | pDPS 182,345 (check OK) | Deaths 1 | Killed by Auto-attack (Brute Bomber, 45,210) | Mechanics: Vulnerability Up x2 (party 3) [Details]
```

**Each party death, as it happens** — who died, when, and from what, optionally with the **overkill** (the damage
beyond the HP the player had). The lines stop once the party wipes, rather than one line per player killed by the wipe:

```
[Death] 7:35 Name (DNC): Memento Mori (Necron, 3,948,501) overkill 1,204,377
```

**At the end of each ultimate phase** — the phase time, the DPS on its bosses against the DPS needed for its enrage, the
margin to the enrage (or the HP left on a wipe), your GCD uptime in the phase and what killed you. In a supported
ultimate these lines replace the pull summary.

<details>
<summary><b>More about the chat summary</b></summary>

- **[Details]** opens the main window on this pull in History (only for pulls kept in the history).
- **Comparisons** — DPS, rDPS, GCD uptime and pDPS can each be compared with your best kill of the fight: `NEW BEST`
  with the gain, or the gap to your best. Only kills are compared: a wipe or a prog pull says nothing about your DPS.
- **pDPS** shows `(check OK)` or the DPS that was needed when the fight has a [DPS check](#dps-checks).
- **Killed by** is the last hit you took before dying, auto-attacks included, with the enemy and the damage. Only a hit
  that could take the HP you had counts; without one it guesses: `falling off the arena`, a debuff that ran out
  (`Doom (debuff)`) or `instant death (arena edge?)`.
- **Mechanics** lists the penalty debuffs you took (Vulnerability Up, Damage Down…), then the party's total.
- The pull summary can be turned off in dungeons only.

</details>

<br>

## Mitigation plans

Who uses which mitigation on each cast of a fight, as raid groups keep it in a spreadsheet: one row per cast, one
column per role (MT, OT, H1, H2, M1, M2, R1, R2, or jobs), the skills of each cell shown by their icon (up to three
side by side, centered). Open it with **Mitigation plans** in Live: the list of the plans of every fight, by name, with a
search (a fight searched shows all its plans). **Show** opens a plan in a compact pop-up, like the compact meter (read only, no title bar,
dragged by its background, sized to the plan; at the right of its tabs, buttons for your position only or the whole group,
edit and close; right click for your column, **your position only** (its column and
the casts where it has something), the check of your mitigations, its background, share and edit), **Edit** opens it in the editor, the **copy** button duplicates it (named "... (1)").

- **New plan** (**+**): pick any ultimate, savage, extreme or criterion fight of the game, pulled or not, with a search,
  a filter by kind and by expansion. The number of your pulls of a fight shows next to it. Without a pull nor a built-in
  timeline, its rows are added by hand until you pull it.
- **Make one from a pull**: in History, **New mitigation plan** next to the timeline of a pull. The casts of the pull
  are listed on the right (the instant attacks too): click one to add it as a row, at its time. In an ultimate, a line with
  the phase's name marks where each phase starts (pulls made since 1.0.12.0).
- **Before your first pull**: most ultimate, savage, extreme and criterion fights have a built-in timeline, their casts
  listed the same way, from [cactbot](https://github.com/OverlayPlugin/cactbot) (Apache License 2.0). It is a starting
  point: some attacks may be missing, and the times are approximate where the pace of the group moves the phases. An
  attack that can be one of several shows all their names. A pull of yours can be picked instead. A plan made before
  (with rows already linked) keeps going by your pulls.
- **Pick the skills**: click a cell to see the skills of its column's role (role actions, then each job: tank skills
  for MT and OT, healer skills for H1 and H2, every DPS skill for the DPS spots, as a ranged may stand in a melee spot),
  and tick as many as needed. Skills are offered as at the fight's level (Sentinel rather than Guardian in a level 80
  fight; the ones not learned yet are left out). A cell can also hold a note, shown on hover of the "?" next to its skills.
- **Jobs of your group**: click the name of a column to choose the job played there: its icon shows next to the name,
  and the cells of the column show and offer its skills only (the others stay in the plan, for other groups); your mitigations are checked on them only, or on the skills of the job you play when no job is chosen. This choice stays with you: a shared plan carries no job, each
  group picks its own.
- **Pre-pull**: **Add a pre-pull row** gives a row for the skills used before the pull, with when they are used (8 s
  before the pull...), set left of the cells. One row per time: an imported pre-pull ("Kera -8s", "Benison -5s") is
  split by time.
- **Import one from a spreadsheet**: select the cells of the plan (the header row naming the roles, the casts and what
  each role uses), copy them, then click the paste button and pick the fight. The skills named in the cells become
  icons, short names included (Soil, Kera, CU, TBN...); what is not a skill stays as a note. Lines like
  `P1: Living Liquid` start a part of the fight; a line of text alone is kept as a note of the cast above it. Rows named
  like a cast of the fight are linked to it right away.
- **Share**: one player makes the plan and copies its code (share button); the others copy the code and click the
  paste button.
- **Edit**: the pen opens the editor: name, **composition** (the positions of the group by role, any roles: two tanks and six DPS, three healers...; click one to change its role or name), **tabs** (one per phase...; right click a tab to rename or remove it), **separators** (a line across the plan, with a word if you like), the note and cast of each row, the part titles (the gold lines, renamed or removed), rows moved or removed (each attack of the pull once), and the **timeline cast** of
  each row (which cast, and which use of it in the pull).
- **During a pull** of the plan's fight, the plan follows the casts as the enemies start them: the cast in progress is
  lit in green, the next one in gold, and the table scrolls to it. Only the rows linked to a cast of the timeline can be
  followed.
- **Your mitigations**: choose **My column** (your role in the plan) and tick **Check my mitigations** (one plan per
  fight). In that fight, **Personal** (Live, then the pull in History) shows each skill of your column not used in
  time: between 15 s before its cast landed and 1 s after; in the pre-pull, around its time. The History timeline can show them too
  (**Plan misses**, one icon per skill missed, at the time its cast landed).
- Plans are kept per fight (several per fight), in the plugin's settings.

<br>

## BiS gearsets

Your best in slot sets, per job. Open it with **BiS gearset** in Live (or `/raidcompanion bis`); it opens on the job
you play.

- **Sets**: pick the job, then a set among its sets (several per job: a savage tier, an ultimate...). Looking at a set
  does not track it: the **target** button at its right tracks the set shown (marked "tracked" in the list), the one
  lit in the game's windows. **+** makes one, the copy button duplicates it, the bin deletes it (hold Ctrl), a right
  click on the list renames it.
- **Share and import**: the **share** button copies a code of the set shown to your clipboard; whoever pastes it and
  clicks **Import** gets the set (read in the plugin, no internet). **Import** also reads a link of
  [xivgear.app](https://xivgear.app) (a set, a whole sheet, or one of its best in slot lists) or
  [etro.gg](https://etro.gg): every set of the link is added.
- **Tracker**: each piece of the set with its item level, whether you have it (equipped, armoury chest, inventory or
  saddlebag) or it is missing, and its materia, lit once melded in the right slot of your copy; the pieces owned, the
  materia melded and the average item level above it, the food and the notes below it.
- **Stats**: the set's main and secondary stats at level 100 (critical hit, determination, direct hit, speed, tenacity,
  piety), from the gear, the materia and the food, what the meld caps cut, and what each one gives (critical hit rate
  and damage, direct hit rate, determination's bonus, GCD, tenacity's bonus, MP regained).
- **Item tooltips**: hover an item (in the set, the editor or the search list) for its item level, weapon damage, stats
  and materia slots, and for a piece of the set what each materia adds; a materia shows its stat, a meal its bonuses.
- **Edit**: the name, the highest item level of the lists (0: no limit), for each slot the item (a list of what the job
  can wear there, searchable), its materia (up to five for an item that can be overmelded) and a note, the food and a
  note for the whole set. Right click an item or materia to clear it.
- **Relics**: a relic whose secondary stats you choose gets them in the editor (imported from xivgear too). The tracker
  counts it once your relic has them: they are worked out from your character's stats (the relic equipped, on the
  job, at level 100, outside a duty), and the last check is kept.
- **Light up in game windows**: the set tracked for the job you play lit in the game's own windows: its pieces, its
  food and the materia still to meld, in green in your inventory, armoury chest, saddlebag and retainer (the slot's
  real item is read, so a look-alike stays unlit); in shops and the loot window, in gold what you still lack.
  In the materia melding window, the pieces with materia still to meld, and for the piece selected the materia it
  still needs.
- **Sets in item tooltips**: the game's item tooltip names, under the item's name, the sets holding it (every job), with
  how many of it when more than one (materia).

<br>

## Opener practice

<p align="center">
  <img src="docs/images/opener.png" width="820" alt="The opener practice window with the Black Mage standard 5+7 opener: Start, Reset, countdown, pre-pull, tincture, /countdown and auto close options, the opener track with GCDs and oGCDs, the next action, the ready check and The Balance's notes"><br>
  <sub>The Black Mage standard opener, ready to start, with The Balance's notes.</sub>
</p>

Imported from [The Balance](https://www.thebalanceffxiv.com/): practice any opener of any job. Start the timer (or an
in-game `/countdown`, or just your first action), then play: the window follows the opener as you press your keys and
tells whether each action was the right one. A **compact** mode and an **auto close** option let it fade out by itself
when you use it during a fight. The Balance's notes are there too if you need them. `/raidcompanion opener`, or *Opener
practice* in the Live tab.

<p align="center">
  <img src="docs/images/opener-compact.png" width="820" alt="The opener practice in compact mode: only the opener track, with Start, Full view, the size, Pre-pull, Tincture, the countdown, Auto close, the background opacity and Close"><br>
  <sub><b>Compact mode</b>: only the opener track, to keep it on screen during a fight.</sub>
</p>

<details>
<summary><b>More about the opener practice</b></summary>

Every job has The Balance's level 100 openers (several for some jobs, e.g. 6 for Monk, 3 for Bard and Red Mage).
GCDs are the big boxes on the track, oGCDs the small ones above; the oGCDs of a weave window can come in any order.
A wrong action flashes the expected box in red, a GCD used before its oGCDs marks them missed. Each GCD shows the time
it was used, and the run ends with the total time, mistakes and missed actions. The pre-pull actions and the tincture
can each be left out. **Auto close** closes the window 3 s after the opener is done, or a chosen time (40 s by default)
after its first action. After a wipe the opener starts over, and **Auto reopen** opens the window again (when it was
open during the pull), ready for the next pull of a prog. Stretch the window sideways to fit a long opener on fewer rows. **Compact** switches to a small
pop-up with only the icons, Start / Reset, **Full view**, the size, **Pre-pull**, **Tincture**, the **countdown** (5 to 16 s, /countdown on or off),
**Auto close**, **Auto reopen**, the background opacity (the border fades with it) and **Close**; right click it for the countdown length and the auto close delay.
Before the pull, a line tells whether you are ready (out of combat, full MP, the opener's cooldowns and tincture back
up) or what is still on cooldown. **Start** launches the in-game `/countdown` (option, 5 to 16 s), or a countdown in the window
when in combat, where the game refuses it.

</details>

### Opener editor

<p align="center">
  <img src="docs/images/opener-editor.png" width="560" alt="The opener editor on Pictomancer: the built-in openers and yours on the left, the steps of your opener with their kind and pre-pull time, the job's actions to add, and the notes"><br>
  <sub>A Pictomancer opener of your own: its steps, the job's actions to add and the notes.</sub>
</p>

Make your own openers, or change a copy of a built-in one, with the pencil next to the opener list (or
`/raidcompanion opener edit`). Add the job's actions from a searchable list (GCD or oGCD is read from the game), the
tincture, reorder the steps, set the pre-pull ones with their time before the pull, and write your notes. Or press
**Record** and play the opener on a striking dummy: each action you use is added, with the time before the pull for
the pre-pull ones. Your openers show up in the opener practice next to the built-in ones.

**Share** an opener with **Copy share code**: the code holds the whole opener, paste it in a chat or a Discord message.
The other player pastes it in their editor and presses **Import**.

<br>

## Commands

| Command | Action |
|---|---|
| `/raidcompanion` | Open / close the main window |
| `/raidcompanion config` | Settings |
| `/raidcompanion history` | Main window on the History tab |
| `/raidcompanion compact` | Open / close the compact meter |
| `/raidcompanion toggle` | Cycle the server bar value: DPS → pDPS → rDPS |
| `/raidcompanion preset <n\|name\|next>` | Switch the server bar to a saved preset: by number, by name, or the next one |
| `/raidcompanion opener` | Open / close the opener practice (in the view used last) |
| `/raidcompanion opener compact` | Open / close the opener practice in its compact view |
| `/raidcompanion opener full` | Open / close the opener practice in its full window |
| `/raidcompanion opener edit` | Open the opener editor: make, change and share your openers |
| `/raidcompanion bis` | Open / close the BiS gearsets |
| `/raidcompanion welcome` | Show the welcome window again |

`/rcomp` is a shorter alias (e.g. `/rcomp preset 2`, handy in a macro). The old `/dpsbar` still works, so existing
macros keep working.

<br>

## Settings

`/raidcompanion config`, or the cog in the main window.

<details>
<summary><b>What's in each tab</b></summary>

| Tab | Contents |
|---|---|
| **Display** | **Language** (English, French, German or Al Bhed; Auto follows Dalamud's language), compact meter (columns, header, background opacity), the rolling window of the DPS graphs, the **lines of Personal**, **cards shown** in Live and History (GCD uptime card off by default), Limit Break in party DPS, **hide player names** (made-up names in every window, for screenshots) |
| **DPS in server bar** | Presets (renamable, switchable with `/raidcompanion preset N`), metric, number format (`12345` / `12,345` / `12.3k`), bar elements and their order, separator, **bar preview** (placeholder values for 10 s), auto-hide, colors |
| **Chat summary** | Pull summary on/off, in dungeons, at the end of each ultimate phase, each party death as it happens (optionally with the overkill), values shown, comparison with your best kill, **preview in chat** |
| **Appearance** | Theme presets (Midnight, Crimson, Emerald, Aether, Slate, Frost), saved custom themes (renamable), themes shared with a code, background opacity, **glass effect** on any theme (frosted see-through windows with the game blurred behind them, blur strength and darkening adjustable, a dark outline around the grey text so it stays readable; Midnight with the glass effect for a new install), **animations** on or off, the theme's ambience and the game's weather, faint moving backgrounds behind some views (a glow in a corner in Live, a corridor of grids in Progression, a hive in Mitigation plans, BiS gearsets, the opener editor and practice, a grid of hexagons fading from the right side in Settings), the welcome window again, custom colors, preview |
| **Pulls history** | Record only in duties, **kinds of content recorded** (ultimates, savage, extremes, criterion, raids, trials, dungeons, other), minimum pull length, history size, tankbuster vulnerabilities ignored |
| **DPS check** (WIP) | Boss HP, enrage time and minimum party DPS per fight; ultimate phases with each phase's HP, enrage and required DPS; other zones / encounters |

</details>

<br>

## Data and privacy

> [!IMPORTANT]
> **Nothing about you is collected, and nothing leaves your computer.** No telemetry, no account, no analytics, no
> upload: the author never receives any data, and neither does anyone else. Everything the plugin records stays on your
> own PC, and you can delete it at any time.

The details:

**What the plugin reads.** While you fight, the plugin reads the combat from the game on your computer: damage, healing, buffs,
deaths, debuffs and mitigation of you and your party members, with their names and jobs. Nothing else, and only
during combat.

**Where it goes.** Nowhere but your computer.

- Recorded pulls are saved in the `pulls` folder (one file per pull), in the plugin's configuration folder
  (`%AppData%\XIVLauncher\pluginConfigs\DpsInServerBar\`). They include your party members' names. Choose what is
  recorded in Settings > Pulls history; delete a pull with its bin icon (hold Ctrl), or everything with **Clear all** (hold Ctrl).
- Screenshots go to `Pictures\Raid Companion`, only when you ask for one.
- Settings are kept in the plugin's configuration file, like any other Dalamud plugin setting.

**Network.** None, except when you import a gear set: the plugin then downloads that set from the site of the link
(xivgear.app or etro.gg). Nothing about you is sent, and nothing else ever goes online.


<br>

## DPS checks and ultimates

### DPS checks

Is the party's damage enough to clear? The **DPS check** settings tab lists every **ultimate, savage raid and extreme
trial** from the game data, most recent first (a search box finds a fight quickly). For each fight, enter the **boss HP**
(one click reads it from the game) and the **enrage time**: the minimum party DPS is `HP / enrage`. You can also enter
a minimum by hand, or add any other zone or encounter under **Other / custom**.

The Stormblood to Dawntrail **extremes and savage raids come filled in**, shown greyed as "built-in" until you enter
your own values: the boss HP from recent FFLogs logs, the enrage as measured when it hits (a community spreadsheet; for
the few fights it has no measure for, the wipes that ended together at the enrage on FFLogs). Some enrages are unknown,
and a fight with several bosses only counts one of them.

The check then shows up everywhere: the party DPS card and its gap in Live, the pDPS color in the server bar, the
**Enrage timer** element, and `(check OK)` in the chat summary. Still a work in progress: some values may be missing
or wrong for now.

### Ultimates

In an ultimate the fight never stops between phases and several bosses are often up at once, so each supported phase
is tracked on its own:

- its timer starts when its boss becomes targetable, and it ends when its bosses die (the transition then starts) or
  as soon as the next boss phase starts;
- only its own bosses count for the DPS check (adds are ignored), with the **Ultimate phase boss DPS** server bar element
  against the DPS needed for the phase's enrage;
- the Enrage timer, GCD uptime, History (duration, boss HP left) and Progression (wipes per phase) follow the phases;
- a chat summary is printed at the end of each phase.

Enter each phase's enrage time once, or take it from your last wipe in one click (some phases come with their enrage
built in, shown greyed until you enter your own). The combined HP of each phase's bosses is read in game the first
time the phase is reached and shown in the DPS check tab with the required DPS (it can be overridden by hand).

Supported so far: **The Epic of Alexander — P1 (Living Liquid), Limit Cut (transition), P2 (Brute Justice & Cruise
Chaser), P3 (Alexander Prime) and P4 (Perfect Alexander)**; **The Unending Coil of Bahamut —
P1 (Twintania), P2 (Nael deus Darnus), P3 (Bahamut Prime), P4 (Twintania & Nael deus Darnus) and P5 (Golden Bahamut)**,
with a transition between them; **The Weapon's Refrain — P1 (Garuda), P2 (Ifrit), P3 (Titan), Intermission (Lahabrea)
and P4 (The Ultima Weapon)**; **Dragonsong's Reprise — P1 (Ser Adelphel & Ser Grinnaux), P2 (King Thordan), P3
(Nidhogg), P4 (the Eyes), Intermission (Spear of the Fury), P5 (King Thordan II), P6 (Nidhogg & Hraesvelgr) and P7
(Dragon-king Thordan)**; **The Omega Protocol — P1 (Omega), P2 (Omega-M & Omega-F), P3 (Final Omega), P4 (Blue Screen),
P5 (Run: Dynamis) and P6 (Alpha Omega)**; **Futures Rewritten — P1 (Fatebreaker), P2 (Usurper of Frost), Intermission
(Ice Veil, down to 50%), P3 (Oracle of Darkness), P4 (Usurper of Frost & Oracle of Darkness) and P5 (Pandora)**;
**Dancing Mad — P1 (Kefka, pushed at 15%), P2 (God Kefka), P3 (Chaos & Exdeath), P4 (Kefka, pushed at 20%) and P5
(Kefka)**. A boss pushed before it dies only counts the HP above its threshold for the check. Most phases have no
enrage built in yet: enter them, or take them from your last wipe.

<br>

## Data source

The plugin reads your party's damage directly from the game: nothing else to install or run. Pets are merged into
their owner and the Limit Break is counted separately. A DoT whose owner cannot be determined is skipped.

<br>

## rDPS

An approximation of [FFLogs' rDPS](https://www.fflogs.com/help/rdps): the damage gained from a raid buff is taken from
the player who dealt it and credited to the player who gave the buff. The plugin follows FFLogs' published method, as
documented in [*FFLogs Buff Allocation Math*](https://docs.google.com/document/d/1pWVsDaroDHpvh1IuB42bWLBE2TMru2CrWnjTDjeAvJY/view)
by joncho.

<details>
<summary><b>How it is computed</b></summary>

- **% damage buffs** — the gain `N − N/M` (M = all external multipliers) is split between buffs in proportion to `ln(multiplier)`.
- **Crit / direct hit rate buffs** — a crit (or DH) is split by the probability that it came from the buffs, `(buffed − own rate) / buffed`;
  that part credits the crit (DH) multiplier to the rate buffers, in proportion to their rate.
- **Guaranteed crits / DHs** (Inner Release, Reassemble, Life Surge…) — rate buffs act as a damage multiplier, as in the game since 6.2.
- **DoTs** — buffs are snapshotted when the DoT is applied; ticks are split over all crit/DH outcomes by probability.
- Self buffs are never redistributed.

Raid buff values for the current expansion are in [`Rdps/RaidBuffs.cs`](DpsInServerBar/Rdps/RaidBuffs.cs)
(status ids come from the game data, percentages must be kept up to date by hand).

</details>

**Accuracy.** The game does not tell the client other players' crit and direct hit rates, which FFLogs knows. The
plugin estimates them from each player's hits (yours come from your real stats at level 100). In tests against FFLogs'
own meter, most players were within ±0.3%; a player receiving a large crit buff (e.g. a Dancer's partner) can be off by
about 1% on a single pull, less after a few pulls with the same group.

<br>

## Known limitations

- rDPS is an estimate (see [Accuracy](#rdps)); raid buff values need updating when a patch changes them.
- Only the guaranteed crit/DH effects listed in `RaidBuffs.cs` are recognised.
- Enrage times are not in the game data: the built-in ones come from FFLogs, the others must be entered by hand.
- GCD uptime: an enemy that stays targetable while invulnerable still counts as available time. Only your own uptime
  is measured (the game does not expose other players' GCD).
- The DPS lost to Damage Down is an estimate: the game does not always send the debuff's strength, the usual one for
  the content is then used.
- Ultimates: only the phases listed in [Ultimates](#ultimates) are tracked; later phases show as "not supported yet".
- For a fight with several bosses or HP pools, the boss HP shown is the biggest enemy's; add the pools up by hand for
  the DPS check.

<br>

## Credits

- [Dalamud](https://github.com/goatcorp/Dalamud) and [FFXIVClientStructs](https://github.com/aers/FFXIVClientStructs).
- joncho's *FFLogs Buff Allocation Math* for the rDPS method.
- [FFLogs](https://www.fflogs.com/) for the rDPS method.
- [The Balance](https://www.thebalanceffxiv.com/) for the openers and their notes.
- [LootView](https://github.com/GitHixy/LootView), whose midnight-blue and gold interface inspired ours.
- [BisBuddy](https://github.com/RajahOmen/BisBuddy) (and haselnussbomber) for how to light the items of a gear set in the
  game's inventories and exchange shops, and [xivgear.app](https://xivgear.app) and [etro.gg](https://etro.gg) for the
  gear sets imported.

This project is not affiliated with FFLogs, Archon, The Balance, xivgear.app, etro.gg or Square Enix.

<br>

## License

[AGPL-3.0-or-later](LICENSE.md)
