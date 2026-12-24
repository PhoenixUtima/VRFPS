using NUnit.Framework;
using VRFPS.Core;
using VRFPS.Desktop;

namespace VRFPS.Tests
{
    public class XrStartTests
    {
        [Test]
        public void Software_IsNamedFromItsManifest_OnlyIfItExists()
        {
            Assert.AreEqual("Meta Quest Link", XrStart.NameOf(@"C:\Program Files\Oculus\Support\oculus-runtime\oculus_openxr_64.json", _ => true));
            Assert.AreEqual("SteamVR", XrStart.NameOf(@"C:\Steam\steamapps\common\SteamVR\steamxr_win64.json", _ => true));
            Assert.IsNull(XrStart.NameOf(@"C:\Oculus\parti.json", _ => false), "désinstallé");
            Assert.IsNull(XrStart.NameOf(null, _ => true));
        }

        [Test]
        public void Rejoin_ReopensTheMenuAtTheKeyboard_AndSaysWhy()
        {
            var line = XrStart.Rejoin(new[] { "VRFPS.exe", "-journaux", @"C:\Mes jeux\j", "-logFile", @"C:\Mes jeux\jeu.log", "-menu", XrStart.BlockedArg });
            Assert.AreEqual(@"-journaux ""C:\Mes jeux\j"" -logFile ""C:\Mes jeux\jeu-suite.log"" -clavier -menu " + XrStart.BlockedArg, line);
            var again = LaunchOptions.Parse(line.Split(' '), false, null);
            Assert.IsTrue(again.Keyboard && again.Menu);
        }
    }
}
