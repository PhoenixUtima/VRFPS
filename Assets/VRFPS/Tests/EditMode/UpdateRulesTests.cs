using System.Linq;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    public class UpdateRulesTests
    {
        const string Source = "https://github.com/a/b/releases/download/";
        static readonly string Sha = new string('A', 64);

        static string Json(string tag = "v0.3.0", string digest = null, string from = Source) =>
            "{\"tag_name\":\"" + tag + "\",\"html_url\":\"page\",\"assets\":[" + string.Join(",", new[] { "VRFPS.apk", "passage-PC.zip", "VRFPS-Windows.zip" }.Select(n =>
                "{\"name\":\"" + n + "\",\"size\":12,\"digest\":\"" + (digest ?? "sha256:" + Sha) + "\",\"browser_download_url\":\"" + from + tag + "/" + n + "\"}")) + "]}";

        [TestCase("0.3.0", "0.2.0", true)]
        [TestCase("v0.2.1", "0.2", true)]
        [TestCase("0.10.0", "0.9.0", true)]
        [TestCase("0.2.0", "0.2.0", false)]
        [TestCase("0.1.9", "0.2.0", false)]
        [TestCase("android-essai-1", "0.2.0", false)]
        public void Newer_ComparesNumbers(string there, string here, bool newer) => Assert.AreEqual(newer, UpdateRules.Newer(there, here));

        [Test]
        public void EachDevice_GetsItsOwnFile()
        {
            StringAssert.EndsWith("VRFPS.apk", UpdateRules.Read(Json(), true, Source).File);
            var pc = UpdateRules.Read(Json(), false, Source);
            StringAssert.EndsWith("VRFPS-Windows.zip", pc.File);
            Assert.AreEqual("0.3.0", pc.Version);
            Assert.AreEqual(Sha.ToLowerInvariant(), pc.Sha256);
            Assert.AreEqual(12, pc.Size);
        }

        [Test]
        public void WithoutFingerprint_OrFromElsewhere_OrUnreadable_Refused()
        {
            Assert.IsNull(UpdateRules.Read(Json(digest: ""), false, Source));
            Assert.IsNull(UpdateRules.Read(Json(from: "https://ailleurs.example/"), false, Source));
            Assert.IsNull(UpdateRules.Read("<html>", false, Source));
            Assert.IsNull(UpdateRules.Read("{}", false, Source));
        }

        [Test]
        public void AndroidCode_Grows() => Assert.IsTrue(UpdateRules.Code("0.2.0") > 1 && UpdateRules.Code("0.2.1") > UpdateRules.Code("0.2.0") && UpdateRules.Code("1.0") > UpdateRules.Code("0.99.99"));

        [Test]
        public void Home_OffersTheUpdate()
        {
            var m = new StartMenuModel();
            StartItem Item() => m.Items.First(i => i.Action == StartAction.OpenUpdate);
            Assert.AreEqual("Mise à jour", Item().Label);
            m.OfferUpdate("0.3.0");
            StringAssert.Contains("0.3.0", Item().Label);
            m.Press(m.Items.ToList().FindIndex(i => i.Action == StartAction.OpenUpdate));
            Assert.IsTrue(m.Items.Any(i => i.Label.Contains("0.3.0")), "la page dit laquelle");
            Assert.AreEqual(StartOrder.Update, m.Press(m.Items.ToList().FindIndex(i => i.Action == StartAction.Update)));
        }
    }
}
