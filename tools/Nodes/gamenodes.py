# Runs whole AI files of the game in the exe, with its own nodes for all kinds that the library has. All other named nodes are stand-ins.
# usage: gamenodes.py <main121> <kinds.txt> <folder that MSysEngineSharp Verify --aifiles wrote> <output .txt.gz> <files, 0 all> <seed> [processes] [only this file]
import base64, collections, gzip, json, multiprocessing, os, random, struct, sys, time
import nodereference as W
from nodeexe import *
NOT = W.NOT | {'QueryGenericGetCurrentSpStepRate', 'QueryActorHasActorLogicBinder'} | {'QueryLogicGet' + k for k in ('Bool', 'S32', 'F32', 'String', 'VoidPtr')} | {'ExecuteLogicSet' + k for k in ('Bool', 'ContraryBool', 'S32', 'F32', 'VoidPtr')}

def start(prefix, kinds, folder):
    global E, F, WHERE; P.load_image(prefix); E = NodeExe([k for k in kinds if k not in NOT], W.boards()); F = folder; WHERE = where(folder)
def where(folder): return dict(l.rstrip('\n').split('\t') for l in open(os.path.join(folder, 'index.txt'), encoding='utf8'))
def read(p): return open(os.path.join(F, p.replace('/', '_')), 'rb').read()
def work(a):
    path, seed, whole = a; e = E; r = random.Random(seed); root = read(path)
    def find(n, c): p = (c or path.split('/')[0]) + '/' + n; return read(p) if p in WHERE else None
    try:
        files = e.order(root, find); f = File(root)
        if files is None: return path, None, 'a module is missing'
        if not f.commands: return path, None, 'no command'
        out = ['case\t%d\t%s\t%s' % (seed, path, '|'.join(base64.b64encode(d).decode() for d in files))]; e.open(files, seed); last = [[], []]
        real = [[j for j in range(x.count) if (n := x.str(x.i(x.nodes + 0x3c * j + 8))) in e.real] for x, _ in e.files]
        if not any(real): return path, None, 'none of the kinds'
        def do(what, action): out.append('> ' + what); e.log = []; action(); out.extend(' '.join(l.split(' ')[:4]) if l.startswith('attachment ') else l for l in e.log)
        def show():
            e.state()
            for k, l in enumerate(real):
                for j in l: e.outputs(j, k)
            for k in (0, 1):
                now = e.dump(k); e.log += ['%s %s' % ('own' if k == 0 else 'group', b) for b in now if b not in last[k]]; last[k] = now
        def command(): return 'command %d %s' % (now := int(r.random() < .5), name := r.choice(f.commands)), lambda: e.set_command(name, now)
        do(*command())
        for t in range(r.choice([5, 8, 12])):
            if t and r.random() < .15: do(*command())
            if r.random() < .08: do('leave', lambda: (e.leave(), show())); do(*command())
            if r.random() < .2: do('sync', e.synchronize)
            frames = r.choice([1, 1, 1, .5, 2, 1.25]); do('calc %08x' % bits(frames), lambda: (e.calc(frames, struct.unpack('<f', struct.pack('<f', frames / 30))[0]), show()))
        do('leave', lambda: (e.leave(), show())); return path, '\n'.join(out), None
    except Exception as x:
        if whole: print('\n'.join(l[:300] for l in out[1:])); import traceback; traceback.print_exc()
        return path, None, str(x)[:120]

if __name__ == '__main__':
    prefix, kinds, folder, output = sys.argv[1:5]; count, seed = int(sys.argv[5]), int(sys.argv[6]); procs = int(sys.argv[7]) if len(sys.argv) > 7 else 3; only = sys.argv[8] if len(sys.argv) > 8 else None
    t = time.time(); kinds = open(kinds, encoding='utf8').read().split(); r = random.Random(seed); names = sorted(p for p in where(folder) if not p.startswith('Logic/')); r.shuffle(names); names = [only] if only else names[:count or len(names)]
    todo = [(p, r.randrange(1 << 31) * 2, bool(only)) for p in names]
    if procs > 1:
        with multiprocessing.Pool(procs, start, (prefix, kinds, folder)) as pool: got = pool.map(work, todo, 4)
    else: start(prefix, kinds, folder); got = [work(a) for a in todo]
    with gzip.GzipFile(output, 'wb', mtime=0) as f: f.write(json.dumps([[{p: base64.b64encode(b).decode() for p, b in files.items()}, tables, info] for files, tables, info in W.boards()]).encode() + b'\n' + '\n'.join(o for _, o, _ in got if o).encode() + b'\n')
    print(sum(1 for g in got if g[1]), 'of', len(todo), 'files,', round(time.time() - t), 's; left out:', collections.Counter((w or '')[:70] for _, _, w in got if w).most_common(12))
