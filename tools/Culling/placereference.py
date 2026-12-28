# Has the TotK 1.2.1 exe decide what is hidden by place, for tools/MSysComponentSharp.Verify --cull: SystemCullingMgr::updateCullingConfig, isCulled, update, reset and the two questions that the searches of the map ask besides,
# at and around the places that the exe knows. Everybody that the SystemCullingMgr talks to is a plain piece of memory here, and the game data are tables with made-up values.
# usage: placereference.py <main121> <output .txt.gz> <cases> <seed> [processes]
import cullreference as C
from cullreference import *

CONFIG, CULLED, FRAME, RESET, APART, THREE, EVENT_NAME, AUTO_ON = 0x710108c894, 0x71013f21fc, 0x7100875978, 0x7101161c48, 0x71011fcffc, 0x71013f2588, 0x7100dab1bc, 0x7100efef88
# 0xd2a685e4 is always there: without it the exe looks at a value that it has not written.
EXPS = [0x6675b10, 0xae51bba7, 0xc10ec66a, 0x5f8eca3b, 0x35026f0a, 0xcbc9b667, 0xcc417831, 0xcd97b8e, 0x5489421a, 0xd42e084, 0x32a14f9a, 0x47797fa0, 0xbbe2bfc1, 0xaa99052, 0x4fdb1c3a, 0x78b2e96a, 0x261d0bb9, 0xb3aad7cb, 0x4abf8482, 0xf39da6c3, 0x66972980]
BOOLS = [0x29e0a2f2, 0x924997c1, 0xac7fb697, 0xf31a08f8, 0xc03a9e1e, 0x219c95e9, 0x77540afa, 0xbce26e25, 0xf8372a80, 0x72a87828, 0xc628b696]
ENUMS = {0xeea87aec: 0x24cfd08f, 0x16c8291d: 0x576277fa, **{h: 0xffa8da63 for h in (0xefee5400, 0x44ee974f, 0x4fc6f080, 0xcf8f7ff4, 0x9018a86f, 0x5c74e434, 0xa8279e61)}}
HASHES = [0x8d432758df151371, 0xa68cdb700008a1b5, 0xd994b3861658a6ba, 0xdddf737d2a5f7b0f, 0x2523101c04ea2c9e, 0x30350cbaeaaff8d9, 0x3c860e18b23caf0f, 0x3d6c327ae80d028b, 0x7070f9cc211774c9, 0x80966b8073ea88e3, 0x8aba912775cfeef1, 0x985f8e9cdbdd7ff6, 0xd848156ba98522b9, 0x764febda00a99935, 0, 1]
SPOTS = [(2940, 115, 3490, 160), (-3220, 180, 2550, 150), (-3831, 95, 2678, 200), (-3851, 135, 2928, 110), (-3851, 200, 2928, 130), (-260, 460, -1062, 60), (-4517, 200, 3611, 160), (-4517, 260, 3611, 60), (-4447, 100, 3540, 60), (-4517, 100, 3611, 320), (-254, 225, -930, 330), (1300, -580, -2850, 260), (1454, -740, -3174, 60),
    (1200, -567, -2900, 200), (1580, -510, -2850, 120), (-2870, 1780, -3010, 280), (-2870, 1600, -3010, 170), (3380, 1880, -730, 210), (3370, 1850, -730, 65), (-254, 157, -98, 80), (-254, 157, -98, 140), (-255, 180, -150, 25), (-255, 180, -150, 45), (3315, 250, -495, 140), (1820, 230, 1000, 130), (-252, -2150, -734, 380), (-252, -1380, -734, 300), (-2535, 325, 628, 120),
    (-435, 170, 610, 160), (2258, 150, 1808, 160), (2421, 550, -2963, 105), (3003, 400, -1174, 160), (-60, 150, 3465, 140), (-1820, 390, -2240, 105), (-3831, 95, 2678, 190), (0, 50, 0, 4000), (1580, -510, -2850, 1500)]

class System(Base):
    def __init__(s):
        super().__init__(); P = lambda a: s.q(0x7100000000 + a); new = lambda n: s.keep(bytes(n))
        for p, e in ((GET_BOOL, False), (GET_BOOL_EXP, True)): s.replace(s.q(p), lambda e=e: s.flag(e))
        s.call(0x71010c0b78); s.said = []; s.g = new(0x400); s.w(s.q(DATA), s.g); s.vals = {}
        for at, count, size, stride in ((0x10, 0x10, 0x2c, 0x18), (0x250, 0x250, 0x26c, 0x38)): s.vals[at] = new(stride * 0x40); s.wi(s.g + count, 0x40); s.w(s.g + at + 8, s.vals[at]); s.vals[at, 't'] = new(0x200); s.w(s.g + at + 0x10, s.vals[at, 't']); s.wi(s.g + size, 0x40)
        s.m = new(0x100); s.w(P(0x46302e0), s.m); o = s.o = {}
        for name, p, n in (('swarm', 0x4634a80, 0x7900), ('physics', 0x462e120, 0x1100), ('terrain', 0x462efb0, 0xa00), ('caves', 0x4630030, 0x1500), ('forest', 0x4630028, 0x100), ('grass', 0x462f4c0, 0x300), ('world', 0x462e148, 0x2400), ('lod', 0x462e818, 0x100), ('gfx', 0x462e188, 0x200), ('gsys', 0x462f3a0, 0x100), ('scene', 0x462e180, 0x500)): o[name] = new(n); s.w(P(p), o[name]); o[name, 'at'] = P(p)
        o['land'] = new(0x300); s.w(o['terrain'] + 0x70, o['land']); s.wb(o['terrain'] + 0x948, 2); o['g1'] = new(0xd00); s.w(o['gfx'] + 0x128, o['g1']); o['g2'] = new(0x4a00); a = new(8); s.w(a, o['g2']); s.w(o['gsys'] + 0x48, a)
        L = new(0x200); c = new(0x60); s.w(o['scene'] + 0x1e8, c); s.wi(c + 0x50, 0x33); s.w(c + 0x58, L); s.w(P(0x462dee0), new(0x100))
        for i, n, size in ((0x32, 'areas', 0x600), (0xf, 'auto', 0x100), (0x16, 'follow', 0x1000)): o[n] = new(size); e = new(8); v = new(8); s.w(e, v); s.w(v, s.trap(lambda n=n: s.ret(s.o[n]))); s.w(L + 8 * i, e)
        for p in (0x4631260, 0x4635bc0, 0x4632d48, 0x46302c0): s.wb(P(p), 1)
        a = new(0x10); b = P(0x46302c8); s.wi(b, 1); s.wi(a, 0xb); s.w(b + 8, a); s.name = new(0x40); s.namep = new(8); s.w(s.namep, s.name)
        def told(): s.said.append('actor %d' % (s.b(s.q(s.q(s.q(s.x(1)))) + 0x31) >> 2 & 1)); s.ret(0)
        def clear(): s.said.append('clear'); s.ret(1)
        s.replace(0x710198b6c8, told); s.replace(0x71019536d8, clear); s.replace(EVENT_NAME, lambda: s.ret(s.namep)); s.replace(AUTO_ON, lambda: s.ret(0)); s.w(o['areas'] + 0x558, new(0x20)); s.mark = s.area
    def table(s, at, values, put):
        t = s.vals[at, 't']; s.u.mem_write(t, bytes(0x200)); T = [0] * 0x40
        for i, (h, v) in enumerate(sorted(values.items())):
            k = h % 0x40
            while T[k]: k = (k + 1) % 0x40
            T[k] = h; s.wi(t + 8 * k, h, i); put(i, v)
    def run(s, c):
        s.area = s.mark; o = s.o; m = s.m; out = []; s.u.mem_write(m, bytes(0x100)); s.wi(o['physics'] + 0x1028, 0); s.wi(o['auto'] + 0x48, 0); s.wb(o['auto'] + 0x1a, 0); s.wi(o['g2'] + 0x49d0, 0x10000); s.wi(o['swarm'] + 0x7880, 1)
        F = lambda a, n=1: hx(s.ints(a, n)); w = s.keep(bytes(0x40))
        for f in c['frames']:
            s.flags = {(h, True): v for h, v in f['exps']}; s.flags.update({(h, False): v for h, v in f['bools']})
            s.table(0x10, dict(f['bools']), lambda i, v: s.wb(s.vals[0x10] + 0x18 * i + 0x16, v)); s.table(0x250, dict(f['enums']), lambda i, v: s.wi(s.vals[0x250] + 0x38 * i + 0x1c, v))
            st = s.half(m + 0x18) & 0xffff; s.wh(m + 0x18, st & ~0x140 | f['state']); s.wb(m + 0x1a, f['stop']); s.wi(o['swarm'] + 0x7884, f['swarm'][0]); s.wb(o['swarm'] + 0x7888, f['swarm'][1]); s.wb(o['swarm'] + 0x1224, f['swarm'][2])
            if f['reset']: s.call(RESET, m)
            if f['config']: s.wi(w, *f['at']); s.call(CONFIG, m, w)
            k = s.b(m + 0x9c); a = m + 0x1c + 0x40 * k; out.append('%d %x %s %s' % (k, s.i(a + 0x30) & 0xffffffff, F(a, 12), F(a + 0x34, 3)))
            for p, h in f['ask']: s.wi(w + 0x10, *p); s.wi(w, *s.ints(a + 0x34, 3)); out.append('%d%d%d' % (s.call(CULLED, m, w + 0x10, HASHES[h]) & 1, s.call(APART, 0, w, w + 0x10) & 1, s.call(THREE, 0, w + 0x10) & 1))
            A = o['areas']; g = f['cave']; s.wi(A + 0x438, *(f['player'] or [NAN, 0, 0])); s.wi(A + 0x448, 5, 6, *g[:2]); s.wb(A + 0x458, g[2]); s.wb(A + 0x568, g[3]); s.wi(A + 0x564, 1 if g[4] is not None else 0)
            if g[4] is not None: s.wi(s.q(A + 0x558), murmur(5, 6), g[4])
            s.u.mem_write(s.name, f['event'].encode() + b'\0'); s.said = []; s.call(FRAME, m)
            u = lambda k, a: s.ints(o[k] + a, 1)[0]; b = lambda k, a: s.b(o[k] + a)
            out.append('%x %d | %d%d%d%d %d%d %d %d | %d %d %s | %d%d | %d %d %s | %d %d | %d' % (s.half(m + 0x18) & 0xffff, u('swarm', 0x7880), b('land', 0x2c4) & 1, b('caves', 0x1475), b('caves', 0x138b), b('caves', 0x138c), b('forest', 0xdb), b('forest', 0xdc), u('grass', 0x2b0) >> 9 & 1, u('physics', 0x1028) >> 1 & 1,
                b('auto', 0x1a) >> 1 & 1, b('auto', 0x4a), ' '.join(s.said), u('world', 0x940) >> 2 & 1, u('follow', 0xf38) >> 2 & 1, u('lod', 0x8c) - (u('lod', 0x8c) >> 31 << 32), u('lod', 0x90), F(o['lod'] + 0x94), u('g1', 0xca4) >> 25 & 1, u('g2', 0x49d0) >> 16 & 1, s.b(m + 0x9d)))
        return out

def make(seed, k):
    r = random.Random('%s system %s' % (seed, k)); frames = []; near = r.choice(SPOTS); some = lambda keys, p, q: [(h, int(r.random() < q)) for h in keys if r.random() < p]
    def spot(c, more=1.0): x, y, z, d = c; return bits_of(x + r.uniform(-d, d) * more, y + r.uniform(-d, d) * more * r.choice([.2, 1, 1]), z + r.uniform(-d, d) * more)
    q = r.choice([.2, .5, .8]); p = r.choice([.5, .9, 1])
    for _ in range(r.randint(2, 6)):
        if r.random() < .15: near = r.choice(SPOTS)
        if r.random() < .3: q = r.choice([.2, .5, .8])
        at = spot(near); frames.append(dict(exps=[(0xd2a685e4, int(r.random() < q))] + some(EXPS, p, q), bools=some(BOOLS, p, 1 - q), enums=[(h, v if r.random() < .12 else r.getrandbits(32)) for h, v in ENUMS.items() if r.random() < .9], state=r.choice([0, 0, 0, 0, 0, 0x100, 0x40]), stop=r.choice([0, 0, 0, 0, 0, 0, 4, 2]), swarm=[*bits_of(r.choice([0, 4.9, 5, 9.9, 10, 20])), int(r.random() < .7), r.choice([0, 0, 8])],
            reset=r.random() < .06, config=r.random() < .85, at=at, ask=[(spot(near if r.random() < .8 else r.choice(SPOTS), r.choice([.3, 1, 1.5])), r.choice([r.randrange(len(HASHES)), 15])) for _ in range(12)], player=at if r.random() < .95 else None,
            cave=[*bits_of(r.choice([0, .9921875, .99, 1]), r.uniform(0, 300)), int(r.random() < .8), r.choice([0, 0, 1]), bits_of(r.uniform(0, 200))[0] if r.random() < .7 else None], event=r.choice(['', '', 'DmT_GE_StoneMind', 'Dm_GE_0026', 'Dm_GE_0027', 'DmT_GE_StoneMin'])))
    return dict(frames=frames)

SYS = None
def work(job):
    global SYS; seed, k = job; SYS = SYS or System(); c = make(seed, k); return json.dumps(dict(k=k, system=c, out=SYS.run(c)), separators=(',', ':'))
def main():
    path, out, cases, seed = sys.argv[1:5]; n = int(sys.argv[5]) if len(sys.argv) > 5 else 1; t = time.time()
    with multiprocessing.Pool(n, C.start, (path, None)) as p, gzip.GzipFile(out, 'wb', mtime=0) as g:
        for line in p.imap(work, [(seed, k) for k in range(int(cases))], 4): g.write(line.encode() + b'\n')
    print(cases, 'cases', '%.0f s' % (time.time() - t))
if __name__ == '__main__': main()
