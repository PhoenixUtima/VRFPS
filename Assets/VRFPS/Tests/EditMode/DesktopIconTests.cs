using System.IO;
using NUnit.Framework;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Session;

namespace VRFPS.Tests
{
    public class DesktopIconTests
    {
        [Test]
        public void AskedOnce_NeverDuringTrials_NorIfThere()
        {
            Assert.IsTrue(IconRules.Ask(false, false, false));
            Assert.IsFalse(IconRules.Ask(true, false, false));
            Assert.IsFalse(IconRules.Ask(false, true, false));
            Assert.IsFalse(IconRules.Ask(false, false, true));
            Assert.IsTrue(IconRules.Trial(new[] { "VRFPS.exe", "-clavier", "-menu", "-logfile", "x" }));
            Assert.IsFalse(IconRules.Trial(new[] { "VRFPS.exe", "-clavier", "-menu" }));
        }

        [Test]
        public void Repairs_OnlyItsOwn_WhenTheGameMoved()
        {
            Assert.IsTrue(IconRules.Repair(true, @"C:\avant\VRFPS.exe", @"C:\ici\VRFPS.exe", _ => false));
            Assert.IsFalse(IconRules.Repair(false, @"C:\avant\VRFPS.exe", @"C:\ici\VRFPS.exe", _ => false), "pas faite par le jeu");
            Assert.IsFalse(IconRules.Repair(true, @"C:\avant\VRFPS.exe", @"C:\ici\VRFPS.exe", _ => true), "un autre exemplaire du jeu, toujours là");
            Assert.IsFalse(IconRules.Repair(true, @"c:/ICI/VRFPS.exe", @"C:\ici\VRFPS.exe", _ => false), "déjà la bonne");
        }

        /// <summary>Écrit un vrai raccourci dans un dossier d'essai, accents compris, et le relit.</summary>
        [Test]
        public void Windows_WritesAndReadsTheShortcut()
        {
            if (Application.platform != RuntimePlatform.WindowsEditor) Assert.Ignore("Windows seulement");
            string folder = Path.Combine(Application.temporaryCachePath, "icône d'essai");
            Directory.CreateDirectory(folder);
            string game = Path.Combine(folder, "Jeu été.exe"), link = Path.Combine(folder, "VRFPS.lnk");
            File.WriteAllText(game, "");
            try
            {
                DesktopIcon.Write(link, game);
                Assert.IsTrue(IconRules.Same(DesktopIcon.TargetOf(link), game), DesktopIcon.TargetOf(link));
                File.WriteAllText(link, "pas un raccourci");
                Assert.AreEqual("", DesktopIcon.TargetOf(link));
            }
            finally { Directory.Delete(folder, true); }
        }

        [Test]
        public void NothingInTheEditor()
        {
            Assert.IsFalse(DesktopIcon.Possible);
            Assert.IsFalse(DesktopIcon.Look(out bool ask));
            Assert.IsFalse(ask);
            Assert.IsFalse(DesktopIcon.Make());
        }
    }
}
