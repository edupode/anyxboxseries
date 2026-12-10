# Julia's Trainer Mod Loader, by edupode.
# Reads a skinned GLB and writes its bind-pose mesh (skinned through its own skeleton) as JSON:
# positions, normals, uvs, triangles per material, joint names, joint world positions, per-vertex joints/weights.
# Up becomes +Z, the model faces -Y (as GTA VI drawables do), feet at the bottom.
import sys, json, struct

b = open(sys.argv[1], 'rb').read(); jl = struct.unpack_from('<I', b, 12)[0]
g = json.loads(b[20:20 + jl]); bin0 = 20 + jl + 8
CT = {5126: ('f', 4), 5123: ('H', 2), 5125: ('I', 4), 5121: ('B', 1)}
NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}


def read(i):
    a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]; f, s = CT[a['componentType']]; n = NC[a['type']]
    st = v.get('byteStride', s * n); o = bin0 + v.get('byteOffset', 0) + a.get('byteOffset', 0)
    out = [struct.unpack_from('<%d%s' % (n, f), b, o + k * st) for k in range(a['count'])]
    if a.get('normalized') and f == 'B': out = [tuple(x / 255 for x in t) for t in out]
    if a.get('normalized') and f == 'H': out = [tuple(x / 65535 for x in t) for t in out]
    return out


def local(node):
    if 'matrix' in node:
        m = node['matrix']; return [[m[c * 4 + r] for c in range(4)] for r in range(4)]
    t = node.get('translation', [0, 0, 0]); x, y, z, w = node.get('rotation', [0, 0, 0, 1]); s = node.get('scale', [1, 1, 1])
    R = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
         [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
         [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
    return [[R[r][0] * s[0], R[r][1] * s[1], R[r][2] * s[2], t[r]] for r in range(3)] + [[0, 0, 0, 1]]


mul = lambda A, B: [[sum(A[r][k] * B[k][c] for k in range(4)) for c in range(4)] for r in range(4)]
world = {}


def walk(i, M):
    world[i] = mul(M, local(g['nodes'][i]))
    for c in g['nodes'][i].get('children', []): walk(c, world[i])


I4 = [[float(r == c) for c in range(4)] for r in range(4)]
for r in g['scenes'][g.get('scene', 0)]['nodes']: walk(r, I4)

skin = g['skins'][0]; joints = skin['joints']
ibm = [[[m[c * 4 + r] for c in range(4)] for r in range(4)] for m in read(skin['inverseBindMatrices'])]
J = [mul(world[j], ibm[k]) for k, j in enumerate(joints)]          # bind-pose skinning matrix per joint

P, N, UV, W, IX, TRI, MAT = [], [], [], [], [], [], []
for node in g['nodes']:
    if 'mesh' not in node: continue
    for p in g['meshes'][node['mesh']]['primitives']:
        at = p['attributes']; base = len(P)
        pos, nor, uv = read(at['POSITION']), read(at['NORMAL']), read(at['TEXCOORD_0'])
        jo, we = read(at['JOINTS_0']), read(at['WEIGHTS_0'])
        for v, n, t, js, ws in zip(pos, nor, uv, jo, we):
            s = sum(ws) or 1
            M = [[sum(ws[k] / s * J[js[k]][r][c] for k in range(4)) for c in range(4)] for r in range(4)]
            P.append([sum(M[r][c] * (v + (1,))[c] for c in range(4)) for r in range(3)])
            N.append([sum(M[r][c] * n[c] for c in range(3)) for r in range(3)])
            UV.append(list(t)); W.append([x / s for x in ws]); IX.append(list(js))
        idx = [t[0] for t in read(p['indices'])]
        TRI.append([[idx[k] + base, idx[k + 1] + base, idx[k + 2] + base] for k in range(0, len(idx), 3)])
        MAT.append(g['materials'][p.get('material', 0)].get('name', ''))
JP = [[world[j][r][3] for r in range(3)] for j in joints]
names = [g['nodes'][j].get('name', '') for j in joints]

# axes: the longest extent is up; the side the nose bone sticks out to is the front
ext = [max(p[a] for p in P) - min(p[a] for p in P) for a in range(3)]
up = ext.index(max(ext))
find = lambda key: names.index(next(n for n in names if key in n))
head, pelvis, nose = find('Head'), find('Pelvis'), find('nose')
sign_up = 1 if JP[head][up] > JP[pelvis][up] else -1
fwd_axis = max((a for a in range(3) if a != up), key=lambda a: abs(JP[nose][a] - JP[head][a]))
sign_f = 1 if JP[nose][fwd_axis] > JP[head][fwd_axis] else -1
side = 3 - up - fwd_axis
remap = lambda v: [v[side], -sign_f * v[fwd_axis], sign_up * v[up]]          # front -> -Y, up -> +Z
P = [remap(p) for p in P]; N = [remap(n) for n in N]; JP = [remap(p) for p in JP]
# keep the left arm (L) at +X, as in the game's drawables; mirroring flips the winding
lhand = find('L-Hand')
if JP[lhand][0] < 0:
    P = [[-p[0], p[1], p[2]] for p in P]; N = [[-n[0], n[1], n[2]] for n in N]; JP = [[-p[0], p[1], p[2]] for p in JP]
    TRI = [[[a, c, bb] for a, bb, c in t] for t in TRI]
zmin = min(p[2] for p in P)
P = [[p[0], p[1], p[2] - zmin] for p in P]; JP = [[p[0], p[1], p[2] - zmin] for p in JP]
for n in N:
    l = sum(x * x for x in n) ** .5 or 1; n[:] = [x / l for x in n]
parents = [next((k for k, j2 in enumerate(joints) if j in g['nodes'][j2].get('children', [])), -1) for j in joints]
json.dump({'positions': P, 'normals': N, 'uvs': UV, 'weights': W, 'joints': IX, 'triangles': TRI, 'materials': MAT,
           'joint_names': names, 'joint_positions': JP, 'parents': parents}, open(sys.argv[2], 'w'))
print('vertices', len(P), 'height %.3f' % max(p[2] for p in P), 'materials', MAT)
