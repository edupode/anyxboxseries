using System.Buffers.Binary;

namespace ViceViewerVI.Core;

// Xbox Series (Scarlett) version, by edupode for Julia's Trainer Mod Loader, replacing Vice Viewer VI's PS5 eboot reader
// (MIT, rpfexplorer). The same RPF9 white-box crypto lives in game_scarlett_master.exe (1.0.2.1): the key table, the
// decrypt and encrypt tables and the root IV were found there by their shape and checked by decrypting archive TOCs.
// The Xbox root TOC key is 0x10000001 (the PS5's is 0x10000005).
public sealed class Eboot
{
    // File offsets in game_scarlett_master.exe.
    const long KeyTable = 0x66E4700;     // {u64 id, u64 va, u64 len} rows, as on the PS5
    const long DecBytes = 0x6035D30;     // 16 x 256 bytes, then 16 x 256 u32 words
    const long EncBytes = 0x603FD30;
    const long RootIvAt = 0x62FC270;
    public const uint RootKeyId = 0x10000001;
    const ulong ImageBase = 0x140000000;

    readonly byte[] _file;
    readonly List<(uint va, uint vs, uint ra, uint rs)> _secs = new();

    public string Path { get; }
    public Dictionary<ulong, byte[]> Keys { get; } = new();
    public WhiteBoxTables Decrypt { get; }
    public WhiteBoxTables Encrypt { get; }
    public byte[] RootIv { get; }

    public Eboot(string path)
    {
        Path = path;
        _file = File.ReadAllBytes(path);
        if (_file.Length < 0x400 || _file[0] != 'M' || _file[1] != 'Z')
            throw new InvalidDataException("not a PE file: pick game_scarlett_master.exe");
        int pe = (int)U32(0x3C);
        int n = BinaryPrimitives.ReadUInt16LittleEndian(_file.AsSpan(pe + 6));
        int opt = BinaryPrimitives.ReadUInt16LittleEndian(_file.AsSpan(pe + 20));
        for (int i = 0, o = pe + 24 + opt; i < n; i++, o += 40)
            _secs.Add((U32(o + 12), U32(o + 8), U32(o + 20), U32(o + 16)));
        for (int i = 0; i < 64; i++)
        {
            long e = KeyTable + 24 * i;
            ulong id = U64(e), va = U64(e + 8), len = U64(e + 16);
            if (va == 0 && len == 0) break;
            if (len == 0x10F4 && va > ImageBase && FileOffset(va - ImageBase) is long off) Keys[id] = _file.AsSpan((int)off, 0x10F4).ToArray();
        }
        if (Keys.Count == 0) throw new InvalidDataException("key table is empty (another game build?)");
        Decrypt = new WhiteBoxTables(Slice(DecBytes, 4096), Slice(DecBytes + 4096, 16384));
        Encrypt = new WhiteBoxTables(Slice(EncBytes, 4096), Slice(EncBytes + 4096, 16384));
        RootIv = Slice(RootIvAt, 16);
    }

    ulong U64(long o) => BinaryPrimitives.ReadUInt64LittleEndian(_file.AsSpan((int)o));
    uint U32(long o) => BinaryPrimitives.ReadUInt32LittleEndian(_file.AsSpan((int)o));
    byte[] Slice(long o, int n) => _file.AsSpan((int)o, n).ToArray();

    long? FileOffset(ulong rva)
    {
        foreach (var s in _secs)
            if (rva >= s.va && rva < s.va + s.rs) return s.ra + (long)(rva - s.va);
        return null;
    }

    public WhiteBoxKey? Key(uint keyId) =>
        Keys.TryGetValue(((ulong)keyId << 32) | 0x02000000, out var b) ? new WhiteBoxKey(b) : null;
}
