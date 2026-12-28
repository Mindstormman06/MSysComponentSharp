# How the AI files of the game use each kind of node: its parameters with their values and classes, and the names of its children. nodereference.py makes its small files from this.
# usage: nodeusage.py <folder that MSysEngineSharp Verify --aifiles wrote> <output .json>
import collections, json, os, struct, sys

def text(d, o): return d[o:d.index(b'\0', o)].decode('utf8')
PROPS, INPUTS, OUTPUTS = [12, 12, 12, 12, 20, 12], [16, 16, 16, 16, 24, 20], [4, 4, 4, 4, 4, 8]

def main(folder, output):
    kinds = {}
    for f in sorted(os.listdir(folder)):
        if not f.endswith('.ainb'): continue
        d = open(os.path.join(folder, f), 'rb').read(); I = lambda o: struct.unpack_from('<i', d, o)[0]; S = lambda o: text(d, I(0x24) + (o & 0x3fffff))
        props = struct.unpack_from('<6i', d, I(0x2c)); io = struct.unpack_from('<12i', d, I(0x34)); nodes = 0x74 + 0x18 * I(0xc)
        for k in range(I(0x10)):
            n = nodes + 0x3c * k
            if struct.unpack_from('<H', d, n)[0]: continue
            e = kinds.setdefault(S(I(n + 8)), {'n': 0, 'p': {}, 'i': {}, 'o': {}, 'c': {}}); e['n'] += 1; p = I(n + 0x14)
            for t in range(6):
                a, c = I(p + 8 * t), I(p + 8 * t + 4)
                for j in range(a, a + c):
                    q = props[t] + j * PROPS[t]; v = [S(I(q + 8))] if t == 3 else list(struct.unpack_from('<3i' if t == 4 else '<i', d, q + 8))
                    e['p'].setdefault('%d %s' % (t, S(I(q))), collections.Counter())[json.dumps(v) if I(q + 4) & 0xfe7fffff == 0 else 'bound'] += 1
                a, c, b, z = struct.unpack_from('<4i', d, p + 0x30 + 16 * t)
                for j in range(a, a + c): q = io[2 * t] + j * INPUTS[t]; e['i'].setdefault('%d %s' % (t, S(I(q))), collections.Counter())[S(I(q + 4)) if t == 5 else 'multi' if struct.unpack_from('<h', d, q + 4)[0] <= -100 else ''] += 1
                for j in range(b, b + z): q = io[2 * t + 1] + j * OUTPUTS[t]; e['o'].setdefault('%d %s' % (t, S(I(q) & 0x7fffffff)), collections.Counter())[S(I(q + 4)) if t == 5 else ''] += 1
            c, first = d[p + 0x94], d[p + 0x95]
            for j in range(c): e['c'].setdefault(S(I(I(p + 0xa4 + 4 * (first + j)) + 4)), 0)
            for j in range(c): e['c'][S(I(I(p + 0xa4 + 4 * (first + j)) + 4))] += 1
    json.dump(kinds, open(output, 'w', encoding='utf8')); print(len(kinds), 'kinds')

main(*sys.argv[1:3])
