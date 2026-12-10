# Julia's Trainer Mod Loader, by edupode.
# Fits a prepared model (glbskin.py JSON) onto the game's mr1 body: same height, arms turned to the body's A pose,
# then every vertex takes the 8 bone hashes and weights of the nearest game vertex. Writes JSON for the encoder.
import sys, json, math, importlib.util
spec = importlib.util.spec_from_file_location('dr', sys.argv[1]); dr = importlib.util.module_from_spec(spec); spec.loader.exec_module(dr)
H = json.load(open(sys.argv[2])); out_path = sys.argv[3]
sources = [(sys.argv[i], int(sys.argv[i + 1], 0)) for i in range(4, len(sys.argv), 2)]

# game vertices (first, most detailed geometry of each piece) with their influences as bone hashes
G = []
for path, virt in sources:
    raw = dr.inflate(open(path, 'rb').read()); P = raw[virt:]; bl = dr.bone_lists(raw, virt)
    vb, n, ib = dr.geometries(raw, virt)[0]
    pos, _ = dr.positions(P[vb:], n)
    for p, (w, ix) in zip(pos, dr.skin(P[vb:], n)):
        G.append((p, [(bl[vb][i], ww) for i, ww in zip(ix, w) if ww]))
gz = [p[2] for p, _ in G]; zmin, zmax = min(gz), max(gz)

V = [list(p) for p in H['positions']]; names = H['joint_names']; JP = H['joint_positions']; par = H['parents']
s = (zmax - zmin) / max(p[2] for p in V)
V = [[x * s, y * s, z * s + zmin] for x, y, z in V]; JP = [[x * s, y * s, z * s + zmin] for x, y, z in JP]
# centre the torso over the game body's torso
gc = [sum(p[a] for p, _ in G if abs(p[0]) < 0.15) / sum(1 for p, _ in G if abs(p[0]) < 0.15) for a in range(2)]
hc = [sum(p[a] for p in V if abs(p[0]) < 0.15) / sum(1 for p in V if abs(p[0]) < 0.15) for a in range(2)]
V = [[p[0] - hc[0] + gc[0], p[1] - hc[1] + gc[1], p[2]] for p in V]; JP = [[p[0] - hc[0] + gc[0], p[1] - hc[1] + gc[1], p[2]] for p in JP]

def descendants(j):
    out = {j}; changed = True
    while changed:
        changed = False
        for k, pk in enumerate(par):
            if pk in out and k not in out: out.add(k); changed = True
    return out

def rotate(v, p, axis, ang):
    x, y, z = (v[i] - p[i] for i in range(3)); ux, uy, uz = axis; c, sn = math.cos(ang), math.sin(ang)
    d = ux * x + uy * y + uz * z
    r = [x * c + (uy * z - uz * y) * sn + ux * d * (1 - c), y * c + (uz * x - ux * z) * sn + uy * d * (1 - c), z * c + (ux * y - uy * x) * sn + uz * d * (1 - c)]
    return [r[i] + p[i] for i in range(3)]

for side, sx in (('L', 1), ('R', -1)):
    ua = names.index(next(n for n in names if '%s-UpperArm' % side in n)); hand = names.index(next(n for n in names if '%s-Hand' % side in n))
    # the game arm: points beyond the shoulder line, principal direction from the shoulder pivot
    arm = [p for p, _ in G if p[0] * sx > 0.30]
    tip = max(arm, key=lambda p: p[0] * sx)
    sh = [sum(p[a] for p in arm if abs(p[0] * sx - 0.30) < 0.03) / max(1, sum(1 for p in arm if abs(p[0] * sx - 0.30) < 0.03)) for a in range(3)]
    dg = [tip[a] - sh[a] for a in range(3)]
    dh = [JP[hand][a] - JP[ua][a] for a in range(3)]
    ng, nh = math.sqrt(sum(x * x for x in dg)), math.sqrt(sum(x * x for x in dh))
    dg = [x / ng for x in dg]; dh = [x / nh for x in dh]
    ax = [dh[1] * dg[2] - dh[2] * dg[1], dh[2] * dg[0] - dh[0] * dg[2], dh[0] * dg[1] - dh[1] * dg[0]]
    la = math.sqrt(sum(x * x for x in ax)); ang = math.atan2(la, sum(dh[a] * dg[a] for a in range(3)))
    ax = [x / la for x in ax]
    D = descendants(ua); piv = JP[ua]
    for i, v in enumerate(V):
        f = sum(w for j, w in zip(H['joints'][i], H['weights'][i]) if j in D)
        if f > 0:
            r = rotate(v, piv, ax, ang); V[i] = [v[a] + f * (r[a] - v[a]) for a in range(3)]
    print(side, 'arm turned %.1f degrees' % math.degrees(ang))

# nearest game vertex, through a coarse grid
cell = 0.05; grid = {}
for k, (p, _) in enumerate(G): grid.setdefault(tuple(int(math.floor(c / cell)) for c in p), []).append(k)
def nearest(v):
    c = [int(math.floor(x / cell)) for x in v]
    for r in range(0, 12):
        best = None
        for dx in range(-r, r + 1):
            for dy in range(-r, r + 1):
                for dz in range(-r, r + 1):
                    if max(abs(dx), abs(dy), abs(dz)) != r: continue
                    for k in grid.get((c[0] + dx, c[1] + dy, c[2] + dz), ()):
                        d = sum((G[k][0][a] - v[a]) ** 2 for a in range(3))
                        if best is None or d < best[0]: best = (d, k)
        if best and math.sqrt(best[0]) <= (r) * cell: return best[1]
        if best and r > 2: return best[1]
    return best[1]
skin = [G[nearest(v)][1] for v in V]
H['positions'] = V; H['joint_positions'] = JP; H['game_skin'] = skin
json.dump(H, open(out_path, 'w'))
print('fitted: scale %.3f, height %.3f..%.3f, %d game vertices as the source' % (s, zmin, zmax, len(G)))
