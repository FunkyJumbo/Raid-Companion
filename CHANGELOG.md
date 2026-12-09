# Changelog

<!-- One "## <version>" section per release. The Release workflow publishes the section of the tagged
     version as the GitHub release notes; the same notes go into pluginmaster.json (shown in Dalamud). -->

## 1.0.13.0

- History, Rotation: an Additional report with the resources left unused at the end of the fight (gauge, charges, procs,
  cooldowns ready).
- Party: the share of the DPS and rDPS of each role under the table.
- History, Timeline and graphs: in an ultimate, a line where each phase starts, with its name (the uptime graph has it
  live too).
- History, Timeline: a full screen button, showing it as wide as the screen in a window fitted to its lanes.
- Settings, Appearance: a Darken behind slider for the glass effect, and a Default button for the blur and darkening.
- Ultimates: TEA no longer has an intermission phase (the cutscene before Perfect Alexander).
- Opener practice, BiS gearsets and Mitigation plans are now tabs of the main window (the opener's compact view and
  the plan pop-up stay windows of their own).
- History: trash mob pulls of dungeons and raids are no longer listed, only bosses; on a dungeon boss, a Trash mob
  button shows the DPS on the trash fought since the previous boss.
- History: pulls can be sorted by any column; deaths and failed mechanics show job icons; Clear only deletes the
  pulls the filters show.
- Graphs: rDPS curves, and a scrollbar to move along a zoomed graph or timeline.
- Compact meter: optional Fail column and Total row.
- Server bar: optional permanent icon (your job's), always there to right click.
- Settings, Display: Accessibility > Show roles, a role tag before each job icon (or just T, H, D).
- Title bar: a button stretching the window to the bottom of the screen.
- Summoner: Aetherflow overcap fixed.
- Various UI changes and adjustments.

## 1.0.12.0

- Rotation errors for every job (with rules from xivanalysis); Raiju Ready, Chakra, Fury, Esprit and Aetherflow overcap.
- Ultimates: phases for every ultimate (UCoB, UwU, TEA up to P4, DSR, TOP, FRU, Dancing Mad).
- History, Progression: with an ultimate picked, a filter by the phase reached.
- Opener practice: it starts over after a wipe.
- Mitigation plans: built-in timelines (from cactbot) for most ultimate, savage, extreme and criterion fights, a fight
  picker with filters, and the casts of an ultimate split by phase.
- DPS check: more built-in enrage times, most of the others corrected by a few seconds.

## 1.0.11.0

- A welcome window presenting the plugin, and animations across the windows (they can be turned off in Settings > Appearance).
- Faint backgrounds behind some views, the theme's ambience, and rain or snow after the game's weather (Settings > Appearance).
- Glass effect: an optional dark outline around the grey text.
- History, Personal, Rotation: hover an action to see its target (new pulls).
- History, Progression: clicking a kind of content shows it alone; All shows them all again.
- BiS gearsets: share a set as a code, rename a set, and the materia melding window lights what is left to meld.
- A dead player's bar goes grey until they are raised.
- Various UI changes and adjustments.

## 1.0.10.0

- BiS gearsets (Live): your best in slot sets per job, made in an editor (items up to an item level, materia, food, relic stats, notes) or imported from xivgear.app and etro.gg.
- What you own of the tracked set and what is missing, its stats (secondary stats, meld caps, food, GCD) and the relic's stats checked.
- The set's items lit in your inventory, armoury chest, saddlebag and retainer, what you lack lit in shops and the loot, and the sets named in the game's item tooltip.
- Various UI changes and adjustments.

## 1.0.9.0

- History, Personal: your rotation in the pull, as a timeline of your GCDs, oGCDs and potions (pre-pull included), with zoom.
- Mitigation plans: the group's composition (any roles), tabs (one per phase...), separators, a compact view of your position only, a duplicate button; each attack once per plan.
- Personal: the mitigation plan shown like the positionals (each skill used in time out of planned), the skills of your plan among your mitigations, and a choice of the lines shown (Settings).
- History timeline: the enemies' attacks on a lane of their own, with the mitigations up when each landed, a line following the mouse with its time, and a zoom.
- Deaths: hovering one shows the vulnerabilities on the player, the party mitigation up and the mitigation on the player when they died.
- Every section of Live and History can be hidden with a click on the dash before its title (a plus shows it again); the graph setting is gone.
- Fights by their usual name: The Unmaking EX (Enuo), AAC Heavyweight M4 (M12S), The Epic of Alexander (TEA).
- Opener: openers with the same name can be told apart, new ones get a number, a right click on the editor's list duplicates or deletes, and the full window has a size option.
- Chat summary: the example in the settings shows the values ticked only.
- Various UI changes and adjustments.

## 1.0.8.0

- Glass effect for every theme (Settings > Appearance): frosted see-through windows, the game blurred behind them. On by default for new installs.
- A new Frost theme, and themes shared with a code (Share the theme in use, Import a theme).
- Various UI changes and adjustments.

## 1.0.7.0

- Mitigation plans (Mitigation plans in Live): the skills each role uses on each cast of a fight, and before the pull, picked by their icon. Made from the casts of a pull in History, imported from a spreadsheet or shared with a code. Followed during the pull, and with your role chosen, the skills you missed show in Personal and on the History timeline.
- History and Progression: the kinds of content go from the hardest (ultimate) to the easiest, and the fights of the list follow them, the latest first; a filter button by the search chooses the expansions shown.
- Casts & debuffs: the enemies' attacks with no cast bar that hurt the party are recorded too (instant raidwides, adds fed to the boss...).
- Rotation errors: Paladin Atonement combo started over too early, Gunbreaker Reign of Beasts combo broken; a broken combo or a lost continuation shows as an error of the combo, not of the action that broke it.

## 1.0.6.0

- Combo errors are now rotation errors, with errors of their own for Paladin, Warrior, Dark Knight and Gunbreaker: buffs that ran out unused, actions used without Surging Tempest or Darkside, Delirium and Gnashing Fang combos broken, lost continuations, a wasted The Blackest Night, and more (hover the "?" for the list).
- Server bar: the two rank elements are now one. Tick Rank for your rank in the party, and click its example in the settings to switch to your rank in your role.
- Screenshots: a camera in the title bar of the main window (instead of the right click on its tabs) and of the opener editor.

## 1.0.5.0

- Opener editor: make your own openers, edit a copy of a built-in one, record one by playing it, and share them with a code (/raidcompanion opener edit, or the pencil in the opener practice).
- Screenshots of the settings, the compact DPS meter and the opener practice (full and compact).
- New plugin icon.
- Lighter on performance during fights.
- Various UI changes and adjustments.
- Dno dymgehk eh lryd. Ryja vih.

## 1.0.4.0

- Removed: ACT support and the FFLogs percentile. The plugin now only uses its built-in tracker and makes no network connection. FFLogs credentials saved in the settings are deleted.
- DPS and uptime graphs: fixed height, zoom with the mouse wheel (drag to move, double click to reset).
- Positionals: every positional action is shown with how many landed (e.g. 2/2 in green, 2/3 in red after a miss).
- GCD uptime: "Late" and "No GCD" are merged into "No GCD".
- Party table and compact meter: new Crit DH column, the share of hits both critical and direct.
- Live and History: each card can be hidden, and a GCD uptime card can be added (Settings > Display).
- Opener practice: the countdown goes from 5 to 16 s.
- Clipping: a table under the clipping timeline shows each clip with the GCD before, the oGCDs woven and the GCD that came late (new pulls).
- Various UI changes and adjustments.

## 1.0.3.0

- Progression: in an ultimate, phases are shown in alternating bands on the graph.
- History: ultimates are listed by their name in the instance filter (e.g. The Epic of Alexander instead of Liminal Space).
- Opener practice: opener names, notes and action names are translated in French and German.
- New language: Al Bhed. Ycg sa ruf E ghuf.
- Action and debuff names (timeline, fight log, mitigation, positionals, combos) follow the plugin language, older pulls included. Causes of death, failed mechanics, DoTs and the last enemy cast too, for new pulls.

## 1.0.2.0

- Fix: in an ultimate, a pull could be shown in the phase reached by the previous pull (e.g. a P1 wipe listed as P2). Pulls already recorded are fixed too.

## 1.0.1.0

- Ultimates: The Epic of Alexander P3 (Alexander Prime) is tracked, with its enrage (4:35) built in.

## 1.0.0.0
