# Runs the exe's own nodes, each in small made-up files (madenode.py), and writes what they do, for tools/MSysComponentSharp.Verify --nodes.
# usage: nodereference.py <main121> <kinds.txt> <usage.json> <output .txt.gz> <files for each kind> <seed> [processes] [only this kind]
#   kinds.txt: the kinds that the library has (Verify --nodekinds), usage.json: how the files of the game use them (nodeusage.py)
import base64, collections, gzip, json, multiprocessing, os, random, struct, sys, time
import nodeexe as N, madenode as M
from nodeexe import *
TABLE, INFO = 'engine__component__BlackboardParamTable', 'engine__component__BlackboardInfo'
NOT = {'QueryAvoidDuplicationRandomChoice', 'QueryGenericIsSleepOrReady', 'OneShotGenericDeleteThisActor', 'OneShotGenericFarDeleteThisActor', 'OneShotGenericResetThisActor', 'OneShotGenericActorErasePauseMask', 'OneShotGenericActorPushPauseMask'}      # the clock; the process of the actor

def boards():
    """The blackboards of the actor and of its group: the same table."""
    f = lambda x: (0xd2, bits(x)); d = {}
    vals = {'String': ['one', '', 'three'], 'S32': [(0xd1, 5), (0xd1, 0xfffffffe), (0xd1, 9)], 'F32': [f(1.5), f(-2.25), f(7.0)], 'Bool': [True, False, True], 'Vec3f': [{'X': f(1.0), 'Y': f(2.0), 'Z': f(-3.0)}, {'X': f(0.0), 'Y': f(1.0), 'Z': f(0.0)}, {'X': f(9.0), 'Y': f(9.0), 'Z': f(9.0)}], 'Ptr': [None] * 3, 'U8': [(0xd3, 3), (0xd3, 200), (0xd3, 7)], 'U32': [(0xd3, 70000), (0xd3, 1), (0xd3, 7)]}
    for k, l in vals.items():
        a = []
        for name, v in zip(M.KEYS, l):
            e = {'BBKey': name, 'IsInstanceParam': name == 'kI', 'IsRecord': False, 'IsSafeParamForExternalTools': False}
            if k == 'String': e['StringParamType'] = 'String32'; e['InitValConverted'] = v
            elif k == 'Ptr': e['AIEditorBindType'] = 'x'
            else: e['InitVal'] = v
            if k[0] == 'U': e['EnumClassName'] = ''
            a.append(e)
        d['BlackboardParam%sArray' % k] = a
    out = []
    for no, shared in enumerate((False, True)):
        p = 'Component/Blackboard/BlackboardParamTable/N%d.%s.bgyml' % (no, TABLE); i = 'Component/Blackboard/BlackboardInfo/N%d.%s.bgyml' % (no, INFO)
        out.append(({p: P.byml(d)[0], i: P.byml({'IsSharedBlackboard': shared, 'IsProductRecord': False})[0]}, [p], i))
    return out

def start(prefix, kinds, usage):
    global E, U; P.load_image(prefix); U = usage; E = NodeExe(kinds, boards())
def work(a):
    kind, seed, whole = a; r = random.Random(seed); d = M.made(r, kind, U[kind]); out = ['case\t%d\t%s\t%s' % (seed & 0xffffffff, kind, base64.b64encode(d).decode())]; e = E; index = 0; look = 'Blackboard' in kind
    def do(what, action): out.append('> ' + what); e.log = []; action(); out.extend(e.log)
    try:
        if e.order(d, lambda n, c: None) is None: return kind, None, 'a module'
        e.open([d], seed & 0xffffffff); last = [[], []]
        def show():
            e.state(); e.outputs(index)
            if not look: return
            e.log.append(e.ai_board())
            for k in (0, 1):
                now = e.dump(k); e.log += ['%s %s' % ('own' if k == 0 else 'group', b) for b in now if b not in last[k]]; last[k] = now
        do('command 1 Root', lambda: e.set_command('Root', 1)); steps = r.choice([6, 9, 14])
        for t in range(steps):
            if t and r.random() < .12: do('command %d Root' % (n := r.randrange(2)), lambda: e.set_command('Root', n))
            if r.random() < .12: do('leave', lambda: (e.leave(), show())); do('command 1 Root', lambda: e.set_command('Root', 1))
            if look and r.random() < .3: do('sync', e.synchronize)
            frames = r.choice([1, 1, 1, .5, 2, 1.25, 1, 0] if r.random() < .5 else [1]); do('calc %08x' % bits(frames), lambda: (e.calc(frames, struct.unpack('<f', struct.pack('<f', frames / 30))[0]), show()))
        do('leave', lambda: (e.leave(), show())); return kind, '\n'.join(out), None
    except Exception as x:
        if whole: print('\n'.join(out[1:])); import traceback; traceback.print_exc()
        return kind, None, str(x)[:120]

if __name__ == '__main__':
    prefix, kinds, usage, output = sys.argv[1:5]; count, seed = int(sys.argv[5]), int(sys.argv[6]); procs = int(sys.argv[7]) if len(sys.argv) > 7 else 3; only = sys.argv[8] if len(sys.argv) > 8 else None
    t = time.time(); kinds = open(kinds, encoding='utf8').read().split(); usage = json.load(open(usage, encoding='utf8')); r = random.Random(seed); todo = [(k, r.randrange(1 << 40), bool(only)) for k in kinds if k in usage and k not in NOT and (only is None or k == only) for _ in range(count)]
    usage = {k: usage[k] for k in kinds if k in usage}
    if procs > 1:
        with multiprocessing.Pool(procs, start, (prefix, kinds, usage)) as pool: got = pool.map(work, todo, 8)
    else: start(prefix, kinds, usage); got = [work(a) for a in todo]
    bad = collections.defaultdict(list); [bad[k].append(why) for k, _, why in got if why]; done = {k for k, o, _ in got if o}
    with gzip.GzipFile(output, 'wb', mtime=0) as f: f.write(json.dumps([[{p: base64.b64encode(b).decode() for p, b in files.items()}, tables, info] for files, tables, info in boards()]).encode() + b'\n' + '\n'.join(o for _, o, _ in got if o).encode() + b'\n')
    print(len(done), 'kinds,', sum(1 for g in got if g[1]), 'cases,', round(time.time() - t), 's; not in the files of the game:', [k for k in kinds if k not in usage])
    for k, l in bad.items(): print(k, len(l), 'left out', collections.Counter(l).most_common(2), '' if k in done else 'NONE LEFT')
