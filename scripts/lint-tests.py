#!/usr/bin/env python3
"""Checks the PlayMode tests against the rules of Tests/AGENTS.md that a machine can see. Needs no Unity.

  python3 scripts/lint-tests.py            all of them
  python3 scripts/lint-tests.py --counts   how many times each suite loads a scene

It reads the C# as text, laid out as everywhere in this project (members indented by eight spaces).
"""
import argparse, pathlib, re, sys

REPO = pathlib.Path(__file__).resolve().parent.parent
TESTS = REPO / 'medival_combat/Assets/_Project/Tests'

# How often a suite loads a scene in one run, not counting one that all its cases share. These numbers may only
# go down: when one does, lower it here. A suite that is not listed may load one.
LOADS = {
    'AnimationStudioTests': 3,
    'BattleTests': 6,
    'DuelModeTests': 10,
    'GrasslandTests': 4,
    'InvasionTests': 11,
    'LadderTests': 2,
    'MountTests': 9,
    'WeatherTests': 4,
}

LONG_WAIT = 2.0  # seconds; from here on the line has to say why
OK = 'lint-ok:'

# (what is looked for, what to say, whether "// lint-ok: why" on the line lets it pass)
FORBIDDEN = [
    (r'\[[^\]\n]*\b(?:Ignore|Retry|Explicit)\b\s*[(,\]]', '不可以跳過或重跑測試，要找出原因再修（第 4 節）', False),
    (r'\bBindingFlags\b|\.(?:GetField|GetMethod|GetProperty)\(', '不要用反射讀私有成員（第 5 節）', False),
    (r'\bfixedDeltaTime\s*[-+*/]?=(?!=)', '不要改 fixedDeltaTime，用 TestClock（第 3 節）', False),
    (r'\btimeScale\s*(?:[-+*/]=|=(?!=)(?!\s*1f?\s*;))', '不要改 timeScale，用 TestClock；只能設回 1（第 3 節）', False),
    (r'\bDebug\.Log\w*\(', '不要留下 Debug.Log，把數字放進斷言的訊息', True),
]

TOKEN = re.compile(r'''//[^\n]*|/\*.*?\*/|\$?@\$?"(?:[^"]|"")*"|\$?"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])+' ''', re.S | re.X)
MEMBER = re.compile(r'^ {8}(?:(?:public|private|protected|internal|static|override|async) )+[^\n=;]*?\b(\w+)\(', re.M)
LOAD = re.compile(r'\bLoadScene(?:AsyncInPlayMode|InPlayMode|Async)?\(')


def strip(text):
    """The code without comments and strings, line for line, and the comments by line."""
    comments = {}

    def blank(m):
        if m[0].startswith('//'):
            comments[text.count('\n', 0, m.start()) + 1] = m[0][2:].strip()
        return re.sub(r'[^\n]', ' ', m[0])

    return TOKEN.sub(blank, text), comments


def members(code):
    """Name, attributes, parameters and body of each method."""
    for m in MEMBER.finditer(code):
        end = re.compile(r'^ {8}\}|;[ \t]*$', re.M) if '=>' in code[m.end():].split('\n', 1)[0] else re.compile(r'^ {8}\}', re.M)
        close = end.search(code, m.end())
        head, _, body = code[m.end():close.end() if close else len(code)].partition('\n')
        above = re.search(r'(?:^ {8}\[[^\n]*\n)*\Z', code[:m.start()], re.M)[0]
        yield m[1], above, head, head + '\n' + body


def loads(code):
    """How many times the suite loads a scene when all its cases run, one after the other."""
    methods = list(members(code))
    known = {}

    def of(name, seen=()):
        if name in seen:
            return 0
        if name not in known:
            known[name] = max((of_body(b, seen + (name,)) for n, _, _, b in methods if n == name), default=0)
        return known[name]

    def of_body(body, seen):
        if re.search(r'\bif \([^\n]*\.isLoaded\)|\bif \(_\w+ == null\)\s*\{\s*yield return', body) and not re.search(r'\bUnloadSceneAsync\(', body):
            return 0  # loads it only where it is not loaded yet: shared by the whole suite
        names = {n for n, *_ in methods}
        return len(LOAD.findall(body)) + sum(of(n, seen) for n in re.findall(r'(?<![.\w])(\w+)\(', body) if n in names)

    total = cases = before = 0
    for name, above, head, body in methods:
        if '[UnitySetUp' in above:
            before += of_body(body, (name,))
        if '[UnityTest' not in above:
            continue
        times = 1
        for values in re.findall(r'\[Values\(([^\]]*)\)\]', head):
            times *= values.count(',') + 1
        cases += times
        total += times * of_body(body, (name,))
    return total + before * cases


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('--counts', action='store_true')
    counts = p.parse_args().counts
    wrong = []
    rules = (TESTS / 'AGENTS.md').read_text(encoding='utf-8')
    owners = re.search(r'^## 7\..*?(?=^## )', rules, re.M | re.S)
    listed = set(re.findall(r'`(\w+Tests)`', owners[0])) if owners else set()
    if not listed:
        wrong.append((TESTS / 'AGENTS.md', 1, '找不到第 7 節「誰負責什麼」的表'))

    suites = set()
    for f in sorted(TESTS.rglob('*.cs')):
        code, comments = strip(f.read_text(encoding='utf-8-sig'))
        lines = code.split('\n')
        for i, line in enumerate(lines, 1):
            comment = comments.get(i, '')
            for pattern, why, may in FORBIDDEN:
                allowed = comment.startswith(OK) and comment[len(OK):].strip()
                if re.search(pattern, line) and not (may and allowed):
                    wrong.append((f, i, why + (f'；真的需要就在同一行寫 // {OK} 理由' if may else '')))
            for seconds in re.findall(r'\bWaitForSeconds(?:Realtime)?\(\s*(\d+(?:\.\d+)?)f?\s*\)', line):
                if float(seconds) >= LONG_WAIT and not comment:
                    wrong.append((f, i, f'固定等 {seconds} 秒：改成等事情發生，或在同一行註解為什麼要等這麼久（第 3 節）'))

        if not re.search(r'\[(?:UnityTest|Test|TestCase)\b', code):
            continue
        suite = f.stem
        suites.add(suite)
        if suite not in listed:
            wrong.append((f, 1, f'{suite} 不在 AGENTS.md 第 7 節「誰負責什麼」的表裡，補一列'))
        now, most = loads(code), LOADS.get(suite, 1)
        if counts and now:
            print(f"    '{suite}': {now},")
        if now > most:
            wrong.append((f, 1, f'跑一輪要載入場景 {now} 次，最多 {most} 次：跟別的 case 共用一次載入，或改用空地測（第 2 節）'))
        elif now < most and suite in LOADS:
            wrong.append((f, 1, f'載入場景從 {most} 次降到 {now} 次了：把 scripts/lint-tests.py 的 LOADS 也改成 {now}，以後才不會變回去'))

    for gone in sorted((listed | set(LOADS)) - suites):
        wrong.append((TESTS / 'AGENTS.md', 1, f'沒有 {gone} 這個 suite 了：從第 7 節的表和 scripts/lint-tests.py 的 LOADS 拿掉'))

    for f, line, why in wrong:
        print(f'{f.relative_to(REPO)}:{line}: {why}')
    print(f'{len(suites)} suites, {len(wrong)} problems' if wrong else f'{len(suites)} suites, all fine')
    return 1 if wrong else 0


if __name__ == '__main__':
    sys.exit(main())
