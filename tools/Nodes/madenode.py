# Makes a small AI file around one kind of node: node 0 is the one in question, node 1 (a stand-in that 0 asks) gives values for its inputs by chance, then its children, which are stand-ins too.
import struct
PSIZE, ISIZE, OSIZE = [12, 12, 12, 12, 20, 12], [16, 16, 16, 16, 24, 20], [4, 4, 4, 4, 4, 8]
KEYS = ['k0', 'k1', 'kI', 'kNone']                 # entries of the three blackboards: kI is one of those that only the map may set, kNone is not there
MAKE_OVER = 'QueryGenericMakeOverwriteParam'

def hash32(b):
    M = 0xffffffff; rot = lambda x, r: (x << r | x >> 32 - r) & M; h = 0; n = len(b)
    for i in range(0, n, 4):
        k = rot(int.from_bytes(b[i:i + 4], 'little') * 0xcc9e2d51 & M, 15) * 0x1b873593 & M; h ^= k
        if i + 4 <= n: h = (rot(h, 13) * 5 + 0xe6546b64) & M
    h ^= n; h ^= h >> 16; h = h * 0x85ebca6b & M; h ^= h >> 13; h = h * 0xc2b2ae35 & M; return h ^ h >> 16

def made(r, kind, info, logic=False):
    """info: {'p': {'type name': {value or 'bound': count}}, 'i': {'type name': {class: count}}, 'o', 'c': {name: count}} from all files of the game."""
    text = bytearray(); at = {}; word = lambda *v: struct.pack('<%dI' % len(v), *[x & 0xffffffff for x in v])
    def s(t):
        if t not in at: at[t] = len(text); text.extend(t.encode() + b'\0')
        return at[t]
    def raw(t, v): return struct.pack('<3f', *v) if t == 4 else struct.pack('<f', v) if t == 2 else word(s(v)) if t == 3 else word(int(v))
    def some(t, name=''):
        if t == 0 and 'Axis' in name: return r.randrange(3)
        if t == 0: return r.choice([0, 1, 2, 3]) if any(x in name for x in ('Result', 'Policy', 'Type', 'Mode', 'Axis')) else r.choice([-1, 0, 1, 2, 3, 5, 8, 9, 30])
        if t == 1: return r.randrange(2)
        if t == 2: return r.choice([0.0, 1.0, -1.0, 0.5, 0.1, 0.9, 2.0, 5.0, 30.0, 90.0, 1e-7, r.uniform(-20, 20)])
        if t == 3: return r.choice(KEYS) if 'Key' in name else r.choice(['', 'a', 'k0', 'Folder/Name.one.two'])
        return [r.choice([0.0, 1.0, -1.0, r.uniform(-9, 9)]) for _ in range(3)]
    def value(t, name, seen):
        l = [k for k in seen if k not in ('bound', 'multi')]
        if t != 3 and l and r.random() < .4: import json; v = json.loads(r.choices(l, [seen[k] for k in l])[0]); return v if t == 4 and isinstance(v[0], float) else struct.unpack('<%df' % len(v), struct.pack('<%di' % len(v), *v))[0 if t == 2 else slice(None)] if t in (2, 4) else v[0]
        return some(t, name)
    # the blackboard of the file: two entries of each type; the third one of the actor's blackboard is missing here
    board = {t: [('k%d' % j, some(t)) if t != 5 else ('k%d' % j, 0) for j in range(2)] for t in (3, 0, 2, 1, 4, 5)}
    props = [b''] * 6; pcount = [0] * 6; inputs = [b''] * 6; icount = [0] * 6; outs = [b''] * 6; ocount = [0] * 6; multi = b''; many = 0; feeds = [[] for _ in range(6)]
    P = [(int(k[0]), k[2:], v) for k, v in info['p'].items()]; I = [(int(k[0]), k[2:], v) for k, v in info['i'].items()]; O = [(int(k[0]), k[2:], v) for k, v in info['o'].items()]
    for t, name, seen in sorted(P, key=lambda x: x[0]):
        bound = t < 5 and r.random() < .12 and not name.endswith(('OnEnter', 'OnEnterOnly', 'EveryFrame', 'IsBusy')) and 'Type' not in name and 'Axis' not in name
        if name == 'BlackboardType' and r.random() < .9: v = r.choice([0, 1, 1, 2])
        elif name in ('OutputOnlyOnEnter', 'SelectChildOnEnterOnly', 'ExecuteOnce'): v = int(r.random() < .15)
        else: v = value(t, name, seen)
        props[t] += word(s(name), 0x80000000 | r.randrange(2) if bound else 0) + raw(t, v); pcount[t] += 1
    def feed(t, c): feeds[t].append(c); return len(feeds[t]) - 1
    needs_over = any(t == 5 and 'bb::OverwriteParam' in seen for t, _, seen in I); children = [c for c in info['c'] if r.random() < .93]
    if kind in ('SelectorStackNode', 'SelectorGenericLoopChildSwitcher'): children = ['c%d' % j for j in range(r.randrange(1, 5))]
    attached = not logic and r.random() < .15; after = not logic and r.random() < .25; first_child = 2 + needs_over
    for t, name, seen in sorted(I, key=lambda x: x[0]):
        c = max(seen, key=seen.get) if t == 5 else ''; head = word(s(name)) + (word(s(c)) if t == 5 else b'')
        if c == 'bb::OverwriteParam': node, out = (2, 0) if r.random() < .9 else (-1, 0)
        elif 'multi' in seen and r.random() < .85:
            n = r.randrange(1, 5); node, out = -100 - len(multi) // 8, n; many += n
            for _ in range(n): multi += struct.pack('<2hI', 1, feed(t, ''), 0)
        elif r.random() < .75 and not (t == 0 and 'Axis' in name): node, out = 1, feed(t, c)
        else: node, out = -1, 0
        if c and node == -1 and c != 'bb::OverwriteParam': node, out = 1, feed(t, c)
        inputs[t] += head + struct.pack('<hH', node, out & 0xffff) + word(0 if node != -1 else 0x80000000 | r.randrange(2) if t < 5 and 'Axis' not in name and r.random() < .3 else r.choice([0x800000, 0x1800000])) + (raw(t, some(t, name)) if t != 5 else word(0)); icount[t] += 1
    for t, name, seen in sorted(O, key=lambda x: x[0]): outs[t] += word(s(name) | (0x80000000 if r.random() < .8 else 0)) + (word(s(max(seen, key=seen.get))) if t == 5 else b''); ocount[t] += 1
    # node: (type, name, flags, props first, count, inputs, outputs, children, transitions, queries, attachments)
    kids = list(range(first_child, first_child + len(children))); last = first_child + len(children); n = last + after
    nodes = [[kind, 4, [0] * 6, pcount, [0] * 6, icount, [0] * 6, ocount, list(zip(kids, children)), [last] if after else [], [1] if needs_over else [0]]]
    if needs_over: nodes[0][10] = [0, 1] if r.random() < .5 else [1, 0]
    base = list(ocount)
    for t in range(6):
        for j, c in enumerate(feeds[t]): outs[t] += word(s('f%d_%d' % (t, j)) | 0x80000000) + (word(s(c)) if t == 5 else b'')
    nodes.append(['Feeder', 1, [0] * 6, [0] * 6, [0] * 6, [0] * 6, base, [len(f) for f in feeds], [], [], []])
    if needs_over:
        p = list(pcount); props[1] += word(s('OutputOnlyOnEnter'), 0) + word(0); b = [ocount[t] + len(feeds[t]) for t in range(6)]; outs[5] += word(s('OverwriteParam'), s('bb::OverwriteParam')); nodes.append([MAKE_OVER, 1, p, [0, 1, 0, 0, 0, 0], [0] * 6, [0] * 6, b, [0, 0, 0, 0, 0, 1], [], [], []])
    for c in children: nodes.append(['Child', 0, [0] * 6, [0] * 6, [0] * 6, [0] * 6, [0] * 6, [0] * 6, [], [], []])
    if after: nodes.append(['After', 4, [0] * 6, [0] * 6, [0] * 6, [0] * 6, [0] * 6, [0] * 6, [], [0], []])
    if logic:        # there all nodes run by themselves, and none asks another. The one that gives the values runs once in a step, or in each round
        nodes[1][0] = r.choice(['Feeder', 'FeederInRounds'])
        for x in nodes: x[1] = 1; x[10] = x[10] if logic == 'asks' and x is nodes[0] else []
    commands = [] if logic else [('Root', 0)]; out = bytearray(0x74); h = [0] * 29
    for c, k in commands: out += word(s(c), 0, 0, 0, 0, k)
    at0 = len(out); out += bytes(0x3c * n); queries = b''
    for k, (name, flags, pf, pc, inf, inc, of, oc, child, go, q) in enumerate(nodes):
        b = bytearray(0xa4)
        for t in range(6): struct.pack_into('<2i', b, 8 * t, pf[t], pc[t]); struct.pack_into('<4i', b, 0x30 + 16 * t, inf[t], inc[t], of[t], oc[t])
        b[0x94], b[0x95], b[0x96], b[0x97] = len(child), 0, len(go), len(child); links = b''; here = len(out) + 0xa4 + 4 * (len(child) + len(go)); where = []
        for c, cn in child: where.append(here + len(links)); links += word(c, s(cn))
        for to in go: where.append(here + len(links)); links += word(to, 0)
        block = len(out); out += b + word(*where) + links
        o = at0 + 0x3c * k; struct.pack_into('<4H', out, o, 0, k, int(attached and k == 0), flags); struct.pack_into('<2I', out, o + 8, s(name), hash32(name.encode())); struct.pack_into('<i', out, o + 0x14, block)
        if k == 0: struct.pack_into('<i', out, o + 0x1c, many)
        struct.pack_into('<2H', out, o + 0x24, len(queries) // 4, len(q)); queries += b''.join(word(x) for x in q)
    def part(k, d): h[k // 4] = len(out); out.extend(d)
    e, v, H, index = b'', b'', [], 0
    for t in (3, 0, 2, 1, 4, 5):
        H.append((2, index, len(v), 0)); index += 2
        for name, x in board[t]: e += word(s(name), s('')); v += raw(t, x) if t != 5 else b''
    part(0x20, b''.join(struct.pack('<4H', *x) for x in H).ljust(0x30, b'\0') + e + v)
    a = len(out) + 24; w = []
    for t in range(6): w.append(a); a += len(props[t])
    part(0x2c, word(*w) + b''.join(props)); a = len(out) + 48; w = []
    for t in range(6): w.append(a); a += len(inputs[t]); w.append(a); a += len(outs[t])
    part(0x34, word(*w) + b''.join(inputs[t] + outs[t] for t in range(6))); part(0x38, multi)
    if attached: a = len(out) + 0x10; part(0x3c, word(s('Attached'), a, 0, hash32(b'Attached')) + bytes(0x34)); part(0x40, word(0))
    else: part(0x3c, b''); part(0x40, b'')
    part(0x4c, queries); a = len(out); part(0x30, word(a + 4) + word(0x80000001))
    part(0x28, word(0)); part(0x48, word(0, 0xffffffff)); part(0x5c, word(0)); part(0x68, word(1, 0, s('Group'), s('State')) if r.random() < .1 else word(0)); part(0x6c, word(0)); part(0x70, word(0)); part(0x50, b''); part(0x54, b'')
    h[0], h[1], h[2], h[3], h[4], h[0x18 // 4], h[0x60 // 4] = 0x20424941, 0x407, s('Made.root'), len(commands), n, int(attached), s('Logic' if logic else 'AI'); h[9] = len(out); struct.pack_into('<29i', out, 0, *h)
    h2 = sum(1 for x in nodes if x[1] & 1); struct.pack_into('<i', out, 0x14, h2); return bytes(out + text)
