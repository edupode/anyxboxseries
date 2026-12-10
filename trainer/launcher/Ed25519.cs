// Julia's Trainer Mod Loader (formerly Xbox Game Trainer), by edupode: https://github.com/edupode/Xbox-game-trainer
// Ed25519 signatures (RFC 8032, section 5.1, as its section 6 reference code does it), for the mod catalog: the
// launcher checks that mods.json was signed by edupode's key before it shows or installs anything from it.
// Plain BigInteger arithmetic: slow next to a real library (a few milliseconds a check) and not constant time,
// which is fine for checking a public file and for the signing tool run on edupode's own machine.

using System;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;

namespace XboxGameTrainer
{
    static class Ed25519
    {
        static readonly BigInteger P = BigInteger.Pow(2, 255) - 19;
        static readonly BigInteger Q = BigInteger.Pow(2, 252) + BigInteger.Parse("27742317777372353535851937790883648493");
        static readonly BigInteger D = Mod(-121665 * Inv(121666));
        static readonly BigInteger SqrtM1 = BigInteger.ModPow(2, (P - 1) / 4, P);
        static readonly BigInteger[] G = Base();

        static BigInteger Mod(BigInteger a) { var r = a % P; return r.Sign < 0 ? r + P : r; }
        static BigInteger Inv(BigInteger a) { return BigInteger.ModPow(Mod(a), P - 2, P); }

        static BigInteger[] Base()
        {
            var y = Mod(4 * Inv(5));
            var x = RecoverX(y, 0);
            return new[] { x, y, BigInteger.One, Mod(x * y) };
        }

        static BigInteger[] Add(BigInteger[] p, BigInteger[] q)
        {
            var a = Mod((p[1] - p[0]) * (q[1] - q[0]));
            var b = Mod((p[1] + p[0]) * (q[1] + q[0]));
            var c = Mod(p[3] * 2 * D * q[3]);
            var d = Mod(p[2] * 2 * q[2]);
            BigInteger e = b - a, f = d - c, g = d + c, h = b + a;
            return new[] { Mod(e * f), Mod(g * h), Mod(f * g), Mod(e * h) };
        }

        static BigInteger[] Mul(BigInteger s, BigInteger[] p)
        {
            var q = new[] { BigInteger.Zero, BigInteger.One, BigInteger.One, BigInteger.Zero };
            while (s.Sign > 0)
            {
                if (!s.IsEven) q = Add(q, p);
                p = Add(p, p);
                s >>= 1;
            }
            return q;
        }

        static bool Equal(BigInteger[] p, BigInteger[] q)
        {
            return Mod(p[0] * q[2] - q[0] * p[2]).IsZero && Mod(p[1] * q[2] - q[1] * p[2]).IsZero;
        }

        /// x from y and x's lowest bit; -1 when there is no such point.
        static BigInteger RecoverX(BigInteger y, int sign)
        {
            if (y >= P) return BigInteger.MinusOne;
            var x2 = Mod((y * y - 1) * Inv(D * y * y + 1));
            if (x2.IsZero) return sign != 0 ? BigInteger.MinusOne : BigInteger.Zero;
            var x = BigInteger.ModPow(x2, (P + 3) / 8, P);
            if (!Mod(x * x - x2).IsZero) x = Mod(x * SqrtM1);
            if (!Mod(x * x - x2).IsZero) return BigInteger.MinusOne;
            if ((int)(x & 1) != sign) x = P - x;
            return x;
        }

        static BigInteger FromLe(byte[] b, int at, int len)
        {
            var t = new byte[len + 1];
            Array.Copy(b, at, t, 0, len);
            return new BigInteger(t);
        }

        static byte[] ToLe(BigInteger v)
        {
            var raw = v.ToByteArray();
            var b = new byte[32];
            Array.Copy(raw, b, Math.Min(32, raw.Length));
            return b;
        }

        static byte[] Compress(BigInteger[] p)
        {
            var zi = Inv(p[2]);
            var x = Mod(p[0] * zi);
            var y = Mod(p[1] * zi);
            var b = ToLe(y);
            if (!x.IsEven) b[31] |= 0x80;
            return b;
        }

        static BigInteger[] Decompress(byte[] s)
        {
            if (s.Length != 32) return null;
            var t = (byte[])s.Clone();
            int sign = t[31] >> 7;
            t[31] &= 0x7F;
            var y = FromLe(t, 0, 32);
            var x = RecoverX(y, sign);
            if (x.Sign < 0) return null;
            return new[] { x, y, BigInteger.One, Mod(x * y) };
        }

        static byte[] Sha512(params byte[][] parts)
        {
            using (var h = SHA512.Create()) return h.ComputeHash(parts.SelectMany(p => p).ToArray());
        }

        static BigInteger HashModQ(params byte[][] parts)
        {
            return FromLe(Sha512(parts), 0, 64) % Q;
        }

        static void Expand(byte[] seed, out BigInteger a, out byte[] prefix)
        {
            if (seed == null || seed.Length != 32) throw new ArgumentException("an Ed25519 secret key is 32 bytes");
            var h = Sha512(seed);
            h[0] &= 0xF8;
            h[31] &= 0x7F;
            h[31] |= 0x40;
            a = FromLe(h, 0, 32);
            prefix = h.Skip(32).ToArray();
        }

        public static byte[] PublicKey(byte[] seed)
        {
            BigInteger a;
            byte[] prefix;
            Expand(seed, out a, out prefix);
            return Compress(Mul(a, G));
        }

        public static byte[] Sign(byte[] msg, byte[] seed)
        {
            BigInteger a;
            byte[] prefix;
            Expand(seed, out a, out prefix);
            var pub = Compress(Mul(a, G));
            var r = HashModQ(prefix, msg);
            var rs = Compress(Mul(r, G));
            var h = HashModQ(rs, pub, msg);
            var s = (r + h * a) % Q;
            return rs.Concat(ToLe(s)).ToArray();
        }

        public static bool Verify(byte[] msg, byte[] sig, byte[] pub)
        {
            if (msg == null || sig == null || pub == null || sig.Length != 64 || pub.Length != 32) return false;
            var a = Decompress(pub);
            if (a == null) return false;
            var rs = sig.Take(32).ToArray();
            var r = Decompress(rs);
            if (r == null) return false;
            var s = FromLe(sig, 32, 32);
            if (s >= Q) return false;
            var h = HashModQ(rs, pub, msg);
            return Equal(Mul(s, G), Add(r, Mul(h, a)));
        }
    }
}
