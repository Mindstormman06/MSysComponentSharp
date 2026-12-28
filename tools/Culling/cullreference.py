# Has the TotK 1.2.1 exe decide what is hidden, for tools/MSysComponentSharp.Verify --cull. The areas of the maps: AreaCullingMgr::loadCullingArea, update, updateConnectedAreas, updatePosRot, getCullingStatus, checkIsActive and
# the function that gives the areas of a map back. What stands in: the reading of the margins, the bools of the game data and what the physics know of caves. Their answers are made up here.
# With a list of the areas of the game (MSysComponentSharp.Verify --cullareas) half of the cases are made of real areas that are near each other.
# usage: cullreference.py <main121> <output .txt.gz> <cases> <seed> [processes] [areas.txt]
import gzip, json, math, multiprocessing, os, random, struct, sys, time
HERE = os.path.dirname(os.path.abspath(__file__)); sys.dont_write_bytecode = True; sys.path.insert(0, os.path.join(HERE, '..', '..', '..', 'MSysEngineSharp', 'tools', 'ModuleTables'))
import runnerexe as R
from runnerexe import *

LOAD, UPDATE, UNLOAD, STATUS, HIDDEN, SHOWN, PLACE = 0x710077623c, 0x7100c2f9f4, 0x710280222c, 0x7100c1bd6c, 0x710083f014, 0x7100aee134, 0x71008203f8
ITER, BOOL_KEY, FLOAT, SUBMIT, INTERIOR, EXTERIOR = 0x710075aa4c, 0x7100775bd8, 0x71007fbc94, 0x710083aee0, 0x71009ddd98, 0x7100637544
GET_BOOL, GET_BOOL_EXP, DATA = 0x7104631508, 0x7104631500, 0x710462e3d8
POOL, NODES = 640, 32
f32 = lambda v: struct.unpack('<f', struct.pack('<f', v))[0]; bits_of = lambda *v: [struct.unpack('<I', struct.pack('<f', x))[0] for x in v]; NAN = 0x7fc00000
floats = lambda *v: [struct.unpack('<f', struct.pack('<I', x))[0] for x in v]; hx = lambda v: ' '.join('nan' if x & 0x7fffffff > 0x7f800000 else '%x' % x for x in v)

def murmur(a, b):
    h = 0
    for k in (a, b): k = k * 0xcc9e2d51 & 0xffffffff; k = (k << 15 | k >> 17) & 0xffffffff; k = k * 0x1b873593 & 0xffffffff; h ^= k; h = (h << 13 | h >> 19) & 0xffffffff; h = (h * 5 + 0xe6546b64) & 0xffffffff
    h ^= 8; h ^= h >> 16; h = h * 0x85ebca6b & 0xffffffff; h ^= h >> 13; h = h * 0xc2b2ae35 & 0xffffffff; return h ^ h >> 16

class Base(R.RunnerExe):
    def __init__(s):
        super().__init__(); s.flags = {}; s.w(s.q(DATA), s.keep(bytes(0x40)))
    def replace(s, at, f): s.u.mem_write(at, code(0x58000049, 0xd61f0120) + struct.pack('<Q', s.trap(f)))
    def wi(s, a, *v): s.u.mem_write(a, struct.pack('<%dI' % len(v), *[x & 0xffffffff for x in v]))
    def wb(s, a, *v): s.u.mem_write(a, bytes(x & 0xff for x in v))
    def wh(s, a, v): s.u.mem_write(a, struct.pack('<H', v & 0xffff))
    def ints(s, a, n): return list(struct.unpack('<%dI' % n, s.u.mem_read(a, 4 * n)))
    def half(s, a): return struct.unpack('<h', s.u.mem_read(a, 2))[0]
    def flag(s, exp):
        v = s.flags.get((s.x(2) & 0xffffffff, exp)); 
        if v is not None: s.wb(s.x(1), v)
        s.ret(int(v is not None))

class Areas(Base):
    def __init__(s):
        super().__init__(); s.margins = {}
        for p, e in ((GET_BOOL, False), (GET_BOOL_EXP, True)): s.w(p, s.trap(lambda e=e: s.flag(e)))
        s.replace(ITER, s._iter); s.replace(BOOL_KEY, s._bool); s.replace(FLOAT, s._float); s.replace(SUBMIT, lambda: s.wi(s.x(0) + 8, s.after))
        s.replace(INTERIOR, lambda: s.u.reg_write(UC_ARM64_REG_S0, s.cave[2])); s.replace(EXTERIOR, lambda: s.u.reg_write(UC_ARM64_REG_S0, s.cave[3]))
        s.mark = s.area
    def key(s, a): d = bytes(s.u.mem_read(a, 32)); return d[:d.index(b'\0')].decode()
    def _iter(s): v = s.dynamic.get(s.key(s.x(2))); s.current = v; s.ret(int(v is not None))
    def _float(s): s.wi(s.x(1), s.current[s.x(2) & 0xffffffff]); s.ret(1)
    def _bool(s): v = s.dynamic.get(s.key(s.x(2))); v is not None and s.wb(s.x(1), v); s.ret(int(v is not None))

    def scene(s, c):
        s.u.mem_write(s.mark, bytes(max(s.area - s.mark, 0))); s.area = s.mark; s.flags = {}; m = s.m = s.keep(bytes(0x600)); s.maps = c['maps']
        L = [s.keep(bytes(0x20)) for _ in range(32)]; [s.w(a, b) for a, b in zip(L, L[1:] + [0])]; s.w(m + 0x20, L[0]); s.wi(m + 0x34, 32); s.wi(m + 0x438, NAN)
        s.w(m + 0x480, m + 0x480, m + 0x480); N = s.keep(bytes(0x140 * NODES)); [s.w(N + 0x140 * k, N + 0x140 * (k + 1) if k + 1 < NODES else 0) for k in range(NODES)]; s.w(m + 0x498, N)
        for free, base in ((0x4c8, 0x4d0), (0x4d8, 0x4e0)):
            a = s.keep(bytes(0x70 * POOL + 0x10)); a = a + 15 & ~15; [s.w(a + 0x70 * k, a + 0x70 * (k + 1) if k + 1 < POOL else 0) for k in range(POOL)]; s.w(m + free, a); s.w(m + base, a)
        for o in (0x4e8, 0x4f8): s.wi(m + o, c['maps']); s.w(m + o + 8, s.keep(b'\xff' * (2 * c['maps'] + 6)))
        t = {}; n = 2 * len(c['caves']); T = [(0, 0)] * n
        for a, b, d in c['caves']:
            h = murmur(a, b); k = h % n if h else 0
            while h and T[k][0] not in (0, h): k = (k + 1) % n
            if h and T[k][0] == 0: T[k] = h, d
        if n: s.w(m + 0x558, s.keep(b''.join(struct.pack('<2I', *e) for e in T))); s.wi(m + 0x564, n)
        s.places = []
        for p in c['places']:
            a = s.keep(bytes(0x30)); s.wi(a + 0x10, NAN); s.wb(a + 0x2c, p['flags'])
            if p['query']: s.w(a, s.keep(bytes(0x80)))
            s.places.append(a)
    def add_area(s, a):
        """What InitPreActorMapData does around loadCullingArea."""
        m = s.m; x, y = s.q(m + 0x4c8), s.q(m + 0x4d8)
        if not x: return 'full'
        s.w(m + 0x4c8, s.q(x)); s.w(m + 0x4d8, s.q(y)); p = s.keep(bytes(0x100)); T = a['transform']
        s.wi(p + 0x40, *T[9:]); s.wi(p + 0x4c, *T[:9]); s.wi(p + 0x70, *a['scale']); s.wi(p + 0x14, a['bits']); s.wi(p + 0xc, a['flag']); s.w(p + 0x88, a['hash']); s.wi(p + 0xa4, a['map']); s.dynamic = a['dynamic']; s.call(LOAD, m, x, y, p, s.keep(bytes(0x20)))
        for z, base, heads in ((x, 0x4d0, 0x4f0), (y, 0x4e0, 0x500)): h = s.q(m + heads) + 2 * a['map']; s.wh(z + 0x64, s.half(h)); s.wh(h, (z - s.q(m + base)) // 0x70)
        s.wi(m + 0x508, s.i(m + 0x508) + 1); return hx(s.ints(x, 0x18 + 1)[:19]) + ' ' + hx(s.ints(x + 0x5c, 2)) + ' | ' + hx(s.ints(y, 19)) + ' ' + hx(s.ints(y + 0x5c, 2)) + ' ' + str(s.b(x + 0x6c))
    def unload(s, k): p = s.keep(bytes(0x10)); q = s.keep(bytes(0x100)); s.w(p + 8, q); s.wi(q + 0xa4, k); s.call(UNLOAD, s.m, p)
    def state(s):
        m = s.m; active = []; L = [s.q(m + 0x18)]
        while L:
            a = L.pop()
            if a: active.append(s.q(a + 0x18)); L += [s.q(a), s.q(a + 8)]
        hidden = []; base = s.q(m + 0x4d0)
        for k in range(s.maps):
            i = s.half(s.q(m + 0x4f0) + 2 * k)
            while i >= 0: hidden.append(str(s.b(base + 0x70 * i + 0x6c) >> 3 & 1)); i = s.half(base + 0x70 * i + 0x64)
        nodes = []; a = s.q(m + 0x488)
        while a != m + 0x480:
            q, cap, start, n = s.q(a + 0x28), s.i(a + 0x30), s.i(a + 0x34), s.i(a + 0x38); nodes.append('%x:%d,%d:%s' % (s.q(s.q(a + 0x10) + 0x50), s.i(a + 0x18), s.half(a + 0x1c), ','.join('%x' % s.q(q + 8 * ((start + j) % cap)) for j in range(n)))); a = s.q(a + 8)
        return '%d %s %s %s' % (s.i(m + 0x508), ','.join('%x' % x for x in sorted(active)), ''.join(hidden), ' '.join(sorted(nodes)))
    def place(s, a, d):
        q = s.q(a); info = 0; s.cave = d['cave']; s.after = d['after']
        if d['info'] is not None:
            info = s.keep(bytes(0x200)); known, other = d['info']; s.wi(info + 0x30, 2 if known else 0); s.wb(info + (0xb0 if other else 0xf8), 7); s.wi(info + 0xe4, *bits_of(5.0 if other else 50.0)); s.wi(info + 0x12c, *bits_of(20.0)); s.wi(info + (0xdc if other else 0x124), *s.cave[:2])
        if q: s.wi(q + 8, d['state']); s.wi(q + 0x54, *s.cave[:2]); s.wh(q + 0x44, 0x80 if d['bytes'][0] is not None else 0); s.wb(q + 0x48, d['bytes'][0] or 0); s.wb(q + 0x4c, d['bytes'][1])
        w = s.keep(bytes(0x40)); s.wi(w, *d['at']); s.wi(w + 0x20, *bits_of(0, 1, 0)); s.wb(w + 0x30, d['kind']); s.call(PLACE, s.m, a, w, w + 0x20, info, w + 0x30)
        return '%x %s %d %d %d%d' % (s.q(a + 8), hx(s.ints(a + 0x10, 1)) if s.ints(a + 0x10, 1)[0] & 0x7fffffff > 0x7f800000 else hx(s.ints(a + 0x10, 3)), s.i(a + 0x1c), s.b(a + 0x2c), s.call(HIDDEN, s.m, a) & 1, s.call(SHOWN, s.m, a) & 1)
    def run(s, c):
        s.scene(c); out = []; m = s.m
        for f in c['frames']:
            for k in f['unload']: s.unload(k)
            for a in f['load']: out.append(s.add_area(a))
            for h, e, v in f['flags']: s.flags[h, bool(e)] = v
            s.wi(m + 0x438, *(f['player'] or [NAN, 0, 0])); g = f['cave']; s.wi(m + 0x448, *g[:4]); s.wb(m + 0x458, g[4]); s.wb(m + 0x568, g[5])
            s.call(UPDATE, m); out.append(s.state()); w = s.keep(bytes(0x20))
            for p in f['ask']: s.wi(w, *p); out.append(str(s.call(STATUS, m, w, 0) & 0xff))
            for k, d in f['places']: out.append(s.place(s.places[k], d))
        return out

def turn(r):
    a, b, c = [r.uniform(-math.pi, math.pi) if r.random() < .8 else 0 for _ in range(3)]
    if r.random() < .6: a = c = 0
    sa, ca, sb, cb, sc, cc = math.sin(a), math.cos(a), math.sin(b), math.cos(b), math.sin(c), math.cos(c)
    return [cb * cc, sa * sb * cc - ca * sc, ca * sb * cc + sa * sc, cb * sc, sa * sb * sc + ca * cc, ca * sb * sc - sa * cc, -sb, sa * cb, ca * cb]
def make(seed, k, real):
    r = random.Random('%s %s' % (seed, k)); maps = r.randint(1, 8); center = [r.uniform(-4000, 4000), r.uniform(-300, 1500), r.uniform(-4000, 4000)]; spread = r.choice([20, 60, 200, 700]); areas = []; flags = [r.getrandbits(32) | 1 for _ in range(6)]
    if real and k % 2:
        a = r.choice(real); center = floats(*a['transform'][9:]); near = sorted(real, key=lambda b: math.dist(floats(*b['transform'][9:]), center))[:r.randint(2, 40)]; spread = max(5, min(300, max(math.dist(floats(*b['transform'][9:]), center) for b in near[:12])))
        for b in near: b = dict(b); b['map'] = r.randrange(maps); b['flag'] = b['flag'] and r.choice(flags); areas.append(b)
    else:
        for _ in range(r.choice([1, 3, 8, 25, 60, 60, 700 if r.random() < .06 else 40])):
            size = r.choice([3, 10, 40]); d = {}
            for n in ('MarginPositive', 'MarginNegative'):
                if r.random() < .4: d[n] = bits_of(*[r.choice([0, -1, r.uniform(0, 30)]) for _ in range(3)])
            if r.random() < .8: d['IsConnectNeighborArea'] = int(r.random() < .85)
            areas.append(dict(transform=bits_of(*turn(r), *[c + r.uniform(-spread, spread) * (.3 if j == 1 else 1) for j, c in enumerate(center)]), scale=bits_of(*[r.uniform(.5, 1) * size for _ in range(3)] if r.random() < .97 else [size, 0, size]), hash=r.getrandbits(64), flag=r.choice(flags) if r.random() < .3 else 0, bits=r.getrandbits(2), map=r.randrange(maps), dynamic=d))
    if k % 25 == 8: # more in one place than an area can have as neighbours
        areas = [dict(transform=bits_of(*turn(r), *[c + r.uniform(-8, 8) for c in center]), scale=bits_of(*[r.uniform(30, 40)] * 3), hash=r.getrandbits(64), flag=0, bits=0, map=r.randrange(maps), dynamic=dict(IsConnectNeighborArea=1)) for _ in range(48)]; spread = 20
    ids = [(r.getrandbits(32), r.getrandbits(32)) for _ in range(4)]; caves = [(*r.choice(ids), *bits_of(r.uniform(0, 40))) for _ in range(r.randint(0, 5))]
    places = [dict(flags=r.choice([0, 0, 0, 32, 4, 8, 16, 12, 36]), query=r.random() < .5) for _ in range(4)]; at = [c + r.uniform(-spread, spread) * .5 for c in center]
    def spot():
        if r.random() < .75: a = r.choice(areas); p = floats(*a['transform'][9:]); z = max(floats(*a['scale'])); return bits_of(*[x + r.uniform(-1.6, 1.6) * z for x in p])
        return bits_of(*[c + r.uniform(-spread, spread) for c in center])
    left = list(areas); r.shuffle(left); gone = []; frames = []; first = True
    for _ in range(r.randint(3, 14)):
        n = len(left) if first and r.random() < .7 else r.randint(0, 4) if first or r.random() < .2 else 0; first = False; load, left = left[:n], left[n:]
        if r.random() < .5: at = [x + r.uniform(-3, 3) for x in at]
        elif r.random() < .5: at = floats(*spot())
        frames.append(dict(unload=[r.randrange(maps)] if r.random() < .08 else [], load=load, flags=[(h, e, r.randint(0, 1)) for h in flags for e in (0, 1) if r.random() < .12], player=bits_of(*at) if r.random() < .96 else None,
            cave=[*r.choice(ids), *bits_of(r.choice([0, 1, .005, .5, .995, .0078125, .9921875]), r.uniform(0, 50)), int(r.random() < .8), r.choice([0, 0, 0, 1, 2, 6])], ask=[spot() for _ in range(3)],
            places=[(j, dict(at=spot(), info=(int(r.random() < .85), r.randint(0, 1)) if r.random() < .5 else None, state=r.choice([0, -2, -2, 1, -1]), after=r.choice([1, 0, -1, 2]), bytes=[r.randrange(256) if r.random() < .8 else None, r.randrange(256) if r.random() < .5 else r.randrange(20)],
                cave=[*r.choice(ids), *bits_of(r.uniform(0, 60), r.uniform(0, 20))], kind=r.choice([5, 5, 0, 1, 6]))) for j in range(4) if r.random() < .7]))
    return dict(maps=maps, caves=caves, places=places, frames=frames)

EXE = None
def work(job):
    global EXE; seed, k, real = job; EXE = EXE or Areas(); c = make(seed, k, REAL)
    return json.dumps(dict(k=k, c=c, out=EXE.run(c)), separators=(',', ':'))
REAL = []
def start(path, real):
    global REAL; load_image(path); REAL = [json.loads(l) for l in open(real)] if real else []
def main():
    path, out, cases, seed = sys.argv[1:5]; n = int(sys.argv[5]) if len(sys.argv) > 5 else 1; real = sys.argv[6] if len(sys.argv) > 6 else None; t = time.time()
    with multiprocessing.Pool(n, start, (path, real)) as p, gzip.GzipFile(out, 'wb', mtime=0) as g:
        for line in p.imap(work, [(seed, k, None) for k in range(int(cases))], 4): g.write(line.encode() + b'\n')
    print(cases, 'cases', '%.0f s' % (time.time() - t))
if __name__ == '__main__': main()
