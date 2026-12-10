# Julia's Trainer Mod Loader, by edupode.
# Draws meshes side by side, coloured per vertex (flat per triangle, shaded), front view. Pure Python RGB PNG.
import sys, json, zlib, struct, math
def png(path, img, W, H):
    raw = b''.join(b'\0' + bytes(img[y * W * 3:(y + 1) * W * 3]) for y in range(H))
    ch = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + ch(b'IHDR', struct.pack('>IIBBBBB', W, H, 8, 2, 0, 0, 0)) + ch(b'IDAT', zlib.compress(raw, 9)) + ch(b'IEND', b''))
def draw(meshes, W, H, yaw=0.0):
    img = bytearray([24] * (W * H * 3)); zb = [-1e9] * (W * H)
    allp = [p for m in meshes for p in m['positions']]
    zs = [p[2] for p in allp]; zmin, zmax = min(zs), max(zs)
    sc = 0.92 * H / (zmax - zmin); slot = W / len(meshes)
    c, s = math.cos(yaw), math.sin(yaw)
    for mi, m in enumerate(meshes):
        P = [(x * c - y * s, x * s + y * c, z) for x, y, z in m['positions']]
        scr = [((p[0]) * sc + slot * (mi + .5), H * 0.96 - (p[2] - zmin) * sc, -p[1]) for p in P]
        for t in m['triangles']:
            a, b, d = t; A, B, C = P[a], P[b], P[d]
            u = [B[i] - A[i] for i in range(3)]; w = [C[i] - A[i] for i in range(3)]
            n = (u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0]); nl = math.sqrt(sum(x * x for x in n)) or 1
            shade = 0.35 + 0.65 * abs(n[1]) / nl
            col = [int(min(255, k * shade)) for k in m['colors'][a]]
            (x0, y0, z0), (x1, y1, z1), (x2, y2, z2) = scr[a], scr[b], scr[d]
            ar = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
            if abs(ar) < 1e-9: continue
            for y in range(max(0, int(min(y0, y1, y2))), min(H - 1, int(max(y0, y1, y2)) + 1)):
                for x in range(max(0, int(min(x0, x1, x2))), min(W - 1, int(max(x0, x1, x2)) + 1)):
                    px, py = x + .5, y + .5
                    w0 = ((x1 - px) * (y2 - py) - (x2 - px) * (y1 - py)) / ar; w1 = ((x2 - px) * (y0 - py) - (x0 - px) * (y2 - py)) / ar; w2 = 1 - w0 - w1
                    if w0 < 0 or w1 < 0 or w2 < 0: continue
                    z = w0 * z0 + w1 * z1 + w2 * z2
                    if z > zb[y * W + x]: zb[y * W + x] = z; img[(y * W + x) * 3:(y * W + x) * 3 + 3] = bytes(col)
    return img
if __name__ == '__main__':
    meshes = json.load(open(sys.argv[1])); W, H = int(sys.argv[3]), int(sys.argv[4])
    png(sys.argv[2], draw(meshes, W, H), W, H)
