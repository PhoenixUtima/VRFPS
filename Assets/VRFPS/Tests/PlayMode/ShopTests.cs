using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Player;
using VRFPS.Shop;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Le magasin, comme on y joue : on y marche, on achète, on peint, on se regarde.</summary>
    public class ShopTests : CityPlay
    {
        string _folder;

        [SetUp]
        public void OwnProgress()
        {
            _folder = Path.Combine(Application.temporaryCachePath, "essai-magasin");
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            ProgressFile.Folder = _folder;
        }

        [TearDown]
        public void Forget() => ProgressFile.Folder = null;

        IEnumerator Enter()
        {
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort());
            yield return SceneManager.LoadSceneAsync("Range", LoadSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByName("Range"));
            yield return Wait(() => (_p = Object.FindAnyObjectByType<DesktopPlayer>()) && _p.Ready, 10f, "joueur prêt");
            _rig = Object.FindAnyObjectByType<PlayerInputs>().transform;
            yield return new WaitForSeconds(0.3f);
            var shop = ShopRoom.Current;
            Assert.IsNotNull(shop, "magasin au stand");
            SessionBootstrap.Settle(new Pose(shop.Entry.position, shop.Entry.rotation));
            yield return Wait(() => shop.CounterScreen, 3f, "écrans construits");
        }

        static Vector3 In(ShopRoom shop, float x, float y, float z) => shop.transform.TransformPoint(new Vector3(x, y, z));

        [UnityTest]
        public IEnumerator Buying_TakesTwoPresses_AndIsKept()
        {
            yield return Enter();
            var shop = ShopRoom.Current;
            Assert.IsTrue(shop.CounterScreen.Press("Soigneur"));
            Assert.AreEqual("", ProgressFile.Now.Kit, "pas assez de points");
            ProgressFile.Do(p => { p.Earn(700); return true; });
            shop.CounterScreen.Press("Soigneur");
            Assert.IsFalse(ProgressFile.Now.Owns("depart-soigneur"), "un seul appui demande");
            shop.CounterScreen.Press("Soigneur");
            Assert.IsTrue(ProgressFile.Now.Owns("depart-soigneur"));
            Assert.AreEqual("depart-soigneur", ProgressFile.Now.Kit);
            Assert.AreEqual(450, ProgressFile.Now.Points);
            var me = PlayerAvatar.Local;
            yield return Wait(() => me.GetComponent<PlayerStyle>().Style.StartKit.Bandages == 2, 2f, "vu par tous");
            var care = me.GetComponent<PlayerCare>();
            me.GetComponent<PlayerLoadout>().ServerStartKit();
            yield return null;
            Assert.IsFalse(care.HasRoom(CareKind.Bandage), "deux bandages de plus");
            ProgressFile.Folder = _folder; // relu du disque, comme au prochain lancement
            Assert.AreEqual("depart-soigneur", ProgressFile.Now.Kit, "gardé");
            _p.LookAt(In(shop, 0f, 1.75f, -3.4f));
            yield return new WaitForSeconds(0.5f);
            Shoot("magasin-comptoir");
            Stand(In(shop, 0f, 0f, 6.5f));
            _p.LookAt(In(shop, 0f, 1.6f, 0f));
            yield return new WaitForSeconds(0.4f);
            Shoot("magasin-dehors");
        }

        [UnityTest]
        public IEnumerator Painting_ShowsOnTheWeaponInHand()
        {
            yield return Enter();
            var shop = ShopRoom.Current;
            ProgressFile.Do(p => { p.Earn(5000); return true; });
            Stand(In(shop, 2.3f, 0f, -0.2f));
            _p.LookAt(In(shop, 4.2f, 1.62f, -0.2f));
            shop.BenchScreen.Press("Taches");
            Assert.IsTrue(ProgressFile.Now.Paint("Rifle").Bare, "essayé, pas acheté");
            yield return new WaitForSeconds(0.4f);
            shop.BenchScreen.Press("Taches");
            var job = ProgressFile.Now.Paint("Rifle");
            Assert.AreEqual(1, job.Pattern(PaintZone.Body));
            ProgressFile.Do(p =>
            {
                foreach (var g in ShopRules.All) p.Buy(g.Id, 0);
                p.SetPaint("Rifle", new PaintJob().With(PaintZone.Body, 8, 1).With(PaintZone.Guard, 3, 3).With(PaintZone.Stock, 5, 0).With(PaintZone.Magazine, 18, 0));
                p.SetPaint("Pistol", new PaintJob().With(PaintZone.Body, 12, 4));
                return true;
            });
            shop.BenchScreen.Press("<");
            shop.BenchScreen.Press(">");
            yield return new WaitForSeconds(0.6f);
            Shoot("magasin-etabli");
            Assert.IsTrue(PlayerAvatar.Local.GetComponent<PlayerLoadout>().TakeFromRack(WeaponId.Rifle, HandSide.Right), "fusil en main");
            yield return Wait(() => PlayerAvatar.Local.GetComponentInChildren<PaintCoat>(), 3f, "l'arme en main est peinte");
            _p.LookAt(In(shop, 0f, 1.4f, 6f));
            yield return new WaitForSeconds(0.6f);
            Shoot("magasin-en-main");
        }

        [UnityTest]
        public IEnumerator Mirror_ShowsThePlayer_AndClothesChange()
        {
            yield return Enter();
            var shop = ShopRoom.Current;
            var mirror = shop.GetComponentInChildren<ShopMirror>();
            var rig = PlayerAvatar.Local.GetComponent<HolsterRig>();
            Assert.IsFalse(mirror.Working, "loin : rien n'est calculé");
            Stand(In(shop, -2.2f, 0f, 0.45f));
            _p.LookAt(In(shop, -4.4f, 1.25f, 0.45f));
            yield return Wait(() => mirror.Working, 2f, "la glace marche");
            yield return new WaitForSeconds(0.5f);
            Shoot("magasin-glace-1");
            int was = rig.Personal(SettingId.OutfitColor);
            shop.DressScreen.Press(">");
            Assert.AreNotEqual(was, rig.Personal(SettingId.OutfitColor));
            yield return new WaitForSeconds(0.4f);
            Shoot("magasin-glace-2");
            rig.SetPersonal(SettingId.OutfitColor, was);
        }
    }
}
