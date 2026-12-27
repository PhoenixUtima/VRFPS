using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Range;
using VRFPS.Session;
using VRFPS.Sights;
using VRFPS.Urban;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Objets à trouver, dans une vraie ville avec un joueur au clavier.</summary>
    public class LootDirectorTests
    {
        const string SceneName = "Range";
        const int Seed = 1561293967;
        PlayerLoadout _loadout;
        PlayerMagazines _mags;

        IEnumerator Open(MatchMode mode, int bots)
        {
            DesktopMode.Launch = new LaunchOptions(true, false, "127.0.0.1", TestNetwork.FreePort(), bots, city: Seed, mode: mode);
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
            SceneManager.SetActiveScene(SceneManager.GetSceneByName(SceneName));
            yield return Wait(() => LootDirector.Current && LootDirector.Current.Placed, 60f, "objets posés");
            foreach (var b in Bots) b.Blind = true;
            _loadout = PlayerAvatar.Local.GetComponent<PlayerLoadout>();
            _mags = PlayerAvatar.Local.GetComponent<PlayerMagazines>();
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            var nm = NetworkManager.Singleton;
            if (nm)
            {
                nm.Shutdown();
                yield return Wait(() => !nm.ShutdownInProgress && !nm.IsListening, 5f, "arrêt du réseau");
                UnityEngine.Object.Destroy(nm.gameObject);
            }
            yield return SceneManager.UnloadSceneAsync(SceneName);
            DesktopMode.Launch = default;
        }

        static IEnumerator Wait(Func<bool> done, float seconds, string what)
        {
            for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
            {
                if (done()) yield break;
                yield return null;
            }
            Assert.Fail("pas à temps : " + what);
        }

        static Bot[] Bots => UnityEngine.Object.FindObjectsByType<Bot>(FindObjectsSortMode.None);
        static List<LootNet> Items { get { var l = new List<LootNet>(); foreach (var i in LootDirector.Current.Items) l.Add(i); return l; } }

        /// <summary>Le joueur se met à côté de cet objet ; rend le point à saisir.</summary>
        IEnumerator GoTo(int index, Action<Vector3> found)
        {
            var n = Items[index];
            var rig = UnityEngine.Object.FindAnyObjectByType<Player.PlayerInputs>().transform;
            var body = rig.GetComponent<CharacterController>();
            body.enabled = false;
            // Du côté libre : dehors, une caisse peut être contre un mur.
            for (int k = 0; k < 8; k++)
            {
                rig.position = n.At + Quaternion.Euler(0f, n.Yaw + k * 45f, 0f) * Vector3.forward * 0.7f + Vector3.up * 0.05f;
                if (n.Set)
                {
                    // Sur un meuble : devant lui, dans la même pièce, les pieds au sol.
                    if (!Physics.Raycast(rig.position + Vector3.up * 0.3f, Vector3.down, out var floor, 1.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || n.At.y - floor.point.y < 0.4f
                        || Physics.Linecast(n.At + Vector3.up * 0.25f, floor.point + Vector3.up * 1.6f, Physics.DefaultRaycastLayers | 1 << 2, QueryTriggerInteraction.Ignore)) continue;
                    rig.position = floor.point + Vector3.up * 0.03f;
                }
                if (!Physics.CheckCapsule(rig.position + Vector3.up * 0.6f, rig.position + Vector3.up * 1.5f, 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) break;
            }
            body.enabled = true;
            Vector3? at = null;
            yield return Wait(() =>
            {
                foreach (var (p, _) in LootDirector.Near(Camera.main.transform.position))
                    if (Vector3.Distance(p, n.At + Vector3.up * (n.Bare ? 0f : LootDirector.CrateHeight)) < 0.45f) at = p;
                return at.HasValue;
            }, 5f, "objet affiché " + n.Item.Name);
            found(at.Value);
        }

        /// <summary>Au départ, l'arme vient seule en main : la ranger, pour les essais qui se servent des mains directement.</summary>
        IEnumerator HandsEmpty()
        {
            var player = UnityEngine.Object.FindAnyObjectByType<DesktopPlayer>();
            yield return Wait(() => _loadout.SoleModel.HasValue && !player.Busy, 8f, "arme en main au départ");
            player.Slot(_loadout.SoleModel == WeaponId.Pistol ? WeaponLocation.Thigh : WeaponLocation.BackRight);
            yield return Wait(() => !player.Busy && _loadout.HandFree(HandSide.Left) && _loadout.HandFree(HandSide.Right), 5f, "arme rangée : " + player.Toast);
        }

        [UnityTest]
        public IEnumerator Mode_StartsWithAPistol_AndEverythingIsFound()
        {
            yield return Open(MatchMode.BattleRoyale, 2);
            yield return Wait(() => MatchDirector.Active, 10f, "manche ouverte");
            yield return new WaitForSeconds(0.5f);

            var items = Items;
            var arms = items.Where(i => i.Kind == LootKind.Weapon).ToList();
            Assert.That(arms.Count, Is.InRange(14, 40 + LootRules.CarsMax));
            foreach (var w in arms.Where(a => a.Car == 0)) Assert.IsTrue(Physics.Raycast(w.At + Vector3.up * 1f, Vector3.up, 8f), "arme sous un plafond : " + w.At);
            Assert.Greater(items.Count, 80);
            foreach (var c in items.Where(i => i.Car == 0 && !i.Loose && !i.Set))
                Assert.That(Physics.Raycast(c.At + Vector3.up * 0.3f, Vector3.down, out var under, 1.5f) ? under.distance : 9f, Is.InRange(0.15f, 0.31f), $"caisse n° {items.IndexOf(c)} posée au sol : {c.At}, {(under.collider ? under.collider.transform.name + " de " + under.collider.transform.root.name : "rien")}");
            foreach (var s in items.Where(i => i.Set))
                Assert.That(Physics.Raycast(s.At + Vector3.up * 0.3f, Vector3.down, out var top, 1.5f) ? top.distance : 9f, Is.InRange(0.2f, 0.36f), $"{s.Item.Name} sur un meuble : {s.At}");
            Assert.That(items.Count(i => i.Set), Is.InRange(28, 86));
            Assert.IsTrue(items.Any(i => i.Set && i.Kind == LootKind.Magazine && i.Left == 0), "des chargeurs vides");
            foreach (LootKind k in Enum.GetValues(typeof(LootKind))) Assert.IsTrue(items.Any(i => i.Kind == k), "il y a : " + k);

            Assert.IsFalse(WeaponRack.All.Any(r => r && r.gameObject.activeInHierarchy), "pas de râtelier");
            Assert.IsFalse(OpticLocker.All.Any(l => l && l.gameObject.activeInHierarchy), "pas de casier");
            Assert.IsFalse(MagazineRack.All.Any(m => m && m.gameObject.activeInHierarchy), "pas de râtelier à chargeurs");
            var pistol = _loadout.Inventory.All.Single();
            Assert.AreEqual(WeaponId.Pistol, _loadout.Inventory.Get(pistol).Model);
            Assert.AreEqual(1, _mags.Server.Magazines.Count, "un seul chargeur, dans le pistolet");
            Assert.AreEqual(0, _mags.Server.ChestShells);
            Assert.IsTrue(Bots.All(b => b.Weapon == WeaponId.Pistol), "les bots aussi commencent au pistolet");

            yield return HandsEmpty();
            // Une arme : dans la main, et l'objet disparaît pour tous.
            int rifle = items.FindIndex(i => i.Kind == LootKind.Weapon && i.What == (byte)WeaponId.Rifle);
            Vector3 at = default;
            yield return GoTo(rifle, p => at = p);
            var rail = PlayerAvatar.Local.GetComponent<RailMount>();
            Assert.IsTrue(LootDirector.TryTake(HandSide.Right, at, _loadout, rail, _mags));
            yield return null; yield return null;
            Assert.IsTrue(_loadout.Inventory.InHand(HandSide.Right).HasValue);
            Assert.IsTrue(Items[rifle].Taken);
            Assert.IsFalse(LootDirector.TryTake(HandSide.Left, at, _loadout, rail, _mags), "plus rien à prendre");

            // Un chargeur : au plastron.
            int mag = items.FindIndex(i => i.Kind == LootKind.Magazine && i.What == (byte)AmmoType.Rifle556);
            yield return GoTo(mag, p => at = p);
            Assert.IsTrue(LootDirector.TryTake(HandSide.Left, at, _loadout, rail, _mags));
            yield return null; yield return null;
            Assert.AreEqual(1, _mags.Server.PouchCount(AmmoType.Rifle556));

            // Un viseur : porté dans la main gauche.
            int optic = items.FindIndex(i => i.Kind == LootKind.Optic);
            yield return GoTo(optic, p => at = p);
            Assert.IsTrue(LootDirector.TryTake(HandSide.Left, at, _loadout, rail, _mags));
            Assert.AreEqual((Optic)items[optic].What, rail.Carried(HandSide.Left));
        }

        /// <summary>Tomber laisse tout au sol, à prendre ; revenir rend l'arme choisie.</summary>
        [UnityTest]
        public IEnumerator Fallen_LeavesHisThings_AndComesBackWithTheChosenGun()
        {
            yield return Open(MatchMode.LastStanding, 2);
            yield return Wait(() => MatchDirector.Active, 10f, "manche ouverte");
            yield return Wait(() => MatchDirector.Fighting, 15f, "la manche commence");
            Assert.IsTrue(_loadout.Inventory.FindModel(MatchDirector.FirstArm).HasValue);
            yield return HandsEmpty();

            Assert.IsFalse(Items.Any(i => i.Loose && !i.Taken));
            var bot = Bots[0];
            var at = bot.transform.position;
            bot.ServerHit(500f, bot.Eyes.position + Vector3.back * 5f);
            yield return null;
            var left = Items.Where(i => i.Loose && !i.Taken).ToList();
            CollectionAssert.AreEquivalent(new[] { LootKind.Weapon, LootKind.Magazine }, left.Select(i => i.Kind));
            foreach (var i in left) Assert.Less(Vector3.Distance(i.At, at), 1.5f, "à ses pieds");
            int gun = Items.FindIndex(i => i.Loose && !i.Taken && i.Kind == LootKind.Weapon);
            Vector3 grab = default;
            yield return GoTo(gun, p => grab = p);
            Assert.IsTrue(LootDirector.TryTake(HandSide.Right, grab, _loadout, PlayerAvatar.Local.GetComponent<RailMount>(), _mags));
            yield return null; yield return null;
            Assert.IsTrue(Items[gun].Taken);

            var me = PlayerAvatar.Local.GetComponent<PlayerHealth>();
            me.ServerHit(500f, me.Eyes.position + Vector3.back * 5f);
            yield return null;
            Assert.IsTrue(Items.Any(i => i.Loose && !i.Taken && i.Kind == LootKind.Weapon && i.What == (byte)WeaponId.Rifle), "son fusil");
            Assert.IsTrue(Items.Any(i => i.Loose && !i.Taken && i.Kind == LootKind.Magazine && i.What == (byte)AmmoType.Rifle556));
            yield return Wait(() => !me.Out, 12f, "revenu");
            yield return null; yield return null; yield return null;
            CollectionAssert.AreEquivalent(new[] { WeaponId.Pistol, WeaponId.Rifle }, _loadout.Inventory.All.Select(i => _loadout.Inventory.Get(i).Model), "arme choisie, et rien d'autre");
        }

        /// <summary>En mêlée, les bots se battent entre eux, sans que le joueur y soit pour rien.</summary>
        [UnityTest]
        public IEnumerator Melee_BotsFightEachOther()
        {
            yield return Open(MatchMode.LastStanding, 7);
            yield return Wait(() => MatchDirector.Fighting, 25f, "manche commencée");
            foreach (var b in Bots) b.Blind = false;
            float before = Time.timeScale;
            Time.timeScale = 5f;
            var game = MatchDirector.Current.Game;
            yield return Wait(() => game.Fighters.Any(f => f.Bot && f.Kills > 0 && game.Fighters.Any(o => o.Bot && o.Deaths > 0)), 60f, "un bot en abat un autre");
            Time.timeScale = before;
        }

        /// <summary>
        /// Boîte de cartouches à la souris : une main tient le chargeur entamé, l'autre va chercher les balles une à une et les pousse dedans ;
        /// lâchée à côté, la balle tombe. Au casque, la même main plongée dans la même boîte en sort une aussi.
        /// </summary>
        [UnityTest]
        public IEnumerator Box_FillsAMagazine_RoundByRound()
        {
            yield return Open(MatchMode.LastStanding, 0);
            yield return new WaitForSeconds(0.5f);
            var player = UnityEngine.Object.FindAnyObjectByType<DesktopPlayer>();
            var loose = _loadout.GetComponent<LooseRounds>();
            int whole = WeaponCatalog.MagazineCapacity(AmmoType.Rifle556);
            int had = _mags.Server.PouchCount(AmmoType.Rifle556);
            _mags.ServerGiveMag(AmmoType.Rifle556);
            _mags.ServerGiveMag(AmmoType.Rifle556, false, whole - 2);
            _mags.ServerGiveMag(AmmoType.Rifle556, false, 0);
            player.Slot(WeaponLocation.Thigh);
            yield return Wait(() => _loadout.SoleItem.HasValue && !player.Busy, 5f, "pistolet en main");

            int box = Items.FindIndex(i => i.Kind == LootKind.Rounds && i.What == (byte)AmmoType.Rifle556);
            Vector3 at = default;
            yield return GoTo(box, p => at = p);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(AmmoType.Rifle556, LootDirector.BoxNear(Vector3.Lerp(player.Eye.position, at, 0.25f)), "penché sur la boîte");
            player.LookAt(at);
            yield return null;
            player.Interact();
            yield return Wait(() => player.Filling && player.MagazineRect().HasValue && player.BoxRect().HasValue, 6f, "vue ouverte (" + player.Toast + ")");
            yield return new WaitForSeconds(0.4f);
            Assert.IsFalse(_loadout.SoleItem.HasValue, "arme rangée");
            var mag = _mags.Server.InHand(HandSide.Left);
            Assert.AreEqual(whole - 2, mag.Rounds, "le chargeur entamé d'abord");
            var screen = new Rect(0f, 0f, Camera.main.pixelWidth, Camera.main.pixelHeight);
            Assert.IsTrue(screen.Contains(player.MagazineRect().Value.center), "chargeur à l'écran");
            Assert.IsTrue(screen.Contains(player.BoxRect().Value.center), "boîte à l'écran");
            Shoot("garnir-1");

            IEnumerator Drag(Func<Vector2> to)
            {
                player.Pointer = player.BoxRect().Value.center;
                yield return null;
                player.PointerHeld = true;
                yield return Wait(() => player.RoundHeld, 1.5f, "balle entre les doigts (" + player.Toast + ")");
                var from = player.Pointer;
                for (float t = 0f; t < 0.3f; t += Time.deltaTime) { player.Pointer = Vector2.Lerp(from, to(), t / 0.3f); yield return null; }
                player.Pointer = to();
                yield return new WaitForSeconds(0.2f);
            }
            // Lâchée à côté : perdue pour la boîte, pas dans le chargeur.
            yield return Drag(() => new Vector2(screen.width * 0.9f, screen.height * 0.3f));
            Shoot("garnir-2");
            Assert.AreEqual(whole - 2, mag.Rounds);
            player.PointerHeld = false;
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(loose.Holds(HandSide.Right), "tombée");
            Assert.AreEqual(whole - 2, mag.Rounds);
            Assert.AreEqual(LootRules.BoxRounds(AmmoType.Rifle556) - 1, Items[box].Left);
            for (int i = 1; i >= 0; i--)
            {
                float began = Time.time;
                yield return Drag(() => player.MagazineRect().Value.center);
                Shoot("garnir-3");
                Assert.AreEqual(whole - 1 - i, mag.Rounds, "pas avant d'avoir lâché");
                player.PointerHeld = false;
                yield return Wait(() => mag.Rounds == whole - i, 2f, "balle dans le chargeur");
                Assert.Greater(Time.time - began, 0.4f);
                yield return new WaitForSeconds(0.4f);
            }
            // Plein : il retourne au plastron, le vide prend sa place tout seul.
            yield return Wait(() => _mags.Server.InHand(HandSide.Left) is MagazineState next && next.Rounds == 0, 4f, "chargeur suivant");
            Assert.AreEqual(LootRules.BoxRounds(AmmoType.Rifle556) - 3, Items[box].Left);
            yield return new WaitForSeconds(0.4f);
            player.StopFilling();
            yield return Wait(() => !player.Filling && !player.Busy && _loadout.SoleItem.HasValue, 6f, "le pistolet revient");
            Assert.AreEqual(had + 3, _mags.Server.PouchCount(AmmoType.Rifle556), "rien de perdu");

            // Au casque : la main dans la boîte.
            player.Slot(WeaponLocation.Thigh);
            yield return Wait(() => !_loadout.SoleItem.HasValue && !player.Busy, 5f, "rangé");
            var rail = PlayerAvatar.Local.GetComponent<RailMount>();
            var inside = LootDirector.Box(box).Value.bounds.center;
            Assert.IsTrue(LootDirector.TryTake(HandSide.Right, inside, _loadout, rail, _mags));
            Assert.IsFalse(LootDirector.TryTake(HandSide.Right, inside, _loadout, rail, _mags), "une à la fois");
            yield return null; yield return null;
            Assert.AreEqual(LootRules.BoxRounds(AmmoType.Rifle556) - 4, Items[box].Left);
            Assert.IsFalse(Items[box].Taken, "la boîte reste");
        }

        /// <summary>
        /// Meuble tenu d'une main : il suit celui qui recule, à l'allure de son poids, et ce qui est dessus tombe ; un appui court le renverse, un
        /// autre le relève ; une balle le traverse. Nouvelle manche : il est à sa place.
        /// </summary>
        [UnityTest]
        public IEnumerator Furniture_FollowsTheHand_ThenTips_AndComesBack()
        {
            yield return Open(MatchMode.LastStanding, 0);
            yield return new WaitForSeconds(0.5f);
            var player = UnityEngine.Object.FindAnyObjectByType<DesktopPlayer>();
            var all = City.Current.Furnishing;
            var rig = UnityEngine.Object.FindAnyObjectByType<Player.PlayerInputs>().transform;
            const int solid = Physics.DefaultRaycastLayers | 1 << 2;
            int table = -1;
            Vector3 back = default;
            // Une table à manger avec de la place pour la tirer et pour la coucher.
            for (int i = 0; i < all.Inside && table < 0; i++)
            {
                if (all.Get(i).Kind != FurnitureKind.DiningTable) continue;
                var home = all.Home(i);
                var size = Furniture.Size(FurnitureKind.DiningTable);
                foreach (var way in new[] { Vector3.forward, Vector3.right, Vector3.left })
                {
                    var dir = home.rotation * way;
                    var from = home.position + home.rotation * new Vector3(0f, 0f, size.z * 0.5f) + dir * (way.z != 0f ? size.z * 0.5f : size.x * 0.5f);
                    if (Physics.CheckBox(from + dir * 1.4f + Vector3.up * 0.95f, new Vector3(0.8f, 0.8f, 1.25f), Quaternion.LookRotation(dir), solid, QueryTriggerInteraction.Ignore)) continue;
                    if (!Physics.Raycast(from + dir * 2.4f + Vector3.up, Vector3.down, 1.2f)) continue;
                    var body = rig.GetComponent<CharacterController>();
                    body.enabled = false;
                    rig.position = from + dir * 0.75f + Vector3.up * 0.05f;
                    body.enabled = true;
                    back = dir;
                    table = i;
                    break;
                }
            }
            Assert.GreaterOrEqual(table, 0, "une table avec de la place");
            yield return HandsEmpty();
            yield return new WaitForSeconds(0.4f);
            var start = all.Home(table);
            player.LookAt(rig.position - back * 0.85f + Vector3.up * 0.72f);
            yield return null;
            Shoot("table-1");
            player.Arms[1] = Vector2.zero; // touche de la main droite tenue
            yield return Wait(() => FurnitureMover.Holds(HandSide.Right), 2f, "main sur la table (" + player.Toast + ")");
            player.Move = Vector2.down;
            yield return new WaitForSeconds(1f);
            Shoot("table-2");
            player.Move = Vector2.zero;
            yield return new WaitForSeconds(0.4f);
            var (at, _) = FurnitureMover.Where(table);
            float moved = Vector3.Dot(at.position - start.position, back);
            Assert.That(moved, Is.InRange(0.5f, 1.6f), "tirée à l'allure de son poids");
            Assert.AreEqual(start.position.y, at.position.y, 0.01f);
            Assert.GreaterOrEqual(FurnitureMover.Fallen, 5, "la vaisselle est tombée");
            float turned = at.rotation.eulerAngles.y;
            for (int i = 0; i < 20; i++) { player.Look(new Vector2(1f, 0f)); yield return null; }
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(turned, FurnitureMover.Where(table).at.rotation.eulerAngles.y)), 8f, "elle tourne avec le corps");
            player.Arms[1] = null;
            yield return Wait(() => !FurnitureMover.Holds(HandSide.Right) && !player.Busy, 2f, "lâchée");
            at = FurnitureMover.Where(table).at;
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(at.position, FurnitureMover.Where(table).at.position, "elle reste là");

            // Une balle la traverse, affaiblie, et finit plus loin.
            var points = new List<Vector3>(); var normals = new List<Vector3>(); var kinds = new List<byte>();
            var middle = at.position + at.rotation * new Vector3(0f, 0.4f, Furniture.Size(FurnitureKind.DiningTable).z * 0.5f);
            Ballistics.Pellet(WeaponCatalog.Get(WeaponId.Rifle), middle + at.rotation * Vector3.forward * 0.9f, at.rotation * Vector3.back, null, 0, points, normals, kinds);
            Assert.AreEqual((byte)ImpactSurface.Wood, kinds[0], "le bois d'abord");
            Assert.GreaterOrEqual(kinds.Count, 2, "puis ce qui est derrière");

            // Un appui court : elle se couche ; un autre : elle se relève.
            Vector3 Center()
            {
                // Le bord du dessus le plus proche de soi.
                var w = FurnitureMover.Where(table);
                var b = FurnitureMoves.Space(FurnitureKind.DiningTable, w.tip);
                b.extents -= Vector3.one * 0.04f;
                return w.at.position + w.at.rotation * b.ClosestPoint(Quaternion.Inverse(w.at.rotation) * (player.Eye.position - w.at.position));
            }
            player.LookAt(Center());
            yield return null;
            player.Interact();
            yield return Wait(() => FurnitureMover.Where(table).tip != FurnitureTip.Up, 2f, "renversée (" + player.Toast + ")");
            yield return new WaitForSeconds(0.7f);
            Shoot("table-3");
            // Couchée, elle montre ses pieds, et le regard passe entre eux : un pas vers elle.
            player.LookAt(Center());
            player.Move = Vector2.up;
            yield return new WaitForSeconds(0.35f);
            player.Move = Vector2.zero;
            player.LookAt(Center());
            yield return null;
            player.Interact();
            yield return Wait(() => FurnitureMover.Where(table).tip == FurnitureTip.Up, 2f, "relevée (" + player.Toast + ")");

            FurnitureMover.ServerRenew();
            yield return null; yield return null;
            Assert.AreEqual(start.position, FurnitureMover.Where(table).at.position, "à sa place");
            Assert.IsTrue(Physics.Raycast(start.position + start.rotation * new Vector3(0f, 1.2f, 0.4f), Vector3.down, out var top, 1f) && all.Find(top.collider, out _, out int again) && again == table);
        }

        /// <summary>Contre un mur, le meuble s'arrête et celui qui pousse aussi ; ce qu'on y avait laissé tombe à côté et se prend toujours.</summary>
        [UnityTest]
        public IEnumerator Furniture_StopsAtWalls_AndLootFallsBeside()
        {
            yield return Open(MatchMode.LastStanding, 0);
            yield return new WaitForSeconds(0.5f);
            var all = City.Current.Furnishing;
            int spilled = 0, tried = 0, blocked = 0;
            var before = Items;
            for (int i = 0; i < all.Inside && tried < 12; i++)
            {
                var kind = all.Get(i).Kind;
                if (!FurnitureMoves.Tips(kind) || !(Furniture.Top(kind) is Vector3 top)) continue;
                var home = all.Home(i);
                int item = before.FindIndex(n => n.Set && Vector3.Distance(n.At, home.position + home.rotation * top) < 0.05f);
                if (item < 0) continue;
                tried++;
                var rig = UnityEngine.Object.FindAnyObjectByType<Player.PlayerInputs>().transform;
                var body = rig.GetComponent<CharacterController>();
                body.enabled = false;
                rig.position = home.position + home.rotation * new Vector3(0f, 0.05f, Furniture.Size(kind).z + 0.6f);
                body.enabled = true;
                yield return null; yield return null;
                // Le dos est au mur : en poussant tout droit, il ne peut pas y entrer.
                bool fell = FurnitureMover.Tip(i, home.rotation * Vector3.back);
                yield return new WaitForSeconds(0.6f);
                var (at, tip) = FurnitureMover.Where(i);
                if (!fell) { blocked++; continue; }
                Assert.AreNotEqual(FurnitureTip.Front, tip, "jamais vers celui qui pousse");
                if (FurnitureMover.RestOf(i) < 1f) continue; // penché contre ce qui l'arrête
                var space = FurnitureMoves.Space(kind, tip);
                Assert.IsFalse(Physics.OverlapBox(at.position + at.rotation * space.center, space.extents - Vector3.one * 0.12f, at.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .Any(c => !(c is CharacterController) && !c.attachedRigidbody && !(all.Find(c, out _, out int o) && o == i)), $"{kind} couché {tip} dans un mur");
                var now = Items[item];
                if (now.At == before[item].At) continue;
                spilled++;
                Assert.Less(Mathf.Abs(now.At.y - home.position.y), 0.15f, "au sol");
                Assert.IsFalse(now.Taken);
            }
            Debug.Log($"[VRFPS] meubles essayés {tried}, coincés {blocked}, objets tombés {spilled}");
            Assert.Greater(spilled, 0, $"essayés {tried}, coincés {blocked}");
            LootDirector.Current.ServerRenew();
            FurnitureMover.ServerRenew();
            yield return null;
            for (int i = 0; i < before.Count; i++) Assert.AreEqual(before[i].At, Items[i].At, "remis à sa place");
        }

        static void Shoot(string name)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(1280, 720, 24);
            var keep = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = keep;
            RenderTexture.active = rt;
            var t = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            System.IO.Directory.CreateDirectory(".superpowers/photos");
            System.IO.File.WriteAllBytes($".superpowers/photos/{name}.png", t.EncodeToPNG());
            UnityEngine.Object.Destroy(t);
            UnityEngine.Object.Destroy(rt);
        }

        /// <summary>Le chemin complet du clavier : viser, touche E.</summary>
        [UnityTest]
        public IEnumerator Keyboard_TakesWhatItLooksAt()
        {
            yield return Open(MatchMode.LastStanding, 1);
            yield return Wait(() => MatchDirector.Active, 10f, "manche ouverte");
            yield return new WaitForSeconds(0.5f);
            var player = UnityEngine.Object.FindAnyObjectByType<DesktopPlayer>();
            var items = Items;
            foreach (var kind in new[] { LootKind.Weapon, LootKind.Magazine, LootKind.Shells, LootKind.Optic })
            {
                int i = items.FindIndex(n => n.Kind == kind);
                Vector3 at = default;
                yield return GoTo(i, p => at = p);
                player.LookAt(at);
                yield return null;
                yield return Wait(() => !player.Busy, 5f, "geste précédent fini");
                player.LookAt(at);
                yield return null;
                var eye = player.Eye;
                string seen = $" ; proposé {player.CanTake}, à {Vector3.Distance(eye.position, at):0.00} m, écart {Vector3.Angle(eye.forward, at - eye.position):0}°, joueur à terre {MatchDirector.Current && !MatchDirector.Active}";
                player.Interact();
                yield return Wait(() => Items[i].Taken, 4f, "pris au clavier : " + items[i].Item.Name + ", " + player.Toast + seen);
            }
            Assert.AreEqual((WeaponId)items.First(n => n.Kind == LootKind.Weapon).What, _loadout.SoleModel);
            Assert.AreEqual(LootRules.ShellsPerBox, _mags.Server.ChestShells);
        }

        /// <summary>Départ et retour : l'arme longue vient seule en main. Une arme sur sa caisse se prend en regardant son bout, avec son nom.</summary>
        [UnityTest]
        public IEnumerator Keyboard_ArmInHandAtStartAndBack_AndTakesAGunByItsEnd()
        {
            yield return Open(MatchMode.LastStanding, 1);
            yield return Wait(() => MatchDirector.Active, 10f, "manche ouverte");
            var player = UnityEngine.Object.FindAnyObjectByType<DesktopPlayer>();
            yield return Wait(() => _loadout.SoleModel == MatchDirector.FirstArm && !player.Busy, 8f, "arme longue en main au départ : " + player.Toast);
            Assert.IsTrue(_loadout.SoleGrip.TwoHanded);

            var items = Items;
            int i = items.FindIndex(n => n.Kind == LootKind.Weapon && WeaponCatalog.Get((WeaponId)n.What).LongGun && n.Car == 0);
            yield return GoTo(i, _ => { });
            yield return null;
            var (at, half, item) = LootDirector.Seen(player.Eye.position).OrderBy(s => Vector3.Distance(s.at, items[i].At)).First();
            Assert.Greater(half.magnitude, 0.3f, "longueur de l'arme");
            player.LookAt(at + half * 0.85f);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(player.CanTake, "proposée par son bout");
            Assert.AreEqual("prendre : " + PickRules.InSentence(item.Name), player.TakeWhat);
            player.Interact();
            yield return Wait(() => Items[i].Taken && !player.Busy, 6f, "prise par son bout : " + player.Toast);

            yield return Wait(() => MatchDirector.Fighting, 20f, "la manche commence");
            var me = PlayerAvatar.Local.GetComponent<PlayerHealth>();
            me.ServerHit(500f, me.Eyes.position + Vector3.back * 5f);
            yield return Wait(() => me.Out, 3f, "à terre");
            player.Look(new Vector2(150f, 20f)); // le regard d'avant ne compte plus
            yield return Wait(() => !me.Out, 12f, "revenu");
            yield return null;
            var shelters = Enumerable.Range(0, City.Current.Plan.Spawns.Count).Select(n => City.Current.Spawn(n));
            var mine = shelters.OrderBy(s => Vector3.Distance(s.position, player.Eye.position)).First();
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(mine.rotation.eulerAngles.y, player.Eye.rotation.eulerAngles.y)), 10f, "tourné vers la sortie de l'abri");
            yield return Wait(() => _loadout.SoleModel == MatchDirector.FirstArm && !player.Busy, 8f, "arme longue en main au retour : " + player.Toast);
        }

        /// <summary>Au doigt, comme sur un téléphone : marcher, tourner, prendre, viser, tirer. L'image est gardée pour contrôle.</summary>
        [UnityTest]
        public IEnumerator Fingers_Walk_Take_Aim_AndShoot()
        {
            TouchControls.Wanted = true;
            try
            {
                yield return Open(MatchMode.LastStanding, 1);
                yield return Wait(() => MatchDirector.Fighting, 25f, "manche commencée");
                var touch = UnityEngine.Object.FindAnyObjectByType<TouchControls>();
                var player = touch.Player;
                Assert.IsNull(UnityEngine.Object.FindAnyObjectByType<DesktopControls>(), "pas de souris en même temps");
                yield return null;
                Vector2 At(TouchButton b) => touch.Pad.Spots.First(s => s.Button == b).Center;
                void Tap(TouchButton b) { touch.Pad.Down(9, At(b)); touch.Pad.Up(9); }
                float unit = Screen.safeArea.height;

                var from = player.Eye.position;
                var thumb = new Vector2(Screen.safeArea.xMin + unit * 0.3f, unit * 0.3f);
                touch.Pad.Down(1, thumb);
                touch.Pad.Drag(1, thumb + Vector2.up * unit * TouchPad.StickReach);
                yield return new WaitForSeconds(0.8f);
                touch.Pad.Up(1);
                Assert.Greater(Vector3.Distance(from, player.Eye.position), 0.8f, "il avance");
                float turned = player.Eye.rotation.eulerAngles.y;
                var free = new Vector2(Screen.safeArea.center.x + unit * 0.05f, unit * 0.6f);
                touch.Pad.Down(2, free);
                touch.Pad.Drag(2, free + Vector2.right * unit * 0.2f);
                touch.Pad.Up(2);
                yield return null; yield return null;
                Assert.AreEqual(TouchPad.DegreesPerHeight * 0.2f, Mathf.DeltaAngle(turned, player.Eye.rotation.eulerAngles.y), 1f, "il tourne");

                int rifle = Items.FindIndex(i => i.Kind == LootKind.Weapon && i.What == (byte)WeaponId.Rifle);
                Vector3 at = default;
                yield return GoTo(rifle, p => at = p);
                player.LookAt(at);
                Tap(TouchButton.Take);
                yield return Wait(() => _loadout.SoleModel == WeaponId.Rifle && !player.Busy, 6f, "fusil pris : " + player.Toast);
                Tap(TouchButton.Aim);
                yield return Wait(() => player.Aiming > 0.95f, 2f, "en joue");
                var gun = _loadout.SoleItem.Value;
                int rounds = _mags.Server.LoadedRounds(gun);
                touch.Pad.Down(3, At(TouchButton.Fire));
                yield return Wait(() => _mags.Server.LoadedRounds(gun) < rounds, 3f, "il tire");
                touch.Pad.Up(3);
            }
            finally { TouchControls.Forget(); }
        }

        /// <summary>Nouvelle manche l'arme à la main : la main est vraiment libre, le premier appui sur E prend une arme.</summary>
        [UnityTest]
        public IEnumerator NewRound_WithAGunInHand_TheHandStillGrabs()
        {
            yield return Open(MatchMode.LastStanding, 0);
            yield return new WaitForSeconds(0.5f);
            var player = UnityEngine.Object.FindAnyObjectByType<DesktopPlayer>();
            var arms = Enumerable.Range(0, Items.Count).Where(i => Items[i].Kind == LootKind.Weapon).Take(3).ToArray();
            foreach (int i in arms)
            {
                Vector3 at = default;
                yield return GoTo(i, p => at = p);
                player.LookAt(at);
                player.Interact();
                yield return Wait(() => Items[i].Taken && _loadout.SoleModel.HasValue && !player.Busy, 5f, "arme prise : " + Items[i].Item.Name + ", " + player.Toast);
                _loadout.ServerStartKit();
                yield return null; yield return null;
                Assert.AreEqual(WeaponId.Pistol, _loadout.Inventory.Get(_loadout.Inventory.All.Single()).Model);
                Assert.IsTrue(_loadout.HandFree(HandSide.Left) && _loadout.HandFree(HandSide.Right));
            }
        }

        /// <summary>Les bots vont à pied chercher une arme : elle vient d'une caisse, qui se vide, et jamais de nulle part.</summary>
        [UnityTest]
        public IEnumerator Bots_WalkToAWeapon_AndTakeItFromItsCrate()
        {
            yield return Open(MatchMode.LastStanding, 4);
            yield return Wait(() => MatchDirector.Fighting, 25f, "manche commencée");
            Assert.IsTrue(Bots.All(b => b.Weapon == WeaponId.Pistol));
            var armedAt = new Dictionary<Bot, (int crate, float gap)>();
            var seeks = new Dictionary<Bot, int>();
            float before = Time.timeScale;
            Time.timeScale = 5f;
            for (float end = Time.realtimeSinceStartup + 60f; Time.realtimeSinceStartup < end && armedAt.Count < 4;)
            {
                foreach (var b in Bots)
                {
                    if (b.Seeking >= 0)
                    {
                        Assert.IsFalse(Bots.Any(o => o != b && o.Seeking == b.Seeking), "deux bots pour la même arme");
                        seeks[b] = b.Seeking;
                    }
                    if (b.Weapon == WeaponId.Pistol || armedAt.ContainsKey(b)) continue;
                    var crate = Items[seeks[b]];
                    armedAt[b] = (seeks[b], Vector3.Distance(b.transform.position, crate.At));
                    Assert.IsTrue(crate.Taken, "la caisse est vide");
                    Assert.AreEqual((WeaponId)crate.What, b.Weapon, "c'est l'arme de la caisse");
                }
                yield return null;
            }
            Time.timeScale = before;
            Assert.AreEqual(4, armedAt.Count, "tous armés : " + string.Join(" ; ", Bots.Select(b => $"{b.Weapon} vise {b.Seeking} en {b.transform.position}")));
            foreach (var a in armedAt.Values) Assert.Less(a.gap, 2.5f, "pris sur place");
            Assert.IsTrue(Bots.All(b => b.Gun), "arme visible en main");
        }

        [UnityTest]
        public IEnumerator Survival_FirstWaves_ComeWithPistols()
        {
            yield return Open(MatchMode.Survival, 3);
            yield return Wait(() => MatchDirector.Active, 10f, "manche ouverte");
            MatchDirector.Current.Game.Hurry(1f);
            yield return Wait(() => MatchDirector.Fighting && Bots.Count(b => !b.Down) == 3, 25f, "première vague");
            yield return new WaitForSeconds(2f);
            Assert.IsTrue(Bots.All(b => b.Weapon == WeaponId.Pistol && b.Seeking < 0));
        }

        /// <summary>Survie : on commence au centre des armes ; elles partent avec la première vague, et reviennent entre deux vagues.</summary>
        [UnityTest]
        public IEnumerator Survival_ArmsInTheMiddle_LeaveWithTheWave_AndComeBack()
        {
            yield return Open(MatchMode.Survival, 2);
            yield return Wait(() => MatchDirector.Active, 10f, "manche ouverte");
            yield return new WaitForSeconds(0.6f);
            var game = MatchDirector.Current.Game;
            Assert.Greater(game.Prepare - game.PhaseSeconds, 20f, "une trentaine de secondes");
            var middle = LootDirector.Current.ArmoryPlace(0).Value.position;
            var ring = Enumerable.Range(0, Items.Count).Where(i => Items[i].Car == 0 && Vector3.Distance(Items[i].At, middle) < LootRules.ArmoryRadius + 0.8f).ToArray();
            Assert.GreaterOrEqual(ring.Length, 8, "plusieurs armes au choix");
            Assert.Greater(ring.Count(i => Items[i].Kind == LootKind.Weapon), 2);
            Vector3 Me() => PlayerAvatar.Local.GetComponent<PlayerHealth>().Eyes.position;
            Assert.Less(Vector3.Distance(Vector3.ProjectOnPlane(Me(), Vector3.up), Vector3.ProjectOnPlane(middle, Vector3.up)), 1.2f, "au centre");
            yield return HandsEmpty();
            int gun = ring.First(i => Items[i].Kind == LootKind.Weapon);
            Vector3 at = default;
            yield return GoTo(gun, p => at = p);
            var rail = PlayerAvatar.Local.GetComponent<RailMount>();
            Assert.IsTrue(LootDirector.TryTake(HandSide.Right, at, _loadout, rail, _mags));

            game.Hurry(0.5f);
            yield return Wait(() => MatchDirector.Fighting && ring.All(i => Items[i].Gone && Items[i].Taken), 5f, "tout est parti");
            for (float end = Time.realtimeSinceStartup + 60f; Time.realtimeSinceStartup < end && game.Break <= 0f;)
            {
                foreach (var b in Bots) if (!b.Down) b.ServerHit(500f, b.Eyes.position + Vector3.back * 5f);
                yield return null;
            }
            Assert.Greater(game.Break, 25f, "trente secondes entre deux vagues");
            yield return Wait(() => ring.All(i => !Items[i].Gone && !Items[i].Taken), 5f, "tout est revenu");
        }

        /// <summary>Plastron plein : le chargeur trouvé va dans l'inventaire et s'y voit.</summary>
        [UnityTest]
        public IEnumerator Magazine_GoesToTheBag_WhenThePouchIsFull()
        {
            yield return Open(MatchMode.LastStanding, 0);
            yield return new WaitForSeconds(0.5f);
            int mag = Items.FindIndex(i => i.Kind == LootKind.Magazine && i.What == (byte)AmmoType.Rifle556);
            for (int i = 0; i < 20 && _mags.ServerGiveMag(AmmoType.Rifle556); i++) { }
            Assert.AreEqual(ChestLayout.PouchCapacity, _mags.Server.PouchCount(AmmoType.Rifle556));
            yield return null; yield return null;
            var bag = PlayerAvatar.Local.GetComponent<Player.PlayerBag>();
            int before = bag.Contents.Items.Count();
            Vector3 at = default;
            yield return GoTo(mag, p => at = p);
            Assert.IsTrue(LootDirector.TryTake(HandSide.Left, at, _loadout, PlayerAvatar.Local.GetComponent<RailMount>(), _mags));
            yield return null; yield return null; yield return null;
            Assert.IsTrue(Items[mag].Taken);
            Assert.AreEqual(1, _mags.Server.Magazines.Count(m => m.Where == MagLocation.Bag));
            Assert.AreEqual(before + 1, bag.Contents.Items.Count(), "rangé dans la grille");
        }

        /// <summary>Une arme sur la banquette : on la prend par la vitre, qui se brise.</summary>
        [UnityTest]
        public IEnumerator Car_HoldsAWeapon_BehindItsGlass()
        {
            yield return Open(MatchMode.LastStanding, 0);
            yield return new WaitForSeconds(0.5f);
            yield return HandsEmpty();
            int i = Items.FindIndex(n => n.Car > 0 && n.Kind == LootKind.Weapon);
            Assert.GreaterOrEqual(i, 0, "au moins une arme en voiture");
            var car = Items[i];
            int Whole() => UnityEngine.Object.FindObjectsByType<CarPane>(FindObjectsSortMode.None).Count(p => p.Index / CarShape.Panes == car.Car - 1 && p.Look && p.Look.enabled);
            int had = Whole();
            Assert.Greater(had, 1);
            Vector3 at = default;
            yield return GoTo(i, p => at = p);
            var eye = PlayerAvatar.Local.Head.position;
            string why = $"{(WeaponId)car.What}, à {Vector3.Distance(eye, at):0.00} m, main {_loadout.HandFree(HandSide.Right)}, obstacle " + (Physics.Linecast(eye, at, out var wall, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? wall.collider.name + " " + wall.collider.transform.parent?.name : "aucun");
            Assert.IsTrue(LootDirector.TryTake(HandSide.Right, at, _loadout, PlayerAvatar.Local.GetComponent<RailMount>(), _mags), why);
            yield return null; yield return null;
            Assert.IsTrue(Items[i].Taken);
            Assert.AreEqual(had - 1, Whole(), "la vitre la plus proche est brisée");
        }

        [UnityTest]
        public IEnumerator FreeCity_KeepsTheRack_AndHasObjects()
        {
            yield return Open(MatchMode.Free, 0);
            Assert.Greater(Items.Count, 80);
            Assert.IsTrue(WeaponRack.All.Any(r => r && r.gameObject.activeInHierarchy));
        }
    }
}
