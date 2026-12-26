using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using NUnit.Framework;
using VRFPS.Core;
using VRFPS.EditorTools;

namespace VRFPS.Tests
{
    /// <summary>Mise à jour légère : même découpage que l'outil de publication, morceaux manquants seulement, fichiers refaits à l'octet près.</summary>
    public class UpdateBlocksTests
    {
        string _dir;

        [SetUp] public void Make() => Directory.CreateDirectory(_dir = Path.Combine(Path.GetTempPath(), "vrfps-essai-" + Guid.NewGuid().ToString("N")));
        [TearDown] public void Clean() => Directory.Delete(_dir, true);

        static byte[] Noise(int size, uint seed)
        {
            var b = new byte[size];
            for (int i = 0; i < size; i++) { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; b[i] = (byte)(seed >> 11); }
            return b;
        }

        static List<int> Cuts(byte[] b)
        {
            var l = new List<int> { 0 };
            BlockCutter.Read(new MemoryStream(b), (at, _, from, n) => { Assert.AreEqual(l.Last(), at); l.Add((int)at + n); });
            return l;
        }

        /// <summary>Bornes calculées par tools/blocs_maj.py sur les mêmes octets.</summary>
        [Test]
        public void SameCuts_AsThePublishingTool()
        {
            var cuts = Cuts(Noise(6000000, 12345));
            Assert.AreEqual(152, cuts.Count);
            Assert.AreEqual("d1f95de4b6ce9319", string.Concat(SHA256.Create().ComputeHash(Encoding.ASCII.GetBytes(string.Join(",", cuts))).Take(8).Select(x => x.ToString("x2"))));
        }

        [Test]
        public void AByteAdded_ChangesOneBlockOrTwo()
        {
            var a = Noise(3000000, 7);
            var b = a.Take(1000000).Append((byte)9).Concat(a.Skip(1000000)).ToArray();
            string Key(byte[] x, int from, int to) => Convert.ToBase64String(SHA256.Create().ComputeHash(x, from, to - from));
            var ca = Cuts(a);
            var cb = Cuts(b);
            var had = new HashSet<string>(ca.Skip(1).Select((to, i) => Key(a, ca[i], to)));
            Assert.LessOrEqual(cb.Skip(1).Select((to, i) => Key(b, cb[i], to)).Count(k => !had.Contains(k)), 2);
        }

        /// <summary>Archive et sommaire comme l'outil les fait : chaque bloc compressé seul.</summary>
        static (byte[] archive, byte[] list) Publish(params (string name, byte[] data)[] files)
        {
            var archive = new MemoryStream();
            var list = new MemoryStream();
            var sha = SHA256.Create();
            using (var w = new BinaryWriter(new GZipStream(list, CompressionMode.Compress, true)))
            {
                w.Write(0x314D4256u);
                w.Write(files.Length);
                foreach (var (name, data) in files)
                {
                    var n = Encoding.UTF8.GetBytes(name);
                    w.Write((ushort)n.Length); w.Write(n); w.Write((long)data.Length); w.Write(sha.ComputeHash(data)); w.Write(true);
                    var cuts = Cuts(data);
                    w.Write(cuts.Count - 1);
                    for (int i = 1; i < cuts.Count; i++)
                    {
                        int from = cuts[i - 1], size = cuts[i] - from;
                        long at = archive.Position;
                        using (var z = new DeflateStream(archive, CompressionLevel.Optimal, true)) z.Write(data, from, size);
                        w.Write(sha.ComputeHash(data, from, size), 0, 16); w.Write(size); w.Write(at); w.Write((int)(archive.Position - at));
                    }
                }
            }
            return (archive.ToArray(), list.ToArray());
        }

        [Test]
        public void OnlyWhatChanged_IsAsked_AndFilesAreRebuilt()
        {
            var same = Noise(900000, 1);
            var old = Noise(3000000, 2);
            var fresh = old.Take(1500000).Concat(Noise(500, 3)).Concat(old.Skip(1500000)).ToArray();
            var added = Noise(20000, 4);
            Directory.CreateDirectory(Path.Combine(_dir, "jeu/Data"));
            File.WriteAllBytes(Path.Combine(_dir, "jeu/same"), same);
            File.WriteAllBytes(Path.Combine(_dir, "jeu/Data/gros"), old);
            var (archive, list) = Publish(("same", same), ("Data/gros", fresh), ("Data/nouveau", added), ("Data/vide", new byte[0]));

            using var p = new UpdatePatch(UpdateManifest.Read(new MemoryStream(list)), n => Path.Combine(_dir, "jeu", n), Path.Combine(_dir, "morceaux"));
            p.Compare(_ => { }, CancellationToken.None);
            CollectionAssert.AreEquivalent(new[] { "Data/gros", "Data/nouveau", "Data/vide" }, p.Changed.Select(f => f.Path));
            Assert.Less(p.ToFetch, 320000, "bien moins que " + archive.Length);
            foreach (var r in p.Ranges)
            {
                var data = archive.Skip((int)r.From).Take((int)r.Length).ToArray();
                var bad = (byte[])data.Clone();
                bad[bad.Length / 2] ^= 0x55;
                Assert.IsFalse(p.Give(r, bad), "abîmé");
                Assert.IsFalse(p.Give(r, data.Take(data.Length - 1).ToArray()), "coupé");
                Assert.IsTrue(p.Give(r, data));
            }
            Assert.IsTrue(p.Build(Path.Combine(_dir, "neuf"), _ => { }, CancellationToken.None));
            CollectionAssert.AreEqual(fresh, File.ReadAllBytes(Path.Combine(_dir, "neuf/Data/gros")));
            CollectionAssert.AreEqual(added, File.ReadAllBytes(Path.Combine(_dir, "neuf/Data/nouveau")));
            Assert.AreEqual(0, new FileInfo(Path.Combine(_dir, "neuf/Data/vide")).Length);
            Assert.IsFalse(File.Exists(Path.Combine(_dir, "neuf/same")), "inutile");
        }

        [Test]
        public void MissingPiece_IsNoticed()
        {
            var (_, list) = Publish(("a", Noise(50000, 5)));
            using var p = new UpdatePatch(UpdateManifest.Read(new MemoryStream(list)), n => Path.Combine(_dir, n), Path.Combine(_dir, "morceaux"));
            p.Compare(_ => { }, CancellationToken.None);
            Assert.IsFalse(p.Build(Path.Combine(_dir, "neuf"), _ => { }, CancellationToken.None));
        }

        [TestCase("Data/a.bin", true)]
        [TestCase("../a", false)]
        [TestCase("a/../../b", false)]
        [TestCase("C:/a", false)]
        [TestCase("/a", false)]
        [TestCase("a\\b", false)]
        [TestCase("", false)]
        public void Paths_StayInTheGame(string path, bool ok)
        {
            Assert.AreEqual(ok, UpdateManifest.Safe(path));
            if (!ok) Assert.Throws<InvalidDataException>(() => UpdateManifest.Read(new MemoryStream(Publish((path, new byte[1])).list)));
        }

        [Test]
        public void Ranges_JoinNeighbours_NotFarOnes()
        {
            UpdateBlock B(long at, int packed) => new UpdateBlock { At = at, Packed = packed, Length = packed };
            var r = UpdateManifest.Ranges(new[] { B(5000000, 10), B(0, 100), B(100, 100), B(1000, 50) });
            Assert.AreEqual(2, r.Count);
            Assert.AreEqual((0L, 1050L), (r[0].From, r[0].To));
            Assert.AreEqual((5000000L, 5000010L), (r[1].From, r[1].To));
        }

        [Test]
        public void Lz4_ComesBackTheSame()
        {
            var words = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Range(0, 9000).Select(i => "mot" + i % 97 + (i % 13 == 0 ? "\n" : " "))));
            foreach (var data in new[] { words, new byte[100000], words.Concat(Noise(3000, 9)).Concat(words).ToArray(), Encoding.ASCII.GetBytes("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa") })
            {
                var small = Lz4.Encode(data, 0, data.Length);
                Assert.Less(small.Length, data.Length * 0.7f);
                var back = new byte[data.Length];
                Lz4.Decode(small, 0, small.Length, back, 0, back.Length);
                CollectionAssert.AreEqual(data, back);
            }
            Assert.IsNull(Lz4.Encode(Noise(5000, 3), 0, 5000), "rien à gagner");
        }

        [Test]
        public void Release_KnowsItsBlocks_OnlyFromTheSamePlace()
        {
            const string from = "https://github.com/a/b/releases/download/";
            string sha = new string('a', 64);
            string Asset(string n, string at) => "{\"name\":\"" + n + "\",\"size\":12,\"digest\":\"sha256:" + sha + "\",\"browser_download_url\":\"" + at + n + "\"}";
            string Json(string at) => "{\"tag_name\":\"v1.0.0\",\"html_url\":\"p\",\"assets\":[" + Asset("J-Windows.zip.blocs", at) + "," + Asset("J-Windows.zip", from) + "," + Asset("J.apk", from) + "]}";
            Assert.AreEqual(from + "J-Windows.zip.blocs", UpdateRules.Read(Json(from), false, from).Blocks);
            Assert.AreEqual(from + "J-Windows.zip", UpdateRules.Read(Json(from), false, from).File);
            Assert.IsNull(UpdateRules.Read(Json("https://ailleurs/"), false, from).Blocks);
            Assert.IsNull(UpdateRules.Read(Json(from), true, from).Blocks, "l'appli n'a pas le sien");
        }
    }
}
