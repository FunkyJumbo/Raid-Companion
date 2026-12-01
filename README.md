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
- **[Opener practice](#opener-practice)** — learn your opener before the pull.
- **[BiS planner and tracker](#bis-gearsets)** — your best in slot sets, per job, and what is still missing.
- **[Mitigation plans](#mitigation-plans)** — who mitigates what, shown during the fight.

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
  mechanics.
- **[History](#history)** — every pull saved, to look back at it in detail.
- **[Progression](#progression)** — your prog on a fight: best pull, what wiped the party most, how far each pull got.

### Live

The fight in progress, or the last one once it is over; a new pull starts it over. Keep it open during the fight, or
check it between pulls.

<p align="center">
  <img src="docs/images/live.png" width="720" alt="The Live tab after a pull: your cards, personal section, party table, deaths and failed mechanics"><br>
  <sub>The Live tab after a pull.</sub>
</p>

- **Cards** — your DPS and rDPS with your rank, the party DPS against the enrage, the boss HP with when it would die at
  this pace, and your pace against your best pull; pick the cards shown in [Settings](#settings) > Display. Under
  them, a DPS graph, or an **Uptime** graph showing when you lost GCD uptime (mouse wheel to zoom, drag to move, double click to see it whole).
- **Personal** — your own play, only what your job has, and shown to you alone: GCD and DoT uptime, gauge overcap,
  positionals, [rotation errors](#rotation-errors), overheal (healers) and tank swaps (tanks).
- **Party** — every player's DPS, rDPS, damage %, crit, direct hit and deaths, sortable; hover an rDPS value for the
  buffs given and received. Under the table, the share of each role.
- **Deaths** — each death of the party and its cause; hover it for the last hits taken, the vulnerabilities and the
  mitigation up.
- **Failed mechanics** — each penalty debuff (Vulnerability Up, Damage Down, Down for the Count) per player, with
  when and from which attack.

At the top right, four buttons open the other windows:

- **[Compact view](#compact-meter)** — a small DPS meter to keep on screen during the fight.
- **[Opener practice](#opener-practice)**
- **[BiS gearset](#bis-gearsets)**
- **[Mitigation plans](#mitigation-plans)**

During the fight, the compact meter and the [server bar entry](#server-bar-entry) (your values in the game's server
info bar) keep your UI clean.

<p align="center">
  <img src="docs/images/bar.png" alt="The server info bar showing 12,468 rDPS, GCD 82.6% and the fight time, above the compact meter with the party's DPS"><br>
  <sub>The server bar (rDPS, GCD uptime, fight time) and the compact meter, during a fight.</sub>
</p>

<a id="rotation-errors"></a>
<details>
<summary><b>Rotation errors</b></summary>

Meant to help you get better at your job: each action you use is checked against your job's rotation: a combo broken or restarted, a proc or buff left to run out
or overwritten, a resource or charge wasted, an action spent at the wrong time (outside its burst window, on a weaker
skill...). Every job has its own checks, and each mistake is listed with when it happened and what was expected, so
you know what to work on.

> [!NOTE]
> Rotation errors were just added and are being checked job by job: some errors may be reported wrongly, or missed,
> until each job is fully validated.

</details>

<a id="server-bar-entry"></a>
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

<a id="compact-meter"></a>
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

Probably the window you will spend the most time in: it holds the most information. Every pull is saved, so you can go
back to any of them whenever you like, read it in far more detail than Live, and compare it with another pull to see
what changed. It is where you understand a wipe, follow your progress on a job and find what to work on next.

<p align="center">
  <img src="docs/images/history.webp" width="560" alt="The History tab: the pull list of an instance, then the selected pull in detail"><br>
  <sub>A pull opened in History: personal section, party, deaths, mitigation, failed mechanics, timeline and casts &amp; debuffs.</sub>
</p>

**What's in History:**

- **Pull list** — each pull with its result, the boss HP left, duration, job, DPS, rDPS and rank. Filter by kind of
  content, instance (searchable) and, in an ultimate, phase reached. Tick **vs** on a pull to **compare** it with the
  selected one.
- **Cards** — your DPS and rDPS, the party DPS, the duration and the boss HP left, each with its gap to the compared
  pull.
- **Personal** — the lines of Live, each opening on its detail: GCD uptime per phase and where the lost time went
  (clipping, no GCD, dead) with every clip, the actions that overcapped your gauge, each missed positional and rotation
  error, each time a DoT dropped, overheal per action, tank swaps and your mitigation. Then:
  - **Rotation** — a timeline of your GCDs, oGCDs and potions, the pre-pull included; hover an icon for its time and
    target. Under it, an **Additional report** of what was left unused at the end (gauge, charges, procs, cooldowns
    ready).
  - **DPS lost** to Damage Down and to Weakness / Brink of Death (*experimental*).
- **Deaths** — every death of the party with its cause, and what led to it: the damage taken in the last 10 seconds,
  the mitigation up on the player and their vulnerabilities when they died.
- **Mitigation** — every mitigation and defensive buff each party member used, and when.
- **Timeline** — the pull on one line per kind of event (deaths, tank swaps, failed mechanics, each player's
  mitigation), with zoom, the phases of an ultimate marked, and a full screen view.
- **Casts & debuffs** — every enemy cast and every debuff on the party: when, on whom, by whom and for how long;
  filterable and searchable.
- Also the uptime graph and the failed mechanics, as in Live. Every section folds with the **dash** before its title.

### Progression

The Progression tab follows your progression on a fight: how far you went, how you performed on a given prog session
or overall, and how you improve over time. Save a party as a **group** under a name to see only the pulls made with
your static, and tick the **pulls** that matter to leave the others out. In an ultimate, a chip per phase keeps the
pulls that ended in it, as in History.

<p align="center">
  <img src="docs/images/progression.webp" width="720" alt="The Progression tab for AAC Light-heavyweight M4 (M4S): pulls, best pull, what wiped the party and the progression graph"><br>
  <sub>Following a prog: best pull, what wiped the party most, and how far each pull got.</sub>
</p>

**What's in Progression:**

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

### Screenshots

Click the camera in the main window's title bar: the view shown (Live, History or Progression) is saved whole as a PNG in
`Pictures\Raid Companion`, even when the window is smaller than its content or taller than your screen (it is then
captured in slices put back together). Pair it with **Hide player names** (Settings > Display) to share it without
real names: every player gets a made-up name, always the same one.

The other windows too: the same camera in the title bar of the settings (the whole page), the opener practice
and the opener editor, or **Screenshot** in the right click menu of the compact DPS meter and of the compact opener practice.

<br>

## Opener practice

Learn your opener before the pull, and keep it on screen during it. `/raidcompanion opener`, or *Opener practice* in
the Live tab. In it:

- **Every job's level 100 openers**, imported from [The Balance](https://www.thebalanceffxiv.com/) (several for some
  jobs), with **The Balance's notes**.
- **The practice** — start the timer, an in-game `/countdown` or just your first action, then play: each action is
  checked off as you press it, a wrong one is shown, and the run ends with its time and mistakes.
- **Pre-pull and tincture** — part of the opener, each can be left out; before the pull, a line tells whether you are
  ready (full MP, cooldowns and tincture back up).
- **Compact mode** — only the opener track, in a small pop-up to keep during a fight.
- **Auto close and auto reopen** — the window fades out after the opener and comes back after a wipe, ready for the
  next pull.
- **[Opener editor](#opener-editor)** — make your own openers or change a copy of a built-in one, record one on a
  striking dummy, and share it with a code.

<p align="center">
  <img src="docs/images/opener.webp" width="820" alt="The opener practice window with the Black Mage standard 5+7 opener: Start, Reset, countdown, pre-pull, tincture, /countdown, auto close and auto reopen options, the background opacity, the opener track with GCDs and oGCDs, the next action, the ready check and The Balance's notes"><br>
  <sub>The Black Mage standard opener, ready to start, with The Balance's notes.</sub>
</p>

<p align="center">
  <img src="docs/images/opener-compact.png" width="820" alt="The opener practice in compact mode: only the opener track, with Start, Full view, the size, Pre-pull, Tincture, the countdown, Auto close, Auto reopen, the background opacity and Close"><br>
  <sub><b>Compact mode</b>: only the opener track, to keep it on screen during a fight.</sub>
</p>

### Opener editor

<p align="center">
  <img src="docs/images/opener-editor.webp" width="560" alt="The opener editor on Black Mage: the built-in openers and yours on the left, import and share codes, the steps of your opener with their kind and pre-pull time, and the job's actions to add"><br>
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

## BiS gearsets

Your best in slot sets, per job. Open it with **BiS gearset** in Live (or `/raidcompanion bis`); it opens on the job
you play.

<p align="center">
  <img src="docs/images/bis.webp" width="720" alt="The BiS gearsets window on Pictomancer: the tracked set, each piece with where you have it, its materia and stats, then the stats table with the GCD"><br>
  <sub>A Pictomancer BiS: what you have and where, the materia melded, and the stats it gives.</sub>
</p>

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

<details>
<summary><b>Screenshots</b></summary>

<p align="center">
  <img src="docs/images/bis-editor.png" width="720" alt="The BiS set editor on Pictomancer: the name and max item level, each slot with its item, materia and stats, and the searchable list of head pieces open with the tooltip of one of them"><br>
  <sub>The editor: the searchable list of what the job can wear in a slot, with the tooltip of an item and its meld cap.</sub>
</p>

<p align="center">
  <img src="docs/images/bis-shop.png" width="720" alt="A game shop list where the Grand Champion's Coat of Aiming, a piece of the tracked set still missing, is lit in gold"><br>
  <sub>In a shop, the piece of your set you still lack is lit in gold.</sub>
</p>

<p align="center">
  <img src="docs/images/bis-tooltip.png" width="460" alt="The game's tooltip of the Grand Champion's Coat of Casting, naming under the item's name the set that holds it, and the piece lit in green in the inventory"><br>
  <sub>The game's item tooltip names the sets holding the item, and the piece is lit in green in your inventory.</sub>
</p>

</details>

<br>

## Mitigation plans

Who uses which mitigation on each cast of a fight, as raid groups keep it in a spreadsheet: one row per cast, one
column per position, the skills shown by their icon. Open them with **Mitigation plans** in Live; **Show** opens a plan
in a compact pop-up to keep on screen during the fight.

<p align="center">
  <img src="docs/images/mitigation-plan.webp" width="820" alt="A mitigation plan for The Epic of Alexander shown in its pop-up: the casts of P1 with their time, and the mitigation icons of each position from MT to R2"><br>
  <sub>A TEA plan in its pop-up: each cast with the mitigation of every position.</sub>
</p>

- **Make a plan** — for any ultimate, savage, extreme or criterion fight: from one of your pulls (its casts listed, click
  to add them), from a built-in timeline before your first pull, or by hand.
- **Import and share** — paste a plan copied from a spreadsheet (skill names become icons, short names included), or
  share it with a code.
- **Edit** — pick the skills of each cell (as at the fight's level), a note per cell, the job of each column, pre-pull
  rows, tabs per phase, separators and the group's composition.
- **During a pull** — the plan follows the fight: the cast in progress is lit in green, the next one in gold. The
  times in the plan are only a guide: each row is tracked by the ID of its cast, so it keeps up when the pace of the
  group moves.
- **Your mitigations** — choose your column, and **Personal** (Live and History) shows each of your skills used in time
  for its cast or missed; the misses can also be shown on the History timeline.

<details>
<summary><b>Screenshots</b></summary>

<p align="center">
  <img src="docs/images/mitigation-list.webp" width="820" alt="The list of mitigation plans, grouped by fight, each with Show, Edit, copy and delete, and a tag on the plan that checks your mitigations"><br>
  <sub>Your plans, by fight: <b>Show</b>, <b>Edit</b>, copy the share code or delete. The tag marks the plan that checks your mitigations.</sub>
</p>

<p align="center">
  <img src="docs/images/mitigation-editor.webp" width="820" alt="The mitigation plan editor for The Epic of Alexander: your column and Check my mitigations at the top, the name, composition and phase tabs, the rows with their note, cast and linked timeline cast, the skills of each position, and the casts of a pull on the right"><br>
  <sub>The editor: rows linked to the casts of a pull (listed on the right), the skills of each position, pre-pull rows, separators and phase tabs.</sub>
</p>

<p align="center">
  <img src="docs/images/mitigation-popup.webp" width="820" alt="The pop-up of the TEA plan with every position: the P1 casts with their time, the cast in progress lit, and the Limit Cut separator"><br>
  <sub>The pop-up during a pull, with every position: your column is highlighted and the current cast lit.</sub>
</p>

<p align="center">
  <img src="docs/images/mitigation-popup-mine.png" width="390" alt="The pop-up of the TEA plan showing only the MT column"><br>
  <sub>The same pop-up showing only your column, to keep it small on screen.</sub>
</p>

</details>

<br>

## Chat summary

The plugin can also tell you what happened right in the chat, without opening any window: each death and its cause
the moment it happens, or a summary of each pull. Each kind of line is turned on or off in Settings > Chat summary, and
**Preview in chat** shows what they look like.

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

Is the party's damage enough to clear? The check is not a raw DPS figure: it follows what happens in the fight. Only
the relevant targets count (an add that pops is left out unless damaging it adds to the boss's), downtime is taken into
account, and fights that need it get rules made to measure.

Each fight's **boss HP** and **enrage time** are set in the **DPS check** settings tab; most extremes and savage raids
come filled in. The check then shows up everywhere: the party DPS card in Live, the pDPS color in the server bar, the
**Enrage timer** element and `(check OK)` in the chat summary. Still a work in progress: some values may be missing or
wrong for now.

### Ultimates

In an ultimate the fight never stops between phases and several bosses are often up at once, so each phase is tracked
on its own: its own timer, its own bosses and its own enrage. The DPS check, GCD uptime, History and Progression all
follow the phases, and a chat summary is printed at the end of each one. The bosses' HP is read in game the first time
a phase is reached; its enrage is entered once, or taken from your last wipe in one click.

Supported so far: **The Unending Coil of Bahamut**, **The Weapon's Refrain**, **The Epic of Alexander**,
**Dragonsong's Reprise**, **The Omega Protocol**, **Futures Rewritten** and **Dancing Mad**.

> [!NOTE]
> The ultimates are still being checked: some errors may remain until each one is fully validated.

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
- **Personal** is yours only: the game does not expose other players' gauges, GCD or positionals.
- GCD uptime: an enemy that stays targetable while invulnerable still counts as available time.
- The DPS lost to Damage Down is an estimate: the game does not always send the debuff's strength, the usual one for
  the content is then used.
- DPS checks: enrage times are not in the game data; the built-in ones were measured by the community, the others are
  entered by hand. A fight with several bosses or HP pools and no rule of its own counts the biggest enemy only.
- Ultimates: the seven listed in [Ultimates](#ultimates) are tracked, and are still being validated.
- Mitigation plans: the built-in timelines are a starting point; some attacks may be missing, and their times are
  approximate where the pace of the group moves the phases.
- Opener practice: The Balance's openers are the level 100 ones.

<br>

## Credits

- [Dalamud](https://github.com/goatcorp/Dalamud) and [FFXIVClientStructs](https://github.com/aers/FFXIVClientStructs).
- joncho's *FFLogs Buff Allocation Math* for the rDPS method.
- [The Balance](https://www.thebalanceffxiv.com/) for the openers and their notes.
- A huge thank you to **Azur Sky** for the feedback, the suggestions and their legendary charisma.

This project is not affiliated with Square Enix, nor with any of the sites and tools named on this page.

<br>

## License

[AGPL-3.0-or-later](LICENSE.md)
