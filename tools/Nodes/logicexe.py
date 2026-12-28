# Runs the logic of maps (game::actor::ActorLogic) of the TotK 1.2.1 exe itself under Unicorn, on the game's own files: the root file of a
# group of actors with its modules, prefabs too. Real: the list of files and how they are joined, the passes of enter, update and leave
# (game::actor::ActorAIGroup), module callers, held-back outputs, the ports of the actors with their binders, and the nodes that are built.
# Replaced: the loading of resources. The other named nodes are stand-ins, as in runnerexe.py.
from nodeexe import *

GROUP_ENTER, GROUP_UPDATE, GROUP_LEAVE, GROUP_CALC = 0x71013f274c, 0x71013f2cb0, 0x710074aed8, 0x71008a5a84      # game::actor::ActorAIGroup; leave_ is the engine's
ARG, LIST_FILES, LOAD_FILE, READY, LOGIC, LOAD_LOGIC_MODULES, ADD = 0x710077abc0, 0x7100b8d260, 0x7100b8db98, 0x7100777624, 0x7100776eb4, 0x7100778058, 0x710077a920
LOGIC_TABLE, AI_MODULE, ACTORS, EVENTS = 0x71042eb288, 0x710462fe18, 0x710462e3c8, 0x710462e3e8
PARSE, SET_BOOL, SET_POINTER = 0x71007a360c, 0x7100f1cfd4, 0x7100de8abc
MARKS, MARK, EMPTY = 0x7104630300, 0x777, 0x71037b8746      # the thread's value for changed outputs, and the empty text
HOLD_TABLE, SPAWN, IS_CREATE, IS_DELETE, SET_ALIVE = 0x7104377a30, 0x71026b2004, 0x71026b1dd0, 0x71026b1e24, 0x71026b1e90      # logic::HoldActorObserverBySensorHitInfo; ActorLogicBinder

def hash_of(s): return murmur(s.encode('utf8'))
class LogicExe(NodeExe):
    """tags: the tags of each node, from Logic/NodeDefinition/Node.Product.120.aidefn.byml."""
    def __init__(s, real, tags, boards=None):
        s.changed = 0; super().__init__(real, boards, 1); s.tags = tags; s.u.mem_write(s.q(s.q(MARKS)) + 0x54, struct.pack('<I', MARK))
        s.w(s.node_table, s.pq(HOLD_TABLE))      # what class it is: only those of the logic may go on in events by their property
        # ai::AIModule: a tree of the nodes by the hash of the name, with the hashes of their tags
        l = sorted((hash_of(n), [hash_of(t) for t in v]) for n, v in tags.items())
        def tree(a, b):
            if a >= b: return 0
            m = (a + b) // 2; h, t = l[m]; left, right = tree(a, m), tree(m + 1, b); return s.keep(struct.pack('<3QI4xi4xQ', left, right, 0, h, len(t), s.keep(struct.pack('<%dI' % len(t), *t) if t else bytes(4))))
        m = s.keep(bytes(0x400)); s.w(m + 0x1d8, tree(0, len(l))); s.w(m + 0x1e8, len(l)); s.w(s.q(AI_MODULE), m)
        a = s.keep(bytes(0x400)); s.actor_state = s.keep(bytes(0x200)); s.w(a + 0x238, s.actor_state); s.w(s.q(ACTORS), a); s.events = s.keep(bytes(0x40)); s.w(s.q(EVENTS), s.events)
        s.replace(READY, lambda: s.ret(1)); s.replace(LOAD_FILE, s._load); s.replace(LOAD_LOGIC_MODULES, s._modules)
        t = [s.pq(LOGIC_TABLE + 8 * k) for k in range(20)]; s.make_creator = t[0x68 // 8]; t[0x68 // 8] = s.creator_of_logic(); s.logic_table = s.keep(struct.pack('<20Q', *t))
        s.group_table = s.keep(struct.pack('<32Q', *[s.keep(RETURN)] * 32)); s.mark = s.area
    def _stub(s, u, a, z, ud):
        n = s.names.get(a)
        if n and 'TlsValue' in n and s.x(0) & 0xffffffff == MARK:
            if 'Set' in n: s.changed = s.x(1) & 0xffffffff
            else: s.ret(s.changed)
        else: super()._stub(u, a, z, ud)
    def write(s, t, a, v):
        """A stand-in writes: as ai::Output::set."""
        old = bytes(s.u.mem_read(a, VALUE_SIZE[t])) if a else b''; super().write(t, a, v)
        if a and s.changed >> 31 and (old != bytes(s.u.mem_read(a, VALUE_SIZE[t])) if t not in (2, 4) else any(x != y for x, y in zip(struct.unpack('<%df' % (len(old) // 4), old), struct.unpack('<%df' % (len(old) // 4), s.u.mem_read(a, len(old)))))): s.changed = 0x80000001
    def answer(s, what, first):
        node = s.x(0); n = s.nodes[node]; S = s.script; s.log.append(('%s %s %s %s' % (what, s.label(node), n[0], s.show(n[1], 'pi'))).rstrip())
        for kind, t, _, q in n[1]:
            if kind == 'o' and S.next(3) != 0: s.write(t, s.q(q) & ~3, S.value(t, s.strings, s.limits))
        s.ret(0xffffffff)
    def creator_of_logic(s):
        """createElementCreator as in the exe, but named nodes that are not built are asked for here."""
        s.after = s.trap(s._creator); s.asked = s.trap(s._create_logic); s.asks = s.keep(bytes(0x80)); s.own_create = None; return s.keep(code(0xa9bf7bfd, *s.load(9, s.make_creator), 0xd63f0120, *s.load(9, s.after), 0xd63f0120, 0xa8c17bfd, 0xd65f03c0))
    def _creator(s):
        c = s.x(0); t = [s.q(s.q(c) + 8 * k) for k in range(9)]
        if s.own_create is None: s.own_create = t[3]; s.u.mem_write(s.asks, s.dispatch())      # once: the emulator keeps what it made of code
        assert t[3] == s.own_create; t[3] = s.asks; s.w(c, s.keep(struct.pack('<9Q', *t)))
    def dispatch(s):
        """The trap answers with a node, or with 1: the exe makes it."""
        return code(0xa9be7bfd, 0xa90107e0, *s.load(9, s.asked), 0xd63f0120, 0xf100041f, 0x54000060, 0xa8c27bfd, 0xd65f03c0, 0xa94107e0, 0xa8c27bfd, *s.load(9, s.own_create), 0xd61f0120)
    def _create_logic(s):
        name = s.cstr(s.q(s.x(1) + 0x18)); t = s.tags.get(name, ())
        if name in s.real or 'ActorLogic' in t: s.ret(1)
        else: s._create_or_not()
    # ---- the files
    def _load(s): b = s.x(0); s.w(b + 0x18, s.files[s.loaded][1]); s.loaded += 1; s.ret(1)
    def _modules(s):
        """loadLogicModules without the resources: x0 the logic, x2 the list of numbers, x3 the file."""
        logic, l, x = s.x(0), s.x(2), s.x(3); todo = []
        def go(x):
            f = next(f for f, r in s.files if r == x)
            for name, category, count in f.modules():
                name = name.rsplit('.', 1)[0]      # 0x71007787b0
                if 'PrefabModule' in s.tags.get(name, ()):
                    for k in range(s.i(logic + 0x18)):
                        r = s.q(s.q(s.q(logic + 0x20) + 0x158 * k) + 0x18)
                        if r and next(g for g, y in s.files if y == r).name == name: go(r); break
                    continue
                ring, n = s.q(logic + 0x38), s.i(logic + 0x48); at = next((k for k in range(n) if s.cstr(s.q(ring + 0x18 * k + 0x10)) == name), n)
                if at == n:
                    assert n < 16, 'too many modules'; d = s.find('Logic/' + name + '.ainb') or s.find('CommonLogic/' + name + '.ainb')
                    assert d, 'a module is missing'; a = s.keep(d + bytes(16)); r = s.extract_now(a); s.files.append((File(d), r)); s.w(ring + 0x18 * n, 1, r, s.text(name)); s.u.mem_write(logic + 0x48, struct.pack('<i', n + 1))
                for _ in range(count): s.add_number(l, at)
                go(s.q(ring + 0x18 * at + 8))
        go(x)
    def extract_now(s, a): return s.ready[next(k for k, d in s.data.items() if bytes(s.u.mem_read(a, len(d))) == d)]
    def add_number(s, l, v):
        """0x710077a920"""
        n, room = s.i(l), s.i(l + 4)
        if n >= room: return
        p = s.q(l + 0x10); s.w(l + 0x10, s.q(p) if p else 0); s.u.mem_write(p, struct.pack('<I', v)); s.w(s.q(l + 8) + 8 * n, p); s.u.mem_write(l, struct.pack('<i', n + 1))
    def prefabs(s, root, find):
        """The files of the group: the root, and one for each prefab in it, with its name and where it is."""
        out = [('Logic/' + root, 'root', '', find('Logic/' + root + '.ainb'))]
        def go(d, at):
            f = File(d)
            for k in range(f.count):
                o = f.nodes + 0x3c * k; name = f.str(f.i(o + 8))
                if not f.d[o + 6] & 2 or 'PrefabModule' not in s.tags.get(name, ()): continue
                p = f.i(o + 0x14); q = next((q for t, n, q in f.params(p, f.props, PSIZE, (3,), 8, 0) if f.str(n) == 'InstanceName'), None); c = find('Logic/' + name + '.ainb')
                if q is None or not c or len(out) >= 64: continue
                inst = f.str(f.i(q + 8)); here = (at + '/' if at else '') + inst; out.append(('Logic/' + name, inst, here, c)); go(c, here)
        go(out[0][3], ''); return out
    # ---- a case
    def open_logic(s, root, find, seed):
        for a, d in s.fixed: s.u.mem_write(a, d)
        s.log = []; s.clear(); s.made = {}; s.nodes = {}; s.texts = {'': EMPTY}; s.changed = 0; s.script = Script(seed); s.files = []; s.loaded = 0; s.find = find; s.seed = seed; s.shared = {}; s.nulls = False; s.strings = STRINGS; s.script.odd = False; s.limits = NUMBERS; s.u.mem_write(s.events, bytes(0x40)); s.u.mem_write(s.actor_state, bytes(0x200))
        r = []; v = seed & 0xffffffff
        for k in range(1, 5): v = ((v ^ v >> 30) * 0x6c078965 + k) & 0xffffffff; r.append(v)
        s.u.mem_write(s.random, struct.pack('<4I', *r)); l = s.prefabs(root, find); s.data = {}; s.ready = {}; s.parts = l
        for _, _, _, d in l: s.files.append((File(d), s.extract(s.keep(d + bytes(16)))))
        # every module that any of them can load is read before, because a trap cannot call the exe
        def all_modules(d):
            for name, _, _ in File(d).modules():
                name = name.rsplit('.', 1)[0]
                if 'PrefabModule' in s.tags.get(name, ()) or name in s.data: continue
                m = find('Logic/' + name + '.ainb') or find('CommonLogic/' + name + '.ainb')
                if m: s.data[name] = m; s.ready[name] = s.extract(s.keep(m + bytes(16))); all_modules(m)
        for p in l: all_modules(p[3])
        g = s.group = s.keep(bytes(0x400)); s.w(g, s.group_table); o = s.logic = s.keep(bytes(0x280)); s.w(g + 0x20, o)
        if s.boards: s.w(g + 0x30, s.boards[1][1])
        s.w(o, s.logic_table); s.w(o + 0x38, o + 0x208 + 0x18); s.w(o + 0x38, s.keep(bytes(0x18 * 16))); s.w(o + 0x40, 16); a = s.keep(bytes(0x4b00)); s.call(ARG, a); s.u.mem_write(a, struct.pack('<I', len(l)))
        for k, (path, inst, here, _) in enumerate(l):
            s.w(a + 8 + 8 * k, s.text(path + '.ain'))
            for at, t in ((0x208, inst), (0x2608, here)): p, n = s.q(a + at + 0x90 * k), s.i(a + at + 0x90 * k + 8); s.u.mem_write(p, t.encode('utf8')[:n - 1] + b'\0')
        s.call(LIST_FILES, o, 0, 0, a, 0, s.heap); assert s.i(o + 0x18) == len(l); s.u.mem_write(o + 0x1de, bytes([s.u.mem_read(o + 0x1de, 1)[0] | 1]))
        assert s.call(LOGIC, o, 0, 0, g, s.heap) & 1; s.last = {}
        for _, c in s.binders():
            if c: s.call(PARSE, c)      # as parseAIGroupBcett does, when the group has its blackboard
    def binders(s): n, a = s.i(s.logic + 0x18), s.q(s.logic + 0x20); return [(k, s.q(a + 0x158 * k + 8)) for k in range(n)]
    def use(s, controller): s.controller = controller; return s.contexts()
    def parts_of(s):
        for k, c in s.binders():
            if c:
                for j, x in enumerate(s.use(c)): yield k, j, x
    def label(s, node):
        c = s.q(node + 8); at = next(((k, j) for k, j, x in s.parts_of() if x == c), None) if s.known is None else s.known.get(c)
        return '%s.%d' % ('%d.%d' % at if at else '?', struct.unpack('<H', s.u.mem_read(node + 0x1c, 2))[0])
    known = None
    def learn(s): s.known = {x: (k, j) for k, j, x in s.parts_of()}
    def step(s, f, frames=1.0): s.u.mem_write(s.time, struct.pack('<f', frames)); s.callf(f, (frames, struct.unpack('<f', struct.pack('<f', frames / 30))[0]), s.group)
    def actors(s):
        """The nodes that stand for an actor: where they are, themselves, and their ports by type and hash."""
        for (k, j), c in sorted((v, x) for x, v in s.known.items()):
            n, a = s.i(c + 0x60), s.q(c + 0x68)
            for i in range(n):
                node = s.q(a + 8 * i)
                if node and s.q(node) == s.port_table: yield (k, j, i), node, s.ports(node)
    port_table = 0x71045fdc70 - 0x10
    def binders_of(s):
        """What the logic wants of each actor, asked as its PreActor asks."""
        s.bound = []
        for (k, j, i), node, ports in s.actors(): b = s.keep(bytes(0x40)); s.w(b + 8, node); s.call(SPAWN, b); s.bound.append(('%d.%d.%d' % (k, j, i), b, node, ports))
    def wants(s):
        for name, b, node, _ in s.bound:
            if s.q(b + 0x18) and s.q(b + 0x20):
                v = 'wants %s %d %d' % (name, s.call(IS_CREATE, b) & 1, s.call(IS_DELETE, b) & 1)
                if s.last.get(b) != v: s.last[b] = v; s.log.append(v)
    def ports(s, node):
        out = {}
        def go(p):
            if p: go(s.q(p)); out[s.i(p + 0x18) & 0xffffffff] = (s.u.mem_read(p + 0x38, 1)[0], s.cstr(s.q(p + 0x20)), s.q(p + 0x28)); go(s.q(p + 8))
        go(s.q(node + 0x20)); return out
    def outs(s):
        """What changed since the last time in all nodes and blackboards."""
        for c, (k, j) in s.known.items():
            f = s.file_of(c); n, a = s.i(c + 0x60), s.q(c + 0x68)
            for i in range(n):
                node = s.q(a + 8 * i); h = s.q(node + 0x10) if node else 0
                if not h: continue
                p = f.i(f.nodes + 0x3c * i + 0x14); m = s.call(s.q(s.q(h) + 0x10), h); held = s.call(s.q(s.q(h) + 0x18), h); lines = []
                for m, first in ((m, 1), (held, 0)):
                    out = []
                    for t, o, z in ((0, 0x3c, 4), (1, 0x4c, 4), (2, 0x5c, 4), (3, 0x6c, 8), (4, 0x7c, 12), (5, 0x8c, 8)):
                        for _ in range(f.i(p + o) if m and (first or t < 5) else 0): out.append(text(s.read(t, m), t)); m += z
                    lines.append(' '.join(out))
                v = 'out %d.%d.%d %s' % (k, j, i, lines[0]) + (' / ' + lines[1] if lines[1] else '')
                if lines[0] and s.last.get(node) != v: s.last[node] = v; s.log.append(v)
            b = s.q(c + 0x20); t0 = s.q(b); out = []
            for t, off, count in ((3, 0x100, 0x250), (0, 0x108, 0x258), (2, 0x110, 0x260), (1, 0x118, 0x268), (4, 0x120, 0x270), (5, 0x128, 0x278)):
                for i in range(s.call(s.q(t0 + count), b) & 0xffff): out.append(text(s.read(t, s.call(s.q(t0 + off), b, i)), t))
            v = 'board %d.%d %s' % (k, j, ' '.join(out))
            if out and s.last.get(b) != v: s.last[b] = v; s.log.append(v)
        s.wants(); s.log.append('state %d %d' % tuple(s.u.mem_read(s.logic + 0x1dc, 2)))
