using System.Linq;
using NUnit.Framework;
using UnityEngine.InputSystem;
using VRFPS.Core;
using VRFPS.Desktop;

namespace VRFPS.Tests
{
    public class KeyMapTests
    {
        static KeyChoices Fresh() => new KeyChoices(KeyMap.Defaults);

        [Test]
        public void EveryCommand_HasAName_AndItsOwnKey()
        {
            Assert.AreEqual(KeyChoices.Count, System.Enum.GetValues(typeof(GameKey)).Length);
            Assert.AreEqual(KeyChoices.Count, KeyChoices.Names.Length);
            Assert.AreEqual(KeyChoices.Count, KeyMap.Defaults.Distinct().Count());
        }

        [Test]
        public void TakenKey_IsShared_AndKeptWhenReadBack()
        {
            var k = Fresh();
            k.Set(GameKey.Reload, (int)Key.E);
            Assert.AreEqual((int)Key.E, k[GameKey.Reload]);
            Assert.AreEqual((int)Key.E, k[GameKey.Interact], "l'autre garde la sienne");
            Assert.IsTrue(k.Shared(GameKey.Reload, GameKey.Interact));
            Assert.AreEqual(k.ToString(), KeyChoices.Parse(k.ToString(), KeyMap.Defaults).ToString(), "gardé d'un lancement à l'autre");
        }

        /// <summary>Jaune seulement là où le jeu sait choisir ; dans le doute, rouge, avec une raison.</summary>
        [Test]
        public void SharedKeys_AreRed_UnlessTheGameCanChoose()
        {
            Assert.AreEqual(KeyClash.Bad, KeySharing.Between(GameKey.Left, GameKey.Right, true));
            Assert.AreEqual(KeyClash.Fine, KeySharing.Between(GameKey.Plate, GameKey.Bandage, true));
            Assert.AreEqual(KeyClash.Bad, KeySharing.Between(GameKey.Talk, GameKey.Mark, true));
            Assert.AreEqual(KeyClash.Fine, KeySharing.Between(GameKey.Talk, GameKey.Mark, false));
            int fine = 0;
            for (int a = 0; a < KeyChoices.Count; a++)
                for (int b = 0; b < KeyChoices.Count; b++)
                {
                    var c = KeySharing.Between((GameKey)a, (GameKey)b, true);
                    Assert.AreEqual(c, KeySharing.Between((GameKey)b, (GameKey)a, true));
                    if (a < b && c == KeyClash.Fine) fine++;
                    Assert.AreEqual(KeySharing.Why((GameKey)a, (GameKey)b), KeySharing.Why((GameKey)b, (GameKey)a));
                }
            Assert.AreEqual(4, fine);
            var k = Fresh();
            Assert.AreEqual(KeyClash.None, KeySharing.Of(GameKey.Reload, i => k[(GameKey)i], true).clash);
            k.Set(GameKey.BoltCatch, k[GameKey.Reload]);
            Assert.AreEqual((KeyClash.Fine, GameKey.BoltCatch), KeySharing.Of(GameKey.Reload, i => k[(GameKey)i], true));
            k.Set(GameKey.Cycle, k[GameKey.Reload]);
            Assert.AreEqual((KeyClash.Bad, GameKey.Cycle), KeySharing.Of(GameKey.Reload, i => k[(GameKey)i], true), "à trois : le pire l'emporte");
        }

        [Test]
        public void Saved_ThenReadBack()
        {
            var k = Fresh();
            k.Set(GameKey.Crouch, (int)Key.LeftCtrl);
            k.Set(GameKey.Aim, KeyMap.MouseBase + 4);
            Assert.AreEqual(k.ToString(), KeyChoices.Parse(k.ToString(), KeyMap.Defaults).ToString());
        }

        [Test]
        public void Unreadable_GivesTheOriginalKeys([Values("", "abc", "1,x,1", "-4")] string text) =>
            Assert.AreEqual(Fresh().ToString(), KeyChoices.Parse(text, KeyMap.Defaults).ToString());

        [Test]
        public void Names_AreReadable()
        {
            Assert.AreEqual("Clic gauche", KeyMap.NameOf(KeyMap.MouseBase, null));
            Assert.AreEqual("1", KeyMap.NameOf((int)Key.Digit1, null));
            Assert.AreEqual("Maj gauche", KeyMap.NameOf((int)Key.LeftShift, null));
        }
    }
}
