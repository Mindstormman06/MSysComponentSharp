# Has the TotK 1.2.1 exe make blackboards (engine::component::BlackboardComponent::postInitialize, 0x71008874f0, on parameter documents that the exe itself reads), then write, reset and
# share values in them, and writes what is in them after each step, for tools/MSysComponentSharp.Verify --blackboard.
# "real" cases have the tables of the actors of the game (MSysComponentSharp.Verify --sets writes which), "made" cases have made-up tables: names that come twice, texts that are too long, more than
# 256 entries of a kind, all kinds of values. The values that are written are made up in both.
# usage: blackboardreference.py <main121> <documents.pkl of MSysROMSharp/tools/ParamSchema/collect.py> <sets.txt> <output .txt.gz> <made-up cases> <seed> [processes] [every nth set]
import base64, gzip, json, math, multiprocessing, os, pickle, random, struct, sys, time
HERE = os.path.dirname(os.path.abspath(__file__)); ROM = os.path.join(HERE, '..', '..', '..', 'MSysROMSharp'); sys.path.insert(0, os.path.join(ROM, 'tools', 'ParamSchema'))
import ppexe as P, ppref
from ppexe import *

POST_INITIALIZE, POST_CALC, NEEDS = 0x71008874f0, 0x7102ae2fbc, 0x40
COMPLETE, CONTAIN_HEAP = 0x71007bc5c4, 0x710462deb0       # GeneralFormatBinder::complete: waits for a file
APPLY, PARSE, RESET, WRITE_SHARED, CUSTOM_LIST = 0x710089144c, 0x71008903c8, 0x71011ebf2c, 0x71015799d4, 0x7102431430
# bb::OverwriteParam::set... cuts the names
KINDS = [None, 'String', 'S32', 'F32', 'Bool', 'Vec3f', 'Ptr', 'S8', 'S16', 'S64', 'U8', 'U16', 'U32', 'U64', 'F64', 'Vec3i', 'Clr4f', 'Mtx33f', 'Mtx34f', 'Quatf', 'CustomType']
FORM = [None, None, '<i', '<I', '<B', '<3I', '<Q', '<b', '<h', '<q', '<B', '<H', '<I', '<Q', '<Q', '<3i', '<4I', '<9I', '<12I', '<4I', '<Q']      # floats as their bits
SET_HASH = {2: 0x7101178a40, 4: 0x71006b3948, 12: 0x7100862cb0, 13: 0x7101739fb4, 3: 0x71006857a4}; SET_BOOL_KEY = 0x7101113810
GET_HASH = {1: 0x7100d3d30c, 2: 0x7101020e14, 3: 0x7100b11d5c}; GET_KEY = {1: 0x7101194094}; GET_PARAM = 0x710244eab8; BOOL_INDEX, BOOL_OR = 0x7101206f38, 0x7100e90124
ACCESS = {1: 0x7102457d60, 2: 0x7102457f04, 3: 0x710093c020, 4: 0x710245807c, 5: 0x71024581f8}
TYPES = ('Reference', 'String16', 'String32', 'String64', 'String128', 'String256'); TABLE, INFO = 'engine__component__BlackboardParamTable', 'engine__component__BlackboardInfo'
bits = lambda f: struct.unpack('<I', struct.pack('<f', f))[0]

def hash32(b):
    M = 0xffffffff; rot = lambda x, r: (x << r | x >> 32 - r) & M; h = 0; n = len(b)
    for i in range(0, n, 4):
        k = rot(int.from_bytes(b[i:i + 4], 'little') * 0xcc9e2d51 & M, 15) * 0x1b873593 & M; h ^= k
        if i + 4 <= n: h = (rot(h, 13) * 5 + 0xe6546b64) & M
    h ^= n; h ^= h >> 16; h = h * 0x85ebca6b & M; h ^= h >> 13; h = h * 0xc2b2ae35 & M; return h ^ h >> 16

class Boards(ppref.Reader):
    def __init__(s, schema):
        super().__init__(schema, False); ret = code(0xd65f03c0); s.marks = {}; s.resets = {}
        s.u.mem_write(COMPLETE, ret)
        make = s.stub(lambda x: s.object(0)); copy = s.stub(lambda x: s.marks.__setitem__(x[0], s.marks[x[1]])); reset = s.stub(lambda x: s.resets.__setitem__(x[0], s.resets[x[0]] + 1)); s.custom = s.put(struct.pack('<8Q', *[reset if i == 3 else copy if i == 2 else STUB for i in range(8)]))
        # the classes of custom values that the exe knows get a constructor that makes a marked object
        n = s.put(b'Nothing\0'); at = s.alloc(16); s.w(at, n); s.call(CUSTOM_LIST, at); s.classes = {}
        head = s.list_head(); step = s.i(head + 0x14); node = s.q(head + 8)
        while node != head: o = node - step; s.classes[s.i(o) & 0xffffffff] = o; s.w(o + 8, make, make); node = s.q(node + 8)
        s.u.ctl_flush_tb(); s.top = s.q(s.heap + 0x40)
    def list_head(s):
        d = bytes(s.u.mem_read(CUSTOM_LIST, 0x80)); w = struct.unpack('<32I', d); regs = {}
        for i, x in enumerate(w):                                                     # adrp/ldr of sCustomTypeListPtr
            if x & 0x9f000000 == 0x90000000: imm = (x >> 5 & 0x7ffff) << 2 | x >> 29 & 3; regs[x & 31] = (CUSTOM_LIST + 4 * i & ~0xfff) + (imm << 12)
            elif x & 0xffc00000 == 0xf9400000 and x >> 5 & 31 in regs and regs[x >> 5 & 31] > BASE + 0x4000000: p = regs[x >> 5 & 31] + (x >> 10 & 0xfff) * 8; v = s.q(p); return v if s.q(v) > HEAP or s.q(v) == v or s.i(v + 0x14) == 0x20 else s.q(v)
    def stub(s, f):
        a = s.put(code(0xd65f03c0)); s.u.hook_add(UC_HOOK_CODE, lambda u, *_: (lambda r: r is None or u.reg_write(X[0], r))(f([u.reg_read(X[i]) for i in range(4)])), begin=a, end=a); return a
    def object(s, mark): o = s.alloc(0x20); s.w(o, s.custom); s.marks[o] = mark; s.resets[o] = 0; return o
    def zero(s, n): return s.put(bytes(n))
    def string(s, t): return s.put(t.encode() + b'\0')
    def ref(s, t): a = s.alloc(16); s.w(a, s.string(t)); return a

    # ---- values
    def pack(s, k, v):
        if k == 1: return struct.pack('<Q', s.string(v))
        if k == 20: return struct.pack('<Q', s.object(v))
        return struct.pack(FORM[k], *v) if isinstance(v, list) else struct.pack(FORM[k], v)
    def overwrites(s, L, cap):
        """bb::OverwriteParam as its own functions fill it: they are not used here, as each kind has another one, but for the cut of the names (0x80 bytes), which is that of a FixedSafeString."""
        a = s.zero(200 * max(cap, 1)); p = s.zero(0x20); s.w(p, cap, a); s.u.mem_write(p + 0x10, struct.pack('<i', len(L)))
        for i in range(cap): s.w(a + 200 * i + 8, a + 200 * i + 0x14, 0x80)
        for i, (k, n, v) in enumerate(L):
            e = a + 200 * (i if i < cap else 0); s.u.mem_write(e, struct.pack('<i', k)); s.u.mem_write(e + 0x14, n.encode()[:127] + b'\0'); s.u.mem_write(e + 0x98, s.pack(k, v))
        return p
    def iter_(s, data):
        a = s.put(data); root = struct.unpack_from('<I', data, 12)[0]; it = s.zero(0x20); s.w(it, a, root | (data[root] if root else 0) << 32); return it

    # ---- what is in it
    def value(s, k, a):
        if k == 1: return s.u_bytes(s.q(a)).decode('utf8', 'replace').encode().hex() if s.q(a) else ''
        b = bytes(s.u.mem_read(a, struct.calcsize(FORM[k]))); v = struct.unpack(FORM[k], b)
        if k == 20: return '%d:%d' % (s.resets[v[0]], s.marks[v[0]]) if v[0] in s.resets else '!%x' % v[0]
        return ','.join('%x' % x for x in struct.unpack('<%dI' % (len(b) // 4), b)) if k in (3, 5, 14, 16, 17, 18, 19) else ','.join(map(str, v))
    def dump(s, bb):
        out = []; rd = lambda a, n: bytes(s.u.mem_read(a, n))
        for k in range(1, 21):
            t = bb if k == 1 else bb + 0x98 + 0x78 * (k - 2); n = s.i(t + 0x10); size = 8 if k == 1 else struct.calcsize(FORM[k]); names, vals, init = s.q(t + 8), s.q(t + 0x18), s.q(t + 0x28)
            if not n: continue
            flags = s.q(t + (0x78 if k == 1 else 0x58)); count = s.q(t + (0x88 if k == 1 else 0x68))
            for i in range(n):
                room = 0
                if k == 1: f = s.q(s.q(t + 0x58) + 8 * i); room = s.i(f + 8) if f else -1 if s.i(s.q(t + 0x48) + 4 * i) else 0
                out.append('%d.%d %s %d %d %d %s' % (k, i, s.u_bytes(s.q(names + 8 * i)).hex(), s.b(flags + i), s.b(count + i), room, s.value(k, vals + size * i) if room <= 0 or s.q(vals + 8 * i) == s.q(f) or getattr(s, 'direct', False) and s.q(vals + 8 * i) else 'unset'))
        return out
    def where(s, bb, k, a):
        """Which entry a pointer to a value belongs to."""
        t = bb if k == 1 else bb + 0x98 + 0x78 * (k - 2); size = 8 if k == 1 else struct.calcsize(FORM[k]); d = a - s.q(t + 0x18); return d // size if a and 0 <= d < size * s.i(t + 0x10) else -1

    # ---- a case
    def go(s, case, data):
        s.reset(); s.loading = []; s.marks = {}; s.resets = {}; docs = [s.load(p, data) for p in case['tables']]; assert all(docs), 'a table is missing'
        info = s.load(case['info'], data); assert info, 'no info'
        me = s.zero(0x48); subs = s.zero(8 * len(docs)); s.w(me, 0x71046027e8 - 0x0); s.w(me + 0x18, info); s.u.mem_write(me + 0x20, struct.pack('<i', len(docs))); s.w(me + 0x28, subs)
        for i, d in enumerate(docs): l = s.zero(0x60); s.w(l + 0x28, d); x = s.zero(0x20); s.w(x + 8, l); s.w(subs + 8 * i, x)
        actor = s.zero(0x400); pre = s.zero(0x100); s.w(actor + 0x218, s.string('Actor')); s.w(actor + 0x370, pre); paths = s.zero(0x20); s.u.mem_write(paths + 0x10, struct.pack('<i', len(docs)))
        s.w(pre, STUB); slots = s.zero(0x200); s.w(slots, me); s.w(actor + 0x228, slots)
        if case.get('dyn'): it = s.iter_(base64.b64decode(case['dyn'])); s.w(pre + 0xb0, s.q(it), s.q(it + 8))
        if case.get('over') is not None: s.w(pre + 0xd0, s.overwrites(case['over'], case['cap']) | 1)
        arg = s.zero(0x60); s.w(arg, actor, s.heap, 0, 0, 0, paths, 0, 0)
        ok = s.call(POST_INITIALIZE, me, arg) & 1; bb = s.q(me + 0x10); assert ok and bb; now = s.dump(bb); out = [['%d %d' % (s.b(bb + 0x980), s.b(me + NEEDS) >> 1 & 1), *now]]
        access = s.zero(0x40); s.w(access, STUB); s.w(access + 0x20, actor)
        for o in case['ops']:
            r = s.op(o, me, bb, access); new = s.dump(bb); out.append([r, *[b for a, b in zip(now, new) if a != b]]); now = new
        return out
    def op(s, o, me, bb, access):
        f = o[0]
        if f == 'set': k, n, v = o[1:]; h = hash32(n.encode()); return str(s.real(k, bb, h, v) & 1)
        if f == 'setkey': return str(s.call(SET_BOOL_KEY, bb, s.ref(o[1]), int(o[2])) & 1)
        if f == 'get':
            k, n = o[1:]; h = hash32(n.encode()); r = []
            if k in GET_HASH: r.append(s.where(bb, k, s.call(GET_HASH[k], bb, h)))
            if k in GET_KEY: r.append(s.where(bb, k, s.call(GET_KEY[k], bb, s.ref(n))))
            if k in ACCESS:
                f = s.zero(0x20); s.w(f, s.string('Work/Component/X.engine__component__BlackboardParamTable.gyml')); a = s.call(ACCESS[k], access, s.ref(n), f, 0); r.append(s.where(bb, k, a))
            if k == 4: i = s.call(BOOL_INDEX, bb, s.ref(n), 1, 0) & 0xffffffff; r.append(i if i < 1 << 31 else -1); r.append(s.where(bb, 4, s.call(BOOL_OR, bb, s.ref(n), 0)))
            return ' '.join(map(str, r))
        if f == 'apply': s.call(APPLY, bb, s.overwrites(o[1], o[2]), o[3]); return ''
        if f == 'dyn': s.call(PARSE, bb, s.iter_(base64.b64decode(o[1])), o[2]); return ''
        if f == 'reset': s.call(RESET, bb); return ''
        if f == 'shared': s.call(WRITE_SHARED, bb, s.ref(o[1]), s.put(bytes([o[2]]))); return ''
        if f == 'sync': s.call(POST_CALC, me, 0); return ''
    def real(s, k, bb, h, v):
        if k == 3: s.u.reg_write(UC_ARM64_REG_S0, v)
        return s.call(SET_HASH[k], bb, h, *([] if k == 3 else [int(v) & 0xffffffffffffffff]))

# ---------------------------------------------------------------- cases
def text(r, long=False):
    n = r.choice((0, 1, 5, 14, 15, 16, 17, 31, 32, 33, 63, 64, 127, 128, 129, 254, 255, 256, 300)) if long or r.random() < .3 else r.randrange(12); return ''.join(r.choice('abcXYZ019_/. éß漢🙂' if r.random() < .3 else 'abcdefgh') for _ in range(n))
def number(r): return bits(r.choice((0., 1., -1., .5, 1e30, -3.25, r.uniform(-1000, 1000))))
def rand_value(r, k):
    if k == 1: return text(r, r.random() < .5)
    if k == 3: return number(r)
    if k == 4: return r.randrange(2)
    if k in (5, 16, 17, 18, 19): return [number(r) for _ in range({5: 3, 16: 4, 17: 9, 18: 12, 19: 4}[k])]
    if k == 6: return r.randrange(1000)
    if k == 14: return struct.unpack('<Q', struct.pack('<d', r.uniform(-9, 9)))[0]
    if k == 15: return [r.randrange(-1 << 31, 1 << 31) for _ in range(3)]
    if k == 20: return r.randrange(1, 1000)
    lo, hi = {2: (-1 << 31, 1 << 31), 7: (-128, 128), 8: (-1 << 15, 1 << 15), 9: (-1 << 63, 1 << 63), 10: (0, 256), 11: (0, 1 << 16), 12: (0, 1 << 32), 13: (0, 1 << 64)}[k]; return r.choice((0, 1, hi - 1, lo, r.randrange(lo, hi)))
def rand_node(r, deep=True):
    """A value in a map file, of any kind, right or wrong."""
    x = r.randrange(11 if deep else 7); u = r.randrange(1 << 32)
    if x == 0: return text(r, True)
    if x == 1: return (0xd1, r.choice((0, 1, 200, 40000, u)))
    if x == 2: return (0xd2, number(r))
    if x == 3: return r.random() < .5
    if x == 4: return (0xd3, r.choice((0, 1, 300, 70000, u)))
    if x == 5: return (r.choice((0xd4, 0xd5)), struct.pack('<Q', r.choice((0, 5, r.randrange(1 << 64), r.randrange(1 << 32)))))
    if x == 6: return (0xd6, struct.pack('<d', r.uniform(-9, 9))) if r.random() < .7 else None
    n = r.choice((3, 3, 4, 4, 2, 5)); one = lambda: r.choice(((0xd2, number(r)), (0xd1, u)) if r.random() < .2 else ((0xd2, number(r)),)); whole = r.random() < .4
    return [(0xd1, r.randrange(1 << 32)) if whole and r.random() < .95 else one() for _ in range(n)]
def fitting(r, k):
    if k == 1: return text(r, True)
    if k in (2, 7, 8): return (0xd1, r.randrange(1 << 32))
    if k == 3: return (0xd2, number(r))
    if k == 4: return r.random() < .5
    if k in (5, 16): return [(0xd2, number(r)) for _ in range(3 if k == 5 else 4)]
    if k == 9: return (0xd4, struct.pack('<Q', r.randrange(1 << 64)))
    if k in (10, 11, 12): return (0xd3, r.randrange(1 << 32))
    if k == 13: return (0xd5, struct.pack('<Q', r.randrange(1 << 64)))
    if k == 15: return [(0xd1, r.randrange(1 << 32)) for _ in range(3)]
    return rand_node(r)
def rand_dyn(r, names):
    n = r.choice((0, 1, 3, 8, 20, 32, 33, 45)); d = {}; first = {}
    for k, m in names: first[m] = min(k, first.get(m, 99))       # the first kind that has the name takes the value
    for _ in range(n):
        if names and r.random() < .9: k, m = r.choice(names)
        else: k, m = r.randrange(1, 21), 'No%d' % r.randrange(50)
        k = first.get(m, k); d[m] = fitting(r, k) if r.random() < .7 or k in (5, 15) else rand_node(r)       # numbers that a Vec3f or Vec3i lacks are not set in the exe: it takes what is on the stack
    return base64.b64encode(byml(d)[0]).decode()
def rand_over(r, names):
    cap = r.choice((1, 4, 32, 32, 32)); L = []
    for _ in range(r.choice((0, 1, 2, 5, cap, cap + 1, cap + 3))):
        k, m = r.choice(names) if names and r.random() < .9 else (r.randrange(1, 21), 'No%d' % r.randrange(50))
        if r.random() < .05: k = r.randrange(1, 21)
        L.append([k, m, rand_value(r, k)])
    return L, cap
def rand_ops(r, names, n, broken):
    """broken: texts without room (kind, name). Writing there crashes the exe."""
    ops = []; pick = lambda ks: r.choice([x for x in names if x[0] in ks] or [(r.choice(ks), 'No')]) if r.random() < .93 else (r.choice(ks), 'No%d' % r.randrange(9))
    while len(ops) < n:
        x = r.randrange(12)
        if x < 3: k, m = pick(list(SET_HASH)); ops.append(['set', k, m, rand_value(r, k)])
        elif x == 3: ops.append(['setkey', pick([4])[1], r.randrange(2)])
        elif x < 6: k, m = pick([1, 2, 3, 4, 5]); ops.append(['get', k, m])
        elif x == 6: L, cap = rand_over(r, names); ops.append(['apply', L, cap, r.randrange(2)])
        elif x == 7: ops.append(['dyn', rand_dyn(r, names), r.randrange(2)])
        elif x == 8 and not broken: ops.append(['reset'])
        elif x == 9: ops.append(['shared', pick([4])[1], r.randrange(2)])
        elif x == 10: ops.append(['sync'])
    return ops
def made_tables(r, no, classes):
    """Tables of one actor, and what is in them."""
    files = {}; paths = []; names = []; pool = ['N%d' % i for i in range(r.choice((3, 12, 40)))] + ['long' + 'é' * 70 + str(i) for i in range(2)] + ['ü漢', 'a/b', '', 'mid' + 'é' * 40, 'cut' + 'x' * 124, 'cut' + 'x' * 124 + 'yz']; broken = False
    many = r.randrange(1, 21) if r.random() < .25 else 0
    for t in range(r.choice((1, 1, 2, 3, 6))):
        d = {}
        for k in range(1, 21):
            n = r.choice((0, 0, 1, 2, 4)) if k != many else r.choice((120, 200, 260)); L = []
            for i in range(n):
                m = r.choice(pool) if k != many else 'M%d_%d' % (t, i); e = {'BBKey': m, 'IsInstanceParam': r.random() < .3, 'IsRecord': r.random() < .2, 'IsSafeParamForExternalTools': r.random() < .2}
                for q in ('IsInstanceParam', 'IsRecord', 'IsSafeParamForExternalTools'):
                    if r.random() < .2: del e[q]
                if k == 1:
                    ty = r.choice(TYPES) if r.random() < .97 else r.choice(('', 'String8', 'string16', 'String512')); v = text(r, r.random() < .4)
                    if r.random() < .93: v = v[:3]
                    elif ty in TYPES[1:]: v = 'e' * ((8 << TYPES.index(ty)) - r.randrange(3))       # it just fits, or just not
                    e['StringParamType'] = ty; e['InitValConverted'] = v
                    if r.random() < .1: del e['StringParamType']
                elif k == 20: e['ClassName'] = r.choice(classes); e['AIEditorBindType'] = ''
                elif k == 6: e['AIEditorBindType'] = 'x'
                elif k in (2, 7, 8, 9): e['InitVal'] = (0xd1, r.choice((0, 5, 0xffffffff, r.randrange(1 << 32))))
                elif k in (10, 11, 12, 13): e['InitVal'] = (r.choice((0xd3, 0xd1)), r.randrange(1 << 31)); e['EnumClassName'] = ''
                elif k in (3, 14): e['InitVal'] = (0xd2, number(r))
                elif k == 4: e['InitVal'] = r.random() < .5
                elif k == 5: e['InitVal'] = {c: (0xd2, number(r)) for c in 'XYZ'}
                elif k == 15: e['InitVal'] = {c: (0xd1, r.randrange(1 << 32)) for c in 'XYZ'}
                if 'InitVal' in e and r.random() < .1: del e['InitVal']
                L.append(e); names.append((k, m))
            if L: d['BlackboardParam%sArray' % KINDS[k]] = L
        p = 'Component/Blackboard/BlackboardParamTable/T%d_%d.%s.bgyml' % (no, t, TABLE); files[p] = byml(d)[0]; paths.append(p)
    info = 'Component/Blackboard/BlackboardInfo/I%d.%s.bgyml' % (no, INFO); files[info] = byml({'IsSharedBlackboard': r.random() < .5, 'IsProductRecord': r.random() < .5})[0]
    return files, paths, info, names

def start(prefix, docs):
    global E, DOCS
    P.load_image(prefix); P.HEAP_SIZE = 0x8000000; E = Boards(ppref.read_schema(os.path.join(ROM, 'src', 'MSysROMSharp', 'Param', 'ParamSchema-1.2.1.txt'))); DOCS = pickle.load(open(docs, 'rb')); DOCS['.%s.bgyml' % INFO] = byml({})[0]
def work(a):
    kind, no, x, seed = a; r = random.Random(seed)
    try:
        if kind == 'made':
            files, paths, info, names = made_tables(r, no, CLASSES); case = {'tables': paths, 'info': info, 'files': {p: base64.b64encode(b).decode() for p, b in files.items()}}; get = files.get
        else:
            case = {'actor': x[0], 'tables': x[2:], 'info': x[1]}; get = DOCS.get
        case['ops'] = []; first = E.go(case, get)[0]; lines = [l.split(' ') for l in first[1:]]; names = [(int(l[0].split('.')[0]), bytes.fromhex(l[1]).decode()) for l in lines]; bad = {(1, bytes.fromhex(l[1]).decode()) for l in lines if l[4] == '-1'}
        names = [n for n in names if (1, n[1]) not in bad and (1, n[1][:127]) not in bad]       # the exe writes into memory that it gave back if such a text gets a value
        if r.random() < .8: case['dyn'] = rand_dyn(r, names)
        if r.random() < .7: case['over'], case['cap'] = rand_over(r, names)
        case['ops'] = rand_ops(r, names, 12 if kind == 'real' else 25, bad); case['out'] = E.go(case, get); return json.dumps(case, ensure_ascii=False, separators=(',', ':')), None
    except Exception as e: import traceback; return None, '%s %d %r %s' % (kind, no, e, traceback.format_exc()[-400:])
CLASSES = ['DefaultRidingTargetInfo', 'AttackIdCustomType', 'NavMeshRequestPathQueryHandleCustomType', 'LumberedCutSurface', 'ActorLinkCustomType']
if __name__ == '__main__':
    t = time.time(); prefix, docs, sets, output = sys.argv[1:5]; n, seed = int(sys.argv[5]), int(sys.argv[6]); procs = int(sys.argv[7]) if len(sys.argv) > 7 else 3; step = int(sys.argv[8]) if len(sys.argv) > 8 else 1
    S = [l.split('\t') for l in open(sets, encoding='utf8').read().splitlines()][::step]; r = random.Random(seed); todo = [('real', i, x, r.randrange(1 << 40)) for i, x in enumerate(S)] + [('made', i, None, r.randrange(1 << 40)) for i in range(n)]
    with multiprocessing.Pool(procs, start, (prefix, docs)) as pool: got = pool.map(work, todo, 8)
    bad = [b for _, b in got if b]; print(*[b.splitlines()[0] + b.splitlines()[-1] for b in bad[:30]], sep='\n')
    with gzip.GzipFile(output, 'wb', mtime=0) as f: f.write('\n'.join(a for a, _ in got if a).encode() + b'\n')
    print(len(S), 'real sets,', n, 'made up,', len(bad), 'failed,', round(time.time() - t), 's')
