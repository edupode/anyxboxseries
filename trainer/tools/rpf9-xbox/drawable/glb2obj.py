# Julia's Trainer Mod Loader, by edupode.
# Reads a GLB (glTF 2.0 binary) and writes its meshes, placed by their node transforms, as one OBJ (Z up).
import sys, json, struct, math
b = open(sys.argv[1], 'rb').read(); jl = struct.unpack_from('<I', b, 12)[0]
g = json.loads(b[20:20 + jl]); bin0 = 20 + jl + 8
CT = {5126: ('f', 4), 5123: ('H', 2), 5125: ('I', 4), 5121: ('B', 1)}; NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}
def read(i):
    a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]; f, s = CT[a['componentType']]; n = NC[a['type']]
    st = v.get('byteStride', s * n); o = bin0 + v.get('byteOffset', 0) + a.get('byteOffset', 0)
    return [struct.unpack_from('<%d%s' % (n, f), b, o + k * st) for k in range(a['count'])]
def mat(node):
    if 'matrix' in node: m = node['matrix']; return [[m[c * 4 + r] for c in range(4)] for r in range(4)]
    t = node.get('translation', [0, 0, 0]); x, y, z, w = node.get('rotation', [0, 0, 0, 1]); s = node.get('scale', [1, 1, 1])
    R = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
    return [[R[r][0] * s[0], R[r][1] * s[1], R[r][2] * s[2], t[r]] for r in range(3)] + [[0, 0, 0, 1]]
mul = lambda A, B: [[sum(A[r][k] * B[k][c] for k in range(4)) for c in range(4)] for r in range(4)]
world = {}
def walk(i, M):
    world[i] = mul(M, mat(g['nodes'][i]))
    for c in g['nodes'][i].get('children', []): walk(c, world[i])
I4 = [[float(r == c) for c in range(4)] for r in range(4)]
for r in g['scenes'][g.get('scene', 0)]['nodes']: walk(r, I4)
out, base = [], 0
for ni, node in enumerate(g['nodes']):
    if 'mesh' not in node: continue
    M = world[ni]
    for p in g['meshes'][node['mesh']]['primitives']:
        P = read(p['attributes']['POSITION']); idx = [t[0] for t in read(p['indices'])]
        for x, y, z in P:
            X, Y, Z = (M[r][0] * x + M[r][1] * y + M[r][2] * z + M[r][3] for r in range(3))
            out.append('v %.5f %.5f %.5f' % (X, -Z, Y))
        out += ['f %d %d %d' % (idx[k] + 1 + base, idx[k + 1] + 1 + base, idx[k + 2] + 1 + base) for k in range(0, len(idx), 3)]
        base += len(P)
open(sys.argv[2], 'w').write('\n'.join(out) + '\n'); print('vertices', base)
