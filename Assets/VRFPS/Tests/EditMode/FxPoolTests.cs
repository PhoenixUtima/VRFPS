using System.Collections.Generic;
using NUnit.Framework;
using VRFPS.Fx;

namespace VRFPS.Tests
{
    /// <summary>Pool d'effets : réutilisation, plafond, recyclage du plus ancien, objets détruits.</summary>
    public class FxPoolTests
    {
        class Item { public int Id; public bool Dead; }

        static FxPool<Item> Pool(int capacity, List<Item> created)
        {
            return new FxPool<Item>(capacity, () =>
            {
                var it = new Item { Id = created.Count };
                created.Add(it);
                return it;
            }, it => !it.Dead);
        }

        [Test]
        public void Get_CreatesUntilCapacity_ThenRecyclesOldest()
        {
            var created = new List<Item>();
            var pool = Pool(3, created);
            var a = pool.Get(); var b = pool.Get(); var c = pool.Get();
            Assert.AreEqual(3, created.Count);
            Assert.IsFalse(pool.LastWasRecycled);
            var d = pool.Get();
            Assert.AreEqual(3, created.Count, "plafonné : aucune création au-delà");
            Assert.AreSame(a, d, "le plus ancien est recyclé");
            Assert.IsTrue(pool.LastWasRecycled);
            Assert.AreSame(b, pool.Get(), "puis le suivant");
            Assert.AreEqual(3, pool.ActiveCount);
        }

        [Test]
        public void BusyItems_AreNeverRecycled_AndNothingIsReturnedWhenAllAreBusy()
        {
            var created = new List<Item>();
            var busy = new HashSet<Item>();
            var pool = new FxPool<Item>(3, () => { var it = new Item { Id = created.Count }; created.Add(it); return it; },
                null, it => busy.Contains(it));
            var a = pool.Get(); var b = pool.Get(); var c = pool.Get();
            busy.Add(a);
            Assert.AreSame(b, pool.Get(), "le plus ancien non occupé est recyclé");
            busy.Add(b); busy.Add(c);
            Assert.IsNull(pool.Get(), "tout est occupé : rien à recycler");
            Assert.IsFalse(pool.LastWasRecycled);
            Assert.AreEqual(3, pool.ActiveCount);
        }

        [Test]
        public void Release_ReusesFreeItem_BeforeCreating()
        {
            var created = new List<Item>();
            var pool = Pool(4, created);
            var a = pool.Get(); var b = pool.Get();
            pool.Release(a);
            Assert.AreEqual(1, pool.ActiveCount);
            Assert.AreSame(a, pool.Get(), "l'objet libéré est réutilisé");
            Assert.AreEqual(2, created.Count);
            Assert.IsFalse(pool.LastWasRecycled);
        }

        [Test]
        public void ActiveCount_NeverExceedsCapacity()
        {
            var created = new List<Item>();
            var pool = Pool(40, created);
            for (int i = 0; i < 500; i++) pool.Get();
            Assert.AreEqual(40, pool.ActiveCount);
            Assert.AreEqual(40, created.Count);
            Assert.AreEqual(40, pool.Count);
        }

        [Test]
        public void DeadItems_AreDropped_AndReplaced()
        {
            var created = new List<Item>();
            var pool = Pool(2, created);
            var a = pool.Get(); var b = pool.Get();
            a.Dead = true; // détruit par quelqu'un d'autre (ex. parent détruit)
            var c = pool.Get();
            Assert.AreNotSame(a, c);
            Assert.AreNotSame(b, c, "b est encore actif et plus récent qu'une place libre");
            Assert.AreEqual(3, created.Count);
            Assert.AreEqual(2, pool.Count);
            Assert.AreEqual(2, pool.ActiveCount);
        }

        [Test]
        public void ReleaseAll_FreesEverything_AndIteratesActives()
        {
            var created = new List<Item>();
            var pool = Pool(5, created);
            for (int i = 0; i < 3; i++) pool.Get();
            int actives = 0;
            for (int i = 0; i < pool.Count; i++) if (pool.IsActive(i)) actives++;
            Assert.AreEqual(3, actives);
            pool.ReleaseAll();
            Assert.AreEqual(0, pool.ActiveCount);
            pool.Get();
            Assert.AreEqual(3, created.Count, "aucune création tant qu'il reste des objets libres");
        }

        [Test]
        public void Release_UnknownOrTwice_IsHarmless()
        {
            var created = new List<Item>();
            var pool = Pool(2, created);
            var a = pool.Get();
            pool.Release(a);
            pool.Release(a);
            pool.Release(new Item());
            Assert.AreEqual(0, pool.ActiveCount);
        }
    }
}
