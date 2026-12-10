# Julia's Trainer Mod Loader, by edupode.
# Renders an OBJ to PNG (front and side views), flat shaded with a z-buffer. Pure Python.
import sys, zlib, struct, math
def load(p):
    v, f = [], []
    for l in open(p):
        if l.startswith('v '): v.append(tuple(map(float, l.split()[1:4])))
        elif l.startswith('f '): f.append(tuple(int(x.split('/')[0]) - 1 for x in l.split()[1:4]))
    return v, f
def render(v, f, W, H, yaw):
    c, s = math.cos(yaw), math.sin(yaw)
    pts = [(x * c - y * s, x * s + y * c, z) for x, y, z in v]   # rotate about z (up)
    xs = [p[0] for p in pts]; zs = [p[2] for p in pts]
    cx, cz = (max(xs) + min(xs)) / 2, (max(zs) + min(zs)) / 2
    sc = 0.9 * min(W / (max(xs) - min(xs) + 1e-9), H / (max(zs) - min(zs) + 1e-9))
    scr = [((p[0] - cx) * sc + W / 2, H / 2 - (p[2] - cz) * sc, -p[1]) for p in pts]
    zb = [-1e9] * (W * H); img = bytearray([30] * (W * H))
    L = (0.4, -0.7, 0.6); n = math.sqrt(sum(a * a for a in L)); L = tuple(a / n for a in L)
    for a, b, d in f:
        A, B, C = pts[a], pts[b], pts[d]
        u = [B[i] - A[i] for i in range(3)]; w = [C[i] - A[i] for i in range(3)]
        nx, ny, nz = u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0]
        nl = math.sqrt(nx * nx + ny * ny + nz * nz) or 1
        shade = int(40 + 200 * abs(nx * L[0] + ny * L[1] + nz * L[2]) / nl)
        (x0, y0, z0), (x1, y1, z1), (x2, y2, z2) = scr[a], scr[b], scr[d]
        area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(area) < 1e-9: continue
        for y in range(max(0, int(min(y0, y1, y2))), min(H - 1, int(max(y0, y1, y2)) + 1)):
            for x in range(max(0, int(min(x0, x1, x2))), min(W - 1, int(max(x0, x1, x2)) + 1)):
                px, py = x + 0.5, y + 0.5
                w0 = ((x1 - px) * (y2 - py) - (x2 - px) * (y1 - py)) / area
                w1 = ((x2 - px) * (y0 - py) - (x0 - px) * (y2 - py)) / area
                w2 = 1 - w0 - w1
                if w0 < 0 or w1 < 0 or w2 < 0: continue
                z = w0 * z0 + w1 * z1 + w2 * z2
                if z > zb[y * W + x]: zb[y * W + x] = z; img[y * W + x] = shade
    return img
def png(path, rows, W, H):
    raw = b''.join(b'\0' + bytes(rows[y * W:(y + 1) * W]) for y in range(H))
    ch = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + ch(b'IHDR', struct.pack('>IIBBBBB', W, H, 8, 0, 0, 0, 0)) + ch(b'IDAT', zlib.compress(raw, 9)) + ch(b'IEND', b''))
v, f = load(sys.argv[1]); W = H = int(sys.argv[3]) if len(sys.argv) > 3 else 420
views = [render(v, f, W, H, a) for a in (0.0, math.pi / 2)]
out = bytearray()
for y in range(H): out += views[0][y * W:(y + 1) * W] + views[1][y * W:(y + 1) * W]
png(sys.argv[2], out, 2 * W, H)
print('wrote', sys.argv[2], len(v), 'vertices', len(f), 'triangles')
