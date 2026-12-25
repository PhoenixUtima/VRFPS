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
        public void TakenKey_IsSwapped_NoCommandIsLost()
        {
            var k = Fresh();
            k.Set(GameKey.Reload, (int)Key.E);
            Assert.AreEqual((int)Key.E, k[GameKey.Reload]);
            Assert.AreEqual((int)Key.R, k[GameKey.Interact]);
            k.Set(GameKey.Reload, (int)Key.E);
            Assert.AreEqual((int)Key.E, k[GameKey.Reload], "la même : rien ne change");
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
        public void Unreadable_OrDoubled_GivesTheOriginalKeys([Values("", "abc", "1,1,1", "-4")] string text) =>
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
