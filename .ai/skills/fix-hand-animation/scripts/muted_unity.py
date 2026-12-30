#!/usr/bin/env python3
"""Runs PlayMode tests and photo sessions on muted copies of the Unity project, several at once.

  muted_unity.py test                          every PlayMode test class, split over the copies
  muted_unity.py test SpearTests BowTests.X    only these classes or tests
  muted_unity.py capture body.cs [more.cs]     photo sessions: C# run inside the arena (see capture_template.cs)

The copies make no sound, open no window, keep their own preferences and never touch the project;
the Unity editor may stay open on it. Each copy is brought up to date before every run.

  --copies N   how many Unity processes at once (default 2: about 3 GB of memory each)
  --work DIR   where the copies, logs, results and pictures live (default: a folder in the temp dir)
"""
import argparse, concurrent.futures as cf, glob, os, pathlib, re, shutil, subprocess, sys, tempfile, time, zlib
import xml.etree.ElementTree as ET

HERE = pathlib.Path(__file__).resolve().parent
REPO = pathlib.Path(subprocess.check_output(['git', '-C', str(HERE), 'rev-parse', '--show-toplevel'], text=True).strip())
PROJECT = REPO / 'medival_combat'
TESTS = 'Assets/_Project/Tests/PlayMode'
CAPTURE = f'{TESTS}/ZzCaptureTests.cs'
# The game sets AudioListener.volume itself as it starts (SoundSettings), over whatever the project says,
# so a copy is muted where no game code reaches: the editor's own Mute Audio, after the listener. The sound
# device stays on, because tests count playing voices and read the volume.
MUTE = 'Assets/ZzMute/Editor/ZzMute.cs'
MUTE_CODE = '''using UnityEditor;

[InitializeOnLoad]
internal static class ZzMute
{
    static ZzMute()
    {
        EditorUtility.audioMasterMute = true;
        EditorApplication.playModeStateChanged += _ => EditorUtility.audioMasterMute = true;
    }
}
'''
SPACE = 'MedievalCombat.Tests'

p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
p.add_argument('mode', choices=['test', 'capture'])
p.add_argument('what', nargs='*')
p.add_argument('--copies', type=int, default=2)
p.add_argument('--work', default=os.path.join(tempfile.gettempdir(), 'medival-muted'))
p.add_argument('--timeout', type=int, default=600, help='seconds before a run is given up')
p.add_argument('--lines', type=int, default=400, help='most "ZZ" log lines printed per photo session')
a = p.parse_args()
work = pathlib.Path(a.work)
work.mkdir(parents=True, exist_ok=True)


def unity():
    if os.environ.get('UNITY'):
        return os.environ['UNITY']
    version = re.search(r'm_EditorVersion: (\S+)', (PROJECT / 'ProjectSettings/ProjectVersion.txt').read_text()).group(1)
    return f'/Applications/Unity/Hub/Editor/{version}/Unity.app/Contents/MacOS/Unity'


def sync(k):
    """Brings copy k up to date with the project, then mutes it and gives it preferences of its own, also apart from another work folder's. The first time it clones Library too (instant on APFS)."""
    copy = work / f'copy{k}'
    if not (copy / 'Library').is_dir():
        copy.mkdir(exist_ok=True)
        subprocess.run(['cp', '-Rc', str(PROJECT / 'Library'), str(copy / 'Library')], check=True)
    subprocess.run(['rsync', '-a', '--delete', '--exclude=/Assets/ZzMute*', *(str(PROJECT / d) for d in ('Assets', 'Packages', 'ProjectSettings')), str(copy)], check=True)
    for name, line, value in (('AudioManager', 'm_Volume', '0'), ('ProjectSettings', 'productName', f'medival_muted_{zlib.crc32(str(work).encode()):08x}_{k}')):
        f = copy / f'ProjectSettings/{name}.asset'
        f.write_text(re.sub(rf'(?m)^(\s*){line}: .*$', rf'\g<1>{line}: {value}', f.read_text(), count=1))
    mute = copy / MUTE
    if not mute.exists():
        mute.parent.mkdir(parents=True, exist_ok=True)
        mute.write_text(MUTE_CODE)
    return copy


def run(k, copy, tests, name):
    result, log = work / f'{name}.xml', work / f'{name}.log'
    result.unlink(missing_ok=True)
    process = subprocess.Popen([unity(), '-batchmode', '-projectPath', str(copy), '-runTests', '-testPlatform', 'PlayMode',
                                '-testFilter', ';'.join(f'{SPACE}.{t}' for t in tests), '-testResults', str(result), '-logFile', str(log)])
    end = time.time() + a.timeout
    while process.poll() is None and time.time() < end:
        time.sleep(1)
        if result.exists() and b'</test-run>' in result.read_bytes()[-200:]:
            try:
                process.wait(8)  # it can hang on the way out once the results are written
            except subprocess.TimeoutExpired:
                break
    if process.poll() is None:
        process.kill()
        process.wait()
    text = log.read_text(errors='ignore') if log.exists() else ''
    if 'Internal build system error' in text:
        print(f'{name}: Unity stumbled over its own build cache, not over the code: run it again')
    for error in sorted(set(re.findall(r'.*error CS.*', text)))[:8]:
        print(error)
    return (ET.parse(result).getroot() if result.exists() else None), text


def weight(cls):
    """How long a class took last time (seconds), or a guess from its number of tests."""
    f = work / 'seconds.txt'
    known = dict(l.split() for l in f.read_text().splitlines()) if f.exists() else {}
    return float(known.get(cls, 3 * (PROJECT / TESTS / f'{cls}.cs').read_text().count('Test]')))


def test():
    if subprocess.run([sys.executable, str(REPO / 'scripts/lint-tests.py')]).returncode:
        print('Unity was not started: put that right first')
        return False
    names = a.what or [pathlib.Path(f).stem for f in glob.glob(str(PROJECT / TESTS / '*Tests.cs'))]
    parts = [[] for _ in range(min(a.copies, len(names)))]
    load = [0.0] * len(parts)
    for n in sorted(names, key=lambda n: -weight(n.split('.')[0])):
        k = load.index(min(load))
        parts[k].append(n)
        load[k] += weight(n.split('.')[0])
    began = time.time()
    with cf.ThreadPoolExecutor(len(parts)) as pool:
        results = list(pool.map(lambda k: run(k, sync(k), parts[k], f'tests{k}'), range(len(parts))))
    total = passed = 0
    seconds = {}
    slow = []
    ok = True
    for k, (root, _) in enumerate(results):
        if root is None:
            print(f'copy {k}: no results, see {work}/tests{k}.log')
            ok = False
            continue
        total += int(root.get('total'))
        passed += int(root.get('passed'))
        for case in root.iter('test-case'):
            cls = case.get('classname', '').split('.')[-1]
            seconds[cls] = seconds.get(cls, 0) + float(case.get('duration', 0))
            slow.append((float(case.get('duration', 0)), f"{cls}.{case.get('name')}"))
            if case.get('result') != 'Passed':
                message = case.find('.//message')
                print(f"FAIL {case.get('fullname')}\n{(message.text if message is not None else '') or ''}"[:2500])
    if not a.what and ok:
        (work / 'seconds.txt').write_text('\n'.join(f'{c} {s:.1f}' for c, s in seconds.items()))
    print('slowest:', *(f'{s:7.1f} s  {name}' for s, name in sorted(slow, reverse=True)[:15]), sep='\n')
    print(f'{passed} of {total} passed; the tests took {sum(seconds.values()):.0f} s, the whole run {time.time() - began:.0f} s')
    return ok and total > 0 and passed == total


def capture():
    template = (HERE / 'capture_template.cs').read_text()

    def one(k, body):
        copy = sync(k)
        name = pathlib.Path(body).stem
        out = work / 'shots' / name
        shutil.rmtree(out, ignore_errors=True)
        out.mkdir(parents=True)
        (copy / CAPTURE).write_text(template.replace('//BODY', pathlib.Path(body).read_text()).replace('OUT_FOLDER', f'{out}/'))
        root, log = run(k, copy, ['ZzCaptureTests'], name)
        lines, last = [], {}
        for i, l in enumerate(re.findall(r'(?m)^ZZ.*$', log)):  # Unity may log a line twice
            if i - last.get(l, -9) > 3:
                lines.append(l)
            last[l] = i
        return name, root is not None and root.get('result') == 'Passed', out, lines, root

    free = list(range(a.copies))

    def job(body):
        k = free.pop()
        try:
            return one(k, body)
        finally:
            free.append(k)

    good = True
    with cf.ThreadPoolExecutor(a.copies) as pool:
        for name, ok, out, lines, root in pool.map(job, a.what):
            good &= ok
            print(f"[{name}] {'done' if ok else 'FAILED'}: {', '.join(sorted(f.name for f in out.iterdir())) or 'no pictures'} in {out}")
            if root is None:
                print(f'no results, see {work}/{name}.log')
            if not ok and root is not None:
                for m in root.iter('message'):
                    print((m.text or '')[:1500])
            print('\n'.join(lines[:a.lines]))
    return good


sys.exit(0 if (test if a.mode == 'test' else capture)() else 1)
