using System.Text;
using NUnit.Framework;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Partie à travers un pont Cloudflare : reconnaître l'adresse, annoncer le bon nom, résumer les mesures.</summary>
    public class BridgeRulesTests
    {
        const string Name = "mots-au-hasard.trycloudflare.com";

        [TestCase("https://" + Name)]
        [TestCase("https://" + Name + "/")]
        [TestCase("WSS://" + Name)]
        [TestCase(Name)]
        public void Address_OfABridge(string typed) => Assert.AreEqual(Name, BridgeRules.HostName(typed));

        [TestCase("192.168.1.20")]
        [TestCase("127.0.0.1")]
        [TestCase("pc-du-salon")]
        [TestCase("http://" + Name, Description = "en clair : refusé, on ne joue pas sans chiffrement sur Internet")]
        [TestCase("https://")]
        [TestCase("https://nom faux")]
        [TestCase("")]
        [TestCase(null)]
        public void Address_Direct_IsNotABridge(string typed) => Assert.IsNull(BridgeRules.HostName(typed));

        [Test]
        public void Launch_BridgeOnBothSides()
        {
            var host = LaunchOptions.Parse("jeu.exe -clavier -heberger -pont -port 7801".Split(' '), false, null);
            Assert.IsTrue(host.Bridge);
            Assert.IsFalse(host.Client);
            var guest = LaunchOptions.Parse(("jeu.exe -clavier -rejoindre https://" + Name).Split(' '), false, null);
            Assert.IsTrue(guest.Client && guest.Bridge);
            Assert.AreEqual(Name, guest.Address);
            Assert.IsFalse(LaunchOptions.Parse("jeu.exe -clavier -rejoindre 192.168.1.20".Split(' '), false, null).Bridge);
            Assert.AreEqual(30, LaunchOptions.Parse("jeu.exe -clavier -mesure 30".Split(' '), false, null).MeasureSeconds);
            Assert.AreEqual(0, LaunchOptions.Parse("jeu.exe -clavier".Split(' '), false, null).MeasureSeconds);
        }

        [TestCase("HTTP/1.1 530 <none>", false)]
        [TestCase("HTTP/1.1 502 Bad Gateway", true)]
        [TestCase("HTTP/1.1 200 OK", true)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void Published_OnlyWhenCloudflareKnowsTheBridge(string line, bool expected) =>
            Assert.AreEqual(expected, BridgeRules.Published(line));

        [TestCase("2026-12-10T10:00:00Z INF |  https://deux-mots-au-hasard.trycloudflare.com    |", "deux-mots-au-hasard.trycloudflare.com")]
        [TestCase("2026-12-23T12:30:56Z INF |  https://quatre-mots-au-hasard.z1.trycloudflare.com  |", "quatre-mots-au-hasard.z1.trycloudflare.com")]
        [TestCase("ERR failed to request quick Tunnel: Post \"https://api.trycloudflare.com/tunnel\": timeout", null)]
        [TestCase("INF Thank you for trying Cloudflare Tunnel.", null)]
        public void Tunnel_AddressInItsLog(string line, string expected) => Assert.AreEqual(expected, BridgeRules.TunnelHost(line));

        const string Hello = "GET / HTTP/1.1\r\nUpgrade: websocket\r\nHost: 127.0.0.1:50123\r\nSec-WebSocket-Version: 13\r\n\r\n";

        static byte[] Rewrite(string sent)
        {
            var bytes = Encoding.ASCII.GetBytes(sent);
            return BridgeRules.WithHost(bytes, bytes.Length, Name);
        }

        [Test]
        public void Hello_AnnouncesTheDomain_AndKeepsTheRest()
        {
            Assert.AreEqual(Hello.Replace("127.0.0.1:50123", Name), Encoding.ASCII.GetString(Rewrite(Hello)));
        }

        [Test]
        public void Hello_KeepsWhatFollowsTheHeaders()
        {
            Assert.AreEqual(Hello.Replace("127.0.0.1:50123", Name) + "Host: x\r\n", Encoding.ASCII.GetString(Rewrite(Hello + "Host: x\r\n")));
        }

        [Test]
        public void Hello_Incomplete_Waits() => Assert.IsNull(Rewrite(Hello.Substring(0, Hello.Length - 2)));

        [Test]
        public void Stats_MedianAndWorst()
        {
            var s = new LinkStats();
            Assert.AreEqual(0f, s.Percentile(50));
            for (int i = 100; i >= 1; i--) s.Add(i);
            Assert.AreEqual(100, s.Count);
            Assert.AreEqual(50f, s.Percentile(50));
            Assert.AreEqual(95f, s.Percentile(95));
            Assert.AreEqual(100f, s.Percentile(100));
            Assert.AreEqual(10, s.Above(90f));
        }
    }
}
