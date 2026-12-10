using System.Collections.Generic;
using NUnit.Framework;
using VRFPS.Core;
using VRFPS.Player;

namespace VRFPS.Tests
{
    /// <summary>
    /// Bug mineur R4 (corrigé le 2026-12-10) : en créatif, un chargeur pris au plastron (numéro provisoire) et rangé
    /// dans le sac avant la réponse de l'hôte s'affichait en double (provisoire + vrai numéro) pendant 1,5 s.
    /// </summary>
    public class BagPendingMagTests
    {
        static readonly ItemId Provisional = new ItemId(uint.MaxValue); // main droite, en créatif
        static readonly ItemId Real = new ItemId(70);

        static Dictionary<ItemId, PlayerBag.PendingMag> StoreProvisional() => new Dictionary<ItemId, PlayerBag.PendingMag>
        {
            [Provisional] = new PlayerBag.PendingMag { Store = true, Type = AmmoType.Rifle556, Since = 0f },
        };

        [Test]
        public void ProvisionalStore_ShownUntilHostAnswers()
        {
            var pending = StoreProvisional();
            var shown = PlayerBag.ShownMags(new List<(ItemId, AmmoType)>(), pending, new HashSet<ItemId>(), 0.1f);
            Assert.AreEqual(1, shown.Count, "rangé tout de suite (prédit)");
            Assert.AreEqual(Provisional, shown[0].Item1);
        }

        [Test]
        public void ProvisionalStore_RealNumberArrives_ShownOnce()
        {
            var pending = StoreProvisional();
            var inBag = new List<(ItemId, AmmoType)> { (Real, AmmoType.Rifle556) };
            var shown = PlayerBag.ShownMags(inBag, pending, new HashSet<ItemId>(), 0.2f);
            Assert.AreEqual(1, shown.Count, "un seul chargeur : le vrai numéro remplace le provisoire");
            Assert.AreEqual(Real, shown[0].Item1);
            Assert.IsEmpty(pending, "plus rien en route");
        }

        [Test]
        public void ProvisionalStore_KnownMagOfSameType_NotTakenForIt()
        {
            var pending = StoreProvisional();
            var old = new ItemId(12);
            var inBag = new List<(ItemId, AmmoType)> { (old, AmmoType.Rifle556) };
            var shown = PlayerBag.ShownMags(inBag, pending, new HashSet<ItemId> { old }, 0.2f);
            Assert.AreEqual(2, shown.Count, "l'ancien chargeur + le rangement encore en route");
        }

        [Test]
        public void ProvisionalStore_OtherTypeArrives_NotMatched()
        {
            var pending = StoreProvisional();
            var inBag = new List<(ItemId, AmmoType)> { (Real, AmmoType.Pistol9) };
            var shown = PlayerBag.ShownMags(inBag, pending, new HashSet<ItemId>(), 0.2f);
            Assert.AreEqual(2, shown.Count);
        }
    }
}
