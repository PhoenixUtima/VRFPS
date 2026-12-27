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
            Assert.AreEqual("depart-soigneur", ProgressFile.Now.Kit, "gratuit pour tous");
            shop.CounterScreen.Press("Tigre");
            Assert.IsFalse(shop.CounterScreen.Press("ACHETER"), "pas de bouton sans les points");
            Assert.IsFalse(ProgressFile.Now.Owns("motif-tigre"), "pas assez de points");
            ProgressFile.Do(p => { p.Earn(700); return true; });
            shop.CounterScreen.Refresh();
            Assert.IsFalse(ProgressFile.Now.Owns("motif-tigre"), "choisi, pas acheté");
            Assert.IsTrue(shop.CounterScreen.Press("ACHETER"));
            Assert.IsTrue(ProgressFile.Now.Owns("motif-tigre"));
            Assert.AreEqual(400, ProgressFile.Now.Points);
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
            Stand(In(shop, 2.1f, 0f, 0.25f));
            _p.LookAt(In(shop, 4.0f, 1.30f, 0.25f));
            int had = ProgressFile.Now.Points;
            shop.BenchScreen.Press("Corps");
            shop.BenchScreen.Press("Sable");
            Assert.IsTrue(ProgressFile.Now.Paint("Rifle").Bare, "cuve fermée");
            Assert.AreEqual(had, ProgressFile.Now.Points, "rien ne s'achète à l'établi");
            shop.BenchScreen.Press("Taches");
            Assert.IsTrue(ProgressFile.Now.Paint("Rifle").Bare, "motif pas à lui");
            shop.BenchScreen.Press("Olive");
            Assert.AreEqual(3, ProgressFile.Now.Paint("Rifle").Color(PaintZone.Body));
            yield return new WaitForSeconds(0.4f);
            ProgressFile.Do(p => p.Buy("motif-taches", 200));
            shop.BenchScreen.Press("Taches");
            Assert.AreEqual(1, ProgressFile.Now.Paint("Rifle").Pattern(PaintZone.Body));
            ProgressFile.Do(p =>
            {
                foreach (var g in ShopRules.All) p.Buy(g.Id, 0);
                p.SetPaint("Rifle", new PaintJob().With(PaintZone.Body, 8, 1).With(PaintZone.Guard, 3, 3).With(PaintZone.Stock, 5, 0).With(PaintZone.Magazine, 18, 0));
                p.SetPaint("Pistol", new PaintJob().With(PaintZone.Body, 12, 4).With(PaintZone.Grip, 5, 1));
                return true;
            });
            shop.BenchScreen.Press("<");
            Assert.IsTrue(shop.Bench.Moving);
            var next = shop.Bench.Weapon;
            shop.BenchScreen.Press("<");
            Assert.AreEqual(next, shop.Bench.Weapon, "le tapis finit son trajet");
            yield return new WaitForSeconds(0.8f);
            Shoot("magasin-tapis");
            yield return Wait(() => !shop.Bench.Moving, 2f, "arme arrivée");
            shop.BenchScreen.Press(">");
            yield return Wait(() => !shop.Bench.Moving, 3f, "fusil revenu");
            yield return new WaitForSeconds(0.3f);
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
            shop.DressScreen.Press("Veste");
            Assert.AreNotEqual(was, rig.Personal(SettingId.OutfitColor));
            yield return new WaitForSeconds(0.4f);
            Shoot("magasin-glace-2");
            rig.SetPersonal(SettingId.OutfitColor, was);
        }

        static ShopScreen Page => ShopRoom.Current.FlatScreens[ShopRoom.Current.FlatScreens.Count - 1];
        static bool Tab(string name) => ShopRoom.Current.FlatScreens[0].Press(name);

        [UnityTest]
        public IEnumerator FlatShop_IsClicked_NotAimed()
        {
            yield return Enter();
            var shop = ShopRoom.Current;
            ProgressFile.Do(p => { p.Earn(9000); return true; });
            // De loin, rien ne s'ouvre ; devant chaque écran, si, et seulement sa page.
            foreach (var (screen, page) in new[] { (shop.CounterScreen, "ÉQUIPEMENT"), (shop.BenchScreen, "PEINTURE"), (shop.DressScreen, "TENUE") })
            {
                var at = screen.transform.position;
                var away = -screen.transform.forward;
                away.y = 0f;
                var floor = new Vector3(at.x, In(shop, 0f, 0f, 0f).y, at.z);
                Stand(floor + away.normalized * 3.2f);
                yield return null; yield return null;
                _p.LookAt(at);
                yield return new WaitForSeconds(0.2f);
                Assert.IsNull(_p.AimedScreen, page + " : trop loin");
                Stand(floor + away.normalized * 1.9f);
                yield return null; yield return null;
                _p.LookAt(at);
                yield return Wait(() => _p.AimedScreen, 2f, page + " : à portée");
                _p.Interact();
                Assert.IsTrue(FlatMenu.IsOpen, page);
                Assert.IsFalse(Tab("PEINTURE") || Tab("TENUE") || Tab("ÉQUIPEMENT"), "pas d'onglets");
                yield return new WaitForSeconds(0.2f);
                Shoot("plat-seul-" + page);
                Assert.IsTrue(Tab("FERMER") || Tab("RETOUR"));
                yield return null;
            }
            Stand(In(shop, 0f, 0f, -1.2f));
            _p.LookAt(shop.CounterScreen.transform.position);
            yield return Wait(() => _p.AimedScreen, 2f, "écran regardé");
            _p.Interact();
            Assert.IsTrue(FlatMenu.IsOpen, "le comptoir s'ouvre à plat");
            Assert.IsTrue(_p.Pointing);
            yield return new WaitForSeconds(0.4f);
            Shoot("plat-comptoir");
            Page.Press("Soigneur");
            Assert.AreEqual("depart-soigneur", ProgressFile.Now.Kit);
            // Une teinte seule, puis le lot : celle déjà à lui n'est pas refacturée.
            int had = ProgressFile.Now.Points;
            Assert.IsFalse(Page.Press("ACHETER"), "rien de choisi");
            Page.Press("Ardoise");
            Assert.AreEqual(had, ProgressFile.Now.Points, "choisi, pas encore payé");
            yield return new WaitForSeconds(0.8f);
            Shoot("plat-comptoir-choisi");
            Assert.IsTrue(Page.Press("ACHETER"));
            Assert.AreEqual(had - 200, ProgressFile.Now.Points);
            foreach (var name in new[] { "leve", "touche", "decolle" }) { yield return new WaitForSeconds(name == "touche" ? 0.12f : 0.16f); Shoot("plat-tampon-" + name); }
            yield return new WaitForSeconds(1f);
            Page.Press("Teintes armée");
            Assert.IsTrue(Page.Press("ACHETER"));
            Assert.AreEqual(had - 200 - 750, ProgressFile.Now.Points, "cinq teintes, 25 % de moins");
            Assert.IsTrue(ProgressFile.Now.Owns("teintes-vives"));
            yield return new WaitForSeconds(1.2f);
            Page.Press("Usure");
            Page.Press("laisser");
            Assert.IsNull(Page.GetComponent<CounterBoard>().Chosen);
            yield return new WaitForSeconds(0.8f);
            Shoot("plat-comptoir-paye");
            Assert.IsTrue(Tab("RETOUR"));
            shop.OpenFlat(ShopPage.Paint);
            yield return new WaitForSeconds(0.4f);
            Shoot("plat-peinture-origine");
            ProgressFile.Do(p => { foreach (var g in ShopRules.All) p.Buy(g.Id, 0); return true; });
            ProgressFile.Do(p => { p.SetPaint("Rifle", new PaintJob().With(PaintZone.Body, 8, 1).With(PaintZone.Guard, 3, 3).With(PaintZone.Stock, 5, 0).With(PaintZone.Magazine, 18, 0)); return true; });
            Page.Refresh();
            yield return new WaitForSeconds(0.5f);
            Shoot("plat-peinture-fusil");
            var bench = shop.FlatBench;
            for (int i = 0; i < 6; i++)
            {
                Page.Press(">");
                yield return new WaitForSeconds(0.9f);
                if (i == 0) Shoot("plat-peinture-tapis");
                yield return Wait(() => !bench.Moving, 2f, "arme arrivée");
                Page.Press("Corps");
                Page.Press("Brun");
                Page.Press("Tigre");
                Page.Press("Poignée");
                Page.Press("Sable");
                Page.Press("Taches");
                Assert.AreEqual(5, ProgressFile.Now.Paint(bench.Weapon.ToString()).Color(PaintZone.Grip), "poignée peinte");
                Assert.AreEqual(3, ProgressFile.Now.Paint(bench.Weapon.ToString()).Pattern(PaintZone.Body), "motif du corps");
                yield return new WaitForSeconds(0.2f);
                Shoot("plat-peinture-" + i);
            }
            Page.Press(">");
            yield return new WaitForSeconds(0.9f);
            yield return Wait(() => !bench.Moving, 2f, "fusil revenu");
            Assert.AreEqual(WeaponId.Rifle, bench.Weapon);
            Page.Press("Corps");
            Page.Press("Poignée");
            for (int i = 1; i <= 4; i++)
            {
                Page.Press("Poignée");
                Assert.AreEqual((GripShape)(i % 4), ProgressFile.Now.Paint("Rifle").Grip, "toucher encore : autre forme");
                yield return new WaitForSeconds(0.3f);
                Shoot("plat-poignee-" + i % 4);
            }
            Page.Press("Avant");
            Page.Press("Avant");
            Assert.IsTrue(ProgressFile.Now.Paint("Rifle").Fore, "petite poignée mise");
            Page.Press("Poignée");
            Page.Press("Poignée");
            yield return new WaitForSeconds(0.3f);
            Shoot("plat-poignee-avant");
            var worn = PlayerAvatar.Local.GetComponent<PlayerStyle>().Style[(int)WeaponId.Rifle];
            Assert.AreEqual((GripShape.Straight, true), (worn.Grip, worn.Fore), "vue par tous");
            Assert.IsTrue(Tab("RETOUR"));
            shop.OpenFlat(ShopPage.Dress);
            int was = PlayerAvatar.Local.GetComponent<HolsterRig>().Personal(SettingId.OutfitColor);
            yield return new WaitForSeconds(0.5f);
            Shoot("plat-tenue");
            Page.Press("Pantalon");
            Assert.AreNotEqual(was, PlayerAvatar.Local.GetComponent<HolsterRig>().Personal(SettingId.OutfitColor));
            PlayerAvatar.Local.GetComponent<HolsterRig>().SetPersonal(SettingId.OutfitColor, was);
            Assert.IsTrue(Tab("FERMER"));
            Assert.IsFalse(FlatMenu.IsOpen);
            _p.Menu();
            yield return new WaitForSeconds(0.8f);
            Shoot("plat-menu");
            _p.Menu();
            yield return null;
            Assert.IsFalse(FlatMenu.IsOpen);
        }

        /// <summary>Sur chaque arme, le pouce arrive vraiment sur le sélecteur, à chaque cran ; une image de près par arme.</summary>
        [UnityTest]
        public IEnumerator Thumb_ReachesTheSelector_OfEveryGun()
        {
            yield return Enter();
            var load = PlayerAvatar.Local.GetComponent<PlayerLoadout>();
            var rig = PlayerAvatar.Local.GetComponent<WeaponRig>();
            var log = "";
            float worst = 0f;
            foreach (WeaponId id in System.Enum.GetValues(typeof(WeaponId)))
            {
                Assert.IsTrue(load.TakeFromRack(id, HandSide.Right), id + " en main, sans rien payer");
                yield return new WaitForSeconds(0.6f);
                var item = load.SoleItem.Value;
                var view = rig.ViewOf(item);
                var hand = System.Array.Find(PlayerAvatar.Local.GetComponentsInChildren<VRFPS.Player.Hands.HandVisual>(), h => h.Side == HandSide.Right);
                for (int n = 0; n < WeaponCatalog.Get(id).FireModes.Count; n++)
                {
                    _p.FireMode();
                    yield return Wait(() => view.Selector.Hold >= 1f, 1f, id + " : le pouce y va");
                    yield return null;
                    float gap = Vector3.Distance(hand.Bones[VRFPS.Player.Hands.HandSkeleton.ThumbIp].position, view.Selector.Moving.TransformPoint(view.Selector.Tip));
                    log += $"{id} {n} : {gap * 1000f:0} mm\n";
                    worst = Mathf.Max(worst, gap);
                    if (n == 0) Close(view, "pouce-" + id);
                    yield return Wait(() => view.Selector.Hold == 0f, 1f, id + " : il revient");
                }
                load.ReturnToRack(item);
                yield return new WaitForSeconds(0.2f);
            }
            Debug.Log("[pouce] " + log);
            Assert.Less(worst, 0.045f, "phalange au plus loin du levier (elle fait 3 cm)\n" + log);
        }

        static void Close(WeaponView view, string name)
        {
            var cam = new GameObject("Photo").AddComponent<Camera>();
            cam.enabled = false;
            cam.nearClipPlane = 0.02f;
            cam.fieldOfView = 40f;
            var at = view.Selector.Moving.position;
            cam.transform.position = at + view.transform.rotation * new Vector3(-0.34f, 0.10f, 0.02f);
            cam.transform.LookAt(at);
            var lamp = cam.gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 2f;
            lamp.intensity = 0.05f;
            var rt = new RenderTexture(900, 506, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(900, 506, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, 900, 506), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes($".superpowers/photos/{name}.png", t.EncodeToPNG());
            Object.Destroy(cam.gameObject);
            Object.Destroy(rt);
            Object.Destroy(t);
        }
    }
}
