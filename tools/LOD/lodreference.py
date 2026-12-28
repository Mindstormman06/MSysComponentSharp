# Has the TotK 1.2.1 exe decide how much of made-up actors is calculated: LODComponent::postInitialize, onReset, setCalcInterval and all that they call, LODModule::calc (0x710077fa74), the rules
# that the game adds (LODCallback) and the pause mask of ActorBase::frameStartCalc_, for tools/MSysComponentSharp.Verify --lod.
# What the exe finds is made here: actors with a place and a box, links between them, bodies, characters, effects, events, cameras. What stands in for the graphics chip gives made-up answers.
# With the documents of the game (documents.pkl of MSysROMSharp/tools/ParamSchema/collect.py) the first line is what the getters of LODParam give for each of its files, after the exe has read them.
# usage: lodreference.py <main121> <output .txt.gz> <cases> <seed> [processes] [documents.pkl]
import base64, gzip, json, math, multiprocessing, os, pickle, random, struct, sys, time
HERE = os.path.dirname(os.path.abspath(__file__)); sys.dont_write_bytecode = True; sys.path.insert(0, os.path.join(HERE, '..', '..', '..', 'MSysEngineSharp', 'tools', 'ModuleTables'))
import runnerexe as R
from runnerexe import *

CALC, POST_INITIALIZE, RESET, START_CALC = 0x710077fa74, 0x7100a2a604, 0x7100d39708, 0x71008a9378
COMPLETE, QUERY_INITIALIZE, QUERY_SUBMIT, QUERY_CALC, REQUEST_PAUSE, PAUSE_PHYSICS, DUMMY = 0x71007bc5c4, 0x7100a2b728, 0x71008e5004, 0x71010c3298, 0x7100786948, 0x7100dded3c, 0x71007b5b70
LINEAR, ANGULAR, PUSH_MASK, ERASE_MASK, SET_SPEED, VISIT_BODIES, VISIT_SENSORS = 0x71007854d0, 0x7100785994, 0x71008aa77c, 0x71007fc9e0, 0x7100f6897c, 0x71008aa374, 0x71008aa574
UPDATE_VIEWS = 0x710077fb90; CALLBACK_TABLE = 0x7104348320; CROWD = 0x71017a6288
PROCESSES, TIME, MODULE, CALLBACK, PHYSICS_MODULE, LINKS = 0x710462ded8, 0x710462df08, 0x710462e818, 0x71046368b0, 0x710462e038, 0x710462e3c8
F, I, B, V = 'f', 'i', 'b', 'v'
# name, kind, its getter, what it is now and then
PARAMS = [('IsAutoPause', B, 0x7100d39854), ('DefaultForbidPushJobPreCalc', B, 0x7100a2b42c), ('DefaultForbidPushJobPostCalc', B, 0x7100a2b068), ('DefaultForbidPushJobPostSensor', B, 0x7100a2b484), ('DefaultForbidPushJobBlank', I, 0x7100a2b4dc),
          ('AlwaysForbidPushJob', B, 0x710074f7b4), ('ForbidPushJobDistance', F, 0x710074f75c), ('ApplyScaleTypeToForbidPushJob', I, 0x710074f80c), ('ForbidPushJobBlank', I, 0x71010a1660), ('ForbidPushJobRadiusOutsideView', F, 0x71010a15b0),
          ('ForbidPushJobPreCalc', B, 0x7100a2afc0), ('ForbidPushJobPostCalc', B, 0x7100a2b014), ('ForbidPushJobPostSensor', B, 0x7100a2b3d4), ('UseAreaJudge', B, 0x7100a2b2cc), ('UseOcclusionQuery', I, 0x7100a2b534), ('UseOcclusionQuerySphere', B, 0x7100784f68),
          ('ActorRadiusScale', F, 0x7100784eb8), ('ActorHeightScale', F, 0x7100784f10), ('ActorPositionOffset', V, 0x7100786c2c), ('AreaNearDistance', F, 0x71010a0ba4), ('AreaMiddle0DistanceScale', I, 0x71010a1608), ('EnableCalcSkip', I, 0x7100a2af18),
          ('CalcIntervalOnCalcSkipForce', I, 0x7100784e60), ('EnableXLinkSkip', B, 0x7100784e08), ('IsCheckKinematicRigidBodyMove', B, 0x7100785018), ('ForbidCalcSkipInFrontViewDist', F, 0x7100786c84), ('EnableClothSkip', I, 0x7100a2b324),
          ('IsAlwaysClothSkip', B, 0x7100785070), ('IsClothSkipForceIfDistant', I, 0x7100a2b274), ('EnableClothSkipRescue', I, 0x7100a2b21c), ('ClothSkipNearestPriority', I, 0x7100784fc0), ('IsClothSkipKeepAtInit', I, 0x7100d398a8),
          ('EnableDrawSkip', I, 0x7100a2b37c), ('CalcSkipRescuePriority', I, 0x7100784db0), ('EnableRescueDistanceLimit', B, 0x71007857d8), ('CalcSkipRescueDistance', F, 0x7100785940), ('EnableRescueInOutsideViewFar', B, 0x7100785210),
          ('IgnoreProhibitionByXLink', B, 0x7100784d58), ('IsAlwaysDisableInEventMember', B, 0x7100a2af6c), ('IsCharacter', I, 0x7100a2b0bc), ('IsConstActor', I, 0x7100a2b114), ('UsePhysicsPause', I, 0x7100a2aec4), ('UseActiveAsMoving', B, 0x7100a2b16c),
          ('CheckMainRigidBodyTrackingBone', B, 0x7100a2b1c4), ('IsNoAutoParentOnModelBind', B, 0x71010a1558)]
OTHERS = [('AlwaysForbidCalcOnSleepJob', B, 0x7100d2c3cc), ('IsFixPostCalcJobInterval', B, 0x71008a9e88)]
# game::lod::GameLODParam: where its values are, as updateUserFlags (0x7101708844) reads them
GAME = [('CalcSkipInFrontEnable', I, 0x34), ('AlwaysCalcSkipInFront', I, 0x30), ('UseCalcSkipInFrontInterval', B, 0x3f), ('IsEnemyForCalcSkipInFront', I, 0x38), ('IsNoBgUpdateEntityWorld', B, 0x3e), ('IgnoreLODDisableOnAreaCulling', B, 0x3d)]
f32 = lambda v: struct.unpack('<f', struct.pack('<f', v))[0]; hexf = lambda *v: [struct.unpack('<I', struct.pack('<f', x))[0] for x in v]; NOT = float('nan')
FRUSTUM = 0x224

class Lod(R.RunnerExe):
    def __init__(s):
        super().__init__(); s.submitted = {}; s.answers = {}; s.velocity = {}; s.count = {}; s.masks = {}; s.stops = set()
        nothing = s.trap(lambda: None); s.nothing = nothing; s.same = s.itself; s.values = {}; s.value = s.trap(lambda: s.ret(s.values.get((s.x(0), 'v'), 0)))
        s.slot = {o: s.trap(lambda o=o: s.ret(s.values.get((s.x(0), o), 0))) for o in (0x60, 0x80, 0xd0, 0xe8, 0xf0, 0x110, 0x148, 0x1b8)}
        s.slot[0xd0] = s.trap(lambda: s.ret(s.values[s.x(0), 0xd0][s.x(1) & 0xffffffff])); s.slot[0x60] = s.trap(lambda: s.u.reg_write(UC_ARM64_REG_S0, s.values[s.x(0), 0x60]))
        t = [nothing] * 0x60; t[0] = s.same
        for o, a in s.slot.items(): t[o // 8] = a
        s.table = s.keep(struct.pack('<96Q', *t))
        for a, f in {COMPLETE: lambda: None, QUERY_INITIALIZE: s._query, QUERY_SUBMIT: s._submit, QUERY_CALC: s._answer, REQUEST_PAUSE: lambda: s.add('requests', s.x(0)), PAUSE_PHYSICS: lambda: s.add('physics', s.x(0)), DUMMY: lambda: s.ret(s.dummy),
                     LINEAR: lambda: s._velocity(0), ANGULAR: lambda: s._velocity(1), PUSH_MASK: lambda: s.masks.__setitem__(s.x(0), s.x(2) & 0xffffffff), ERASE_MASK: lambda: s.masks.__setitem__(s.x(0), 0), SET_SPEED: lambda: s.stops.add(s.x(0)),
                     VISIT_BODIES: lambda: None, VISIT_SENSORS: lambda: None}.items(): s.replace(a, f)
        # where the values are: each getter gives the address of its own, if the byte that says that it is there is set
        probe = s.keep(b'\xff' * 0x180); s.fields = [(n, k, s.call(g, probe) - probe) for n, k, g in PARAMS]
        s.dummy = s.game({}); s.processes = s.keep(bytes(0x600)); s.w(s.q(PROCESSES), s.processes); s.time = s.keep(bytes(0x200)); s.w(s.q(TIME), s.time)
        s.links = s.keep(bytes(0x40)); a = s.keep(bytes(0x300)); s.w(a + 0x240, s.links); s.w(s.q(LINKS), a)
        s.constraints = s.keep(bytes(0x40)); a = s.keep(bytes(0x200)); b = s.keep(bytes(0x200)); s.w(a + 200, b); s.w(b + 0x120, s.constraints); s.w(s.q(PHYSICS_MODULE), a)
        e = s.keep(bytes(0x200)); s.w(e, e + 0x100, e + 0x120); s.w(e + 0x20, e + 0x140); s.w(e + 0x30, e + 0x160)          # {no value, one tied by the first, one by the second}
        s.w(e + 0x120, 0); x = s.keep(bytes(0x200)); y = s.keep(bytes(0x200)); z = s.keep(bytes(0x200)); s.w(y + 0x1d8, 1); s.w(z + 0x1e0, 1); L = s.keep(bytes(0x80)); s.w(L, x); s.w(L + 0x20, y); s.w(L + 0x40, z); s.w(L + 0x60, 0)
        s.u.mem_write(s.constraints + 0x28, struct.pack('<i', 4)); s.w(s.constraints + 0x30, L)
        s.u.mem_write(UPDATE_VIEWS, code(0xd503201f))                                          # the cameras are made here
        thread = [s.nothing] * 32; thread[0x60 // 8] = s.trap(lambda: s.ret(0x10)); s.w(s.tls, s.keep(struct.pack('<32Q', *thread)))      # the thread of the processes itself: nothing is locked
        s.mark = s.area
    def replace(s, at, f): s.u.mem_write(at, code(0x58000049, 0xd61f0120) + struct.pack('<Q', s.trap(f)))
    def add(s, what, o): s.count[what, o] = s.count.get((what, o), 0) + 1
    def wi(s, a, *v): s.u.mem_write(a, struct.pack('<%dI' % len(v), *[x & 0xffffffff for x in v]))
    def wb(s, a, *v): s.u.mem_write(a, bytes(x & 0xff for x in v))
    def wh(s, a, v): s.u.mem_write(a, struct.pack('<H', v & 0xffff))
    def wf(s, a, *v): s.u.mem_write(a, struct.pack('<%dI' % len(v), *v))         # floats as their bits
    def new(s, n): a = s.keep(bytes(n)); s.w(a, s.table); return a
    def _velocity(s, k): s.wf(s.x(1), *s.velocity[s.x(0)][k])
    def _query(s): q = s.x(0); b = s.new(0x100); s.w(q + 8, b); s.wb(q + 0x20, 0); s.queries[q] = b
    def _submit(s): b = s.queries[s.x(0)]; s.submitted[s.x(0)] = list(struct.unpack('<5I', s.u.mem_read(b + 0x80, 0x14)))
    def _answer(s): a = s.answers.get(s.x(0)); s.wb(s.x(0) + 0x20, 0 if a is None else 1 | a << 1)
    def put_values(s, at, fields, values, has):
        s.u.mem_write(at + has[0], b'\1' * has[1])
        for n, k, o in fields:
            v = values[n]
            if k == B: s.wb(at + o, v)
            elif k == I: s.wi(at + o, v)
            else: s.wf(at + o, *(v if k == V else [v]))
    def game(s, values):
        a = s.new(0x80); v = {n: 0 for n, _, _ in GAME}; v.update(values); s.put_values(a, GAME, v, (0x40, 8)); return a

    def scene(s, c):
        """Sets up what stays the same."""
        s.u.mem_write(s.mark, bytes(max(s.area - s.mark, 0))); s.area = s.mark; s.velocity.clear(); s.values.clear(); s.queries = {}; s.answers.clear(); s.count.clear(); s.submitted.clear(); s.masks.clear()
        m = s.module = s.new(0x200); s.w(s.q(MODULE), m); cb = s.keep(bytes(0x40)); s.w(cb, CALLBACK_TABLE); s.wb(cb + 8, 1); s.w(s.q(CALLBACK), cb); s.w(m + 0xb8, cb); s.callback = cb
        for o in (0x20, 0x38, 0xc8, 0xe8): s.w(m + o, m + o, m + o)
        s.wi(m + 0x34, 0x20); s.wi(m + 0x8c, 3, 6); s.wf(m + 0x94, *hexf(1.0))
        params = []
        for p in c['params']: d = s.new(0x180); s.put_values(d, s.fields, p, (0xb0, 0x40)); r = s.keep(bytes(0x200)); s.w(r + 0x150, d); s.wi(r + 0x164, 100); params.append(r)
        s.views = []
        s.actors = []; s.comps = []; s.units = []; s.parts = []; table = []
        for k, a in enumerate(c['actors']):
            o = s.new(0x800); t = s.new(0x800); unit = s.keep(bytes(0x80)); s.w(unit + 0x40, o); s.wi(unit + 0x48, a['id']); s.w(o + 0x228, t); s.wi(o + 0x10, a['id']); s.wi(o + 0x24, 4)
            pre = s.keep(bytes(0x100)); info = s.keep(bytes(0x100)); s.w(o + 0x370, pre); s.w(pre + 0x18, info); s.wh(pre + 0xac, a['group']); s.wi(pre + 0xf0, 0x7fffffff)
            if a['row']: r = s.keep(bytes(0x100)); s.w(info + 200, r); s.wi(r + 0x88, a['row'][1]); s.wf(r + 0xac, a['row'][0])
            s.actors.append(o); s.units.append(unit); s.parts.append({})
        rows = [(n, a) for a in range(len(c['actors'])) for n in c['actors'][a]['links']]; at = s.keep(bytes(0x20 * len(rows) + 0x20)); s.wi(s.links + 0x20, len(rows)); s.w(s.links + 0x28, at)
        for j, (n, a) in enumerate(rows):
            last = j + 1 == len(rows) or rows[j + 1][1] != a; s.wi(at + 0x20 * j, 0x7fffffff if last else j + 1); s.w(at + 0x20 * j + 8, a + 1, 0, s.keep(n.encode() + b"\0"))
            if j == 0 or rows[j - 1][1] != a: s.wi(s.q(s.actors[a] + 0x370) + 0xf0, j)
        for k, a in enumerate(c['actors']): s.setup(k, a, params, table)
        d = s.keep(b''.join(struct.pack('<2Q', *e) for e in table) + bytes(16)); s.wi(s.processes + 0x2f0, len(table) + 1); s.w(s.processes + 0x2f8, d)
    def link(s, at, to): s.w(at, 0, s.units[to]); s.wi(at + 0x10, s.i(s.units[to] + 0x48))
    def setup(s, k, a, params, table):
        o = s.actors[k]; t = s.q(o + 0x228); P_ = s.parts[k]; put = lambda slot, v: s.w(t + 8 * slot, v)
        c = s.new(0xc0); s.comps.append(c); s.wh(c + 0x74, 1); s.wi(c + 0x70, 0xffffffff); s.wi(c + 0x80, 0xffff); s.wi(c + 0x84, 0x7fc00000); s.wb(c + 0xae, 1); put(22, c)
        for x in (a['slots'] or []): put(x, s.new(0x200))
        if a['model'] is not None:
            m = s.new(0x40); put(1, m); s.values[m, 0xf0] = a['model'][1]
            if a['model'][0] is not None: x = s.new(0x100); y = s.new(0x100); s.w(x + 0x40, y); s.wi(y + 0x38, a['model'][0]); s.values[m, 0xe8] = x
        if a['physics'] is not None:
            p = s.new(0x100); put(10, p); P_['physics'] = p; h = a['physics']
            if h['set']:
                q = s.new(0x200); s.w(p + 0x20, q); P_['bodies'] = [[s.new(0x300) for _ in g] for g in h['groups']]; own = len(h['groups']) - h['cloth groups']; e = []
                for g, B_ in zip(h['groups'], P_['bodies']):
                    r = s.new(0x40); L = s.keep(b''.join(struct.pack('<3Q', 0, b, 0) for b in B_) + bytes(24)); N = s.keep(b''.join(struct.pack('<2I2Q', 0, 0xffffffff if bone else 0xffff0003 if j % 2 else 3, 0, 0) for j, bone in enumerate(g)) + bytes(24))
                    s.wi(r + 0x10, len(B_)); s.w(r + 0x18, L); s.wi(r + 0x20, len(B_)); s.w(r + 0x28, N); e.append(r)
                L = []
                for r in e[:own]: w = s.new(0x20); s.w(w + 8, r); L.append(w)
                s.wi(q + 0x18, own); s.w(q + 0x20, s.keep(struct.pack('<%dQ' % (own + 1), *L, 0)))
                if h['cloth groups']: y = s.new(0x40); s.w(q + 0x128, y); s.values[y, 0x80] = len(e) - own; s.values[y, 0xd0] = e[own:]
                if h['main'] is not None: s.w(q + 0x150, P_['bodies'][h['main'][0]][h['main'][1]])
                if h['cloth']: y = s.new(0x200); s.w(q + 0x158, y); s.wi(y + 0xb0, h['cloth'][0]); s.w(y + 0xb8, s.keep(struct.pack('<Q', s.keep(struct.pack('<Q', s.new(0x80) if h['cloth'][1] else 0))))); s.w(y + 0x130, h['cloth'][2])
                if h['tie'] is not None: y = s.new(0x20); s.wh(y + 0xc, h['tie']); s.w(q + 0x140, y)
                s.wb(q + 0x189, h['fixed'] << 3)
                if h['character'] is not None:
                    y = s.new(0x100); s.w(q + 0x10, y); P_['control'] = y; x = s.new(0x100); s.w(y + 8, x); P_['mover'] = x; z = s.new(0x300); s.w(x + 0x20, z); P_['push'] = z
                    z = s.new(0x80); s.w(x + 0x40, z); P_['states'] = z; [s.w(z + 0x38 + 8 * j, s.new(0x20)) for j in range(3)]
                    if h['character']: b = s.new(0x300); s.w(x + 0x18, b); P_['own'] = b
            P_['physics'] = p
        if a['effects']: x = s.new(0x100); put(13, x); s.w(x + 0x10, o); P_['effects'] = x, s.new(0x60), s.new(0x60); z = s.new(0x20); put(14, z); P_['sub'] = z
        if a['event']: x = s.new(0x100); put(17, x); P_['event'] = x
        if a['bound'] is not None or a['bind']: x = s.new(0x100); put(3, x); s.wi(x + 0x80, 0xffffffff); P_['bind'] = x
        if a['mode'] is not None: x = s.new(0x100); put(77, x); s.wb(x + 0x2e, a['mode'])
        if a['held'] is not None:
            x = s.new(0x200); put(136, x); s.wi(x + 0x80, 0xffffffff); s.wi(x + 0xd8, 3 if a['held'] == 2 else 1)
            if a['held'] == 1: s.link(x + 0x70, k)
        if a['attention'] is not None: x = s.new(0x100); put(38, x); s.w(x + 0x70, a['attention'])
        for j, n in enumerate(a['jobs']):
            if n is not None: x = s.new(0x40); y = s.new(0x40); s.w(x + 0x28, y); s.wb(y + 0x12, 1, n); s.w(o + 0x258 + 8 * j, x)
        
        if k == 0: table.append((0, 0))
        ring = [len(table) + j for j in range(len(a['needs']))]
        for d in a['needs']: table.append((o, s.actors[d]))
        cap = len(ring) + 2; start = a['id'] % cap; L = [0] * cap
        for j, r in enumerate(ring): L[(start + j) % cap] = r
        s.w(o + 0x1c0, s.keep(struct.pack('<%dH' % cap, *L))); s.wi(o + 0x1c8, cap, start, len(ring))
        if a['game'] is not None: x = s.new(0x80); put(21, x); y = s.keep(bytes(0x200)); s.w(x + 0x18, y); s.w(y + 0x150, 1); g = s.keep(bytes(0x200)); s.w(g + 0x150, s.game(a['game'])); L = [(0x1000, 0), (0x52e3e0b8, g), (0xf0000000, 0)]; s.wi(x + 0x30, 3); s.w(x + 0x38, s.keep(struct.pack('<3Q', *[s.keep(struct.pack('<2Q', *e)) for e in L])))
        s.wf(o + 0x2e4, *a['scale']); arg = s.keep(bytes(0x80)); b = s.keep(bytes(0x40)); s.w(arg, o, s.heap, s.heap)
        if a['param'] is not None: s.w(b + 0x18, params[a['param']]); s.w(arg + 0x38, b); s.call(POST_INITIALIZE, c, arg)
        else: s.w(c + 0x10, o); s.w(c + 0x18, 0); [s.w(c + d, s.q(t + 8 * n)) for d, n in ((0x30, 17), (0x38, 13), (0x40, 3), (0x48, 10))]; p = s.q(t + 80); s.w(c + 0x50, s.q(p + 0x20) if p else 0)
        s.w(o + 0x28, 0)

    def dynamic(s, k, a, d):
        """What is new in this frame."""
        o, c, P_ = s.actors[k], s.comps[k], s.parts[k]; s.wi(o + 0x24, d['state']); T = d['transform']; s.wf(o + 0x2c0, *T[:9]); s.wf(o + 0x2b4, *T[9:]); s.wf(o + 0x2e4, *d['scale']); s.wf(o + 0x350, *d['box'])
        s.wb(o + 0x4b0, d['calculated']); s.wi(o + 0x3fc, d['pause'] << 5); s.wi(o + 0x440, d['changed'] << 12 | d['no effects'] << 25); s.values[o, 0x110] = d['drawable']; s.values[o, 0x1b8] = d['rate']
        flags = struct.unpack('<Q', s.u.mem_read(c + 0xb0, 8))[0]; s.w(c + 0xb0, (flags | d['on']) & ~d['off']); s.wi(c + 0x5c, (s.i(c + 0x5c) & 0xffffffff | d['game on']))
        if d['later']: s.w(c + 0xb0, s.q(c + 0xb0) | 1 << 52); s.wb(s.q(s.q(o + 0x260) + 0x28) + 0x12, 0) if s.q(o + 0x260) else None
        for r in d['reasons']: s.call(0x71006858a4, c, r)
        if d['now']: s.call(0x7100842d10, c)
        s.wb(c + 0xbf, s.b(c + 0xbf)); q = s.q(c + 0x98)
        if q: s.answers[q] = d['answer']
        s.wi(c + 0x70, 0xffffffff)
        if d['own'] is not None: s.link(c + 0x60, d['own'])
        if 'bind' in P_: s.wi(P_['bind'] + 0x80, 0xffffffff); d['bound'] is not None and s.link(P_['bind'] + 0x70, d['bound'])
        def body(b, v): bits_, T, x, y = v; s.w(b + 0x68, bits_ << 6 & 0xc0 | (bits_ >> 2) << 15); s.velocity[b] = x, y; s.wf(b + 0x98, *[z for r in range(3) for z in (*T[3 * r:3 * r + 3], T[9 + r])])
        if d['bodies'] is not None: [body(b, v) for B_, G in zip(P_['bodies'], d['bodies']) for b, v in zip(B_, G)]
        if 'physics' in P_: s.wi(P_['physics'] + 0x48, d['bit6'] << 6)
        if d['character'] is not None:
            y = d['character']; s.values[P_['mover'], 0x60] = y['speed']; s.wf(P_['push'] + 0x1ec, *y['push']); z = P_['states']; s.wi(z + 0x50, y['state'][0]); [s.wi(s.q(z + 0x38 + 8 * j) + 8, v) for j, v in enumerate(y['state'][1])]
            if 'own' in P_: body(P_['own'], y['body']); s.wi(P_['own'] + 0x240, y['plain'])
        if d['effects'] is not None:
            x, y, z = P_['effects']; e = d['effects']; s.w(x + 0x70, y if e[0] is not None else 0, z if e[1] is not None else 0); s.values[P_['sub'], 0x148] = e[2]
            for r, v in ((y, e[0]), (z, e[1])): v is not None and (s.wi(r + 0x40, v[0]), s.wb(r + 0x18, v[1]))
        if d['event'] is not None:
            e = d['event']; x = P_['event']; r = s.new(0x200); s.w(x + 0x18, r if e[0] is not None else 0); s.wh(x + 0x84, e[1])
            for j, v in enumerate(e[0] or []): v is not None and (s.w(r + (0x10, 0x48, 0x80, 0xb8)[j], 1), s.wb(r + (0x18, 0x50, 0x88, 0xc0)[j], v))

    def view(s, v):
        a = s.new(0x4e0); s.wf(a + 0x50, *v['at']); s.wf(a + 0x284, *v['layer at']); s.wb(a + 0x4b8, v['same'])
        for o, ok, f in ((0x5c, 0x280, v['frustum']), (0x290, 0x4b4, v['layer'])):
            if f: s.wf(a + o, *f[0]); s.wf(a + o + 0xa0, *f[1]); s.wf(a + o + 0x180, f[2], f[3]); s.wf(a + o + 0x194, f[4]); s.wb(a + ok, 1)
        return a

    def frame(s, c, f):
        m = s.module
        for k in f['reset']: s.call(RESET, s.comps[k])
        for k, d in enumerate(f['actors']): s.dynamic(k, c['actors'][k], d)
        views = [s.view(v) for v in f['views']]; s.w(m + 0x38, m + 0x38, m + 0x38); last = m + 0x38                                                        # it goes from +0x40 back
        for a in reversed(views): n = a + 0x4c0; s.w(n, m + 0x38, last); s.w(last, n); s.w(m + 0x40, n); last = n
        s.wi(m + 0x48, len(views)); g = f['module']; s.wi(m + 0x8c, g['cloth'], g['turns']); s.wf(m + 0x94, g['near']); s.wb(m + 0x158, s.b(m + 0x158) & 0x10 | g['modes']); s.call(CROWD, g['crowd'][0], g['crowd'][1]); s.wb(s.callback + 8, g['simple'])
        s.wi(s.processes + 0x418, f['frame']); s.wf(s.time + 8, f['time'][0]); s.wf(s.time + 0x108, f['time'][1]); [s.wf(s.time + 0x88 + 8 * j, v) for j, v in enumerate(f['time'][2])]
        pause = s.keep(bytes(0x100)); arg = s.keep(bytes(0x20)); s.w(arg + 8, pause)
        if g['paused']: t = s.keep(bytes(0x20)); s.w(t, s.keep(struct.pack('<2I', 0x9f0b75e7, 0)), s.keep(b'\5')); s.wi(t + 0x14, 1); s.w(pause + 0x10, t); s.wi(pause, 1 << 5)
        s.count.clear(); s.submitted.clear(); s.why = None; s.call(CALC, m, arg)
        if s.why: raise Exception(s.why)
        order = []; n = s.q(m + 0x28)
        while n != m + 0x20: order.append(s.comps.index(n - 0x20)); n = s.q(n + 8)
        out = [order, list(struct.unpack('<6i', s.u.mem_read(m + 0x9c, 24))), s.i(m + 0x88), s.b(m + 0x158)]; L = []
        for k, x in enumerate(s.comps):
            d = bytes(s.u.mem_read(x, 0xc0)); at = lambda t, p: struct.unpack_from('<' + t, d, p)[0]; o = s.actors[k]; q = at('Q', 0x98); s.masks.clear(); s.stops.clear(); w = s.i(o + 0x440) & 0xffffffff
            s.wi(o + 0x440, w & ~0x3000); s.wi(o + 0x3fc, 0); jobs = [s.b(s.q(s.q(o + 0x258 + 8 * j) + 0x28) + 0x12) if s.q(o + 0x258 + 8 * j) else None for j in range(4)]; before = at('i', 0xb8); s.pause_only(o)
            L.append([at('Q', 0xb0), at('I', 0x5c), at('H', 0xbc), d[0xbe], d[0xbf], d[0xac], d[0xad], at('I', 0x84), at('I', 0x58), d[0xae], d[0xaf], d[0x82], d[0x83], at('I', 0x90), at('I', 0x88), at('I', 0x8c), at('I', 0xa0), at('I', 0xa4), at('i', 0xa8),
                      s.comps.index(at('Q', 0x78)) if at('Q', 0x78) else -1, jobs, s.count.get(('physics', at('Q', 0x48)), 0), s.count.get(('requests', o), 0), w >> 13 & 1, w >> 24 & 1, s.submitted.get(q), 1 if q else 0, s.i(x + 0xb8) & 0xffffffff, len(s.stops)])
        out.append(L); return out
    def pause_only(s, o):
        t = s.q(o + 0x228); keep = [(j, s.q(t + 8 * j)) for j in (13, 14, 15, 16)]; [s.w(t + 8 * j, 0) for j, _ in keep]; s.why = None; s.call(START_CALC, o, s.nowhere()); [s.w(t + 8 * j, v) for j, v in keep]
        if s.why: raise Exception('pause ' + s.why)
    def nowhere(s): return s.keep(bytes(0x80))

# ---- the made-up scenes
def pick(r, usual, others, share=.25): return r.choice(others) if r.random() < share else usual
def turn(r, k=None):
    """A turn, as the nine numbers of its matrix."""
    k = r.random() if k is None else k
    if k < .3: return [1., 0., 0., 0., 1., 0., 0., 0., 1.]
    a, b, c = (r.uniform(-3.2, 3.2) for _ in range(3)); a, c = (a, c) if k > .6 else (0, 0); sx, cx, sy, cy, sz, cz = math.sin(a), math.cos(a), math.sin(b), math.cos(b), math.sin(c), math.cos(c)
    return [cy * cz, sx * sy * cz - cx * sz, cx * sy * cz + sx * sz, cy * sz, sx * sy * sz + cx * cz, cx * sy * sz - sx * cz, -sy, sx * cy, cx * cy]
def frustum(r, at, m, narrow=False):
    near, far = r.choice([.1, 1.]), r.choice([1000., 25000., 60.]); h = math.tan(r.uniform(.2, .8)); w = h * r.choice([1., 1.78, .6]); P_ = []
    for x, y, z in ((-1, 0, w), (1, 0, w), (0, 1, h), (0, -1, h)): n = math.sqrt(x * x + y * y + z * z); P_ += [x / n, y / n, z / n, 0.]
    M = []
    for k in range(3): row = [m[k], m[3 + k], m[6 + k]]; M += [*row, -sum(a * b for a, b in zip(row, at))]
    return [hexf(*P_), hexf(*M), *hexf(near, far, h)]
def made(seed):
    r = random.Random(seed); n = r.choice([1, 2, 2, 3, 3, 4, 5, 6, 8, 14]); even = r.random() < .12; still = r.random() < .15; share = r.choice([.05, .15, .4]); E = lambda: r.choice([0, 1, 2]); fl = lambda *v: hexf(r.choice(v))[0]
    def param():
        c = lambda u, *o: pick(r, u, o, share); z = lambda u, *o: hexf(pick(r, u, o, share))[0]; e = lambda: pick(r, 0, (1, 2), share); b = lambda u: pick(r, u, (0, 1), share)
        return {'IsAutoPause': b(0), 'DefaultForbidPushJobPreCalc': b(0), 'DefaultForbidPushJobPostCalc': b(0), 'DefaultForbidPushJobPostSensor': b(0), 'DefaultForbidPushJobBlank': c(0, 1, 2, 3, 5, 64, 100, -3), 'AlwaysForbidPushJob': b(0),
                'ForbidPushJobDistance': z(500., 0., 30., 100., 5., -1.), 'ApplyScaleTypeToForbidPushJob': c(8, *range(9)), 'ForbidPushJobBlank': c(64, 0, 1, 2, 3, 4, 5, 255, 256, -1), 'ForbidPushJobRadiusOutsideView': z(0., 5., 60.),
                'ForbidPushJobPreCalc': b(1), 'ForbidPushJobPostCalc': b(1), 'ForbidPushJobPostSensor': b(1), 'UseAreaJudge': 0 if r.random() < .05 else 1, 'UseOcclusionQuery': e(), 'UseOcclusionQuerySphere': b(0), 'ActorRadiusScale': z(1., .5, 2.3),
                'ActorHeightScale': z(1., .7, 3.1), 'ActorPositionOffset': hexf(*pick(r, (0., 0., 0.), ((0., 1., 0.), (.3, -.7, 2.1), (1.1, 0., 0.), (0., 0., .4)), share)), 'AreaNearDistance': z(10., 0., 3., 25.5), 'AreaMiddle0DistanceScale': c(5, 0, 1, 2, 9),
                'EnableCalcSkip': pick(r, 2, (0, 1), .3), 'CalcIntervalOnCalcSkipForce': c(0, 1, 2, 3, 7, -1), 'EnableXLinkSkip': b(1), 'IsCheckKinematicRigidBodyMove': b(1), 'ForbidCalcSkipInFrontViewDist': z(0., 10., 45.3, 200.), 'EnableClothSkip': e(),
                'IsAlwaysClothSkip': b(0), 'IsClothSkipForceIfDistant': e(), 'EnableClothSkipRescue': e(), 'ClothSkipNearestPriority': c(0, 1, 2, 3, -1), 'IsClothSkipKeepAtInit': e(), 'EnableDrawSkip': e(), 'CalcSkipRescuePriority': c(-1, 0, 1, 2, 3, 4),
                'EnableRescueDistanceLimit': b(1), 'CalcSkipRescueDistance': z(50., 5., 300.), 'EnableRescueInOutsideViewFar': b(0), 'IgnoreProhibitionByXLink': b(0), 'IsAlwaysDisableInEventMember': b(1), 'IsCharacter': e(), 'IsConstActor': 2 if still and r.random() < .85 else e(),
                'UsePhysicsPause': e(), 'UseActiveAsMoving': b(0), 'CheckMainRigidBodyTrackingBone': b(0), 'IsNoAutoParentOnModelBind': 1 if r.random() < .06 else 0}
    params = [param() for _ in range(r.choice([1, 1, 2, 3]))]; A = []; ids = r.sample(range(1, 4000), n); center = [r.choice([0., r.uniform(-4000, 4000)]) for _ in range(3)]
    for k in range(n):
        ph = None; own_param = r.randrange(len(params)) if r.random() < .97 else None
        if r.random() < .7:
            ph = {'set': int(r.random() < .92), 'groups': [], 'cloth groups': 0, 'main': None, 'cloth': None, 'tie': None, 'fixed': r.randrange(2), 'character': None}
            if ph['set']:
                ph['groups'] = [[r.randrange(2) for _ in range(r.choice([0, 1, 1, 2, 3]))] for _ in range(r.choice([0, 1, 1, 1, 2, 3]))]; ph['cloth groups'] = r.randrange(len(ph['groups']) + 1) if r.random() < .2 else 0
                some = [(g, i) for g, G in enumerate(ph['groups']) for i in range(len(G))]
                if some and r.random() < .8: ph['main'] = r.choice(some)
                if r.random() < .5: ph['cloth'] = [r.choice([0, 1, 1, 1, 2]), int(r.random() < .9), r.randrange(2)]
                if r.random() < .15 and own_param is not None: ph['tie'] = r.choice([0, 1, 2, 9])
                if r.random() < .35: ph['character'] = int(r.random() < .92)
        links = [r.choice(['ForSale', 'Reference', 'Follow']) for _ in range(r.choice([0, 0, 0, 1, 2, 3]))]
        A.append({'id': ids[k], 'param': own_param, 'group': r.choice([-1, -1, 4]), 'row': None if r.random() < .05 else [fl(1000., 30., 60., 200., 0., -1.), r.randrange(9)], 'slots': [x for x in (9, 31, 43, 60, 117) if r.random() < .15],
                  'model': None if r.random() < .1 else [r.choice([None, 0, 5, 1]), r.randrange(2)], 'physics': ph, 'effects': int(r.random() < .5), 'event': int(r.random() < .3), 'bound': None, 'bind': int(r.random() < .3), 'mode': r.randrange(4) if r.random() < .1 else None,
                  'held': r.randrange(3) if r.random() < .15 else None, 'attention': r.choice([0, 1, 1 << 52, 1 << 52 | 8]) if r.random() < .2 else None, 'links': links, 'jobs': [r.randrange(256) if r.random() < .95 else None for _ in range(4)],
                  'needs': [d for d in range(k) if r.random() < (.6 if still else .2)], 'game': None if r.random() < .7 else {'CalcSkipInFrontEnable': E(), 'AlwaysCalcSkipInFront': E(), 'UseCalcSkipInFrontInterval': r.randrange(2), 'IsEnemyForCalcSkipInFront': E(), 'IsNoBgUpdateEntityWorld': r.randrange(2),
                  'IgnoreLODDisableOnAreaCulling': r.randrange(2)}, 'scale': hexf(*pick(r, (1., 1., 1.), ((2., 2., 2.), (.5, 1.3, 2.7), (12., 3., 1.), (150., 1., 1.)), .3))})
    # what hangs on what: mostly on one before it, now and then round in a circle
    own, bound = {}, {}; tied = r.random() < .6
    if tied:
        for k in range(n):
            if k and r.random() < .5: (own if r.random() < .5 else bound)[k] = r.randrange(k) if r.random() < .93 else r.randrange(n)
        for k in bound: A[k]['bind'] = 1
    place = [[c + (r.uniform(-1, 1) * r.choice([2., 8., 40., 150., 700., 3000.])) * (.2 if j == 1 else 1) for j, c in enumerate(center)] for _ in range(n)]; turns = [turn(r) for _ in range(n)]; F_ = []
    boxes = [[-x, 0., -z, x * r.choice([1, 1.5]), y, z] for x, y, z in ([r.choice([.2, .7, 2., 9.]) * r.uniform(.6, 1.4) for _ in range(3)] for _ in range(n))]; time = r.randrange(100000); eye = [c + r.uniform(-6, 6) for c in center]; look = turn(r); extra = r.choice([0, 0, .1, .3])
    if even:            # whole numbers, so that something is exactly at a limit
        eye = [0., 0., 0.]; look = turn(r, 0); turns = [turn(r, 0) for _ in range(n)]; boxes = [r.choice([[0.] * 6, [-1., -1., 0., 1., 1., 0.], [-3., 0., -4., 3., 0., 4.]]) for _ in range(n)]; place = [[r.choice([0., 0., 6., 36.]), 0., -r.choice([8., 10., 48., 50., 60., 30., 200., 15., 55.])] for _ in range(n)]
    flags = [1 << b for b in (0, 1, 2, 3, 5, 6, 10, 14, 32, 33, 34, 34, 34, 35, 36, 36, 37, 38, 41, 42, 43, 47, 49, 50, 54, 55, 56, 57, 62)]; hot = [sum({f for f in flags if r.random() < extra}) & (-1 if r.random() < .5 else ~0x3) for _ in range(n)]
    states = [r.choice([0, 1, 4, 4, 4]) for _ in range(n * 6)]
    for f in range(r.choice([1, 2, 4, 6, 9])):
        time += r.choice([1, 1, 1, 1, 2, 30]); eye = [e + (r.choice([0, 0, 1]) if even else r.uniform(-2, 2)) for e in eye]
        if r.random() < .15: look = turn(r)
        V_ = []
        for j in range(r.choice([1, 1, 1, 1, 2, 3, 0])):
            u = frustum(r, eye, look) if r.random() < .9 else None; same = r.random() < .6; e2 = eye if same else [x + r.uniform(-9, 9) for x in eye]
            V_.append({'at': [0x7fc00000, 0, 0] if r.random() < .04 else hexf(*[a + r.choice([0., -5. * look[3 * i + 2]]) * (not even) for i, a in enumerate(eye)]), 'frustum': u, 'layer at': [0x7fc00000, 0, 0] if r.random() < .05 else hexf(*e2),
                       'layer': u if same else frustum(r, e2, turn(r) if r.random() < .3 else look) if r.random() < .85 else None, 'same': int(same)})
        L = []
        for k, a in enumerate(A):
            if r.random() < .3 and not even: place[k] = [x + r.choice([0., .005, .02, 1., 30.]) * r.uniform(-1, 1) for x in place[k]]
            T = hexf(*turns[k], *place[k]); small = lambda v: hexf(*[r.choice([0., v * .9, v, v * 1.1, -v * 1.05, 1e-39, v * 30, NOT if r.random() < .2 else v]) if r.random() < .3 else 0. for _ in range(3)])
            def body():
                U = [*turns[k], *place[k]]; q = r.random()
                if q < .3: j = r.randrange(12); U[j] += r.choice([.009, .0099999, .0100001, .011, -.0101, 3., NOT if r.random() < .1 else 1e-5])
                bits_ = r.choice([0, 0, 0, 1, 2]) | (4 if r.random() < .5 else 0); return [bits_, hexf(*U), small(.03), small(.005)]
            h = a['physics']; H = h and h['set']; X = r.random()
            if r.random() < .02: T[r.randrange(12)] = 0x7fc00000
            old = F_[-1]['actors'][k] if F_ else None; hold = old is not None and r.random() < .6
            L.append({'state': r.choice([4, 4, 4, 4, 4, 4, 4, 5, 2, 7]) if r.random() < .4 else 4, 'transform': T, 'scale': a['scale'], 'box': hexf(*([3.4e38] * 3 + [-3.4e38] * 3 if r.random() < .03 else boxes[k])), 'calculated': 15 if r.random() < .93 else r.randrange(16),
                      'pause': int(r.random() < .05), 'changed': int(r.random() < .1), 'no effects': int(r.random() < .1), 'drawable': int(r.random() < .93), 'rate': r.choice([0, 0, 0, 1, 7, 15, 16, 200]), 'on': hot[k] | (r.choice(flags) if r.random() < extra else 0),
                      'off': r.choice(flags) if r.random() < extra else 0, 'game on': sum(1 << b for b in (1, 2, 10, 11, 12, 14, 15, 16, 17, 18, 19, 20, 21) if r.random() < extra / 4), 'later': int(r.random() < .1), 'reasons': [r.choice([0, 5, 6, 8, 11, 28, 29])] if r.random() < extra / 3 else [],
                      'now': int(r.random() < .04), 'answer': r.choice([None, 0, 0, 1, 1]), 'own': own.get(k) if r.random() < .97 else None, 'bound': bound.get(k) if r.random() < .97 else None,
                      'bodies': old['bodies'] if hold else [[body() for _ in g] for g in h['groups']] if H else None, 'bit6': int(r.random() < .04),
                      'character': None if not H or h['character'] is None else {'speed': hexf(r.choice([0., 0., 0., 1.5, -1., NOT if r.random() < .1 else 0.]))[0], 'push': small(.005), 'state': [r.randrange(4), [r.choice([0, 1, 1, 2]) for _ in range(3)]], 'body': body(), 'plain': r.randrange(2)},
                      'effects': None if not a['effects'] else [None if r.random() < .3 else [r.choice([0, 0, 0, 1, -1]), r.choice([0, 0, 0, 4, 3])], None if r.random() < .3 else [r.choice([0, 0, 0, 2]), r.choice([0, 0, 0, 4, 9])], int(r.random() < .1)],
                      'event': None if not a['event'] else [None if r.random() < .2 else [r.randrange(4) if r.random() < .2 else None for _ in range(4)], r.choice([0, 1, 2, 3, 7])]})
        F_.append({'reset': list(range(n)) if f == 0 else [k for k in range(0) ], 'actors': L, 'views': V_, 'frame': time, 'time': [fl(1., .5, 2., 1.7), fl(1., .3), [fl(1., .1, .7, 0.) for _ in range(16)]],
                   'module': {'cloth': r.choice([3, 3, 6, 0, 1, 2, -1, 7]), 'turns': r.choice([6, 6, 0, 1, 2, 8]), 'near': fl(1., .4, 1.6), 'modes': r.choice([0] * 14 + [1, 2, 4, 8, 16, 20]), 'crowd': r.choice([[0, 0]] * 5 + [[1, 0], [1, 1]]), 'simple': r.choice([1, 1, 1, 2, 5, 0]), 'paused': int(r.random() < .05)}})
    return {'params': params, 'actors': A, 'frames': F_}

def documents(prefix, docs):
    import ppref
    load_image(prefix); ROM = os.path.join(HERE, '..', '..', '..', 'MSysROMSharp'); E = ppref.Reader(ppref.read_schema(os.path.join(ROM, 'src', 'MSysROMSharp', 'Param', 'ParamSchema-1.2.1.txt')), False); D = pickle.load(open(docs, 'rb')); out = {}
    for n in sorted(k for k in D if k.endswith('.engine__component__LODParam.bgyml')):
        E.reset(); d = E.load(n, D.get); assert d and not E.problems, n; o = E.q(d + 0x150); v = {}
        for name, k, g in PARAMS + OTHERS: a = E.call(g, o); v[name] = [E.i(a + 4 * j) & 0xffffffff for j in range(3)] if k == V else E.b(a) if k == B else E.i(a) if k == I else E.i(a) & 0xffffffff
        out[n] = v
    v = {n: base64.b64encode(D[n]).decode() for n in out}
    return {'values': out, 'files': v}
def focus(prefix, count, seed):
    """What calc does with a camera: 0x7100780304 to 0x7100780398, with the constants that it loads before (s9, s12, s13)."""
    from unicorn.arm64_const import UC_ARM64_REG_S9, UC_ARM64_REG_S12, UC_ARM64_REG_S13, UC_ARM64_REG_X0, UC_ARM64_REG_X22, UC_ARM64_REG_PC
    load_image(prefix); s = RunnerExe(); r = random.Random(seed); cam = s.keep(bytes(0x100)); view = s.keep(bytes(0x100)); out = []; pc = UC_ARM64_REG_PC
    for k in range(count):
        a = [r.uniform(-5000, 5000) for _ in range(3)]; kind = k % 8
        b = [v + r.uniform(-20, 20) for v in a] if kind < 4 else list(a) if kind == 4 else [v + r.choice([0, 1e-14, -3e-14, 1e-13, 1e-10]) for v in (0, 0, 0)] if kind == 5 else [r.choice([1e19, -3e20, 0, 1e38, -3e38]) for _ in a] if kind == 6 else [r.choice([math.nan, math.inf, 1., -math.inf, 0.]) for _ in a]
        if kind == 5: a = [0., 0., 0.]
        raw = struct.pack('<6f', *a, *b); s.u.mem_write(cam + 0x38, raw); s.u.mem_write(view + 0x50, bytes(12)); s.u.reg_write(UC_ARM64_REG_X0, cam); s.u.reg_write(UC_ARM64_REG_X22, view)
        s.u.reg_write(UC_ARM64_REG_S9, struct.unpack('<I', s.u.mem_read(0x7103811eb0, 4))[0]); s.u.reg_write(UC_ARM64_REG_S12, 0x40a00000); s.u.reg_write(UC_ARM64_REG_S13, 0x3f800000)
        s.u.emu_start(0x7100780304, 0x7100780398, count=2000); assert s.u.reg_read(pc) == 0x7100780398
        out.append(list(struct.unpack('<6I', raw)) + list(struct.unpack('<3I', s.u.mem_read(view + 0x50, 12))))
    return out
def start(prefix): global S; load_image(prefix); S = Lod()
def work(seed):
    c = made(seed)
    try:
        S.scene(c); c['made'] = [[s_, g] for s_, g in ((S.q(x + 0xb0), S.i(x + 0x5c) & 0xffffffff) for x in S.comps)]
        for f in c['frames']: f['out'] = S.frame(c, f)
    except Exception as e: return seed, None, repr(e)[:300]
    return seed, json.dumps(c, separators=(',', ':')), None

if __name__ == '__main__':
    prefix, out, count, seed = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4]); procs = int(sys.argv[5]) if len(sys.argv) > 5 else 1; docs = sys.argv[6] if len(sys.argv) > 6 else None; t = time.time()
    r = random.Random(seed); seeds = [r.randrange(1 << 40) for _ in range(count)]
    if procs > 1:
        with multiprocessing.Pool(procs, start, (prefix,)) as pool: got = pool.map(work, seeds, 4)
    else: start(prefix); got = [work(x) for x in seeds]
    with gzip.GzipFile(out, 'wb', mtime=0) as f: f.write('\n'.join(([json.dumps({'documents': documents(prefix, docs), 'focus': focus(prefix, 4000, seed)}, separators=(',', ':'))] if docs else []) + [j for _, j, _ in got if j]).encode())
    bad = [(s_, e) for s_, _, e in got if e]; print(len(got) - len(bad), 'cases,', len(bad), 'did not run,', round(time.time() - t), 's'); [print(*b) for b in bad[:6]]
