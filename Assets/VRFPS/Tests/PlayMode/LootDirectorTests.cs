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
            foreach (var c in items.Where(i => i.Car == 0 && !i.Loose))
                Assert.That(Physics.Raycast(c.At + Vector3.up * 0.3f, Vector3.down, out var under, 1.5f) ? under.distance : 9f, Is.InRange(0.15f, 0.31f), $"caisse n° {items.IndexOf(c)} posée au sol : {c.At}, {(under.collider ? under.collider.transform.name + " de " + under.collider.transform.root.name : "rien")}");
            foreach (LootKind k in Enum.GetValues(typeof(LootKind))) Assert.IsTrue(items.Any(i => i.Kind == k), "il y a : " + k);

            Assert.IsFalse(WeaponRack.All.Any(r => r && r.gameObject.activeInHierarchy), "pas de râtelier");
            Assert.IsFalse(OpticLocker.All.Any(l => l && l.gameObject.activeInHierarchy), "pas de casier");
            var pistol = _loadout.Inventory.All.Single();
            Assert.AreEqual(WeaponId.Pistol, _loadout.Inventory.Get(pistol).Model);
            Assert.AreEqual(1, _mags.Server.Magazines.Count, "un seul chargeur, dans le pistolet");
            Assert.AreEqual(0, _mags.Server.ChestShells);
            Assert.IsTrue(Bots.All(b => b.Weapon == WeaponId.Pistol), "les bots aussi commencent au pistolet");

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
            int i = Items.FindIndex(n => n.Car > 0 && n.Kind == LootKind.Weapon);
            Assert.GreaterOrEqual(i, 0, "au moins une arme en voiture");
            var car = Items[i];
            int Whole() => UnityEngine.Object.FindObjectsByType<CarPane>(FindObjectsSortMode.None).Count(p => p.Index / CarShape.Panes == car.Car - 1 && p.Look && p.Look.enabled);
            int had = Whole();
            Assert.Greater(had, 1);
            Vector3 at = default;
            yield return GoTo(i, p => at = p);
            Assert.IsTrue(LootDirector.TryTake(HandSide.Right, at, _loadout, PlayerAvatar.Local.GetComponent<RailMount>(), _mags));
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
