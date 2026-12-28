# Runs the logic of maps in the exe, on the files of the game, and writes what it does, for tools/MSysComponentSharp.Verify --logic.
# usage: logicreference.py <main121> <nodes.txt> <tags.json> <folder with the AI files> <output .txt.gz> <cases for each file> <seed> [processes] [share of the files, or one root, or "made"] [usage.json]
#   nodes.txt: the kinds that the library has and tags.json: node -> tags, from Logic/NodeDefinition, both by Verify --logickinds; the folder: "/" is "_" there, and index.txt has the paths
#   made: instead of the files of the game small ones around each kind of nodes.txt (madenode.py), as usage.json (nodeusage.py) says that the game uses it
import base64, collections, gzip, json, multiprocessing, os, random, sys, time
from logicexe import *
import madenode as M, nodereference as NR
PASSES = {'enter': GROUP_ENTER, 'update': GROUP_UPDATE, 'leave': GROUP_LEAVE, 'calc': GROUP_CALC}

def start(prefix, kinds, tags, folder, usage=None):
    global E, W, D, U; U = usage; P.load_image(prefix); D = folder; W = {l.split('\t')[0] for l in open(os.path.join(folder, 'index.txt'), encoding='utf8')}; E = LogicExe(kinds, tags | {'Feeder': ['Hold'], 'FeederInRounds': ['Operate']}, NR.boards())
def find(p): return open(os.path.join(D, p.replace('/', '_')), 'rb').read() if p in W else None

def work(a):
    began = time.time(); g = work_(a); took = time.time() - began
    if took > 20: print('   ', a[0], round(took), 's', g[1].count('\n') if g[1] else g[2], flush=True)
    return g
def work_(a):
    root, seed, whole = a; r = random.Random(seed); e = E; out = []; made = {'Logic/%s.ainb' % root: M.made(r, root[5:-11], U[root[5:-11]], True)} if root.startswith('Made.') else {}; last = []
    def do(what, action):
        nonlocal last
        out.append('> ' + what); e.log = []; action(); e.outs(); out.extend(e.log)
        if made and 'lack' in root: now = e.dump(1); out.extend('group ' + b for b in now if b not in last); last = now
    def port():
        name, _, node, ports = r.choice(e.bound); l = [(h, n) for h, (t, n, _) in sorted(ports.items()) if t == 7]
        if l: h, n = r.choice(l); v = r.randrange(2); do('port %s %s %d' % (name, n, v), lambda: e.call(SET_BOOL, node, hash_of(n), v))
    def flag(what, on):
        if what == 'pause': e.u.mem_write(e.actor_state + 0x119, bytes([4 * on]))
        elif what == 'count': e.u.mem_write(e.events + 0x1c, struct.pack('<i', on))
        elif what == 'event': e.u.mem_write(e.events + 0x20, struct.pack('<i', on))
        else: b = e.u.mem_read(e.logic + 0x1de, 1)[0]; e.u.mem_write(e.logic + 0x1de, bytes([b | 4]))
    try:
        e.open_logic(root, lambda p: made.get(p) or find(p), seed & 0xffffffff); e.learn(); e.binders_of()
        out.append('case\t%d\t%s\t%s' % (seed & 0xffffffff, root, '\t'.join('%s|%s|%s' % p[:3] for p in e.parts) + ''.join('\t=' + base64.b64encode(b).decode() for b in made.values())))
        out.append('contexts ' + ' '.join('%d.%d' % v for v in sorted(e.known.values())))
        if r.random() < .2: do('calc 1', lambda: e.step(GROUP_CALC))
        inside = r.random() < .8
        if inside: do('enter 1', lambda: e.step(GROUP_ENTER))
        for t in range(r.choice([3, 5, 8])):
            for _ in range(r.randrange(3) if e.bound else 0): port()
            if r.random() < .2: w = r.choice(['pause', 'count', 'event']); v = r.randrange(2); do('%s %d' % (w, v), lambda: flag(w, v))
            if made and 'lack' in root and r.random() < .5: do('sync 1', e.synchronize)
            if r.random() < .15: do('stood 1', lambda: flag('stood', 1))
            if r.random() < .1: do('leave 1', lambda: e.step(GROUP_LEAVE)); do('enter 1', lambda: e.step(GROUP_ENTER)) if r.random() < .6 else None
            f = r.choice([1, 1, 1, .5, 2, 0]); do('update %g' % f, lambda: e.step(GROUP_UPDATE, f))
        do('leave 1', lambda: e.step(GROUP_LEAVE)); return root, '\n'.join(out), None, {p[0] + '.ainb': 0 for p in e.parts} | {n: 0 for n in e.data}
    except Exception as x:
        if whole: print('\n'.join(out)); import traceback; traceback.print_exc()
        return root, None, '%s %s' % (type(x).__name__, str(x)[:100]), {}

if __name__ == '__main__':
    prefix, kinds, tags, folder, output = sys.argv[1:6]; count, seed = int(sys.argv[6]), int(sys.argv[7]); procs = int(sys.argv[8]) if len(sys.argv) > 8 else 3; share = sys.argv[9] if len(sys.argv) > 9 else '1'
    t = time.time(); kinds = open(kinds, encoding='utf8').read().split(); tags = json.load(open(tags, encoding='utf8')); r = random.Random(seed); a = (prefix, kinds, tags, folder, json.load(open(sys.argv[10], encoding='utf8')) if len(sys.argv) > 10 else None)
    roots = [p[6:-5] for p in sorted(l.split('\t')[0] for l in open(os.path.join(folder, 'index.txt'), encoding='utf8')) if p.startswith('Logic/')]; one = share if '.logic' in share else None
    todo = [(p, r.randrange(1 << 40), one is not None) for p in roots for _ in range(count) if (p == one if one else share != 'made' and ('.root' in p or r.random() < .1) and r.random() < float(share))]
    if share == 'made': todo = [('Made.%s.logic.root' % k, r.randrange(1 << 40), False) for k in kinds if k in a[4] for _ in range(count)]
    if procs > 1:
        with multiprocessing.Pool(procs, start, a) as pool: got = pool.map(work, todo, 1)
    else: start(*a); got = [work(x) for x in todo]
    start_folder = folder; files = {}; names = {n for g in got for n in g[3]}; index = {l.split('\t')[0] for l in open(os.path.join(folder, 'index.txt'), encoding='utf8')}
    for n in names:
        for p in (n, 'Logic/%s.ainb' % n, 'CommonLogic/%s.ainb' % n):
            if p in index: files[p] = base64.b64encode(open(os.path.join(folder, p.replace('/', '_')), 'rb').read()).decode(); break
    with gzip.GzipFile(output, 'wb', mtime=0) as f: f.write(json.dumps([files, [[{p: base64.b64encode(b).decode() for p, b in x.items()}, tables, info] for x, tables, info in NR.boards()], kinds], sort_keys=True).encode() + b'\n' + '\n'.join(o for _, o, _, _ in got if o).encode() + b'\n')
    print(sum(1 for g in got if g[1]), 'cases,', sum(g[1].count('\n') for g in got if g[1]), 'lines,', round(time.time() - t), 's; left out', collections.Counter(w for _, _, w, _ in got if w).most_common(5))
