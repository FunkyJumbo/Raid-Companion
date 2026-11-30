"""Turns cactbot raidboss timelines (.txt) into the data the plugin embeds, one <territory id>.json per fight.

    python tools/convert_timeline.py <timelines.jar or folder> <fights.tsv> DpsInServerBar/Timelines

The first argument holds timelines.csv (territory id to file) and timeline/<file>.txt: Triggevent's
timelines-*.jar, which carries cactbot's files, or a folder laid out the same way. fights.tsv lists the fights to
convert: territory id, kind, name (tab separated).

Kept: the named abilities with an id, also the ones cactbot comments out (a real hit it does not sync on) unless they
follow up an attack already listed. Left out: "--sync--" lines and the remarks in parentheses. The timeline's jumps
forward are followed (but those to an enrage) and long blank stretches cut, so times count from the pull
(approximate where the pace of the group moves the phases).

Do not run it again over a file adjusted by hand: it is rewritten whole.

Timelines: cactbot (https://github.com/OverlayPlugin/cactbot), Apache License 2.0.
"""
import collections
import csv
import io
import json
import os
import re
import sys
import zipfile

ENTRY = re.compile(r'^(\d+(?:\.\d+)?)\s+(.*)$')
ABILITY = re.compile(r'^"([^"]*)"\s+(#?)\s*(Ability|StartsUsing)\s*\{(.*?)\}')
IDS = re.compile(r'\bid:\s*(\[[^\]]*\](?=\s*(?:,|$))|"[^"]*"|\'[^\']*\')')
SOURCE = re.compile(r'\bsource:\s*\[?\s*["\']([^"\']+)["\']')
JUMP = re.compile(r'\b(?:force)?jump\s+(?:"([^"]+)"|(\d+(?:\.\d+)?))')
LABEL = re.compile(r'^label\s+"([^"]+)"')

# A commented line within this long after a listed attack of its group is that attack's follow-up.
FOLLOW_UP = 8.0


def expand(pattern):
    """"482[BC]" -> 482B, 482C; "48[0-2]A" -> 480A, 481A, 482A; "31(AE|B0)" or "31AE|31B0" -> both."""
    group = re.search(r'\(([^()]*)\)', pattern)
    if group:
        return [i for part in group[1].split('|') for i in expand(pattern[:group.start()] + part + pattern[group.end():])]
    if '|' in pattern:
        return [i for part in pattern.split('|') for i in expand(part)]
    match = re.search(r'\[([0-9A-F-]+)\]', pattern)
    if not match:
        return [int(pattern, 16)]
    chars = []
    for first, last, single in re.findall(r'([0-9A-F])-([0-9A-F])|([0-9A-F])', match[1]):
        chars += [single] if single else ['%X' % n for n in range(int(first, 16), int(last, 16) + 1)]
    return [i for c in chars for i in expand(pattern[:match.start()] + c + pattern[match.end():])]


def parse_ids(fields):
    match = IDS.search(fields)
    if not match:
        return []
    ids = []
    for quoted in re.findall(r'["\']([^"\']*)["\']', match[1]):
        try:
            ids += expand(quoted.strip().upper())
        except ValueError:
            return []  # a pattern this does not read ("TODO"): the line is left out (counted by the caller)
    return list(dict.fromkeys(ids))


def played(text):
    """The lines in the order the fight plays them, on a clock counting from the pull: forward jumps followed."""
    entries, labels = [], {}
    for line in text.splitlines():
        match = ENTRY.match(line.strip())
        if not match:
            continue
        at, rest = float(match[1]), match[2]
        label = LABEL.match(rest)
        if label:
            labels[label[1]] = at
        else:
            entries.append((at, rest))
    entries.sort(key=lambda e: e[0])

    offset, k, out = 0.0, 0, []
    while k < len(entries):
        at, rest = entries[k]
        out.append((round(at + offset, 1), rest))
        jump = JUMP.search(rest.split(' #')[0])
        # A jump to an enrage is what happens when the group is too slow: not the course of the fight.
        if jump and at > 1 and 'enrage' not in (jump[1] or ''):
            target = labels.get(jump[1]) if jump[1] else float(jump[2])
            if target is not None and target > at + 0.5:
                offset += at - target
                k = next((n for n, e in enumerate(entries) if n > k and e[0] >= target - 0.01), len(entries))
                continue
        k += 1
    return compact(out)


# Timelines leave long blank stretches between parts that a sync bridges in game (no fight is silent that long).
LONGEST_SILENCE, SILENCE_KEPT = 75.0, 10.0


def compact(entries):
    out, cut, last = [], 0.0, None
    for at, rest in entries:
        if last is not None and at - last > LONGEST_SILENCE:
            cut += at - last - SILENCE_KEPT
        last = at
        out.append((round(at - cut, 1), rest))
    return out


def convert(text):
    names = {}
    every = text.split('# ALL ENCOUNTER ABILITIES')
    if len(every) > 1:
        for raw, name in re.findall(r'^# ([0-9A-F]+) (.+?)\s*$', every[1], re.M):
            if not name.startswith('--'):
                names[int(raw, 16)] = name

    casts, unread = [], 0
    for at, rest in played(text):
        match = ABILITY.match(rest)
        if not match:
            continue
        label, commented, kind, fields = match[1], match[2] == '#', match[3], match[4]
        if label.startswith('--') or label.startswith('('):
            continue
        ids = parse_ids(fields)
        if not ids:
            unread += 1
            continue
        source = SOURCE.search(fields)
        casts.append({'at': at, 'ids': ids, 'source': source[1] if source else '', 'label': label,
                      'starts': kind == 'StartsUsing', 'commented': commented})

    # What a file lists past the (last) enrage is never reached: other branches of the timeline.
    ends = [c['at'] for c in casts if 'enrage' in c['label'].lower()]
    if ends and max(ends) > casts[-1]['at'] / 2:
        casts = [c for c in casts if c['at'] <= max(ends) + 1]

    used = {i for c in casts for i in c['ids']}
    for cast in casts:
        mine = {names[i] for i in cast['ids'] if i in names}
        cast['bars'] = sorted(i for i, name in names.items() if name in mine and i not in used)

    # Ids of one attack (listed together, or of one name) are counted together.
    parent = {}

    def find(i):
        while parent.setdefault(i, i) != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    by_name = {}
    for i, name in names.items():
        by_name.setdefault(name, []).append(i)
    for group in [c['ids'] + c['bars'] for c in casts] + list(by_name.values()):
        for i in group[1:]:
            parent[find(i)] = find(group[0])

    # The commented lines that follow up a listed attack add nothing to a plan.
    kept, last = [], {}
    for cast in casts:
        group = find(cast['ids'][0])
        if cast.pop('commented') and group in last and cast['at'] - last[group] < FOLLOW_UP:
            continue
        last[group] = cast['at']
        kept.append(cast)

    used = {i for c in kept for i in c['ids']}
    canonical = {}
    for i in sorted(used):
        canonical.setdefault(find(i), i)
    aliases = {str(i): canonical[find(i)] for i in sorted(parent) if find(i) in canonical and canonical[find(i)] != i}
    return kept, aliases, unread


def write(path, territory, boss, casts, aliases):
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        f.write('{\n')
        f.write('  "source": "cactbot (https://github.com/OverlayPlugin/cactbot), Apache License 2.0; converted",\n')
        f.write(f'  "territory": {territory},\n  "boss": {json.dumps(boss)},\n')
        f.write(f'  "aliases": {json.dumps(aliases)},\n  "casts": [\n')
        rows = []
        for c in casts:
            row = {'at': c['at'], 'label': c['label'], 'ids': c['ids']}
            if c['source']:
                row['source'] = c['source']
            if c['bars']:
                row['bars'] = c['bars']
            if c['starts']:
                row['starts'] = True
            rows.append('    ' + json.dumps(row, ensure_ascii=False))
        f.write(',\n'.join(rows))
        f.write('\n  ]\n}\n')


def main():
    where, fights, folder = sys.argv[1:4]
    if os.path.isdir(where):
        def read(name):
            with open(os.path.join(where, name), encoding='utf-8') as f:
                return f.read()
    else:
        archive = zipfile.ZipFile(where)

        def read(name):
            return archive.read(name).decode('utf-8')

    files = {int(r[0]): r[1] for r in csv.reader(io.StringIO(read('timelines.csv'))) if len(r) > 1 and r[0].strip().isdigit()}
    # The final boss of the zones the plugin knows the HP of, to name the fight as the History does.
    defaults = os.path.join(folder, '..', 'Tracking', 'FightDefaults.cs')
    bosses = {}
    if os.path.exists(defaults):
        with open(defaults, encoding='utf-8') as f:
            bosses = {int(t): name for t, name in re.findall(r'new\((\d+), "([^"]+)"', f.read())}

    os.makedirs(folder, exist_ok=True)
    with open(fights, encoding='utf-8-sig') as f:
        wanted = [line.rstrip('\n').split('\t') for line in f if line.strip()]
    for territory, kind, name in wanted:
        territory = int(territory)
        if territory not in files:
            print(f'no timeline\t{kind}\t{territory}\t{name}')
            continue
        casts, aliases, unread = convert(read('timeline/' + files[territory]))
        if not casts:
            print(f'no casts\t{kind}\t{territory}\t{name}')
            continue
        sources = collections.Counter(c['source'] for c in casts if c['source'])
        boss = bosses.get(territory) or (sources.most_common(1)[0][0] if sources else name)
        write(os.path.join(folder, f'{territory}.json'), territory, boss, casts, aliases)
        print(f'ok\t{kind}\t{territory}\t{name}\t{len(casts)} casts\tlast {max(c["at"] for c in casts):.0f}s\tunread {unread}')


if __name__ == '__main__':
    main()
