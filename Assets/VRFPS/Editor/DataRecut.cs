using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using VRFPS.Core;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Données du jeu sur téléphone (« data.unity3d », format UnityFS). Unity les compresse par tranches de taille fixe, comptées depuis le début :
    /// un seul octet ajouté change toutes les tranches d'après, et toute l'appli serait à retélécharger. Ici elles sont recoupées d'après leur
    /// contenu (<see cref="BlockCutter"/>), fichier par fichier : ce qui n'a pas changé redonne exactement les mêmes octets.
    /// </summary>
    public static class DataRecut
    {
        struct Block { public int Raw, Packed; public ushort Flags; }

        public static void Recut(string path)
        {
            var b = File.ReadAllBytes(path);
            int at = 0;
            string Text() { int from = at; while (b[at] != 0) at++; return Encoding.ASCII.GetString(b, from, at++ - from); }
            if (Text() != "UnityFS") throw new InvalidDataException("pas un fichier UnityFS : " + path);
            int version = (int)Big(b, ref at, 4);
            Text(); Text();
            int sizes = at; // taille du tout, puis du sommaire (compressé, brut), puis options
            long whole = Big(b, ref at, 8);
            int packedInfo = (int)Big(b, ref at, 4), rawInfo = (int)Big(b, ref at, 4);
            uint flags = (uint)Big(b, ref at, 4);
            if (version < 7 || whole != b.Length || (flags & 0x3F) < 2 || (flags & 0x3F) > 3 || (flags & 0x40) == 0 || (flags & 0x80) != 0) throw new InvalidDataException($"format inattendu : {version}, 0x{flags:x}");
            at = Align(at);
            int infoAt = at;
            var info = new byte[rawInfo];
            Lz4.Decode(b, at, packedInfo, info, 0, rawInfo);
            at += packedInfo;
            if ((flags & 0x200) != 0) at = Align(at);

            int i = 16;
            var old = new Block[(int)Big(info, ref i, 4)];
            for (int k = 0; k < old.Length; k++) old[k] = new Block { Raw = (int)Big(info, ref i, 4), Packed = (int)Big(info, ref i, 4), Flags = (ushort)Big(info, ref i, 2) };
            int folder = i; // la liste des fichiers est gardée telle quelle
            var raw = new byte[old.Sum(o => (long)o.Raw)];
            var jobs = new List<(int from, long to, Block block)>();
            long dest = 0;
            foreach (var o in old) { jobs.Add((at, dest, o)); at += o.Packed; dest += o.Raw; }
            if (at != b.Length) throw new InvalidDataException("données inattendues à la fin");
            Parallel.ForEach(jobs, j =>
            {
                if ((j.block.Flags & 0x3F) == 0) Buffer.BlockCopy(b, j.from, raw, (int)j.to, j.block.Raw);
                else Lz4.Decode(b, j.from, j.block.Packed, raw, (int)j.to, j.block.Raw);
            });

            // Chaque fichier recommence un bloc : ce qui le précède ne compte pas.
            var starts = new SortedSet<int> { 0, raw.Length };
            for (int n = (int)Big(info, ref i, 4); n > 0; n--)
            {
                starts.Add((int)Big(info, ref i, 8));
                i += 8 + 4;
                while (info[i++] != 0) { }
            }
            var cuts = new List<(int from, int to)>();
            int before = -1;
            foreach (int stop in starts)
            {
                if (before >= 0) for (int from = before; from < stop;) { int to = BlockCutter.Next(raw, from, stop); cuts.Add((from, to)); from = to; }
                before = stop;
            }
            var packed = new byte[cuts.Count][];
            Parallel.For(0, cuts.Count, k => packed[k] = Lz4.Encode(raw, cuts[k].from, cuts[k].to - cuts[k].from)); // null : pas plus petit

            using var fresh = new MemoryStream();
            fresh.Write(info, 0, 16);
            Put(fresh, cuts.Count, 4);
            for (int k = 0; k < cuts.Count; k++)
            {
                int size = cuts[k].to - cuts[k].from;
                Put(fresh, size, 4); Put(fresh, packed[k]?.Length ?? size, 4); Put(fresh, packed[k] != null ? 3 : 0, 2);
            }
            fresh.Write(info, folder, info.Length - folder);
            var list = fresh.ToArray();
            var smallList = Lz4.Encode(list, 0, list.Length) ?? throw new InvalidDataException("sommaire incompressible");

            using var all = new MemoryStream(b.Length + (1 << 20));
            all.Write(b, 0, infoAt);
            all.Write(smallList, 0, smallList.Length);
            if ((flags & 0x200) != 0) while (all.Length % 16 != 0) all.WriteByte(0);
            for (int k = 0; k < cuts.Count; k++) if (packed[k] != null) all.Write(packed[k], 0, packed[k].Length); else all.Write(raw, cuts[k].from, cuts[k].to - cuts[k].from);
            long total = all.Length;
            all.Position = sizes;
            Put(all, total, 8); Put(all, smallList.Length, 4); Put(all, list.Length, 4);
            File.WriteAllBytes(path, all.ToArray());
            UnityEngine.Debug.Log($"[VRFPS] données recoupées : {old.Length} blocs → {cuts.Count}, {b.Length >> 20} Mo → {total >> 20} Mo");
        }

        static int Align(int at) => (at + 15) & ~15;

        static long Big(byte[] b, ref int at, int bytes)
        {
            long v = 0;
            for (int k = 0; k < bytes; k++) v = v << 8 | b[at++];
            return v;
        }

        static void Put(Stream s, long v, int bytes) { for (int k = bytes - 1; k >= 0; k--) s.WriteByte((byte)(v >> (8 * k))); }
    }

    /// <summary>Compression LZ4 (blocs), lente et serrée à l'écriture. Toujours les mêmes octets pour la même entrée.</summary>
    public static class Lz4
    {
        const int MinMatch = 4, LastLiterals = 5, MatchLimit = 12, Farthest = 65535, Depth = 96, HashBits = 15;

        public static void Decode(byte[] s, int at, int size, byte[] d, int to, int raw)
        {
            int end = at + size, stop = to + raw;
            while (at < end)
            {
                int token = s[at++], n = token >> 4;
                if (n == 15) for (int x = 255; x == 255;) n += x = s[at++];
                Buffer.BlockCopy(s, at, d, to, n);
                at += n; to += n;
                if (at >= end) break;
                int back = s[at] | s[at + 1] << 8;
                at += 2;
                n = token & 15;
                if (n == 15) for (int x = 255; x == 255;) n += x = s[at++];
                n += MinMatch;
                if (back == 0 || to + n > stop) throw new InvalidDataException("LZ4 abîmé");
                for (int from = to - back; n > 0; n--) d[to++] = d[from++];
            }
            if (to != stop) throw new InvalidDataException("LZ4 abîmé");
        }

        /// <summary>null : ne gagne rien, à garder tel quel.</summary>
        public static byte[] Encode(byte[] s, int start, int size)
        {
            var o = new byte[size];
            int w = 0, end = start + size, limit = end - MatchLimit, anchor = start, at = start, seen = start;
            var head = new int[1 << HashBits];
            var chain = new int[size];
            for (int k = 0; k < head.Length; k++) head[k] = -1;

            uint Four(int p) => (uint)(s[p] | s[p + 1] << 8 | s[p + 2] << 16 | s[p + 3] << 24);
            int Hash(int p) => (int)(Four(p) * 2654435761u >> (32 - HashBits));
            void Learn(int until) { for (; seen < until && seen <= end - 4; seen++) { int h = Hash(seen); chain[seen - start] = head[h]; head[h] = seen; } }

            (int length, int back) Best(int p)
            {
                Learn(p);
                int best = MinMatch - 1, from = 0;
                uint four = Four(p);
                int most = end - LastLiterals - p;
                for (int c = head[Hash(p)], tries = Depth; c >= 0 && p - c <= Farthest && tries > 0; c = chain[c - start], tries--)
                {
                    if (best < most && s[c + best] != s[p + best]) continue;
                    if (Four(c) != four) continue;
                    int n = 4;
                    while (n < most && s[c + n] == s[p + n]) n++;
                    if (n > best && n <= most) { best = n; from = p - c; if (n >= most) break; }
                }
                return best >= MinMatch ? (best, from) : (0, 0);
            }
            bool Room(int n) => w + n <= size - 1;
            bool Long(int n) { for (n -= 15; n >= 255; n -= 255) { if (!Room(1)) return false; o[w++] = 255; } if (!Room(1)) return false; o[w++] = (byte)n; return true; }
            bool Write(int literals, int length, int back)
            {
                if (!Room(literals + 3)) return false;
                int m = length - MinMatch;
                o[w++] = (byte)(Math.Min(15, literals) << 4 | (length > 0 ? Math.Min(15, m) : 0));
                if (literals >= 15 && !Long(literals)) return false;
                if (!Room(literals + 2)) return false;
                Buffer.BlockCopy(s, anchor, o, w, literals);
                w += literals;
                if (length == 0) return true;
                o[w++] = (byte)back; o[w++] = (byte)(back >> 8);
                return m < 15 || Long(m);
            }

            while (at < limit)
            {
                var m = Best(at);
                if (m.length == 0) { at++; continue; }
                // Un octet plus loin, peut-être mieux.
                while (at + 1 < limit)
                {
                    var next = Best(at + 1);
                    if (next.length <= m.length + 1) break;
                    m = next;
                    at++;
                }
                if (!Write(at - anchor, m.length, m.back)) return null;
                at += m.length;
                anchor = at;
            }
            if (!Write(end - anchor, 0, 0)) return null;
            Array.Resize(ref o, w);
            return o;
        }
    }
}
