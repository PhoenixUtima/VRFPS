using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Urban;

namespace VRFPS.Tests
{
    /// <summary>Un enregistrement chiffré ne s'ouvre qu'avec le code de sa cassette.</summary>
    public class TapeCodeTests
    {
        static byte[] Key(byte seed) => Enumerable.Range(0, TapeCode.KeyBytes).Select(i => (byte)(seed * 31 + i * 7)).ToArray();

        [Test]
        public void Seal_OpensOnlyWithItsOwnCode()
        {
            var plain = Encoding.ASCII.GetBytes("OggS" + new string('x', 5000));
            var shut = TapeCode.Seal(plain, Key(1), 12, false);
            Assert.IsFalse(Encoding.ASCII.GetString(shut).Contains("OggS") || Encoding.ASCII.GetString(shut).Contains("xxxx"), "rien de lisible");
            CollectionAssert.AreEqual(plain, TapeCode.Open(shut, Key(1), 12, false));
            Assert.IsNull(TapeCode.Open(shut, Key(2), 12, false), "autre code");
            Assert.IsNull(TapeCode.Open(shut, Key(1), 13, false), "autre cassette");
            Assert.IsNull(TapeCode.Open(shut, Key(1), 12, true), "autre usure");
            Assert.IsNull(TapeCode.Open(shut, null, 12, false), "sans code");
            shut[40] ^= 1;
            Assert.IsNull(TapeCode.Open(shut, Key(1), 12, false), "abîmé");
            Assert.IsNull(TapeCode.Open(new byte[10], Key(1), 12, false));
            CollectionAssert.AreNotEqual(TapeCode.Seal(plain, Key(1), 12, false), TapeCode.Seal(plain, Key(1), 12, false), "jamais deux fois pareil");
        }

        [Test]
        public void EveryCassette_HasItsOwnCode_WhenTheyAreHere()
        {
            var codes = Resources.Load<TextAsset>(CassetteHunt.CodesPath);
            if (!codes) Assert.Ignore("codes absents : copie publique du projet");
            var all = CassetteHunt.All.Select(c => string.Concat(TapeCode.Of(codes.bytes, c.Number).Select(b => b.ToString("x2")))).ToList();
            Assert.AreEqual(all.Count, all.Distinct().Count());
            Assert.IsNull(TapeCode.Of(codes.bytes, 0));
            Assert.IsNull(TapeCode.Of(null, 1));
        }
    }
}
