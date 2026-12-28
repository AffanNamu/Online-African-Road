using System;
using System.IO;
using System.Text;

namespace ARO.NetCore
{
    /// <summary>
    /// Text that ships gzip-packed (the route files of the big cities: about 300 KB of JSON become 60). Reads the standard gzip/deflate format (RFC 1951, 1952) in plain C#, because the browser build cannot count on the
    /// platform's own decompressor. Text that is not packed is returned as it is, so both kinds of file go through the same call.
    /// </summary>
    public static class PackedText
    {
        public const int MaxBytes = 32 * 1024 * 1024;       // a file that would unpack to more than this is refused

        public static bool IsPacked(byte[] b) => b != null && b.Length > 18 && b[0] == 0x1f && b[1] == 0x8b;

        public static string Read(byte[] b)
        {
            if (b == null) return null; if (IsPacked(b)) b = Unzip(b); int skip = b.Length > 2 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? 3 : 0; return Encoding.UTF8.GetString(b, skip, b.Length - skip);
        }

        public static byte[] Unzip(byte[] b)
        {
            if (!IsPacked(b) || b[2] != 8) throw new InvalidDataException("not a gzip file");
            int p = 10, flags = b[3]; if ((flags & 4) != 0) p += 2 + b[p] + (b[p + 1] << 8); if ((flags & 8) != 0) { while (b[p++] != 0) { } } if ((flags & 16) != 0) { while (b[p++] != 0) { } } if ((flags & 2) != 0) p += 2;
            int n = b.Length; long size = (uint)(b[n - 4] | b[n - 3] << 8 | b[n - 2] << 16 | b[n - 1] << 24); if (size > MaxBytes) throw new InvalidDataException("packed file is too large");
            var data = new Inflater(b, p, (int)size).Run(); uint crc = (uint)(b[n - 8] | b[n - 7] << 8 | b[n - 6] << 16 | b[n - 5] << 24);
            if (data.Length != size || Crc(data) != crc) throw new InvalidDataException("packed file is damaged"); return data;
        }

        static uint[] _table;
        static uint Crc(byte[] d)
        {
            if (_table == null) { var t = new uint[256]; for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; t[i] = c; } _table = t; }
            uint r = 0xFFFFFFFFu; foreach (byte x in d) r = _table[(r ^ x) & 255] ^ (r >> 8); return r ^ 0xFFFFFFFFu;
        }

        sealed class Inflater
        {
            static readonly int[] LenBase = { 3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258 }, LenExtra = { 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0 };
            static readonly int[] DistBase = { 1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193, 257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577 }, DistExtra = { 0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13 };
            static readonly int[] Order = { 16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15 };
            readonly byte[] _in, _out; int _p, _o, _bits, _count;
            public Inflater(byte[] data, int start, int size) { _in = data; _p = start; _out = new byte[size]; }

            struct Code { public short[] Count, Symbol; }
            static Code Build(byte[] len, int at, int n)
            {
                var c = new Code { Count = new short[16], Symbol = new short[n] }; for (int i = 0; i < n; i++) c.Count[len[at + i]]++; c.Count[0] = 0; var off = new int[16]; for (int i = 1; i < 16; i++) off[i] = off[i - 1] + c.Count[i - 1];
                for (int i = 0; i < n; i++) if (len[at + i] != 0) c.Symbol[off[len[at + i]]++] = (short)i; return c;
            }
            int Bits(int n) { while (_count < n) { if (_p >= _in.Length) throw new InvalidDataException("packed file ends too soon"); _bits |= _in[_p++] << _count; _count += 8; } int v = _bits & ((1 << n) - 1); _bits >>= n; _count -= n; return v; }
            int Next(in Code c) { int code = 0, first = 0, index = 0; for (int l = 1; l < 16; l++) { code |= Bits(1); int k = c.Count[l]; if (code - k < first) return c.Symbol[index + code - first]; index += k; first = (first + k) << 1; code <<= 1; } throw new InvalidDataException("packed file is damaged"); }
            void Put(byte v) { if (_o >= _out.Length) throw new InvalidDataException("packed file is damaged"); _out[_o++] = v; }

            public byte[] Run()
            {
                bool last;
                do
                {
                    last = Bits(1) == 1; int type = Bits(2);
                    if (type == 0) { _bits = 0; _count = 0; if (_p + 4 > _in.Length) throw new InvalidDataException("packed file ends too soon"); int n = _in[_p] | _in[_p + 1] << 8; _p += 4; if (_p + n > _in.Length) throw new InvalidDataException("packed file ends too soon"); while (n-- > 0) Put(_in[_p++]); }
                    else if (type == 3) throw new InvalidDataException("packed file is damaged");
                    else { Tables(type, out var lit, out var dist); Block(lit, dist); }
                } while (!last);
                if (_o != _out.Length) throw new InvalidDataException("packed file is damaged"); return _out;
            }

            void Tables(int type, out Code lit, out Code dist)
            {
                var len = new byte[320];
                if (type == 1) { for (int i = 0; i < 288; i++) len[i] = (byte)(i < 144 ? 8 : i < 256 ? 9 : i < 280 ? 7 : 8); for (int i = 288; i < 318; i++) len[i] = 5; lit = Build(len, 0, 288); dist = Build(len, 288, 30); return; }
                int nl = Bits(5) + 257, nd = Bits(5) + 1, nc = Bits(4) + 4; var cl = new byte[19]; for (int i = 0; i < nc; i++) cl[Order[i]] = (byte)Bits(3); var cc = Build(cl, 0, 19);
                for (int i = 0; i < nl + nd;)
                {
                    int s = Next(cc); if (s < 16) { len[i++] = (byte)s; continue; }
                    int prev = 0, rep; if (s == 16) { if (i == 0) throw new InvalidDataException("packed file is damaged"); prev = len[i - 1]; rep = 3 + Bits(2); } else rep = s == 17 ? 3 + Bits(3) : 11 + Bits(7);
                    if (i + rep > nl + nd) throw new InvalidDataException("packed file is damaged"); while (rep-- > 0) len[i++] = (byte)prev;
                }
                lit = Build(len, 0, nl); dist = Build(len, nl, nd);
            }

            void Block(in Code lit, in Code dist)
            {
                while (true)
                {
                    int s = Next(lit); if (s < 256) { Put((byte)s); continue; } if (s == 256) return; s -= 257; if (s >= 29) throw new InvalidDataException("packed file is damaged");
                    int n = LenBase[s] + Bits(LenExtra[s]), d = Next(dist); if (d >= 30) throw new InvalidDataException("packed file is damaged"); int back = DistBase[d] + Bits(DistExtra[d]); if (back > _o) throw new InvalidDataException("packed file is damaged");
                    while (n-- > 0) Put(_out[_o - back]);
                }
            }
        }
    }
}
