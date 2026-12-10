# Julia's Trainer Mod Loader, by edupode.
# Decodes a GTA VI (Xbox) drawable: meshlet triangles, quantised positions, normals, UVs and skin weights,
# as the game's own mesh shaders (MS_VS_Transform_PositionOnly, MSNC_VS_PedTransformSkinD) read them.
import struct, sys, zlib


def stream(vb, slot):
    """(codec, offset, stride) of one of the 24 vertex streams described by dwords at the start of the buffer."""
    d = struct.unpack_from('<I', vb, slot * 4)[0]
    return d & 15, (d >> 7) & 0x1fffffc, (d >> 3) & 60


def positions(vb, n):
    codec, off, stride = stream(vb, 0)
    o = struct.unpack_from('<3f', vb, 0x60); s = struct.unpack_from('<3f', vb, 0x70)
    mode = struct.unpack_from('<I', vb, 0x6c)[0]
    out = []
    for i in range(n):
        lo, hi = struct.unpack_from('<II', vb, off + i * stride)
        a = (lo >> 8) * s[0] + o[0]                                   # 24 bits
        b = ((lo & 0xff) | ((hi & 0xffff) << 8)) * s[1] + o[1]       # 24 bits
        c = (hi >> 16) * s[2] + o[2]                                  # 16 bits
        # the shader's axis order, by the dword at 0x6c: 0 -> (c, b, a), 1 -> (b, c, a), 2 -> (a, b, c)
        out.append((c, b, a) if mode == 0 else (b, c, a) if mode == 1 else (a, b, c))
    return out, (stride, off, mode)


def _octa(x, y):
    z = 1 - abs(x) - abs(y); t = max(-z, 0.0)
    x += -t if x >= 0 else t; y += -t if y >= 0 else t
    l = (x * x + y * y + z * z) ** .5 or 1
    return x / l, y / l, z / l


def normals(vb, n):
    """Stream 2, one dword per vertex: bit 31 set = octahedral normal in 10+10 bits (and a 10-bit tangent angle),
    clear = 8+8 bits (and a 7+7-bit octahedral tangent); bit 30 is the bitangent sign."""
    codec, off, stride = stream(vb, 2); out = []
    for i in range(n):
        w = struct.unpack_from('<I', vb, off + i * stride)[0]
        if w & 0x80000000: x, y = (w & 0x3ff) / 1023 * 2 - 1, ((w >> 10) & 0x3ff) / 1023 * 2 - 1
        else: x, y = (w & 0xff) / 255 * 2 - 1, ((w >> 8) & 0xff) / 255 * 2 - 1
        out.append(_octa(x, y))
    return out


def uvs(vb, n):
    """Stream 3: two snorm16 times the float at 0x7c (codec 2: two floats)."""
    codec, off, stride = stream(vb, 3); scale = struct.unpack_from('<f', vb, 0x7c)[0]; out = []
    for i in range(n):
        if codec == 2: out.append(struct.unpack_from('<2f', vb, off + i * stride)); continue
        u, v = struct.unpack_from('<2h', vb, off + i * stride)
        out.append((max(u / 32767, -1) * scale, max(v / 32767, -1) * scale))
    return out


def skin(vb, n):
    """Eight influences per vertex: weights (streams 6 and 7, bytes summing to 255) and drawable-local bone
    numbers (streams 8 and 9: four u32, low 12 bits, or four bytes when the codec is 5)."""
    w0, w1, i0, i1 = (stream(vb, s) for s in (6, 7, 8, 9)); out = []
    for k in range(n):
        w = list(vb[w0[1] + k * 4: w0[1] + k * 4 + 4]) + list(vb[w1[1] + k * 4: w1[1] + k * 4 + 4])
        ix = []
        for codec, off, stride in (i0, i1):
            ix += list(vb[off + k * 4: off + k * 4 + 4]) if codec == 5 else [b & 0xfff for b in struct.unpack_from('<4I', vb, off + k * 16)]
        out.append((w, ix))
    return out


def triangles(ib):
    d0, d1, d2 = struct.unpack_from('<3I', ib, 0)
    count = d0 & 0xffff
    base = ((d0 << 4) & 0x1ffff0) | 12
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


def inflate(entry):
    """A decoded drawable entry (16 zero bytes, then zlib chunks) as one block: virtual part, then physical."""
    data, out = entry[16:], b''
    while data:
        d = zlib.decompressobj(); out += d.decompress(data); data = d.unused_data.lstrip(bytes(1))
    return out


def geometries(raw, virt):
    """(vertex buffer offset, vertex count, index buffer offset) for each geometry, from the buffer records in
    the virtual block: u32 dwords, u16 4, u16 kind (9 vertices, 8 meshlet indices), u32 flags, u32 0, u64
    0x6000_0000 + offset in the physical block. A vertex buffer pairs with the index buffer whose highest
    vertex number is its vertex count - 1."""
    V, P = raw[:virt], raw[virt:]
    vbs, ibs = [], []
    for o in range(0, virt - 24, 8):
        dw, es, kind = struct.unpack_from('<IHH', V, o)
        ptr = struct.unpack_from('<Q', V, o + 16)[0]
        if es != 4 or kind not in (8, 9) or ptr & ~0x0fffffff != 0x60000000: continue
        off = ptr - 0x60000000
        if off + dw * 4 > len(P): continue
        (vbs if kind == 9 else ibs).append(off)
    out = []
    for vb in vbs:
        starts = [stream(P[vb:], k)[1] for k in range(1, 23) if stream(P[vb:], k)[2]]
        n = (min(x for x in starts if x > 0x80) - 0x80) // stream(P[vb:], 0)[2]
        for ib in ibs:
            tris, _, _ = triangles(P[ib:])
            if tris and max(max(t) for t in tris) == n - 1:
                out.append((vb, n, ib)); ibs.remove(ib); break
    return out


if __name__ == '__main__':
    # drdecode.py entry.bin virt_size out.obj   (entry.bin: the drawable as ViceViewerVI --pull writes it)
    raw = inflate(open(sys.argv[1], 'rb').read()); V = int(sys.argv[2], 0); P = raw[V:]
    lines, base = [], 0
    for vb_off, n, ib_off in geometries(raw, V):
        pos, info = positions(P[vb_off:], n); nor = normals(P[vb_off:], n); uv = uvs(P[vb_off:], n)
        tris, mc, nt = triangles(P[ib_off:])
        print(f'geometry vb {vb_off:#x} ib {ib_off:#x}: {n} vertices, {mc} meshlets, {len(tris)} of {nt} triangles')
        lines += ['v %.5f %.5f %.5f' % p for p in pos] + ['vn %.4f %.4f %.4f' % q for q in nor]
        lines += ['vt %.5f %.5f' % (u, 1 - v) for u, v in uv]
        lines += ['f %d/%d/%d %d/%d/%d %d/%d/%d' % tuple(x + 1 + base for t in tri for x in (t, t, t)) for tri in tris]
        base += n
    open(sys.argv[3], 'w').write(chr(10).join(lines) + chr(10))


def bone_lists(raw, virt):
    """{vertex buffer offset: [bone name hashes]}: the drawable keeps (bone info, geometry) pointer pairs; the bone
    info has the hash count as a u16 at +0x14 and the sorted hash list at +0x28; the geometry points (+8) to its
    vertex buffer record, whose physical pointer is at +0x18. A vertex's bone number indexes that list."""
    V = raw[:virt]; out = {}
    isv = lambda p: p >> 28 == 5 and p - 0x50000000 < virt
    for o in range(0, virt - 16, 8):
        p1, p2 = struct.unpack_from('<QQ', V, o)
        if not (isv(p1) and isv(p2)): continue
        a, g = p1 - 0x50000000, p2 - 0x50000000
        if a + 0x30 > virt or g + 0x10 > virt: continue
        r = struct.unpack_from('<Q', V, g + 8)[0]
        if not isv(r) or r - 0x50000000 + 0x20 > virt: continue
        r -= 0x50000000
        if struct.unpack_from('<H', V, r + 0xe)[0] != 9: continue
        vb = struct.unpack_from('<Q', V, r + 0x18)[0]
        hp = struct.unpack_from('<Q', V, a + 0x28)[0]; cnt = struct.unpack_from('<H', V, a + 0x14)[0]
        if vb >> 28 != 6 or not isv(hp) or not 0 < cnt < 1024: continue
        out[vb - 0x60000000] = list(struct.unpack_from('<%dI' % cnt, V, hp - 0x50000000))
    return out
