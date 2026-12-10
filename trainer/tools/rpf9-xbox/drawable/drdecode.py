# Julia's Trainer Mod Loader, by edupode.
# Decodes a GTA VI (Xbox) drawable geometry: meshlet index buffer + quantised positions, as MS_VS_Transform_PositionOnly does.
import struct, sys

def positions(vb, n):
    d0 = struct.unpack_from('<I', vb, 0)[0]
    stride = (d0 >> 3) & 60; off = (d0 >> 7) & 0x1fffffc
    o = struct.unpack_from('<4f', vb, 0x60); s = struct.unpack_from('<4f', vb, 0x70)
    mode = struct.unpack_from('<I', vb, 0x6c)[0]
    out = []
    for i in range(n):
        lo, hi = struct.unpack_from('<II', vb, off + i * stride)
        a = (lo >> 8) * s[0] + o[0]                                   # v1
        b = ((lo & 0xff) | ((hi & 0xffff) << 8)) * s[1] + o[1]       # v2
        c = (hi >> 16) * s[2] + o[2]                                  # v3
        if mode == 1: a, b, c = c, a, b                               # the shader's axis swap (unused when 0)
        out.append((c, b, a))                                         # matrix takes (v3, v2, v1) as x, y, z
    return out, (stride, off, mode)

def triangles(ib):
    d0, d1, d2 = struct.unpack_from('<3I', ib, 0)
    count = d0 & 0xffff
    base = (((d0 << 4) & 0x1ffff0) | 12)
    tris = []
    for m in range(count):
        s6, s7 = struct.unpack_from('<II', ib, (m << 4) | 12)
        nv = (s6 & 0x7f) + 1; npr = ((s6 >> 7) & 0x7f) + 1
        poff = ((s6 << 1) & 0x10000) | (s7 >> 16)
        voff = ((s6 << 2) & 0x10000) | (s7 & 0xffff)
        vidx = [struct.unpack_from('<H', ib, base + d1 * 4 + (voff + k) * 2)[0] for k in range(nv)]
        for p in range(npr):
            w = struct.unpack_from('<I', ib, base + (poff + p) * 4)[0]
            i0, i1, i2 = w & 0x7f, (w >> 7) & 0x7f, (w >> 14) & 0x7f
            if max(i0, i1, i2) < nv: tris.append((vidx[i0], vidx[i1], vidx[i2]))
    return tris, count, d1

if __name__ == '__main__':
    raw = open(sys.argv[1], 'rb').read(); V = int(sys.argv[2], 0); P = raw[V:]
    geoms = [(int(a, 0), int(b, 0), int(c, 0)) for a, b, c in (g.split(':') for g in sys.argv[4:])]   # vb_off:vertex_count:ib_off
    lines = []; base = 0
    for vb_off, n, ib_off in geoms:
        pos, info = positions(P[vb_off:], n); tris, mc, nt = triangles(P[ib_off:])
        print(f'geometry: {n} vertices, layout {info}, {mc} meshlets, {len(tris)} of {nt} triangles, max index {max(max(t) for t in tris)}')
        xs = list(zip(*pos)); print('  bounds', [(round(min(a), 3), round(max(a), 3)) for a in xs])
        lines += ['v %.5f %.5f %.5f' % p for p in pos]
        lines += ['f %d %d %d' % (a + 1 + base, b + 1 + base, c + 1 + base) for a, b, c in tris]
        base += n
    open(sys.argv[3], 'w').write('\n'.join(lines) + '\n')
