# Julia's Trainer Mod Loader, by edupode.
# Writes a mesh into a GTA VI (Xbox) drawable in place of its geometries: meshlets with culling spheres, quantised
# positions, octahedral normals, UVs and eight bone influences per vertex, in the layout drdecode.py reads.
# New buffers go at the end of the physical block and each geometry's bone list is replaced by a longer one
# appended to the virtual block; everything else in the drawable stays as it was.
import sys, json, math, struct, importlib.util

spec = importlib.util.spec_from_file_location('dr', sys.argv[1]); dr = importlib.util.module_from_spec(spec); spec.loader.exec_module(dr)
VA, PA = 0x50000000, 0x60000000


def records(raw, virt):
    """Per geometry: vertex buffer record, index buffer record, count record, bone info offsets (in the virtual block)."""
    V = raw[:virt]
    isv = lambda p: p >> 28 == 5 and p - VA < virt
    bufs = {}
    for o in range(0, virt - 24, 8):
        dw, es, kind = struct.unpack_from('<IHH', V, o)
        ptr = struct.unpack_from('<Q', V, o + 16)[0]
        if es == 4 and kind in (8, 9) and ptr & ~0x0fffffff == PA: bufs[ptr - PA] = o
    out = []
    for vb, n, ib in dr.geometries(raw, virt):
        vrec, irec = bufs[vb], bufs[ib]
        cnt = next(o for o in range(0, virt - 16, 8) if struct.unpack_from('<Q', V, o)[0] == VA + irec - 8)
        info = None
        for o in range(0, virt - 16, 8):
            p1, p2 = struct.unpack_from('<QQ', V, o)
            if isv(p1) and isv(p2) and p2 - VA + 16 <= virt and struct.unpack_from('<Q', V, p2 - VA + 8)[0] == VA + vrec - 8:
                info = p1 - VA
        out.append({'vb': vb, 'n': n, 'ib': ib, 'vrec': vrec, 'irec': irec, 'cnt': cnt, 'info': info})
    return out


def f16(x):
    return struct.unpack('<H', struct.pack('<e', min(x, 65000.0)))[0]


def octa(n):
    x, y, z = n; s = abs(x) + abs(y) + abs(z) or 1; x, y, z = x / s, y / s, z / s
    if z < 0: x, y = (1 - abs(y)) * (1 if x >= 0 else -1), (1 - abs(x)) * (1 if y >= 0 else -1)
    q = lambda v: max(0, min(1023, int(round((v + 1) / 2 * 1023))))
    return q(x), q(y)


def meshlets(tris, pos, maxv=128, maxt=128):
    """Greedy meshlets over the triangles in Morton order of their centres."""
    lo = [min(p[a] for p in pos) for a in range(3)]; hi = [max(p[a] for p in pos) for a in range(3)]
    def morton(t):
        c = [(sum(pos[v][a] for v in t) / 3 - lo[a]) / ((hi[a] - lo[a]) or 1) for a in range(3)]
        q = [min(1023, int(x * 1023)) for x in c]; m = 0
        for bit in range(10):
            for a in range(3): m |= ((q[a] >> bit) & 1) << (bit * 3 + a)
        return m
    out, cur, vmap = [], [], {}
    for t in sorted(tris, key=morton):
        new = [v for v in dict.fromkeys(t) if v not in vmap]
        if cur and (len(vmap) + len(new) > maxv or len(cur) + 1 > maxt):
            out.append((list(vmap), cur)); cur, vmap = [], {}; new = list(dict.fromkeys(t))
        for v in new: vmap[v] = len(vmap)
        cur.append(tuple(vmap[v] for v in t))
    if cur: out.append((list(vmap), cur))
    return out


def index_buffer(mls, pos, d0_flags):
    tri_words, vref, recs = [], [], []
    for verts, tl in mls:
        voff, poff = len(vref), len(tri_words)
        ps = [pos[v] for v in verts]
        c = [(min(p[a] for p in ps) + max(p[a] for p in ps)) / 2 for a in range(3)]
        r = max(math.sqrt(sum((p[a] - c[a]) ** 2 for a in range(3))) for p in ps)
        e = 7
        while 2 ** e < max(abs(x) for x in c) + r and e < 22: e += 1
        q = [max(0, min(4095, int(round((c[a] + 2 ** e) * 2047 / 2 ** e)))) for a in range(3)]
        err = 2 ** e / 2047 * math.sqrt(3)
        s6 = (len(verts) - 1) | (len(tl) - 1) << 7 | ((voff >> 16) & 1) << 14 | ((poff >> 16) & 1) << 15 | f16(r * 1.25 + err + 0.02) << 16
        s7 = (voff & 0xffff) | (poff & 0xffff) << 16
        s8 = q[0] | q[1] << 12 | (e - 7) << 28
        s9 = q[2]                                              # no normal cone: the game never culls it as back-facing
        recs.append(struct.pack('<4I', s6, s7, s8, s9))
        tri_words += [a | b << 7 | c2 << 14 for a, b, c2 in tl]
        vref += verts
    assert len(tri_words) < 1 << 17 and len(vref) < 1 << 17
    body = struct.pack('<3I', len(mls) | d0_flags, len(tri_words), len(vref)) + b''.join(recs)
    body += struct.pack('<%dI' % len(tri_words), *tri_words) + struct.pack('<%dH' % len(vref), *vref)
    return body + bytes(-len(body) % 16)


def quant_weights(infl):
    infl = sorted(infl, key=lambda x: -x[1])[:8]
    tot = sum(w for _, w in infl) or 1
    raw = [w / tot * 255 for _, w in infl]; q = [int(x) for x in raw]
    for k in sorted(range(len(q)), key=lambda k: q[k] - raw[k])[:255 - sum(q)]: q[k] += 1
    return [(h, w) for (h, _), w in zip(infl, q) if w]


def vertex_buffer(tmpl, tn, mesh, bone_index):
    """A new vertex buffer with the template's streams (same codecs and strides, offsets repacked)."""
    P, N, UV, SK = mesh['positions'], mesh['normals'], mesh['uvs'], mesh['skin']
    n = len(P); mode = struct.unpack_from('<I', tmpl, 0x6c)[0]
    # stream layout
    streams = [(k,) + dr.stream(tmpl, k) for k in range(24)]
    live = sorted((s for s in streams if s[3]), key=lambda s: s[2])
    head = bytearray(tmpl[:0x80]); off = 0x80; layout = {}
    for k, codec, o, stride in live:
        layout[k] = (off, stride)
        d = struct.unpack_from('<I', tmpl, k * 4)[0]
        struct.pack_into('<I', head, k * 4, (d & 0x1ff) | (off >> 2) << 9)
        off += n * stride
    buf = bytearray(off); buf[:0x80] = head
    # positions: (x, y, z) back to the stored (a, b, c) for the template's axis mode
    abc = [((z, y, x) if mode == 0 else (z, x, y) if mode == 1 else (x, y, z)) for x, y, z in P]
    lo = [min(p[a] for p in abc) for a in range(3)]; hi = [max(p[a] for p in abc) for a in range(3)]
    bits = (24, 24, 16); sc = [((hi[a] - lo[a]) or 1e-6) / ((1 << bits[a]) - 1) for a in range(3)]
    struct.pack_into('<3f', buf, 0x60, *lo); struct.pack_into('<3f', buf, 0x70, *sc)
    o0, st0 = layout[0]
    for i, p in enumerate(abc):
        a, b, c = (max(0, min((1 << bits[k]) - 1, int(round((p[k] - lo[k]) / sc[k])))) for k in range(3))
        struct.pack_into('<II', buf, o0 + i * st0, (a << 8) | (b & 0xff), (b >> 8) | (c << 16))
    # normals (bit 31: 10+10-bit octahedral; tangent angle left at its middle value)
    o2, st2 = layout[2]
    for i, nn in enumerate(N):
        x, y = octa(nn); struct.pack_into('<I', buf, o2 + i * st2, 0x80000000 | x | y << 10 | 512 << 20)
    # UVs: snorm16 over the template's UV scale
    o3, st3 = layout[3]; us = struct.unpack_from('<f', tmpl, 0x7c)[0]
    for i, (u, v) in enumerate(UV):
        struct.pack_into('<2h', buf, o3 + i * st3, *(max(-32767, min(32767, int(round(t / us * 32767)))) for t in (u, v)))
    # skin: weights in streams 6 and 7, bone numbers (into the new sorted hash list) in 8 and 9
    for i, infl in enumerate(SK):
        q = quant_weights(infl) + [(None, 0)] * 8
        w = [x for _, x in q[:8]]; ix = [bone_index[h] if h is not None else 0 for h, _ in q[:8]]
        for k, (st, part) in enumerate(((6, w[:4]), (7, w[4:]))):
            o, s = layout[st]; buf[o + i * s: o + i * s + 4] = bytes(part)
        for st, part in ((8, ix[:4]), (9, ix[4:])):
            o, s = layout[st]
            if dr.stream(tmpl, st)[0] == 5: buf[o + i * s: o + i * s + 4] = bytes(part)
            else: struct.pack_into('<4I', buf, o + i * s, *part)
    # every other stream: the bytes of the nearest template vertex
    tpos, _ = dr.positions(tmpl, tn)
    cell = 0.05; grid = {}
    for k, p in enumerate(tpos): grid.setdefault(tuple(int(c // cell) for c in p), []).append(k)
    def near(p):
        c = [int(x // cell) for x in p]
        for r in range(0, 60):
            best = None
            for dx in range(-r, r + 1):
                for dy in range(-r, r + 1):
                    for dz in range(-r, r + 1):
                        if max(abs(dx), abs(dy), abs(dz)) != r: continue
                        for k in grid.get((c[0] + dx, c[1] + dy, c[2] + dz), ()):
                            d = sum((tpos[k][a] - p[a]) ** 2 for a in range(3))
                            if best is None or d < best[0]: best = (d, k)
            if best: return best[1]
        return 0
    others = [k for k, *_ in live if k not in (0, 2, 3, 6, 7, 8, 9)]
    if others:
        nearest = [near(p) for p in P]
        for k in others:
            o, s = layout[k]; to, ts = dr.stream(tmpl, k)[1], dr.stream(tmpl, k)[2]
            for i, j in enumerate(nearest): buf[o + i * s: o + i * s + s] = tmpl[to + j * ts: to + j * ts + s]
    return bytes(buf), (lo, hi)


def encode(raw, virt, mesh):
    V, P = bytearray(raw[:virt]), bytearray(raw[virt:])
    recs = records(raw, virt)
    hashes = sorted({h for infl in mesh['skin'] for h, _ in quant_weights(infl)})
    bone_index = {h: i for i, h in enumerate(hashes)}
    allp = mesh['positions']
    for g in recs:
        tmpl = bytes(raw[virt + g['vb']: virt + g['vb'] + struct.unpack_from('<I', V, g['vrec'])[0] * 4])
        vbuf, _ = vertex_buffer(tmpl, g['n'], mesh, bone_index)
        mls = meshlets([tuple(t) for t in mesh['triangles']], allp)
        d0 = struct.unpack_from('<I', P, g['ib'])[0]
        ibuf = index_buffer(mls, allp, d0 & 0xffff0000)
        for buf, rec in ((vbuf, g['vrec']), (ibuf, g['irec'])):
            P += bytes(-len(P) % 0x100); at = len(P); P += buf
            struct.pack_into('<I', V, rec, len(buf) // 4); struct.pack_into('<Q', V, rec + 16, PA + at)
        d1 = struct.unpack_from('<I', ibuf, 4)[0]; d2 = struct.unpack_from('<I', ibuf, 8)[0]
        struct.pack_into('<HH', V, g['cnt'] + 8, len(mls), d1)
        low = struct.unpack_from('<I', V, g['cnt'] + 12)[0] & 0xff
        struct.pack_into('<I', V, g['cnt'] + 12, d2 << 8 | low)
        # the bone list: a new sorted list at the end of the virtual block
        a = g['info']
        V += bytes(-len(V) % 16); at = len(V); V += struct.pack('<%dI' % len(hashes), *hashes); V += bytes(-len(V) % 16)
        struct.pack_into('<H', V, a + 0x14, len(hashes)); struct.pack_into('<Q', V, a + 0x28, VA + at)
        f = struct.unpack_from('<H', V, a + 0x30)[0]; struct.pack_into('<H', V, a + 0x30, (f & 0xff00) | (len(hashes) & 0xff))
    # bounds: widen every axis-aligned box of the drawable to the new mesh (as (min, min.x)/(max, max.x) vec4 pairs)
    lo = [min(p[a] for p in allp) for a in range(3)]; hi = [max(p[a] for p in allp) for a in range(3)]
    old_lo, old_hi = None, None
    for g in recs:
        pos, _ = dr.positions(raw[virt + g['vb']:], g['n'])
        l = [min(p[a] for p in pos) for a in range(3)]; h = [max(p[a] for p in pos) for a in range(3)]
        old_lo = l if old_lo is None else [min(old_lo[a], l[a]) for a in range(3)]
        old_hi = h if old_hi is None else [max(old_hi[a], h[a]) for a in range(3)]
    fixed = 0
    for o in range(0, virt - 32, 16):
        a4 = struct.unpack_from('<4f', V, o); b4 = struct.unpack_from('<4f', V, o + 16)
        dz = a4[2] - old_lo[2]
        if all(abs(a4[k] - old_lo[k] - (dz if k == 2 else 0)) < 0.01 for k in range(3)) and \
           all(abs(b4[k] - old_hi[k] - (dz if k == 2 else 0)) < 0.01 for k in range(3)):
            struct.pack_into('<3f', V, o, lo[0], lo[1], lo[2] + dz); struct.pack_into('<3f', V, o + 16, hi[0], hi[1], hi[2] + dz)
            if abs(a4[3] - a4[0]) < 1e-6: struct.pack_into('<f', V, o + 12, lo[0])
            if abs(b4[3] - b4[0]) < 1e-6: struct.pack_into('<f', V, o + 28, hi[0])
            fixed += 1
    return bytes(V) + bytes(P), len(V), len(hashes), fixed


if __name__ == '__main__':
    # drencode.py drdecode.py piece.bin virt fitted.json out.raw
    raw = dr.inflate(open(sys.argv[2], 'rb').read()); virt = int(sys.argv[3], 0)
    H = json.load(open(sys.argv[4]))
    mesh = {'positions': H['positions'], 'normals': H['normals'], 'uvs': H['uvs'], 'skin': H['game_skin'],
            'triangles': [t for tt in H['triangles'] for t in tt]}
    out, nv, nb, fixed = encode(raw, virt, mesh)
    open(sys.argv[5], 'wb').write(out)
    print('wrote %s: virtual 0x%x (was 0x%x), physical 0x%x, %d bones, %d bounding boxes widened' % (sys.argv[5], nv, virt, len(out) - nv, nb, fixed))
