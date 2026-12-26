using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;

namespace VRFPS.Core
{
    /// <summary>
    /// Découpe un fichier d'après son contenu : quelques octets ajoutés au milieu ne changent que le bloc où ils tombent, tous les autres se
    /// retrouvent. Le même découpage est refait par tools/blocs_maj.py : ne rien y changer sans l'autre (sinon tout se télécharge, sans erreur).
    /// </summary>
    public static class BlockCutter
    {
        public const int Smallest = 8 << 10, Largest = 128 << 10;
        const int Bits = 15, Window = 32;
        static readonly uint[] s_gear = Gear();

        static uint[] Gear()
        {
            var g = new uint[256];
            uint x = 2463534242u;
            for (int i = 0; i < g.Length; i++)
            {
                x ^= x << 13; x ^= x >> 17; x ^= x << 5;
                g[i] = x;
            }
            return g;
        }

        /// <summary>Fin du bloc qui commence là.</summary>
        public static int Next(byte[] b, int from, int end)
        {
            int stop = Math.Min(end, from + Largest), i = from + Smallest;
            if (i >= stop) return stop;
            uint h = 0;
            for (int k = i - Window; k < i; k++) h = (h << 1) + s_gear[b[k]];
            for (; i < stop; i++)
            {
                h = (h << 1) + s_gear[b[i]];
                if (h >> (32 - Bits) == 0) return i + 1;
            }
            return stop;
        }

        /// <summary>Tous les blocs d'un fichier, dans l'ordre : où il commence, et ses octets dans la mémoire prêtée.</summary>
        public static void Read(Stream file, Action<long, byte[], int, int> block)
        {
            var b = new byte[4 << 20];
            int have = 0;
            long at = 0;
            for (bool last = false; !last || have > 0;)
            {
                while (!last && have < b.Length)
                {
                    int n = file.Read(b, have, b.Length - have);
                    if (n <= 0) last = true; else have += n;
                }
                int from = 0;
                while (have - from >= Largest || (last && from < have))
                {
                    int to = Next(b, from, have);
                    block(at + from, b, from, to - from);
                    from = to;
                }
                Buffer.BlockCopy(b, from, b, 0, have - from);
                have -= from;
                at += from;
            }
        }
    }

    /// <summary>Empreinte d'un bloc : seize octets suffisent pour les distinguer, le fichier refait est vérifié en entier.</summary>
    public readonly struct BlockKey : IEquatable<BlockKey>
    {
        readonly ulong _a, _b;
        public BlockKey(byte[] hash) { _a = BitConverter.ToUInt64(hash, 0); _b = BitConverter.ToUInt64(hash, 8); }
        public bool Equals(BlockKey o) => _a == o._a && _b == o._b;
        public override bool Equals(object o) => o is BlockKey k && Equals(k);
        public override int GetHashCode() => (int)_a;
    }

    public struct UpdateBlock
    {
        public BlockKey Key;
        /// <summary>Taille, puis place et taille dans l'archive publiée.</summary>
        public int Length, Packed;
        public long At;
    }

    public sealed class UpdateFile
    {
        public string Path;
        public long Size;
        public byte[] Sha256;
        /// <summary>Blocs compressés un par un dans l'archive ; sinon tels quels.</summary>
        public bool Deflated;
        public UpdateBlock[] Blocks;
    }

    /// <summary>Morceau de l'archive à demander d'un coup.</summary>
    public readonly struct UpdateRange
    {
        public readonly long From, To;
        public long Length => To - From;
        public UpdateRange(long from, long to) { From = from; To = to; }
    }

    /// <summary>Sommaire publié à côté d'une version : les blocs de chacun de ses fichiers, et où les prendre dans l'archive.</summary>
    public sealed class UpdateManifest
    {
        const uint Magic = 0x314D4256; // « VBM1 »
        public List<UpdateFile> Files { get; } = new List<UpdateFile>();

        public static UpdateManifest Read(Stream packed)
        {
            using var z = new GZipStream(packed, CompressionMode.Decompress);
            using var r = new BinaryReader(z);
            if (r.ReadUInt32() != Magic) throw new InvalidDataException("sommaire inconnu");
            var m = new UpdateManifest();
            int files = r.ReadInt32();
            if (files < 0 || files > 100000) throw new InvalidDataException("sommaire abîmé");
            for (int i = 0; i < files; i++)
            {
                var f = new UpdateFile { Path = System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16())), Size = r.ReadInt64(), Sha256 = r.ReadBytes(32), Deflated = r.ReadBoolean() };
                if (!Safe(f.Path)) throw new InvalidDataException("nom refusé : " + f.Path);
                int blocks = r.ReadInt32();
                if (blocks < 0 || blocks > f.Size) throw new InvalidDataException("sommaire abîmé");
                f.Blocks = new UpdateBlock[blocks];
                long total = 0;
                for (int k = 0; k < blocks; k++)
                {
                    var b = new UpdateBlock { Key = new BlockKey(r.ReadBytes(16)), Length = r.ReadInt32(), At = r.ReadInt64(), Packed = r.ReadInt32() };
                    if (b.Length <= 0 || b.Length > BlockCutter.Largest || b.Packed <= 0 || b.Packed > 2 * BlockCutter.Largest || b.At < 0) throw new InvalidDataException("sommaire abîmé");
                    f.Blocks[k] = b;
                    total += b.Length;
                }
                if (total != f.Size) throw new InvalidDataException("sommaire abîmé");
                m.Files.Add(f);
            }
            return m;
        }

        /// <summary>Un chemin qui reste dans le dossier du jeu.</summary>
        public static bool Safe(string path) => !string.IsNullOrEmpty(path) && !path.Contains("\\") && !path.Contains(":") && !path.StartsWith("/")
            && path.Split('/').All(p => p.Length > 0 && p != "." && p != "..");

        /// <summary>Ce qu'il faut demander pour ces blocs : ceux qui se suivent, ou presque, d'un seul coup.</summary>
        public static List<UpdateRange> Ranges(IEnumerable<UpdateBlock> blocks, int gap = 32 << 10, int most = 4 << 20)
        {
            var list = new List<UpdateRange>();
            long from = -1, to = -1;
            foreach (var b in blocks.OrderBy(b => b.At))
            {
                long end = b.At + b.Packed;
                if (from >= 0 && b.At - to <= gap && Math.Max(to, end) - from <= most) { to = Math.Max(to, end); continue; }
                if (from >= 0) list.Add(new UpdateRange(from, to));
                (from, to) = (b.At, end);
            }
            if (from >= 0) list.Add(new UpdateRange(from, to));
            return list;
        }
    }

    /// <summary>
    /// Refait les fichiers d'une nouvelle version à partir de ceux qu'on a et des seuls morceaux qui manquent. Sans réseau ici :
    /// <see cref="Compare"/> dit quoi demander, on lui donne les morceaux, <see cref="Build"/> refait et vérifie.
    /// </summary>
    public sealed class UpdatePatch : IDisposable
    {
        readonly UpdateManifest _manifest;
        readonly Func<string, string> _here;
        readonly Dictionary<BlockKey, (string file, long at)> _have = new Dictionary<BlockKey, (string, long)>();
        readonly Dictionary<BlockKey, UpdateBlock> _missing = new Dictionary<BlockKey, UpdateBlock>();
        readonly HashSet<BlockKey> _deflated = new HashSet<BlockKey>();
        readonly Dictionary<BlockKey, long> _got = new Dictionary<BlockKey, long>();
        readonly string _pieces;
        FileStream _store;

        /// <summary>Fichiers à refaire ; les autres sont déjà les bons.</summary>
        public List<UpdateFile> Changed { get; } = new List<UpdateFile>();
        public List<UpdateRange> Ranges { get; private set; } = new List<UpdateRange>();
        /// <summary>Octets à télécharger.</summary>
        public long ToFetch => Ranges.Sum(r => r.Length);

        /// <param name="here">Chemin du sommaire → fichier de la version installée (qui peut manquer).</param>
        /// <param name="pieces">Fichier où garder les morceaux reçus.</param>
        public UpdatePatch(UpdateManifest manifest, Func<string, string> here, string pieces)
        {
            _manifest = manifest;
            _here = here;
            _pieces = pieces;
        }

        static bool Same(byte[] a, byte[] b) => a.AsSpan().SequenceEqual(b);

        /// <summary>Compare les fichiers installés à ceux de la nouvelle version, sur plusieurs cœurs.</summary>
        public void Compare(Action<float> progress, System.Threading.CancellationToken stop)
        {
            long total = Math.Max(1, _manifest.Files.Sum(f => f.Size)), done = 0;
            var how = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount - 1)), CancellationToken = stop };
            System.Threading.Tasks.Parallel.ForEach(_manifest.Files.OrderByDescending(f => f.Size), how, f =>
            {
                string mine = _here(f.Path);
                bool there = File.Exists(mine);
                bool same = false;
                if (there && new FileInfo(mine).Length == f.Size)
                    using (var sha = SHA256.Create())
                    using (var s = File.OpenRead(mine)) same = Same(sha.ComputeHash(s), f.Sha256);
                if (!same)
                {
                    lock (Changed) Changed.Add(f);
                    if (there)
                    {
                        var found = new List<(BlockKey, long)>();
                        using (var sha = SHA256.Create())
                        using (var s = File.OpenRead(mine)) BlockCutter.Read(s, (at, b, from, n) => { stop.ThrowIfCancellationRequested(); found.Add((new BlockKey(sha.ComputeHash(b, from, n)), at)); });
                        lock (_have) foreach (var (key, at) in found) _have[key] = (mine, at);
                    }
                }
                progress(System.Threading.Interlocked.Add(ref done, f.Size) / (float)total);
            });
            foreach (var f in Changed)
                foreach (var b in f.Blocks)
                {
                    if (_have.ContainsKey(b.Key) || _missing.ContainsKey(b.Key)) continue;
                    _missing[b.Key] = b;
                    if (f.Deflated) _deflated.Add(b.Key);
                }
            Ranges = UpdateManifest.Ranges(_missing.Values);
        }

        /// <summary>Range un morceau reçu ; faux s'il est abîmé.</summary>
        public bool Give(UpdateRange range, byte[] data)
        {
            if (data.Length != range.Length) return false;
            using var sha = SHA256.Create();
            foreach (var b in _missing.Values)
            {
                if (b.At < range.From || b.At + b.Packed > range.To) continue;
                var raw = new byte[b.Length];
                int from = (int)(b.At - range.From);
                if (!_deflated.Contains(b.Key))
                {
                    if (b.Packed != b.Length) return false;
                    Buffer.BlockCopy(data, from, raw, 0, raw.Length);
                }
                else
                {
                    try
                    {
                        using var z = new DeflateStream(new MemoryStream(data, from, b.Packed), CompressionMode.Decompress);
                        for (int n = 0, k; n < raw.Length; n += k) if ((k = z.Read(raw, n, raw.Length - n)) <= 0) return false;
                    }
                    catch (Exception e) when (e is InvalidDataException || e is IOException) { return false; }
                }
                if (!new BlockKey(sha.ComputeHash(raw)).Equals(b.Key)) return false;
                lock (_got)
                {
                    _store ??= new FileStream(_pieces, FileMode.Create, FileAccess.ReadWrite);
                    if (_got.ContainsKey(b.Key)) continue;
                    _store.Position = _store.Length;
                    _got[b.Key] = _store.Position;
                    _store.Write(raw, 0, raw.Length);
                }
            }
            return true;
        }

        /// <summary>Refait les fichiers changés dans ce dossier ; faux si l'un d'eux n'est pas exactement celui de la nouvelle version.</summary>
        public bool Build(string into, Action<float> progress, System.Threading.CancellationToken stop)
        {
            long total = Math.Max(1, Changed.Sum(f => f.Size)), done = 0;
            var open = new Dictionary<string, FileStream>();
            var buffer = new byte[BlockCutter.Largest];
            try
            {
                foreach (var f in Changed)
                {
                    string to = Path.Combine(into, f.Path);
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    using var sha = SHA256.Create();
                    using (var w = File.Create(to))
                    {
                        foreach (var b in f.Blocks)
                        {
                            stop.ThrowIfCancellationRequested();
                            FileStream source;
                            if (_have.TryGetValue(b.Key, out var mine))
                            {
                                if (!open.TryGetValue(mine.file, out source)) open[mine.file] = source = File.OpenRead(mine.file);
                                source.Position = mine.at;
                            }
                            else if (_got.TryGetValue(b.Key, out long at)) { source = _store; source.Position = at; }
                            else return false;
                            for (int n = 0, k; n < b.Length; n += k) if ((k = source.Read(buffer, n, b.Length - n)) <= 0) return false;
                            sha.TransformBlock(buffer, 0, b.Length, null, 0);
                            w.Write(buffer, 0, b.Length);
                            progress((done += b.Length) / (float)total);
                        }
                    }
                    sha.TransformFinalBlock(buffer, 0, 0);
                    if (!Same(sha.Hash, f.Sha256)) return false;
                }
                return true;
            }
            finally { foreach (var s in open.Values) s.Dispose(); }
        }

        public void Dispose()
        {
            _store?.Dispose();
            _store = null;
            try { if (File.Exists(_pieces)) File.Delete(_pieces); }
            catch (IOException) { }
        }
    }
}
