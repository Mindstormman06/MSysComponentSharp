# Has the TotK 1.2.1 exe look for the game parameters of AIs, for tools/MSysComponentSharp.Verify --parameters:
#   component::GameParameterTable::loadComponents (0x7100e89018), BlackboardAccessor::loadAIBlackboardDocuments (0x7100d2c75c) on the blackboards of real AI files,
#   BlackboardAccessor::getGameParameter (0x710093c19c) and TypedParam::getProp (0x710093c52c), on parameter documents that the exe itself reads.
# "actor" cases are the sets of the actors of the game (MSysComponentSharp.Verify --parametersets writes them) with what their AIs ask for, "made" cases are actors of the game with a made-up table and
# made-up senses, and "prop" cases ask documents of the game for names of all shapes, right and wrong.
# usage: parameterreference.py <main121> <documents.pkl of MSysROMSharp/tools/ParamSchema/collect.py> <sets.txt> <folder with the .ainb files, '/' in their names as '_'> <output .txt.gz>
#                              <made-up actors> <documents for names> <seed> [processes] [every nth set]
import base64, gzip, json, multiprocessing, os, pickle, random, re, struct, sys, time
HERE = os.path.dirname(os.path.abspath(__file__)); ROM = os.path.join(HERE, '..', '..', '..', 'MSysROMSharp'); sys.path[:0] = [os.path.join(ROM, 'tools', 'ParamSchema'), os.path.join(HERE, '..', 'BlackboardTables')]
import ppexe as P, ppref
from ppexe import *
from blackboardreference import hash32

LOAD_COMPONENTS, LOAD_FOR, GET, GET_PROP = 0x7100e89018, 0x7100d2c75c, 0x710093c19c, 0x710093c52c
ACCESSOR, DUMMIES, DUMMIES_CREATE = 0x71042ec860, 0x710462f5b0, 0x7101126634          # game::actor::BlackboardAccessor, DummyGeneralFormatParamMgr
LOAD_DOCUMENT, TRY_LOAD = 0x71007a395c, 0x7100d2d3ec                     # GeneralFormatMgr: get their documents from here instead of the threads that load files
TABLE = 'engine__actor__GameParameterTable'; SENSES = 'game__component__PerceptionReceiverParam'
class_of = lambda p: p.split('/')[-1].rsplit('.', 1)[0]

class Parameters(ppref.Reader):
    def __init__(s, schema, folder):
        super().__init__(schema, False); s.folder = folder; s.ai = {}
        def give(u, a, z, ud):
            p = s.cstr(s.q(u.reg_read(X[1]))); p = ppref.resource_path(p) if a == LOAD_DOCUMENT else '%s.%s.bgyml' % (p, s.cstr(s.q(u.reg_read(X[2])))); d = s.docs.get(p, 0)
            if p and not d and p not in s.absent: s.miss = p
            s.w(u.reg_read(UC_ARM64_REG_X8), d)
        for a in (LOAD_DOCUMENT, TRY_LOAD): s.u.mem_write(a, code(0xd65f03c0)); s.u.hook_add(UC_HOOK_CODE, give, begin=a, end=a)
        s.u.ctl_flush_tb(); s.dummies = s.call(DUMMIES_CREATE, s.heap); s.fresh = bytes(s.u.mem_read(s.dummies, 0x70)); assert s.q(s.q(DUMMIES)) == s.dummies; s.top = s.q(s.heap + 0x40)
    def reset(s):
        super().reset(); s.absent = set()
        if hasattr(s, 'fresh'): s.u.mem_write(s.dummies, s.fresh)
    def zero(s, n): return s.put(bytes(n))
    def string(s, t): return s.put(t.encode() + b'\0')
    def ref(s, t): a = s.alloc(16); s.w(a, s.string(t)); return a
    def blackboard(s, path):
        b = s.ai.get(path)
        if b is None: d = open(os.path.join(s.folder, path.replace('/', '_')), 'rb').read(); b = s.ai[path] = d[struct.unpack_from('<I', d, 0x20)[0]:]
        return b
    def retry(s, data, f):
        while True:
            s.miss = None; r = f()
            if not s.miss: return r
            s.load(s.miss, data)
    def controller(s, paths):
        n = len(paths); a = s.zero(0x18 * max(n, 1)); c = s.zero(0x40); s.u.mem_write(c + 0x18, struct.pack('<i', n)); s.w(c + 0x20, a)
        for i, p in enumerate(paths): x = s.zero(0x20); y = s.zero(0x40); s.w(a + 0x18 * i, x); s.w(x + 0x10, y); s.w(y + 0x30, s.put(s.blackboard(p)))
        return c
    def value(s, a):
        """The first 16 bytes and, if they begin with the address of a text, this text: the AI knows which it wants."""
        if not a: return None
        b = bytes(s.u.mem_read(a, 16)); p = struct.unpack_from('<Q', b)[0]; t = None
        if P.BASE <= p < P.BASE + len(P.img) or P.HEAP <= p < P.HEAP + P.HEAP_SIZE: t = s.u_bytes(p).hex()
        return [b.hex(), t]
    def actor(s, c, data):
        s.reset(); s.loading = []; slots = s.zero(0x400); doc = lambda p: s.load(p, data) if p else 0
        if c['table']:
            t = s.zero(0x60); s.w(slots + 0xa8, t); assert doc(c['table']); s.w(t + 8, s.string(c['table']))
            def table():
                s.u.mem_write(t + 0x10, bytes(0x50)); return s.call(LOAD_COMPONENTS, t + 0x10, s.ref(c['table']), s.heap)
            assert s.retry(data, table) & 1; assert s.q(t + 0x18)
        if c['bsa']: b = s.zero(0x2700); s.w(slots + 0x158, b); s.w(b + 0x25d0, doc(c['movement'])); L = s.zero(0x20); s.w(b + 0x1e0, L); s.u.mem_write(L + 0x10, struct.pack('<i', 1)); s.w(L + 0x18, s.put(struct.pack('<Q', s.controller(c['ai'][2]))))
        if c['senses']: p = s.zero(0x40); s.w(slots + 0x380, p); s.w(p + 0x10, doc(c['senses']))
        if c['miasma']: p = s.zero(0x40); s.w(slots + 0x338, p); s.w(p + 0x10, doc(c['miasma']))
        if c['ai'][0] is not None:
            x = s.zero(0x40); s.w(x + 0x18, s.controller(c['ai'][0])); L = s.zero(0x10); s.u.mem_write(L, struct.pack('<i', 1)); s.w(L + 8, s.put(struct.pack('<Q', x))); p = s.zero(0x40); s.w(slots + 0x48, p); s.u.mem_write(p + 0x10, struct.pack('<4i', 0, -1, -1, -1)); s.w(p + 0x28, L)
        if c['ai'][1] is not None: p = s.zero(0x60); s.w(slots + 0x90, p); s.w(p + 0x48, s.controller(c['ai'][1]))
        me = s.zero(0x400); s.w(me + 0x228, slots); access = s.zero(0x40); s.w(access, ACCESSOR); s.w(access + 0x20, me)
        names = b''
        for d in c['docs']: k = class_of(d); q = k.rfind('.'); names += struct.pack('<2Q', s.string(d.split('/')[-1] and d[:d.rindex('/') + 1] + k[:q]), s.string(k[q + 1:]))
        cache = s.zero(0x40); s.u.mem_write(cache + 0x18, struct.pack('<i', len(c['docs']))); s.w(cache + 0x20, s.put(names or bytes(16)))
        def load():
            s.u.mem_write(access + 8, bytes(0x18)); return s.call(LOAD_FOR, access, cache, s.heap)
        assert s.retry(data, load) & 1; n = s.i(access + 0x10); own = [struct.unpack('<IIQ', s.u.mem_read(s.q(access + 0x18) + 16 * i, 16)) for i in range(n)]; assert [o[0] for o in own] == sorted(o[0] for o in own)
        out = [' '.join('%x' % o[0] for o in own), '']
        if c['table']:
            docs = {v: k for k, v in s.docs.items()}; at = [s.q(s.q(t + 0x38) + 8 * i) for i in range(s.i(t + 0x30))]; out[1] = ' '.join('%x=%s' % (s.i(a) & 0xffffffff, docs.get(s.q(a + 8), '')) for a in at)
        for name, file, *_ in c['queries']:
            f = s.zero(0x20); k = class_of(file); s.w(f, s.string(file)); s.u.mem_write(f + 8, struct.pack('<2I', 0, hash32(k.encode()))); r = s.ref(name); out.append(s.ask(lambda: s.retry(data, lambda: s.call(GET, access, r, f, 0)), ('access 0 from 710093c944',)))
        return out
    def props(s, c, data):
        o = 0; out = []
        for n in c['names']:
            if not o: s.reset(); s.loading = []; d = s.load(c['doc'], data); assert d; o = s.q(d + 0x150)          # also after a crash, which can leave anything in the memory
            out.append(s.ask(lambda: s.call(GET_PROP, o, s.ref(n)), jumps='/' in n))
            if out[-1] == 'crash': o = 0
        return out
    def ask(s, f, crashes=(), jumps=False):
        """Where the game crashes: names with a '/' that lead into a list or map, where the game calls whatever follows the functions of that class (jumps), and the parameters of a movement that the actor does not have."""
        try: return s.value(f())
        except Exception:
            if not (jumps or s.why in crashes): raise
            s.why = None; return 'crash'

# ---------------------------------------------------------------- cases
def node(data):
    """BYML to dict/list/value, enough for the documents of the game."""
    e = '<' if data[:2] == b'YB' else '>'; u = lambda o: struct.unpack_from(e + 'I', data, o)[0]; u24 = lambda o: int.from_bytes(data[o:o + 3], 'little' if e == '<' else 'big')
    def table(o): return [data[o + u(o + 4 + 4 * i):].split(b'\0', 1)[0].decode() for i in range(u24(o + 1))] if o else []
    K, S = table(u(4)), table(u(8))
    def at(t, v):
        if t == 0xa0: return S[v]
        if t in (0xc1, 0xc4): return {K[u24(v + 4 + 8 * i)]: at(data[v + 7 + 8 * i], u(v + 8 + 8 * i)) for i in range(u24(v + 1))}
        if t == 0xc0: n = u24(v + 1); p = v + 4 + (n + 3 & ~3); return [at(data[v + 4 + i], u(p + 4 * i)) for i in range(n)]
        if t == 0xc8: n = u24(v + 1); return [at(data[v + 4], u(v + 8 + 4 * i)) for i in range(n)]
        return bool(v) if t == 0xd0 else None if t == 0xff else (t, v)
    r = u(12); return at(data[r], r) if r else {}

MIASMA = 'game__component__MiasmaConversionParam'

class Maker:
    def __init__(s, docs, schema, sets, seed):
        s.docs, (s.cls, s.enums), s.sets = docs, schema, sets; s.r = random.Random(seed); s.by = {}
        for p in sorted(docs):
            if p.count('.') >= 2 and docs[p]: s.by.setdefault(p.split('.')[-2], []).append(p)
        s.asked = {}
        for c in sets:
            for q in c['queries']: s.asked.setdefault(class_of(q[1]), set()).add((q[0], q[2]))
        s.miasma = [c for c in sets if c['table'] and any(MIASMA in d for d in c['docs'])]
        s.all = sorted(s.by); s.hashes = set(); now = ''
        for l in open(SCHEMA, encoding='utf8'):
            k = l.rstrip('\n').split('\t'); now = k[1] if k[0] == 'T' else now
            if k[0] == 'prop' and k[-1] == 'hash': s.hashes.add((now, k[1]))
        s.converted = [c for c in s.all if any(c == h[0] for h in s.hashes)]
        # the made-up documents of MSysROMSharp (ppcases.py), with values that the game refuses; those of one set name each other as parents
        s.odd, s.set_of, now = [], {}, None
        for l in gzip.open(os.path.join(ROM, 'tools', 'MSysROMSharp.Verify', 'ParamCases-1.2.1.txt.gz'), 'rt', encoding='utf8'):
            k = l.rstrip('\n').split(' ')
            if k[0] != 'D' or len(k) < 3 or k[1].startswith('Empty/'): now = None; continue
            if now is None: now = {}
            now[k[1]] = k[2]; s.set_of[k[1]] = now; s.docs[k[1]] = base64.b64decode(k[2]); s.odd.append(k[1])
        s.odd = [p for p in s.odd if p.split('.')[-2] in s.cls]
    def names(s, cls, deep=0):
        """Right names of one class."""
        r = s.r; out = []
        for k, m in s.cls[cls].items():
            if m[0] == 'prop': out.append(k)
            elif m[0] == 'struct': out.append(k); out += [k + r.choice('....[{') + x for x in r.sample(L, min(len(L), 6))] if deep < 3 and (L := s.names(m[1], deep + 1)) else []
            elif m[0] == 'proplist': out += ['%s[%d]' % (k, i) for i in (0, 1, r.randrange(12))]
            elif m[0] == 'propenummap': out += [k + r.choice('.[{') + e[0] + r.choice(('', ']', '}')) for e in r.sample(s.enums[m[2]], min(3, len(s.enums[m[2]])))]
            else: out += [k, k + '[0]', k + '.' + r.choice(('0', 'Default', 'Normal'))]
        return out
    def spoil(s, n):
        r = s.r; k = r.randrange(13); i = r.randrange(len(n) + 1)
        if k == 0: return n[:i] + r.choice('.[]{}/') + n[i:]
        if k == 1: return n + r.choice(('.', '[]', ']', '}', '..', '/', '[0]', '[-1]', '.x', '[0'))
        if k == 2: return r.choice(('.', '/', '[', '..', '<')) + n
        if k == 3: return n.replace('[', r.choice(('[+', '[ ', '[0', '[-', '.', '{', '[0x')))
        if k == 4: return n.replace('.', r.choice(('/', '..', '.[', '].', '}', '_')))
        if k == 5: return n[:i]
        if k == 6: return n + r.choice('xX_ 0é')
        if k == 7: return n.swapcase()
        if k == 8: return r.choice(('A' * 260 + '/', 'X' * 40 + '.', '')) + n
        if k == 9: return n + '/' + n
        if k == 10: return n[:31] if len(n) > 31 else n + 'y' * (31 - len(n)) + r.choice(('', 'z'))
        if k == 11: return n.replace(']', r.choice(('', '9]', ' ]', '.5]', 'a]')))
        return re.sub(r'\[\d+', '[' + r.choice(('4294967296', '2147483648', '2147483647', '99999999999999999999')), n) if '[' in n else n.replace('/', '')
    def prop(s, i):
        r = s.r
        if r.random() < .25 and s.odd:
            p = r.choice(s.odd); c = p.split('.')[-2]; names = r.sample(q := s.keys(p) + s.names(c), min(len(q), 60)); return {'kind': 'prop', 'doc': p, 'names': names or ['A'], 'files': {k: v for k, v in s.set_of[p].items()}}
        while True:
            c = r.choice(s.converted) if r.random() < .1 else r.choice(s.all)
            if c in s.cls: break
        p = r.choice(s.by[c]); names = s.keys(p) + s.names(c); names = r.sample(names, min(len(names), 40)); names += [s.spoil(r.choice(names)) for _ in range(20)] if names else ['', 'A']; return {'kind': 'prop', 'doc': p, 'names': names}
    def keys(s, p):
        """Names of what the file itself sets, with the keys of its maps."""
        out = []
        def go(v, name, depth):
            if isinstance(v, dict):
                for k, x in v.items(): go(x, name + ('.' if name else '') + k, depth + 1)
            elif isinstance(v, list): [go(x, '%s[%d]' % (name, i), depth + 1) for i, x in enumerate(v[:4])]
            elif name: out.append(name)
        go(node(s.docs[p]), '', 0); return [n for n in out if '$parent' not in n]
    def family(s, p):
        """A document and all the parents it and its structures name."""
        out = []; todo = [p]
        def go(v):
            if isinstance(v, dict): [todo.append(ppref.resource_path(x)) if k == '$parent' and isinstance(x, str) else go(x) for k, x in v.items()]
            elif isinstance(v, list): [go(x) for x in v]
        while todo:
            p = todo.pop(0)
            if p and p not in out and s.docs.get(p): out.append(p); go(node(s.docs[p]))
        return out
    def point(s, c, files, old, new):
        """Has the ActorParam name another file for a component. The file itself could not be replaced, as the game always has some of them in memory."""
        p = 'Actor/%s.engine__actor__ActorParam.bgyml' % c['actor']; me = files.get(p) or node(s.docs[p]); keys = {k: v for q in reversed(s.family(p)) for k, v in node(s.docs[q]).get('Components', {}).items()}; keys.update(me.get('Components', {}))
        found = [k for k, v in keys.items() if ppref.resource_path(v) == old]; assert found, (c['actor'], old); me.setdefault('Components', {}).update({k: '?' + new for k in found}); files[p] = me
    def made(s, i):
        r = s.r; own = r.random() < .08 and s.miasma; c = json.loads(json.dumps(r.choice(own or s.sets))); c['real'] = c['docs']; used = [k for k in s.asked if k in s.by]; files = {}; ref = lambda p: '?' + p; gone = 'GameParameter/Missing/M%d.game__enemy__EnemyCommonParam.bgyml'
        L = []; n = r.choice((0, 1, 2, 3, 5, 9, 20, 30)); pool = r.sample(used, min(len(used), 12))
        for j in range(n):
            k = r.random(); L.append(gone % j if k < .1 else r.choice(s.by[r.choice(s.all)]) if k < .2 else '' if k < .23 else r.choice(s.by[r.choice(pool)]))
        if own: L.insert(r.randrange(len(L) + 1), r.choice(s.by[MIASMA]))          # one more file of a class that the component looks at in its own file
        L = [p for p in L if c['table'] not in s.family(p)] if c['table'] else L          # the made-up table takes the place of this one
        parent = 'GameParameter/GameParameterTable/Parent.%s.bgyml' % TABLE; me = 'GameParameter/GameParameterTable/Made.%s.bgyml' % TABLE; key = lambda: 'K%x' % r.randrange(1 << r.choice((3, 30))); half = r.randrange(len(L) + 1) if r.random() < .4 else 0; root = {}
        if half: files[parent] = {'Components': {key(): ref(p) if p else '' for p in L[:half]}}; root['$parent'] = 'Work/' + parent[:-5] + 'gyml'
        if L[half:] or r.random() < .8: root['Components'] = {key(): ref(p) if p else '' for p in L[half:]}
        files[me] = root; L = [p[1:] for p in {**files.get(parent, {}).get('Components', {}), **root.get('Components', {})}.values()]
        if c['table']: drop = set(c['only']); c['docs'] = [d for j, d in enumerate(c['docs']) if j not in drop]; c['docs'] += [d for d in dict.fromkeys(d for p in L for d in s.family(p)) if d not in c['docs']]; s.point(c, files, c['table'], me); c['table'] = me
        else: files = {}
        if c['senses'] and r.random() < .8:
            names = ['SightParam', 'HearingParam', 'TerrorParam', 'IntuitionParam', 'SensorParam']; real = s.by[SENSES]; at = lambda n: 'Component/PerceptionReceiverParam/%s.%s.bgyml' % (n, SENSES); up = None
            for j in range(r.randrange(1, 4)):
                o = {}
                for n in names:
                    if r.random() < .5: v = node(s.docs[r.choice(real)]).get(n); o[n] = {k: x for k, x in v.items() if (isinstance(x, (str, bool)) or isinstance(x, tuple) and x[0] in (0xd1, 0xd2, 0xd3)) and k != '$parent'} if isinstance(v, dict) else {}
                if up: o['$parent'] = 'Work/' + up[:-5] + 'gyml'
                elif r.random() < .3 and c['senses'] not in s.family(q := r.choice(real)): o['$parent'] = 'Work/' + q[:-5] + 'gyml'
                up = at('Made%d' % j); files[up] = o
            s.point(c, files, c['senses'], up); c['senses'] = up; c['docs'] = [d for d in c['docs'] if SENSES not in d] + [d for d in dict.fromkeys(list(files) + [d for p in list(files) if SENSES in p for d in s.family(ppref.resource_path(files[p].get('$parent', '')) or '')]) if SENSES in d]
        qs = [[q[0], 'Work/Gdyml/%s.gdyml' % k, q[1]] for k in dict.fromkeys(p.split('.')[-2] if p else 'x' for p in L) if k in s.asked for q in r.sample(sorted(s.asked[k]), min(6, len(s.asked[k])))]
        qs += [[q[0], 'Work/Gdyml/%s.gdyml' % k, q[1]] for k in ('game__perception__SightParam', 'game__perception__HearingParam', 'game__perception__TerrorParam', 'game__perception__IntuitionParam', 'game__perception__SensorParam', SENSES) if k in s.cls for q in
               (sorted(s.asked[k])[:4] if k in s.asked else [[n, -1] for n in [x for x, m in s.cls[k].items() if m[0] == 'prop'][:4]])]
        kinds = {'s32': 0, 'u32': 0, 'bool': 1, 'f32': 2, 'str': 3, 'vec3': 4}      # members that no AI of the game asks for
        for k in dict.fromkeys(p.split('.')[-2] for p in L if p and p.split('.')[-2] in s.cls):
            for n, m in r.sample(sorted((n, m) for n, m in s.cls[k].items() if m[0] == 'prop' and m[1] in kinds), min(3, sum(m[0] == 'prop' and m[1] in kinds for m in s.cls[k].values()))): qs.append([n, 'Work/Gdyml/%s.gdyml' % k, 0 if (k, n) in s.hashes else kinds[m[1]]])
        if own: qs += [[n, 'Work/Gdyml/%s.gdyml' % MIASMA, kinds[m[1]]] for n, m in s.cls[MIASMA].items() if m[0] == 'prop' and m[1] in kinds]
        c['queries'] = r.sample(c['queries'], min(len(c['queries']), 30)) + qs + [[q[0] + 'x', q[1], q[2]] for q in qs[:3]] + [['A', f, 3] for f in ('Work/Gdyml/NoSuchClass.gdyml', 'game__enemy__EnemyCommonParam.gdyml', 'Work/Gdyml/engine__actor__ActorParam.gdyml')]
        c['files'] = {p: base64.b64encode(byml(v)[0]).decode() for p, v in files.items()}; c['kind'] = 'made'; return c

def work(job):
    if work.exe is None: P.load_image(sys.argv[1]); work.exe = Parameters(ppref.read_schema(SCHEMA), sys.argv[4]); work.docs = pickle.load(open(sys.argv[2], 'rb'))
    files = {k: base64.b64decode(v) for k, v in job.get('files', {}).items()}; data = lambda p: files.get(p) or work.docs.get(p)
    try:
        job['out'] = work.exe.props(job, data) if job['kind'] == 'prop' else work.exe.actor(job, data)
        # what the packs of the game do not give the checker: the documents of made-up tables and those asked alone
        if job['kind'] != 'actor': job['files'] = {p: base64.b64encode(data(p)).decode() for p in sorted({*work.exe.docs, *files}) if p in files or p not in job.get('real', ())}
    except Exception as e: import traceback; job['error'] = '%s line %d %s %s' % (type(e).__name__, traceback.extract_tb(e.__traceback__)[1].lineno, e, work.exe.why); work.exe.why = None
    return job
work.exe = None
SCHEMA = os.path.join(ROM, 'src', 'MSysROMSharp', 'Param', 'ParamSchema-1.2.1.txt')

if __name__ == '__main__':
    made, props, seed = map(int, sys.argv[6:9]); procs = int(sys.argv[9]) if len(sys.argv) > 9 else 1; nth = int(sys.argv[10]) if len(sys.argv) > 10 else 1; t = time.time()
    sets = [dict(json.loads(l), kind='actor') for l in open(sys.argv[3], encoding='utf8')]; docs = pickle.load(open(sys.argv[2], 'rb'))
    for c in sets: c['bsa'] = c['ai'][2] is not None
    m = Maker(docs, ppref.read_schema(SCHEMA), sets, seed); jobs = sets[::nth] + [m.made(i) for i in range(made)] + [m.prop(i) for i in range(props)]; del docs; bad = 0; n = 0
    with gzip.open(sys.argv[5], 'wt', encoding='utf8', newline='\n') as f, multiprocessing.Pool(procs) as pool:
        for j in pool.imap(work, jobs, 4):
            if 'error' in j: bad += 1; bad < 12 and print(j['kind'], j.get('actor') or j.get('doc'), j['error'][:300], flush=True); continue
            n += len(j['out']); [j.pop(k, None) for k in ('docs', 'real', 'only', 'bsa')]; f.write(json.dumps(j, ensure_ascii=False, separators=(',', ':')) + '\n')
    print('%d cases, %d answers, %d failed, %d s' % (len(jobs), n, bad, time.time() - t))
