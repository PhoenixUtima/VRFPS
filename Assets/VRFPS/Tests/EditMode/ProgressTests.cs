using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Shop;

namespace VRFPS.Tests
{
    public class ProgressTests
    {
        static Progress Rich()
        {
            var p = new Progress();
            for (int i = 0; i < 5; i++) p.Earn(400);
            Assert.IsTrue(p.Buy("teintes-vives", 250));
            Assert.IsTrue(p.Buy("motif-tigre", 300));
            Assert.IsTrue(p.Choose("depart-soigneur"));
            p.SetPaint("Rifle", new PaintJob(0).With(PaintZone.Stock, 7, 3).With(PaintZone.Body, 18, 0));
            return p;
        }

        [Test]
        public void Weapons_WearWithMatches_AndPaintStaysClean()
        {
            var p = Rich();
            Assert.AreEqual(0, p.Look("Rifle").Wear, "neuve");
            int was = 0;
            for (int i = 1; i <= 60; i++) { p.Serve("Rifle"); int now = p.Look("Rifle").Wear; Assert.GreaterOrEqual(now, was); was = now; }
            Assert.AreEqual(15, was);
            Assert.AreEqual(0, p.Look("Pistol").Wear, "les autres restent neuves");
            Assert.IsTrue(new PaintJob(0).Worn(9).Bare, "usée mais pas peinte");
            Assert.AreEqual(9, ShopRules.Clean(new PaintJob(0).Worn(9).With(GripShape.Own, true)).Wear);
            var raw = p.Paint("Rifle").Raw;
            p.SetPaint("Rifle", p.Look("Rifle")); // repeindre depuis ce qu'on voit n'écrit pas l'usure
            var read = Progress.Read(p.Write());
            Assert.AreEqual(raw, read.Paint("Rifle").Raw);
            Assert.AreEqual(60, read.Served("Rifle"));
        }

        [Test]
        public void Written_ThenRead_IsTheSame()
        {
            var p = Progress.Read(Rich().Write());
            Assert.AreEqual((1450, 2000, 5, "depart-soigneur"), (p.Points, p.Earned, p.Matches, p.Kit));
            CollectionAssert.AreEquivalent(new[] { "teintes-vives", "motif-tigre" }, p.Owned);
            var job = p.Paint("Rifle");
            Assert.AreEqual((7, 3, 18, 0), (job.Color(PaintZone.Stock), job.Pattern(PaintZone.Stock), job.Color(PaintZone.Body), job.Color(PaintZone.Guard)));
            Assert.AreEqual(Rich().Write(), p.Write());
            Assert.AreEqual(Rich().Write(), Progress.Read(Rich().Write().Replace("\n", "\r\n")).Write(), "fins de ligne de Windows");
        }

        [Test]
        public void NewerFile_KeepsWhatThisVersionIgnores()
        {
            // Une ligne d'une version future, avec une somme juste : lue comme inconnue, puis réécrite.
            var known = Rich();
            var text = known.Write();
            var body = text.Substring(0, text.LastIndexOf("fin=")) + "medaille=or:3\n";
            uint h = 2166136261;
            foreach (char c in body) unchecked { h = (h ^ c) * 16777619; }
            var p = Progress.Read(body + "fin=" + h + "\n");
            Assert.IsNotNull(p);
            Assert.IsTrue(p.Buy("teintes-terre", 100));
            StringAssert.Contains("medaille=or:3\n", p.Write());
            Assert.IsNotNull(Progress.Read(p.Write()));
        }

        [Test]
        public void DamagedFile_IsRefused()
        {
            var text = Rich().Write();
            Assert.IsNull(Progress.Read(null));
            Assert.IsNull(Progress.Read(""));
            Assert.IsNull(Progress.Read(text.Substring(0, text.Length / 2)), "coupé");
            Assert.IsNull(Progress.Read(text.Replace("points=1450", "points=1458")), "abîmé");
        }

        [Test]
        public void Buying_NeedsPoints_OnlyOnce()
        {
            var p = new Progress();
            Assert.IsFalse(p.Buy("motif-tigre", 300));
            p.Earn(310);
            Assert.IsFalse(p.Choose("motif-tigre"), "pas un équipement");
            Assert.IsTrue(p.Choose("depart-soigneur"), "gratuit pour tous");
            Assert.IsTrue(p.Buy("motif-tigre", 300));
            Assert.IsFalse(p.Buy("motif-tigre", 0));
            Assert.AreEqual((10, 310), (p.Points, p.Earned));
        }

        [Test]
        public void Earned_PaysLosersToo_NotQuitters_AndIsCapped()
        {
            Assert.AreEqual(0, ShopRules.Earned(9, 0, true, 20f), "partie quittée tout de suite");
            Assert.AreEqual(3 * ShopRules.PerKill + 4 * ShopRules.PerMinute, ShopRules.Earned(3, 0, false, 250f));
            Assert.AreEqual(ShopRules.ForWinning, ShopRules.Earned(3, 0, true, 250f) - ShopRules.Earned(3, 0, false, 250f));
            Assert.AreEqual(ShopRules.MostPerMatch, ShopRules.Earned(500, 50, true, 9000f));
        }

        [Test]
        public void WhatHelpsInCombat_IsFree_AndRefundedOnce()
        {
            // Progression d'avant la 0.6.2 : une arme et un équipement payés.
            var p = new Progress();
            p.Earn(1000);
            Assert.IsTrue(p.Buy("arme-carabine", 700));
            Assert.IsTrue(p.Buy("depart-soigneur", 250));
            p = Progress.Read(p.Write());
            Assert.AreEqual((1000, 1000), (p.Points, p.Earned), "tout est rendu");
            Assert.AreEqual(0, p.Owned.Count);
            Assert.AreEqual(1000, Progress.Read(p.Write()).Points, "une seule fois");
        }

        [Test]
        public void Shop_HasStableUniqueNames_AndFairPrices()
        {
            Assert.AreEqual(ShopRules.All.Length, ShopRules.All.Select(g => g.Id).Distinct().Count());
            foreach (var g in ShopRules.All)
            {
                if (g.Kind == GoodsKind.Kit) Assert.AreEqual(0, g.Price, "rien qui aide en combat ne se paie");
                else Assert.That(g.Price, Is.InRange(50, 1500), g.Id);
                Assert.AreNotEqual(GoodsKind.Weapon, g.Kind, "les armes sont à tout le monde");
                Assert.IsNotEmpty(g.About);
                Assert.IsFalse(g.Id.Contains("=") || g.Id.Contains("\n") || g.Id.Contains(" "), g.Id);
                if (g.Kind == GoodsKind.Kit) Assert.AreNotEqual(default(StartKit), ShopRules.KitOf(g.Id), g.Id);
            }
            // Une bonne partie paie une petite chose, jamais tout le magasin.
            Assert.AreEqual(0, ShopRules.Earned(10, 0, true, 20f), "partie quittée");
            Assert.That(ShopRules.Earned(8, 0, true, 400f), Is.InRange(100, 180));
            Assert.That(ShopRules.Earned(2, 0, false, 400f), Is.InRange(30, 60), "perdre rapporte aussi");
            Assert.AreEqual(ShopRules.MostPerMatch, ShopRules.Earned(200, 10, true, 4000f));
        }

        /// <summary>200 points la teinte ; le lot, 25 % de moins, ne fait payer que celles qui manquent.</summary>
        [Test]
        public void Colors_SellAlone_AndThePackSkipsOwnedOnes()
        {
            Goods earth = ShopRules.Find("teintes-terre"), bright = ShopRules.Find("teintes-vives"), metal = ShopRules.Find("teintes-metal");
            var p = new Progress();
            p.Earn(5000);
            Assert.AreEqual((600, 900, 600), (ShopRules.PriceOf(p, earth), ShopRules.PriceOf(p, bright), ShopRules.PriceOf(p, metal)));
            for (int c = 0; c < ShopRules.ColorCount; c++)
            {
                var one = ShopRules.Single(c);
                Assert.AreEqual(ShopRules.PackOf(c) != 0, one != null, ShopRules.ColorName(c));
                if (one == null) continue;
                Assert.AreEqual(ShopRules.ColorName(c), one.Name);
                Assert.AreEqual(200, ShopRules.PriceOf(p, one));
            }
            Assert.IsTrue(p.Buy("teinte-sable", 200));
            Assert.IsTrue(ShopRules.HasColor(p, 5));
            Assert.IsFalse(ShopRules.HasColor(p, 6));
            Assert.AreEqual(450, ShopRules.PriceOf(p, earth), "trois teintes manquent");
            foreach (var id in new[] { "teinte-brun", "teinte-rouille", "teinte-ocre" }) p.Buy(id, 200);
            Assert.IsTrue(ShopRules.Has(p, earth), "toutes à lui : plus de lot à vendre");
            Assert.IsFalse(ShopRules.Has(p, bright));
            // Un lot acheté dans une ancienne version garde toutes ses teintes, et elles ne se revendent pas.
            var old = Progress.Read(p.Write());
            old.Buy("teintes-metal", 500);
            Assert.IsTrue(ShopRules.HasColor(old, 18));
            Assert.AreEqual(0, ShopRules.PriceOf(old, ShopRules.Single(18)));
        }

        /// <summary>Une progression d'avant la zone « Poignée » : rien ne change sur l'arme, et la suite garde les deux.</summary>
        [Test]
        public void OldPaints_KeepTheirGrip_AndTheNewOneIsSaved()
        {
            var p = new Progress();
            p.SetPaint("Rifle", new PaintJob().With(PaintZone.Body, 8, 3).With(PaintZone.Magazine, 18, 1));
            var lines = p.Write().Replace("poignee=Rifle:0\n", "");
            lines = lines.Substring(0, lines.LastIndexOf("fin=", StringComparison.Ordinal));
            uint sum = 2166136261;
            foreach (char c in lines) unchecked { sum = (sum ^ c) * 16777619; }
            var old = Progress.Read(lines + "fin=" + sum + "\n");
            var job = old.Paint("Rifle");
            Assert.AreEqual((8, 3, 18, 1), (job.Color(PaintZone.Grip), job.Pattern(PaintZone.Grip), job.Color(PaintZone.Magazine), job.Pattern(PaintZone.Magazine)));
            old.SetPaint("Rifle", job.With(PaintZone.Grip, 0, 0));
            old.SetPaint("Pistol", new PaintJob().With(PaintZone.Grip, 5, 2));
            var again = Progress.Read(old.Write());
            Assert.AreEqual((0, 8), (again.Paint("Rifle").Color(PaintZone.Grip), again.Paint("Rifle").Color(PaintZone.Body)), "remise d'origine, elle le reste");
            Assert.AreEqual((5, 2, 0), (again.Paint("Pistol").Color(PaintZone.Grip), again.Paint("Pistol").Pattern(PaintZone.Grip), again.Paint("Pistol").Color(PaintZone.Body)));
        }

        [Test]
        public void Paints_FitInTheirBits_UnknownOnesTurnPlain()
        {
            Assert.LessOrEqual(ShopRules.ColorCount, 32);
            Assert.LessOrEqual(ShopRules.PatternCount, 8);
            var none = new Progress();
            Assert.IsTrue(ShopRules.HasColor(none, 1));
            Assert.IsFalse(ShopRules.HasColor(none, ShopRules.ColorCount - 1));
            Assert.IsFalse(ShopRules.HasPattern(none, 1));
            Assert.IsTrue(ShopRules.HasPattern(Rich(), 3));
            var odd = ShopRules.Clean(new PaintJob(0).With(PaintZone.Guard, 31, 7).With(PaintZone.Body, 2, 1));
            Assert.AreEqual((0, 2, 1), (odd.Color(PaintZone.Guard), odd.Color(PaintZone.Body), odd.Pattern(PaintZone.Body)));
        }

        [Test]
        public void File_SurvivesDamage_WithItsSpare()
        {
            var was = ProgressFile.Folder;
            var folder = Path.Combine(Path.GetTempPath(), "vrfps-essai-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                ProgressFile.Folder = folder;
                Assert.IsTrue(ProgressFile.Do(p => { p.Earn(300); return true; }));
                Assert.IsTrue(ProgressFile.Do(p => p.Buy("motif-taches", 200)));
                ProgressFile.Folder = folder; // comme un nouveau lancement
                Assert.AreEqual(100, ProgressFile.Now.Points);
                File.WriteAllText(ProgressFile.FilePath, "VRFPS progr"); // panne de courant
                ProgressFile.Folder = folder;
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("secours"));
                Assert.AreEqual(300, ProgressFile.Now.Points, "copie de secours");
                Assert.IsTrue(File.Exists(ProgressFile.FilePath + ".illisible"));
                ProgressFile.Save();
                ProgressFile.Folder = folder;
                Assert.AreEqual(300, ProgressFile.Now.Points);
            }
            finally
            {
                ProgressFile.Folder = was;
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
