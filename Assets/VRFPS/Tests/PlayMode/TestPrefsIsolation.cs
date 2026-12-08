using NUnit.Framework;
using UnityEngine;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>
    /// Les tests ne lisent ni n'écrivent les préférences du joueur (même registre que le jeu lancé dans l'éditeur) :
    /// un joueur réglé en gaucher ne doit pas faire échouer les tests d'étuis, et les tests ne doivent pas changer son réglage.
    /// </summary>
    [SetUpFixture]
    public class TestPrefsIsolation
    {
        [OneTimeSetUp]
        public void Isolate()
        {
            HolsterRig.HandednessKey = "VRFPS.Tests.LeftHanded";
            PlayerPrefs.DeleteKey(HolsterRig.HandednessKey);
        }

        [OneTimeTearDown]
        public void Restore()
        {
            PlayerPrefs.DeleteKey(HolsterRig.HandednessKey);
            HolsterRig.HandednessKey = HolsterRig.SavedHandednessKey;
        }
    }
}
