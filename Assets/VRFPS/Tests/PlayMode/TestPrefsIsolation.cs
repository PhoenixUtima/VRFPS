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
            HolsterRig.PrefsPrefix = "VRFPS.Tests.";
            HolsterRig.DeleteSavedPersonal();
        }

        [OneTimeTearDown]
        public void Restore()
        {
            HolsterRig.DeleteSavedPersonal();
            HolsterRig.PrefsPrefix = HolsterRig.SavedPrefsPrefix;
        }
    }
}
