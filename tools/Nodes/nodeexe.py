# The AI runner of the TotK 1.2.1 exe with the exe's own nodes, under Unicorn. It is runnerexe.py of MSysEngineSharp, but nodes with a name that is in "real" are made by the exe itself
# (ai::AIMgr::buildNodeFactory). All other named nodes stay stand-ins, which feed them with values by chance and choose children by chance. The actor has two blackboards that the exe made too.
import sys, os, struct, math
sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__)); LIBS = os.path.join(HERE, '..', '..', '..')
sys.path[:0] = [os.path.join(LIBS, 'MSysEngineSharp', 'tools', 'ModuleTables'), os.path.join(HERE, '..', 'BlackboardTables')]
import runnerexe as R
from runnerexe import *
import blackboardreference as B

FACTORY = 0x710471bc50      # keys (hash of the name + hash of the category), creators, how many, places
BUILD_FACTORY, SET_CATEGORIES, TIME = 0x71011b6f20, 0x710245c930, 0x710462df08
GET_REFERENCE, IS_VALID, DESTRUCT = (0x710086a170, 0x71006cb510, 0x7100753530), 0x71009ee828, 0x7100f85448; CONNECT = 0x7100809ecc      # of links to actors

# what the stand-ins give
STRINGS = ['', 'a', 'b', 'k0', 'Folder/Sub/Name.one.two', 'é漢 text', 'x' * 100, 'y' * 300]
NUMBERS = [0.0, 1.0, -1.0, 0.5, 30.0, 90.0, 180.0, 360.0, 1e-6, 1e-20, 1000.0, 0.99]
ODD = [math.nan, -0.0, math.nan, 1e-40, -1e-30]      # one case out of five has these too. Not infinity: the turning of angles into one circle never ends with it, in the game too
CLASSES = {'const sead::Matrix33f': 'm33', 'const sead::Matrix34f': 'm34', 'const u32': 'u32', 'const u8': 'u8', 'const sead::Vector2f': 'v2', 'const sead::Quatf': 'q', 'game::actor::ActorLinkBase': 'actor', 'bb::OverwriteParam': 'over'}
FORMS = {'m33': '<9I', 'm34': '<12I', 'u32': '<I', 'u8': '<B', 'v2': '<2I', 'q': '<4I'}

def rotation(S):
    """Nine numbers: seven times out of eight those of a rotation, from four whole numbers."""
    if S.next(8) == 0: return [(S.next(401) - 200) / 8.0 for _ in range(9)]
    x, y, z, w = [float(S.next(7) - 3) for _ in range(4)]; n = x * x + y * y + z * z + w * w
    if n == 0: return [1.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 1.0]
    s = 2.0 / n; return [1.0 - (y * y + z * z) * s, (x * y - z * w) * s, (x * z + y * w) * s, (x * y + z * w) * s, 1.0 - (x * x + z * z) * s, (y * z - x * w) * s, (x * z - y * w) * s, (y * z + x * w) * s, 1.0 - (x * x + y * y) * s]
def vector(S):
    k = S.next(8); v = [(S.next(401) - 200) / 8.0 for _ in range(3)]
    if k == 3 and getattr(S, 'odd', False): at = S.next(3); v[at] = ODD[S.next(5)]
    if k == 4 and getattr(S, 'place', None): return list(S.place)      # where the actor is
    return [0.0, 0.0, 0.0] if k == 0 else [0.0, 1.0, 0.0] if k == 1 else [v[0], 0.0, v[2]] if k == 2 else v
def content(S, c):
    if c == 'm33': return struct.pack('<9f', *rotation(S)) + bytes(0x10)      # some nodes read beyond the end; there is nothing
    if c == 'm34': r = rotation(S); v = vector(S); return struct.pack('<12f', *r[:3], v[0], *r[3:6], v[1], *r[6:], v[2]) + bytes(0x10)
    if c == 'u32': return struct.pack('<I', S.next(6) if S.next(2) else S.next(1 << 20) * 4096)
    if c == 'u8': return bytes([S.next(256)])
    if c == 'v2': return struct.pack('<2f', *vector(S)[:2])
    x = [float(S.next(7) - 3) for _ in range(4)]; n = math.sqrt(sum(a * a for a in x)); return struct.pack('<4f', *([a / n for a in x] if n else [0.0, 0.0, 0.0, 1.0]))

def murmur(b, h=0):
    M = 0xffffffff; mix = lambda k: ((k * 0xcc9e2d51 & M) << 15 | (k * 0xcc9e2d51 & M) >> 17) * 0x1b873593 & M; n = len(b) & ~3
    for i in range(0, n, 4): h ^= mix(int.from_bytes(b[i:i + 4], 'little')); h = ((h << 13 | h >> 19) & M) * 5 + 0xe6546b64 & M
    if len(b) & 3: h ^= mix(int.from_bytes(b[n:], 'little'))
    h ^= len(b); h = (h ^ h >> 16) * 0x85ebca6b & M; h = (h ^ h >> 13) * 0xc2b2ae35 & M; return h ^ h >> 16

class NodeExe(RunnerExe):
    """kind: 0 the AI of actors, 1 Logic, 2 Sequence, 3 MetaAI, as in ControllerCreator::setValidNodeCategories. boards: the files of the actor's blackboard and of that of its group."""
    def __init__(s, real, boards=None, kind=0):
        super().__init__(); s.real = set(real); s.call(BUILD_FACTORY, s.heap); s.compiled = set(struct.unpack('<%dI' % s.i(FACTORY + 0x14), s.u.mem_read(s.q(FACTORY), 4 * s.i(FACTORY + 0x14)))) - {0}; s.top = s.q(s.heap + 0x40)
        s.creator_arg = s.keep(bytes(0x2890)); s.u.mem_write(s.creator_arg + 0x2848, struct.pack('<i', kind))
        s.time = s.keep(bytes(0x200)); s.w(s.q(TIME), s.time); s.fixed = []; s.boards = []
        t = next(a for a, f in s.traps.items() if getattr(f, '__name__', '') == '_create'); s.traps[t] = s._create_or_not
        if boards: s.make_boards(boards)
        # links to actors: 1 and 2 lead to one, 3 leads nowhere
        s.links = [0] + [s.keep(bytes(0x20)) for _ in range(3)]; s.others = {}
        for a in GET_REFERENCE: s.replace(a, s._reference)
        s.replace(CONNECT, lambda: s.others.__setitem__(s.x(0), s.x(1))); s.replace(IS_VALID, lambda: s.ret(int(s.others.get(s.x(0), 0) != 0)))
        s.u.mem_write(DESTRUCT, RETURN); s.mark = s.area
    def replace(s, at, f): s.u.mem_write(at, code(0x58000049, 0xd61f0120) + struct.pack('<Q', s.trap(f)))
    def _reference(s): s.w(s.u.reg_read(UC_ARM64_REG_X8), s.others.get(s.x(0), 0), 0, 0)
    def is_class(s, name):
        """The exe has a class with this name: the key is in ai::sNodeFactory."""
        return name.endswith('.module') and murmur(name.encode()) + murmur(b'AI') & 0xffffffff in s.compiled
    def _create_or_not(s):
        name = s.cstr(s.q(s.x(1) + 0x18))
        if name in s.real: s.ret(0)
        elif s.is_class(name): node = s.keep(bytes(0x60)); s.w(node, s.node_table); s.u.mem_write(node + 0x1e, b'\xff'); s.ret(node)      # a module that is compiled into the exe
        else: s._create()
    def call(s, f, *a):
        if f == INITIALIZE: s.call(SET_CATEGORIES, 0, a[1], s.creator_arg)
        return super().call(f, *a)

    # ---- the blackboards: made in an exe of their own, with other memory, and copied from there
    def make_boards(s, sets):
        old = P.HEAP, P.HEAP_SIZE; P.HEAP, P.HEAP_SIZE = 0x7900000000, 0x4000000
        try:
            for k, m in enumerate((P, B)): setattr(m, 'HEAP', P.HEAP)
            b = B.Boards(B.ppref.read_schema(os.path.join(LIBS, 'MSysROMSharp', 'src', 'MSysROMSharp', 'Param', 'ParamSchema-1.2.1.txt')))
            for files, tables, info in sets:
                docs = [b.load(p, files.get) for p in tables]; i = b.load(info, files.get); assert all(docs) and i
                me = b.zero(0x48); subs = b.zero(8 * len(docs)); b.w(me, 0x71046027e8); b.w(me + 0x18, i); b.u.mem_write(me + 0x20, struct.pack('<i', len(docs))); b.w(me + 0x28, subs)
                for j, d in enumerate(docs): l = b.zero(0x60); b.w(l + 0x28, d); x = b.zero(0x20); b.w(x + 8, l); b.w(subs + 8 * j, x)
                actor = b.zero(0x400); pre = b.zero(0x100); b.w(actor + 0x218, b.string('Actor')); b.w(actor + 0x370, pre); paths = b.zero(0x20); b.u.mem_write(paths + 0x10, struct.pack('<i', len(docs))); b.w(pre, B.STUB); slots = b.zero(0x200); b.w(slots, me); b.w(actor + 0x228, slots)
                arg = b.zero(0x60); b.w(arg, actor, b.heap, 0, 0, 0, paths, 0, 0); ok = b.call(B.POST_INITIALIZE, me, arg) & 1; board = b.q(me + 0x10); assert ok and board; s.boards.append((me, board, slots))
            end = b.q(b.heap + 0x40) + 0xfff & ~0xfff; s.fixed = [(P.HEAP, bytes(b.u.mem_read(P.HEAP, end - P.HEAP)))]; s.u.mem_map(P.HEAP, end - P.HEAP); s.reader = b
        finally: P.HEAP, P.HEAP_SIZE = old; B.HEAP = old[0]
    def dump(s, k): return B.Boards.dump(s, s.boards[k][1])
    def value(s, k, a):
        if k == 6: a = s.q(a); return str(a) if a < 9 else s.pointer('actor', a)
        return B.Boards.value(s, k, a)
    resets = {}; direct = True      # a node lets the entry lead to its own text, not to the memory of the blackboard
    def synchronize(s): s.call(B.POST_CALC, s.boards[1][0], 0)

    # ---- a case
    def open(s, files, seed, change=0):
        for a, d in s.fixed: s.u.mem_write(a, d)
        super().open(files, seed, change); s.nulls = seed % 4 == 0; s.strings = STRINGS; s.script.odd = seed % 5 == 3; s.limits = NUMBERS + ODD if s.script.odd else NUMBERS; c = s.controller; t = list(struct.unpack('<64Q', s.u.mem_read(s.q(c), 0x200)))
        pre = s.keep(bytes(0x100)); t[0x40 // 8] = s.trap_pre(); s.pre = pre; s.w(c, s.keep(struct.pack('<64Q', *t))); actor = s.q(c + 0x1f8)
        if s.boards: s.w(c + 0x200, s.boards[0][1]); s.w(actor + 0x228, s.boards[0][2]); s.w(pre + 0x30, s.boards[1][1])
        s.w(actor + 0x370, pre); S = Script(seed ^ 0x22222222); s.u.mem_write(actor + 0x2e4, struct.pack('<3f', *[(S.next(401) - 200) / 8.0 for _ in range(3)])); s.u.mem_write(actor + 0x24, struct.pack('<i', S.next(8))); s.u.mem_write(actor + 0x290, struct.pack('<9f', *rotation(S))); s.others = {}
        for k in (1, 2):
            a = bytearray(0x600); a[0x284:0x290] = struct.pack('<3f', *vector(S)); a[0x2b4:0x2c0] = struct.pack('<3f', *vector(S)); a[0x2c0:0x2e4] = struct.pack('<9f', *rotation(S)); s.others[s.links[k]] = s.keep(a)
        s.script.place = struct.unpack('<3f', s.u.mem_read(actor + 0x2b4, 12))
    def trap_pre(s):
        if not hasattr(s, '_pre'): s._pre = s.trap(lambda: s.ret(s.pre))
        return s._pre
    def calc(s, frames, seconds): s.u.mem_write(s.time, struct.pack('<2f', frames, seconds)); super().calc(frames, seconds)

    # ---- the LODComponent of the actor. One of five has none
    def open_lod(s, seed): s.lod = s.keep(bytes(0x100)) if (seed >> 3) % 5 else 0; s.w(s.q(s.q(s.controller + 0x1f8) + 0x228) + 0xb0, s.lod)
    def change_lod(s, time, demand, flags, game):
        if s.lod: s.u.mem_write(s.lod + 0x88, struct.pack('<f', time)); s.u.mem_write(s.lod + 0x90, struct.pack('<I', demand)); s.w(s.lod + 0xb0, flags); s.u.mem_write(s.lod + 0x5c, struct.pack('<I', game))
    def show_lod(s):
        if s.lod: s.log.append('lod %x %x %x' % (s.i(s.lod + 0x90) & 0xffffffff, s.q(s.lod + 0xb0), s.i(s.lod + 0x5c) & 0xffffffff))

    # ---- the component ActorLogicNode: a made-up node of a map's logic, with inputs and outputs that have a name of this list, and a made-up file with the defaults
    PLUGS = ['', 'a', 'b', 'k0', 'Folder/Name.one.two', 'Folder/Sub/Name.one.two']
    MODULE, POST_LOGIC, RESET_LOGIC, MESSAGE_LOGIC, RELEASE_LOGIC = 0x710462fe18, 0x71010f3474, 0x710272236c, 0x71027223a0, 0x7101407294
    @staticmethod
    def definitions(r):
        f = lambda: (0xd2, bits(r.choice([0.0, 1.5, -2.25, 30.0]))); one = {'Bool': lambda: r.random() < .5, 'Int': lambda: (0xd1, r.choice([0, 1, 7, 0xffffffff])), 'Float': f, 'String': lambda: r.choice(['', 'one', 'two words']), 'Vector3': lambda: [f(), f(), f()], 'const void': lambda: ''}
        def entry(): return {'Inputs': {k: {n: {'default': v()} for n in NodeExe.PLUGS if r.random() < .5} for k, v in one.items() if r.random() < .8}, 'Tags': ['ActorLogic']} if r.random() < .95 else {'Tags': ['ActorLogic']}
        return P.byml({n: entry() for n in ('ActorLogicA', 'ActorLogicB', 'Other') if r.random() < .9} or {'Other': entry()})[0]
    def open_plugs(s, seed, file):
        S = s.plug_script = Script(seed ^ 0x44444444); how = S.next(8); u = s.u; actor = s.q(s.controller + 0x1f8); c = s.component = s.keep(bytes(0x1c0)); node = s.keep(bytes(0x80)); binder = s.keep(struct.pack('<2Q', 0, node if how != 1 else 0)); s.plug_in, s.plug_out = [], []; entries = []
        pointers = s.keep(bytes(8 * len(s.PLUGS))); count = 0
        for name in s.PLUGS:
            for t, kind in ((1, 0), (0, 1), (2, 2), (3, 3), (5, 6)):
                for out in (0, 1):
                    if S.next(3) == 0: continue
                    k = {0: 8, 1: 7, 2: 9, 5: 13}.get(t) if out else kind
                    if k is None: continue
                    if out and t == 5: a = pointers + 8 * count; count += 1
                    else: a = s.keep(bytes(0x20))
                    if t == 3: s.write(3, a, '')
                    (s.plug_out if out else s.plug_in).append((t, a)); entries.append((murmur(name.encode()) ^ k, a | (out if t == 5 else 0), k))
        after = 0
        for h, a, k in sorted(entries, reverse=True): e = s.keep(bytes(0x40)); u.mem_write(e, struct.pack('<QQQI', 0, after, 0, h)); s.w(e + 0x28, a); u.mem_write(e + 0x38, bytes([k])); after = e      # a tree without branches to the left
        if not hasattr(s, '_outs'): s._outs = s.trap(lambda: s.ret(s.pointers)); s._data = s.trap(lambda: s.ret(s.q(s.x(0) + 0x30)))
        s.pointers = pointers; data = s.keep(bytes(0x90)); u.mem_write(data + 0x8c, struct.pack('<i', count)); held = s.keep(struct.pack('<4Q', 0, 0, s._outs, 0)); s.w(held, held); table = bytearray(0xa0); table[0x98:] = struct.pack('<Q', s._data)
        s.w(node, s.keep(bytes(table))); s.w(node + 0x10, held); s.w(node + 0x20, after); s.w(node + 0x30, data); root = struct.unpack_from('<I', file, 12)[0]; module = s.keep(bytes(0x40)); s.w(module + 0x38, s.keep(struct.pack('<QII', s.keep(file), root, file[root]))); s.w(s.q(s.MODULE), module)
        s.w(c + 8, s.keep(b'Work/Logic/NodeDefinition/Node/ActorLogicA.aidefn\0')); u.mem_write(c + 0x30, b'\1'); u.mem_write(c + 0x50, struct.pack('<I', murmur(b''))); s.call(s.POST_LOGIC, c, s.keep(struct.pack('<4Q', actor, 0, 0, 0)))
        s.w(s.pre + 0x80, binder if how else 0); slots = s.q(actor + 0x228); s.w(slots + 0xd0, c); u.mem_write(c + 0x58, bytes(0x1c))
        if how > 2: s.reset_plugs()
    def reset_plugs(s): s.call(s.RESET_LOGIC, s.component)
    def release_plugs(s): s.call(s.RELEASE_LOGIC, s.component)
    def message_plugs(s, kind, name, b, i, f, v, x):
        data = s.keep(bytes(0x28)); s.u.mem_write(data, struct.pack('<IB3xif', murmur(name.encode()), b, i, f)); s.w(data + 0x10, s.text(v)); s.u.mem_write(data + 0x18, struct.pack('<3f', *x)); m = s.keep(struct.pack('<IIQQ', 0, kind, 0, 0 if name == 'none' else data)); s.log.append('taken %d' % (s.call(s.MESSAGE_LOGIC, s.component, m) & 1))
    def change_plugs(s):
        for t, a in s.plug_in: s.write(t, a, s.plug_script.value(t, s.PLUGS))
    def show_plugs(s): s.log.append('plugs ' + ' '.join(text(s.read(t, a), t) for t, a in s.plug_out))

    # ---- the stand-ins give pointers by the class that the file says, and the values of real nodes are looked at by it too
    def classes(s, f, p, out): return [f.str(f.i(q + 4)) for t, n, q in f.params(p + 0x30, f.io[1 if out else 0::2], OSIZE if out else ISIZE, (5,), 16, 8 if out else 0)]
    def answer(s, what, first):
        node = s.x(0); n = s.nodes[node]; S = s.script; s.log.append('%s %s %s' % (what, s.label(node), n[0])); child = -1; f = s.file_of(s.q(node + 8)); index = struct.unpack('<H', s.u.mem_read(node + 0x1c, 2))[0]; cl = None
        if any(k == 'o' and t == 5 for k, t, _, _ in n[1]): cl = iter(s.classes(f, f.i(f.nodes + 0x3c * index + 0x14), True))
        for kind, t, _, q in n[1]:
            if kind != 'o': continue
            c = CLASSES.get(next(cl)) if t == 5 else None
            if c in FORMS and c not in ('u32', 'u8') and (first or not s.nulls): pass      # most nodes take it for granted that there is a matrix
            elif S.next(3) == 0: continue
            a = s.q(q) & ~3
            if t == 4: s.write(4, a, vector(S))
            elif c in FORMS:
                if s.nulls and S.next(12) == 0: s.w(a, 0)
                else:
                    if (node, q) not in s.blocks: s.blocks[(node, q)] = s.keep(bytes(0x40))
                    s.u.mem_write(s.blocks[(node, q)], content(S, c)); s.w(a, s.blocks[(node, q)])
            elif c == 'actor': s.w(a, s.links[S.next(4)])
            else: s.write(t, a, S.value(t, s.strings, s.limits))
        r = S.next(16); n[3] = (1 if r < 6 else 2 if r < 10 else 0 if r < 12 else 3)
        if n[2] and (first or S.next(8) == 0): child = S.next(n[2])
        s.ret(child & 0xffffffff)
    def pointer(s, c, a):
        """What a pointer leads to, by its class."""
        if a == 0: return '0'
        if c in FORMS: b = bytes(s.u.mem_read(a, struct.calcsize(FORMS[c]))); v = struct.unpack(FORMS[c], b); return ' '.join(num(x) for x in v) if c not in ('u32', 'u8') else str(v[0])
        if c == 'actor': return 'actor%d' % s.links.index(a) if a in s.links else 'actor'
        if c == 'over': n, l = s.i(a + 0x10), s.q(a + 8); return '(' + ' '.join('%d:%s:%s' % (s.i(l + 200 * i), s.cstr(s.q(l + 200 * i + 8)), (s.cstr(s.q(l + 200 * i + 0x98)) if s.i(l + 200 * i) == 1 else s.value(s.i(l + 200 * i), l + 200 * i + 0x98))) for i in range(min(n, s.i(a)))) + ')'
        return str(a)
    def outputs(s, index, context=0):
        c = s.contexts()[context]; f = s.file_of(c); node = s.q(s.q(c + 0x68) + 8 * index); h = s.q(node + 0x10) if node else 0
        if not h: return
        p = f.i(f.nodes + 0x3c * index + 0x14); m = s.call(s.q(s.q(h) + 0x10), h); out = []; cl = iter(s.classes(f, p, True))
        for t, o, z in ((0, 0x3c, 4), (1, 0x4c, 4), (2, 0x5c, 4), (3, 0x6c, 8), (4, 0x7c, 12), (5, 0x8c, 8)):
            for _ in range(f.i(p + o)): out.append(text(s.read(t, m), t) if t != 5 else s.pointer(CLASSES.get(next(cl)), s.q(m))); m += z
        if out: s.log.append('out %s%d %s' % ('%d.' % context if context else '', index, ' '.join(out)))
    def ai_board(s):
        b = s.q(s.contexts()[0] + 0x20); t0 = s.q(b); out = []
        for t, off, count in ((3, 0x100, 0x250), (0, 0x108, 0x258), (2, 0x110, 0x260), (1, 0x118, 0x268), (4, 0x120, 0x270), (5, 0x128, 0x278)):
            for j in range(s.call(s.q(t0 + count), b) & 0xffff): v = s.read(t, s.call(s.q(t0 + off), b, j)); out.append(('p%d' % s.links.index(v) if v in s.links and v else str(v) if v < 9 else 'p') if t == 5 else text(v, t))
        return 'board ' + ' '.join(out)
    def clear(s): super().clear(); s.blocks = {}; s.last = {}
