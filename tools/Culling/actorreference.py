# Has the TotK 1.2.1 exe decide which actors stand still for the area that they are in (GameActor::calcAreaCulling), for tools/MSysComponentSharp.Verify --cull. The areas and what is asked about a place are the exe's own, as in cullreference.py.
# Made up is the actor: its LODComponent, its brain, what holds it, its body, and whether an event runs.
# usage: actorreference.py <main121> <output .txt.gz> <cases> <seed> [processes]
import gzip, json, multiprocessing, os, random, sys, time
sys.dont_write_bytecode = True; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cullreference as C
from cullreference import *

CALC, IS_VALID, PARENT, FIGHT, UNBOUND, GO_ON, FADE_OUT, TLS = 0x7100aed5f0, 0x71009ee828, 0x71006a9170, 0x710081cf2c, 0x7100efb6ec, 0x7100ba9e90, 0x7100842d3c, 0x7102b17ae0
SCENES, SLOT, EVENTS, FRAME, GUARD, WORLD = 0x710462e180, 0x710462dee0, 0x710462e3e8, 0x7104631230, 0x7104631260, 0x518

class Actors(C.Areas):
    def __init__(s):
        super().__init__(); s.log = []
        s.replace(TLS, lambda: s.ret(0)); s.replace(IS_VALID, lambda: s.ret(s.valid[s.x(0) == s.link])); s.replace(PARENT, lambda: None); s.replace(FIGHT, lambda: s.ret(s.now['fight'])); s.replace(UNBOUND, s._unbound)
        s.replace(GO_ON, lambda: (s.log.append('goes on %d' % s.x(1)), s.ret(0))); s.replace(FADE_OUT, lambda: (s.log.append('pauses %d' % (s.x(1) & 0xffffffff)), s.ret(0)))
        s.component, s.runs = s.trap(lambda: s.ret(s.m)), s.trap(lambda: s.ret(s.now['runs'])); s.mark = s.area
    def _unbound(s):
        v = s.now['body']; v and s.wi(s.x(1), *v); s.ret(int(v is not None))
    def scene(s, c):
        super().scene(c); K = lambda n: s.keep(bytes(n)); m = K(0x500); s.w(s.q(SCENES), m); scene = K(0x80); s.w(m + 0x1e8, scene); s.wi(scene + 0x50, 60); all = K(0x200); s.w(scene + 0x58, all); one = K(0x10); s.w(all + 0x190, one); table = K(0x10); s.w(one, table); s.w(table, s.component)
        s.w(s.q(SLOT), K(0x100)); s.wb(GUARD if False else s.q(GUARD), 1); s.frame = K(0x200); s.w(s.q(FRAME), s.frame); s.events = K(0x80); s.w(s.q(EVENTS), s.events); e = s.event = K(0x1000); l = K(0x40); s.w(e + 0xeb8, l); s.wi(e + 0xeb0, 3); s.wi(e + 0xf18, 1); one = K(0x300); s.w(l + 8, one); x = K(0x10); s.w(one + 0x220, x); t = K(0x80); s.w(x, t); s.w(t + 0x40, s.runs)
        s.actors = []
        for a in c['actors']:
            p = K(0x700); s.wi(p + 0x10, a['id']); s.wi(p + 0x5d0, NAN); s.wi(p + 0x5e0, NAN); s.wb(p + 0x5bc, a['kind']); s.wb(p + 0x5ec, a['flags']); parts = K(0x600); s.w(p + 0x228, parts)
            if a['query']: s.w(p + 0x5c0, K(0x80))
            lod = K(0x200) if a['lod'] else 0; s.w(parts + 0xb0, lod); brain = K(0x3000) if a['brain'] else 0; s.w(parts + 0x158, brain); s.w(parts + 0x440, K(0x100) if a['holder'] else 0); s.actors.append((p, parts, lod, brain))
    def actor(s, k, d):
        p, parts, lod, brain = s.actors[k]; s.now = d; s.cave = d['cave']; s.after = d['after']; s.log = []; info = 0; q = s.q(p + 0x5c0); s.link = s.q(parts + 0x440) + 0x70; s.valid = {True: d['holds'], False: d['parent']}
        if d['info'] is not None: info = s.keep(bytes(0x200)); s.wi(info + 0x30, 2 if d['info'] else 0); s.wb(info + 0xf8, 7); s.wi(info + 0xe4, *bits_of(50.0)); s.wi(info + 0x12c, *bits_of(20.0)); s.wi(info + 0x124, *s.cave[:2])
        s.w(parts + WORLD, info); s.wi(p + 0x2b4, *d['at']); s.wi(p + 0x2c4, *bits_of(0)); s.wi(p + 0x2d0, *bits_of(1)); s.wi(p + 0x2dc, *bits_of(0)); s.wi(p + 0x5e0, *(d['was'] or [NAN, 0, 0])); s.wi(p + 0x3fc, d['mask']); s.wi(p + 0x5ac, d['off'] & 1 | (d['off'] >> 1 & 1) << 28); s.wi(p + 0x440, (d['off'] >> 2 & 1) << 20)
        if q: s.wi(q + 8, d['state']); s.wi(q + 0x54, *s.cave[:2]); s.wh(q + 0x44, 0x80); s.wb(q + 0x48, d['bytes'][0]); s.wb(q + 0x4c, d['bytes'][1])
        if lod: s.wi(lod + 0x5c, d['lod']); s.wb(lod + 0xbc, d['skips'])
        if brain: s.wi(brain + 0x58, d['mind']); s.wb(brain + 0x16ac + 0x10 * (d['mind'] if d['mind'] < 0x3a else 0), d['mark'])
        s.w(s.events + 0x58, s.event if d['event'] else 0); s.wi(s.frame + 0x154, d['frame']); s.call(CALC, p, d['how'])
        return '%x %s %d %d %s %s' % (s.q(p + 0x5c8), hx(s.ints(p + 0x5d0, 1 if s.ints(p + 0x5d0, 1)[0] == NAN else 3)), s.i(p + 0x5dc), s.b(p + 0x5ec), '%x' % (s.i(lod + 0x5c) & 0xffffffff) if lod else '-', ', '.join(s.log))
    def run(s, c):
        s.scene(c); out = []; m = s.m
        for f in c['frames']:
            for a in f['load']: out.append(s.add_area(a))
            s.wi(m + 0x438, *(f['player'] or [NAN, 0, 0])); g = f['cave']; s.wi(m + 0x448, *g[:4]); s.wb(m + 0x458, g[4]); s.wb(m + 0x568, g[5]); s.call(UPDATE, m); out.append(s.state())
            for k, d in f['actors']: out.append(s.actor(k, d))
        return out

def make(seed, k):
    c = C.make('actors %s' % seed, k * 2, None); r = random.Random('actor %s %s' % (seed, k)); boxes = [a for f in c['frames'] for a in f['load']]; ids = [(r.getrandbits(32), r.getrandbits(32)) for _ in range(2)]; c['caves'] = [(*i, *bits_of(r.uniform(0, 20))) for i in ids]; c['places'] = []
    c['actors'] = [dict(id=r.randrange(2000), kind=r.choice([5, 5, 0, 1]), flags=r.choice([0, 0, 0, 8, 32]), query=r.random() < .3, lod=r.random() < .75, brain=r.random() < .4, holder=r.random() < .4) for _ in range(4)]; now = r.randrange(1000); at = [None] * 4; frames = []
    def spot():
        if boxes and r.random() < .9: a = r.choice(boxes); p = floats(*a['transform'][9:]); z = max(floats(*a['scale'])); return [x + r.uniform(-1.1, 1.1) * z for x in p]
        return [r.uniform(-500, 500) for _ in range(3)]
    for f in c['frames'] * r.randint(1, 3):
        now += r.choice([1, 1, 1, 7]); f = dict(load=f['load'] if len(frames) < len(c['frames']) else [], player=f['player'], cave=[*r.choice(ids), *bits_of(r.choice([0, 1, 1, .5]), r.uniform(0, 50)), int(r.random() < .7), r.choice([0, 0, 0, 1, 2, 6, 6, 4])], actors=[])
        for j, a in enumerate(c['actors']):
            if at[j] is None or r.random() < .3: at[j] = spot()
            elif r.random() < .5: at[j] = [x + r.uniform(-1.3, 1.3) for x in at[j]]
            p = bits_of(*at[j]); was = [x + r.uniform(-.75, .75) for x in at[j]]
            for how in r.sample([0, 1, 2], r.randint(1, 3)):
                f['actors'].append((j, dict(how=how, at=p, was=bits_of(*was) if r.random() < .6 else None, body=p if r.random() < .6 else None, off=r.choice([0] * 12 + [1, 2, 4]), mask=r.choice([0, 0x80, 0xff, 0x7f, 0x180]), lod=r.choice([0, 0x1000, 0x1400, 0x400, 0x200, 0xffffebfb, 4]) if r.random() < .95 else r.getrandbits(32), skips=r.choice([0, 8, 0xf7, 0xff]),
                    mind=r.choice([0, 1, 0x39, 0x3a, 90]), mark=r.choice([0, 0, 0x7f, 0x80, 0xff]) if r.random() < .5 else 0, holds=int(r.random() < .5), parent=int(r.random() < .5), fight=int(r.random() < .1), event=int(r.random() < .3), runs=int(r.random() < .7), frame=now if r.random() < .5 else now - now % 10 + a['id'] % 10,
                    info=r.choice([None, 0, 1, 1]), state=r.choice([0, -2, -2, 1, -1]), after=r.choice([1, 0, -1, 2]), bytes=[r.randrange(256), r.randrange(256) if r.random() < .5 else r.randrange(20)], cave=[*r.choice(ids), *bits_of(r.uniform(0, 30), r.uniform(0, 20))])))
        frames.append(f)
    c['frames'] = frames; return c

EXE = None
def work(job):
    global EXE; seed, k = job; EXE = EXE or Actors(); c = make(seed, k)
    return json.dumps(dict(k=k, actors=1, c=c, out=EXE.run(c)), separators=(',', ':'))
def main():
    path, out, cases, seed = sys.argv[1:5]; n = int(sys.argv[5]) if len(sys.argv) > 5 else 1; t = time.time()
    with multiprocessing.Pool(n, load_image, (path,)) as p, gzip.GzipFile(out, 'wb', mtime=0) as g:
        for line in p.imap(work, [(seed, k) for k in range(int(cases))], 4): g.write(line.encode() + b'\n')
    print(cases, 'cases', '%.0f s' % (time.time() - t))
if __name__ == '__main__': main()
