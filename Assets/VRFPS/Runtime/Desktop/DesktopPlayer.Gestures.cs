using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.UI;
using VRFPS.Range;
using VRFPS.Weapons;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Gestes tout faits du joueur clavier-souris : une touche joue la suite de mouvements et de gâchettes qu'un joueur VR
    /// ferait avec ses mains. Un seul geste à la fois ; chaque prise est vérifiée, un geste raté s'arrête là.
    /// </summary>
    public partial class DesktopPlayer
    {
        /// <summary>Attente de la réponse de l'hôte (s).</summary>
        const float HostTimeout = 1.5f;
        /// <summary>Portée de la main (m) : plus long qu'un bras, pour ramasser au sol sans se baisser.</summary>
        public const float HandReach = 2.2f;
        /// <summary>Écart au regard toléré pour viser un objet à prendre (m).</summary>
        const float PickRadius = 0.18f;

        Coroutine _gesture;
        /// <summary>Un geste est en cours.</summary>
        public bool Busy => _gesture != null;
        WeaponLocation? _home;
        ItemId _homeOf = ItemId.None;
        float _cycleAt = -1f;
        int _cycleTries;
        bool _handTakenTold;
        /// <summary>Le geste en cours est la culasse manœuvrée d'elle-même : on reste en joue, les touches attendent leur tour.</summary>
        bool _auto;
        Action _next;
        bool _stopLoading;

        /// <summary>Manœuvres automatiques essayées par tir ; ensuite, au joueur de le faire (F).</summary>
        const int MaxCycleTries = 2;

        bool Begin(IEnumerator gesture)
        {
            if (InThrow.HasValue && !PinOut) _putBack = true; // un autre geste demandé : la grenade encore goupillée se range
            if (Busy || !Ready) return false;
            _gesture = StartCoroutine(Run(gesture));
            return true;
        }

        void StopGestures()
        {
            StopAllCoroutines();
            if (_wells) _wells.Shut = _wells.Wanted = false;
            _lookingAt = null;
            if (InThrow.HasValue && _grenades) foreach (var h in Hands) _grenades.PutBack(h);
            InThrow = null;
            PinOut = false;
            _gesture = null;
            _next = null;
            _auto = false;
            _passing = false;
            _view = null;
            Reloading = false;
            Filling = false;
            Pushing = false;
            Step = ReloadStep.None;
            foreach (var side in Hands)
            {
                var h = side;
                _pad.SetGrip(h, false);
                SetGoal(h, () => Resting(h), 0f);
            }
        }

        /// <summary>Touche pressée pendant la manœuvre automatique : jouée juste après (la dernière gagne).</summary>
        bool Later(Action command)
        {
            if (!_auto) return false;
            _next = command;
            return true;
        }

        IEnumerator Run(IEnumerator gesture)
        {
            yield return gesture;
            foreach (var h in Hands)
            {
                if (!HoldsAnything(h)) _pad.SetGrip(h, false);
                Rest(h);
            }
            _gesture = null;
            _auto = false;
            var next = _next;
            _next = null;
            next?.Invoke();
        }

        bool HoldsAnything(HandSide h) => !_loadout.HandFree(h) || CarriesObject(h);

        /// <summary>Un objet dans cette main, autre que l'arme tenue.</summary>
        bool CarriesObject(HandSide h) =>
            _chest.Carries(h) || _shells.Holds(h) || _rail.Busy(h) || _mags.Mirror.RoundInHand(h).HasValue || (_grenades && _grenades.Holds(h)) || (_care && _care.Holds(h)) || (_boards && _boards.Holds(h));

        /// <summary>Amène la main à cette pose, puis deux images : les prises lisent la main de l'image d'avant.</summary>
        IEnumerator MoveHand(HandSide h, Func<Pose> goal, float seconds = 0.18f)
        {
            SetGoal(h, goal, seconds);
            for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
            yield return null;
            yield return null;
        }

        static IEnumerator Until(Func<bool> done, float timeout = HostTimeout)
        {
            for (float t = 0f; t < timeout && !done(); t += Time.deltaTime) yield return null;
        }

        ChamberState Chamber => _view ? _mags.Mirror.Chamber(_view.Item) : null;
        /// <summary>Culasse arrêtée en arrière ; cartouches prêtes dans le chargeur en place.</summary>
        public bool BoltOpen => Chamber != null && Chamber.BoltLocked;
        public bool RoundsReady => _view && _mags.Mirror.LoadedRounds(_view.Item) > 0;
        /// <summary>L'autre arme du dos que celle qu'on tient ; sinon celle de droite, si elle y est.</summary>
        public WeaponLocation OtherBack
        {
            get
            {
                if (MainItem is ItemId held && _homeOf == held && _home == WeaponLocation.BackRight) return WeaponLocation.BackLeft;
                bool left = MainItem is ItemId other && _homeOf == other && _home == WeaponLocation.BackLeft;
                return left || !Ready || _loadout.Inventory.At(WeaponLocation.BackRight).HasValue ? WeaponLocation.BackRight : WeaponLocation.BackLeft;
            }
        }
        bool Creative => _mags.Mirror.Settings.Mode == GameMode.Creative;

        // ---------- Dégainer, ranger, lâcher ----------

        /// <summary>Touches 1, 2, 3 : dos droit, dos gauche, cuisse. La même touche range l'arme qu'on en a sortie.</summary>
        public void Slot(WeaponLocation holster)
        {
            if (_auto && _drawnFrom == holster) return; // elle en sort déjà toute seule : ne pas la ranger aussitôt
            if (!Later(() => Slot(holster))) Begin(DrawOrStow(holster));
        }

        /// <summary>Délai avant de sortir l'arme : le joueur est arrivé à sa place (s).</summary>
        const float ReadyDelay = 0.25f;
        int _kitSeen;
        bool _wantArm;
        float _armAt;
        WeaponLocation? _drawnFrom;

        /// <summary>Équipement reçu, ou retour après être tombé : il faudra une arme en main.</summary>
        void WatchKit()
        {
            if (!Ready) return;
            bool given = _loadout.KitsGiven != _kitSeen;
            _kitSeen = _loadout.KitsGiven;
            if (!given && !(_life && _life.Out)) return;
            _wantArm = true;
            _armAt = Time.time + ReadyDelay;
        }

        /// <summary>Départ et retour dans une manche : l'arme longue sort seule, sinon le pistolet. Pas dans la salle de préparation.</summary>
        void StepReady()
        {
            if (!Busy) _drawnFrom = null;
            if (!_wantArm || Time.time < _armAt || Busy || Pointing || LoadingScreen.Covering) return;
            _wantArm = false;
            if (!VRFPS.Combat.MatchDirector.Active || (VRFPS.Urban.City.Current && VRFPS.Urban.City.Current.IsLobby)) return;
            foreach (var h in Hands) if (HoldsAnything(h)) return;
            foreach (var l in new[] { WeaponLocation.BackRight, WeaponLocation.BackLeft, WeaponLocation.Thigh })
            {
                if (!_loadout.Inventory.At(l).HasValue) continue;
                if (Begin(DrawOrStow(l))) (_auto, _drawnFrom) = (true, l); // une touche pressée entre-temps attend son tour
                return;
            }
        }

        IEnumerator DrawOrStow(WeaponLocation holster)
        {
            if (MainItem is ItemId held)
            {
                bool same = _homeOf == held && _home == holster;
                yield return Stow();
                if (same || MainItem.HasValue) yield break;
            }
            var gun = GunHand;
            if (HoldsAnything(gun)) { Say("Main prise (G pour lâcher)"); yield break; }
            if (!_loadout.Inventory.At(holster).HasValue) { Say("Étui vide"); yield break; }
            var arm = ArmFor(holster, gun);
            if (HoldsAnything(arm)) arm = gun; // ce bras porte un objet : l'autre passe par-dessus la tête
            yield return ReachHolster(arm, holster);
            _pad.SetGrip(arm, true);
            yield return null; // l'arme est dans la main avant que celle-ci reparte
            if (_loadout.HandFree(arm)) yield break;
            _home = holster;
            _homeOf = MainItem ?? ItemId.None;
            if (arm == gun) yield return BringOut(gun, holster);
            else
            {
                _passing = true;
                yield return BringOut(arm, holster, Passing(arm));
                yield return PassTo(arm, gun);
                _passing = false;
                foreach (var h in Hands) Rest(h, 0.18f);
                yield return Until(() => _reach[(int)gun].Elapsed > 0.1f, 0.3f);
            }
            yield return Support();
        }

        /// <summary>L'arme vient d'arriver dans la main de tir : la mettre devant soi, puis la main de soutien.</summary>
        IEnumerator TakeInHands(HandSide gun)
        {
            Rest(gun, 0.2f);
            yield return Until(() => _view && _reach[(int)gun].Elapsed > 0.22f, 0.5f);
            yield return Support();
        }

        IEnumerator Support()
        {
            if (!_view || MainGrip?.BarrelHand != null) yield break;
            var h = FreeHand;
            if (HoldsAnything(h)) yield break;
            _pad.SetGrip(h, false);
            yield return MoveHand(h, () => OnShownWeapon(h, _supportLocal), 0.15f);
            _pad.SetGrip(h, true);
            if (_loadout.HandFree(h)) _pad.SetGrip(h, false);
            Rest(h, 0.05f);
        }

        void DropSupport()
        {
            var h = FreeHand;
            if (!_loadout.HandFree(h)) _pad.SetGrip(h, false);
        }

        WeaponLocation? FreeHolster(WeaponId model)
        {
            if (_homeOf == MainItem && _home is WeaponLocation home && Free(home)) return home;
            foreach (var l in new[] { WeaponLocation.BackRight, WeaponLocation.BackLeft, WeaponLocation.Thigh }) if (Free(l)) return l;
            return null;
            bool Free(WeaponLocation l) => WeaponInventory.Accepts(l, model) && !_loadout.Inventory.At(l).HasValue;
        }

        IEnumerator Stow()
        {
            if (!(MainItem is ItemId item) || !_view) yield break;
            if (!(FreeHolster(_view.Id) is WeaponLocation to)) { Say("Aucun étui libre (G pour lâcher)"); yield break; }
            var gun = GunHand;
            DropSupport();
            var arm = ArmFor(to, gun);
            if (arm != gun && !HoldsAnything(arm))
            {
                _passing = true;
                _pad.SetGrip(arm, false);
                SetGoal(gun, Passing(gun), 0.18f);
                yield return PassTo(gun, arm);
                _passing = false;
                if (MainGrip?.GripHand == arm) { Rest(gun, 0.25f); gun = arm; }
            }
            yield return PutBack(gun, to);
            _pad.SetGrip(gun, false);
            _home = null;
            _homeOf = ItemId.None;
            yield return Until(() => !_loadout.Held.Holds(item), 0.5f);
        }

        /// <summary>G : ouvre les deux mains.</summary>
        public void Drop()
        {
            if (Later(Drop) || Busy || !Ready) return;
            if (!_second) _pad.SetGrip(FreeHand, false); // une arme par main : d'abord celle de la main forte
            _pad.SetGrip(GunHand, false);
            foreach (var h in Hands) Rest(h);
        }

        // ---------- Recharger, armer ----------

        /// <summary>Change le chargeur, ou remplit le tube, tout seul (tirer : s'arrête là). Les joueurs passent par <see cref="ReloadByHand"/>, au clavier comme au doigt.</summary>
        public void Reload()
        {
            if (!_view || Later(Reload)) return;
            _stopLoading = false;
            Begin(WeaponCatalog.Get(_view.Id).Feed == FeedKind.TubeShells ? LoadTube() : ChangeMagazine());
        }

        IEnumerator ChangeMagazine()
        {
            var view = _view;
            var item = view.Item;
            var h = FreeHand;
            var ammo = FirstMag();
            DropSupport();
            if (HoldsAnything(h) && !_chest.Carries(h)) { Say("Main prise (E pour poser)"); yield break; }
            if (_wells.IsInserted(item))
            {
                int left = _mags.Mirror.LoadedRounds(item);
                if (!Creative && StockMags().Count == 0) { Say("Plus de chargeur"); yield return Support(); yield break; }
                var zone = MagazineBase(view);
                yield return MoveHand(h, () => OnShownWeapon(h, zone));
                yield return GripMagazine(h);
                if (_chest.Carries(h))
                {
                    var old = _chest.CarriedMag(h).Type;
                    if (left > 0) yield return MoveHand(h, () => OnBody(PouchPoint(old)));
                    else yield return MoveHand(h, () => OnShownWeapon(h, zone + Vector3.down * 0.25f)); // vide : il tombe
                    _pad.SetGrip(h, false);
                    yield return Until(() => !_chest.Carries(h) && _mags.Mirror.InHand(h) == null);
                }
                else Say("Le chargeur ne sort pas");
                _pad.SetGrip(h, false);
            }
            if (!_wells.IsInserted(item)) yield return InsertMagazine(view, h, ammo);
            yield return Until(() => Chamber == null || !Chamber.Inserted.IsNone);
            if (Chamber != null && !Chamber.Inserted.IsNone && !Chamber.ReadyToFire) yield return WorkAction();
            yield return Support();
        }

        Vector3 PouchPoint(AmmoType ammo)
        {
            var p = _chest.PouchView(ammo);
            return p ? p.position : _avatar.Head.position;
        }

        IEnumerator InsertMagazine(WeaponView view, HandSide h, AmmoType ammo)
        {
            if (!_chest.Carries(h))
            {
                yield return MoveHand(h, () => OnBody(PouchPoint(ammo)));
                _pad.SetGrip(h, true);
                yield return Until(() => _chest.HandMagView(h), 0.5f);
                yield return null;
            }
            var mag = _chest.HandMagView(h);
            _wells.Shut = false;
            if (!mag) { Say("Plus de chargeur"); yield break; }
            var below = MagazineAt(view, h, mag);
            yield return MoveHand(h, () => below(0.13f));
            yield return MoveHand(h, () => below(0.01f), 0.12f);
            yield return Until(() => _wells.IsInserted(view.Item), 0.3f);
            _pad.SetGrip(h, false);
            if (!_wells.IsInserted(view.Item)) Say("Le chargeur n'est pas entré");
        }

        IEnumerator LoadTube()
        {
            var view = _view;
            var h = FreeHand;
            DropSupport();
            if (HoldsAnything(h)) { Say("Main prise (E pour poser)"); yield break; }
            int full = MagazineLedger.TubeCapacity(view.Id);
            while (!_stopLoading && _view == view && Chamber != null && Chamber.TubeRounds < full)
            {
                if (!Creative && _mags.Mirror.ChestShells <= 0) { Say("Plus de cartouche"); break; }
                int before = Chamber.TubeRounds;
                yield return MoveHand(h, () => OnBody(_shells.BeltView ? _shells.BeltView.position : _avatar.Head.position), 0.14f);
                _pad.SetGrip(h, true);
                yield return Until(() => _mags.Mirror.ShellInHand(h), 0.5f);
                if (!_shells.Holds(h)) break;
                var port = view.transform.InverseTransformPoint(view.LoadingPort.position);
                yield return MoveHand(h, () => OnShownWeapon(h, port), 0.14f);
                yield return Until(() => Chamber == null || Chamber.TubeRounds > before, 0.6f);
                _pad.SetGrip(h, false);
                if (Chamber == null || Chamber.TubeRounds <= before) break;
            }
            _pad.SetGrip(h, false);
            yield return Support();
            if (Chamber != null && !Chamber.Chambered && Chamber.TubeRounds > 0) yield return WorkAction();
        }

        /// <summary>F : manœuvre la culasse, la pompe ou le verrou une fois.</summary>
        public void Cycle() => Begin(CycleOnce());

        IEnumerator CycleOnce()
        {
            if (!_view) yield break;
            yield return WorkAction();
            yield return Support();
        }

        /// <summary>Pompe et verrou : après le tir, le joueur manœuvre sans qu'on le demande.</summary>
        void WatchAction()
        {
            if (Fire) _stopLoading = true;
            if (!SpentByHand)
            {
                _cycleAt = -1f;
                _cycleTries = 0;
                _handTakenTold = false;
                return;
            }
            if (Busy || _cycleTries >= MaxCycleTries) { _cycleAt = -1f; return; }
            if (CarriesObject(FreeHand) || _second)
            {
                _cycleAt = -1f;
                if (!_handTakenTold) Say("Main prise (E pour poser)");
                _handTakenTold = true;
                return;
            }
            if (_cycleAt < 0f) _cycleAt = Time.time + 0.2f;
            else if (Time.time >= _cycleAt)
            {
                _cycleAt = -1f;
                _cycleTries++;
                _auto = Begin(CycleAfterShot());
            }
        }

        /// <summary>Douille tirée encore dans la chambre d'une arme qui se manœuvre à la main.</summary>
        bool SpentByHand => Chamber is ChamberState c && c.Spent && ActionRules.CyclesByHand(_view.Id);

        IEnumerator CycleAfterShot()
        {
            yield return WorkAction();
            yield return Until(() => !SpentByHand, 0.5f); // réponse de l'hôte
            if (SpentByHand && _cycleTries >= MaxCycleTries) Say("Culasse à manœuvrer");
            yield return Support();
        }

        IEnumerator WorkAction()
        {
            var view = _view;
            if (!view || !view.ActionMoving) yield break;
            var rule = ActionRules.For(view.Id);
            var h = FreeHand;
            if (!ActionRules.CyclesByHand(view.Id) && Chamber != null && Chamber.BoltLocked)
            {
                BoltCatch();
                yield return Until(() => Chamber == null || !Chamber.BoltLocked);
                yield break;
            }
            if (ActionRules.CyclesByHand(view.Id) && !ActionRules.BoltAction(view.Id))
            {
                yield return Support(); // la pompe est le garde-main
                float travel = 0f;
                SetGoal(h, () => OnWeapon(h, _supportLocal + Vector3.back * travel), 0f);
                yield return Sweep(0.12f, k => travel = k * (rule.MaxTravel + ActionRules.PumpDeadZone + 0.01f));
                yield return null;
                yield return Sweep(0.12f, k => travel = (1f - k) * (rule.MaxTravel + ActionRules.PumpDeadZone + 0.01f));
                yield return null;
                yield break;
            }
            DropSupport();
            if (HoldsAnything(h) || !view.ActionZone) yield break;
            Physics.SyncTransforms(); // sinon la zone est encore où l'arme était au dernier pas de physique : à côté, en tournant
            var rest = view.transform.InverseTransformPoint(view.ActionZone.bounds.center);
            yield return MoveHand(h, () => OnShownWeapon(h, rest));
            // L'arme peut encore bouger sous la main (mur, regard qui passe sur un écran) : ne fermer la main que dessus.
            yield return Until(() =>
            {
                Physics.SyncTransforms();
                return !view || view.ActionDistance(_avatar.Hand(h).position) < GripModel.ContactTolerance * 0.7f;
            }, 0.6f);
            if (!view) yield break;
            _pad.SetGrip(h, true);
            if (!_action.Holds(h)) { _pad.SetGrip(h, false); Say("Culasse hors d'atteinte"); yield break; }
            if (ActionRules.BoltAction(view.Id))
            {
                var axis = view.transform.InverseTransformPoint(view.BoltLift ? view.BoltLift.position : view.transform.position);
                float lift = 0f, back = 0f, fullLift = rule.LiftDeg + 5f, fullBack = rule.MaxTravel + 0.01f;
                SetGoal(h, () => OnShownWeapon(h, DesktopAim.BoltPalm(rest, axis, lift, back)), 0f);
                yield return Sweep(0.12f, k => lift = k * fullLift);
                yield return Sweep(0.14f, k => back = k * fullBack);
                yield return null;
                yield return Sweep(0.14f, k => back = (1f - k) * fullBack);
                yield return Sweep(0.12f, k => lift = (1f - k) * fullLift);
                yield return null;
                yield return null;
            }
            else
            {
                var axis = view.ActionAxis;
                yield return MoveHand(h, () => OnShownWeapon(h, rest + axis * (rule.MaxTravel + 0.02f)), 0.14f);
            }
            _pad.SetGrip(h, false);
            yield return Until(() => !_action.IsOpen(view.Item), 0.5f);
        }

        static IEnumerator Sweep(float seconds, Action<float> at)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) { at(t / seconds); yield return null; }
            at(1f);
            yield return null;
        }

        // ---------- Prendre, poser ----------

        /// <summary>E : tend la main vers ce qui est au milieu de l'image et le prend ; avec un objet en main, le pose.</summary>
        public void Interact()
        {
            if (!Ready || Later(Interact)) return;
            foreach (var h in Hands)
                if (_loadout.HandFree(h) && HoldsAnything(h)) { Begin(PutAway(h)); return; }
            if (AimedScreen is PointerScreen s && s) { FlatMenu.Current.Use(s); return; }
            Begin(ReachOut());
        }

        float _hintAt;
        bool _hint;

        /// <summary>Quelque chose à prendre au milieu de l'image, à portée de main (l'écran n'a pas de réticule).</summary>
        public bool CanTake
        {
            get
            {
                if (!Ready || Busy || Bagging || Inspecting || _frozen || CarriesObject(HandSide.Left) || CarriesObject(HandSide.Right)) return false;
                if (Time.time < _hintAt) return _hint;
                _hintAt = Time.time + 0.2f;
                Target(out _, out _hint, out string name);
                if (name != _hintName) (_hintName, TakeWhat) = (name, name == null ? "prendre" : "prendre : " + PickRules.InSentence(name));
                return _hint;
            }
        }

        string _hintName;
        /// <summary>« prendre : fusil à pompe », pour ce que montre <see cref="CanTake"/>.</summary>
        public string TakeWhat { get; private set; } = "prendre";

        float _doorAt;
        string _doorHint;

        /// <summary>« ouvrir » ou « fermer » : le battant au milieu de l'image ; null s'il n'y en a pas. Rien par une ouverture déjà libre.</summary>
        public string DoorHint
        {
            get
            {
                if (!Ready || Busy || Bagging || Inspecting || _frozen || CanTake || CarriesObject(HandSide.Left) || CarriesObject(HandSide.Right)) return null;
                if (Time.time < _doorAt) return _doorHint;
                _doorAt = Time.time + 0.2f;
                int i = AimedDoor(out _, out bool leaf);
                return _doorHint = i < 0 || !leaf ? null : VRFPS.Urban.CityOpenings.StateOf(i) == LeafState.Open ? "fermer" : "ouvrir";
            }
        }

        int AimedDoor(out Vector3 point, out bool leaf) => VRFPS.Urban.CityOpenings.Aimed(Eye.position, Eye.rotation * Vector3.forward, HandReach, out point, out leaf);

        /// <summary>Pousse ou tire un battant, de la main libre.</summary>
        IEnumerator UseDoor(int door, Vector3 point)
        {
            bool armed = MainItem.HasValue;
            var h = armed ? FreeHand : GunHand;
            if (armed) DropSupport();
            yield return MoveHand(h, () => new Pose(point, Upright(h, Eye.rotation)), 0.12f);
            VRFPS.Urban.CityOpenings.Toggle(door);
            _doorAt = 0f;
            yield return new WaitForSeconds(0.12f);
            if (armed) yield return Support();
        }

        Vector3? Target(out bool weapon) => Target(out weapon, out _, out _);

        static readonly Dictionary<WeaponId, (Vector3 back, Vector3 front)> s_lengths = new Dictionary<WeaponId, (Vector3, Vector3)>();

        /// <summary>De la crosse au bout du canon, dans le repère de l'arme.</summary>
        static (Vector3 back, Vector3 front) LengthOf(WeaponView v)
        {
            if (s_lengths.TryGetValue(v.Id, out var found)) return found;
            var b = WeaponDisplay.LocalBounds(v);
            return s_lengths[v.Id] = (new Vector3(b.center.x, b.center.y, b.min.z), new Vector3(b.center.x, b.center.y, b.max.z));
        }

        /// <summary>
        /// Point à toucher au milieu de l'image : arme, viseur ou chargeur à portée, sinon le décor ; null si trop loin. Une arme se vise n'importe
        /// où sur sa longueur, la main va toujours à sa poignée.
        /// </summary>
        Vector3? Target(out bool weapon, out bool thing, out string name)
        {
            var eye = Eye;
            var dir = eye.rotation * Vector3.forward;
            Vector3? best = null;
            float bestOff = PickRadius;
            bool bestWeapon = false;
            string bestName = null;
            float wall = LookHit(eye, HandReach, QueryTriggerInteraction.Ignore, out var hit) ?? HandReach;
            void Consider(Vector3 p, bool isWeapon, string what, Vector3 from, Vector3 to)
            {
                if ((p - eye.position).sqrMagnitude > HandReach * HandReach) return;
                float off = PickRules.Off(eye.position, dir, from, to, out float along);
                if (along < 0.1f || along > Mathf.Min(HandReach, wall + 0.4f) || off >= bestOff) return;
                best = p;
                bestOff = off;
                bestWeapon = isWeapon;
                bestName = what;
            }
            void Small(Vector3 p, string what) => Consider(p, false, what, p, p);
            void Gun(Vector3 grip, WeaponView v, WeaponId id)
            {
                var (back, front) = v ? LengthOf(v) : default;
                Consider(grip, true, WeaponCatalog.Get(id).DisplayName, v ? v.transform.TransformPoint(back) : grip, v ? v.transform.TransformPoint(front) : grip);
            }
            foreach (var r in WeaponRack.All)
                for (int i = 0; r && i < r.Slots.Length; i++) if (r.Slots[i]) Gun(r.Slots[i].position, r.CopyOf((WeaponId)i), (WeaponId)i);
            foreach (var l in OpticLocker.All)
                for (int i = 0; l && i < l.Slots.Length; i++) if (l.Slots[i]) Small(l.Slots[i].position, WeaponCatalog.OpticName(l.Holds[i]));
            foreach (var r in MagazineRack.All)
                for (int i = 0; r && i < r.Slots.Length; i++) if (r.Slots[i]) Small(r.Slots[i].position, WeaponCatalog.MagazineName(MagazineRack.Types[i]));
            foreach (var (at, half, item) in VRFPS.Urban.LootDirector.Seen(eye.position)) Consider(at, item.Kind == LootKind.Weapon, item.Name, at - half, at + half);
            foreach (var at in VRFPS.Urban.CassetteHunt.Seen(eye.position)) Small(at, VRFPS.Urban.CassetteHunt.Name);
            foreach (var w in DroppedWeapon.On(_avatar.NetworkManager)) if (w.View && w.View.GripPoint) Gun(w.View.GripPoint.position, w.View, w.Id);
            foreach (var m in DroppedMagazine.On(_avatar.NetworkManager)) Small(m.Body ? m.Body.bounds.center : m.transform.position, WeaponCatalog.MagazineName(m.Type));
            foreach (var o in VRFPS.Sights.DroppedOptic.On(_avatar.NetworkManager)) Small(o.transform.position, WeaponCatalog.OpticName(o.Type));
            weapon = bestWeapon;
            name = bestName;
            thing = best.HasValue;
            if (best.HasValue) return best;
            return hit.collider ? hit.point : (Vector3?)null;
        }

        /// <param name="with">Main demandée ; null : la main libre, l'arme tenue étant d'abord rangée si c'en est une autre.</param>
        IEnumerator ReachOut(HandSide? with = null)
        {
            var seen = Target(out bool weapon, out bool thing, out _);
            if (!thing && AimedDoor(out var leafAt, out _) is int door && door >= 0) { yield return UseDoor(door, leafAt); yield break; }
            if (!thing && AimedFurniture(out var grip) is int piece && piece >= 0) { yield return Topple(with ?? (MainItem.HasValue ? FreeHand : GunHand), piece, grip); yield break; }
            if (!(seen is Vector3 point)) { Say("Rien à portée"); yield break; }
            if (thing && VRFPS.Urban.LootDirector.BoxAt(point, 0.02f) is int box && box >= 0) { yield return FillView(box); yield break; }
            if (weapon && MainItem.HasValue && !with.HasValue)
            {
                yield return Stow();
                if (MainItem.HasValue) yield break;
            }
            var h = with ?? (MainItem.HasValue ? FreeHand : GunHand);
            if (MainItem.HasValue) DropSupport();
            yield return MoveHand(h, () => new Pose(point, Upright(h, Eye.rotation)), 0.2f);
            _pad.SetGrip(h, true);
            yield return null;
            if (!_loadout.HandFree(h))
            {
                _home = null;
                _homeOf = ItemId.None;
                yield return TakeInHands(h);
                yield break;
            }
            if (_rail.Carried(h).HasValue) { yield return PutAway(h); yield break; } // monté si l'arme n'en a pas, sinon rangé
            if (_chest.Carries(h) && MagazineRack.AnyNear(point, _chest.CarriedMag(h).Type, 0.02f)) { yield return Pocket(h); yield break; }
            if (HoldsAnything(h)) { Say("Main prise"); yield break; }
            _pad.SetGrip(h, false);
            yield return new WaitForSeconds(0.15f); // bouton ou caisse : le contact suffit
            if (MainItem.HasValue) yield return Support();
        }

        /// <summary>Chargeur pris au râtelier : dans sa poche ; sans poche pour lui, ou pleine, dans l'inventaire ; sinon il retourne au râtelier.</summary>
        IEnumerator Pocket(HandSide h)
        {
            yield return Until(() => !_chest.Carries(h) || !_mags.Mirror.CanTakeFromRack(_chest.CarriedMag(h).Type, h), 0.6f); // l'hôte a donné le sien
            if (!_chest.Carries(h)) { _pad.SetGrip(h, false); yield break; }
            var type = _chest.CarriedMag(h).Type;
            bool pouch = false;
            foreach (var p in _mags.Pouches) pouch |= p.Type == type;
            if (pouch && _mags.Mirror.PouchCount(type) < ChestLayout.PouchCapacity) { yield return PutAway(h); yield break; }
            Say(WeaponCatalog.MagazineName(type) + (_bag.StoreHeldMag(h) ? " : dans l'inventaire" : " : plus de place"));
            _pad.SetGrip(h, false);
            yield return null;
            if (MainItem.HasValue) yield return Support();
        }

        /// <summary>Objet en main : viseur sur le rail libre de l'arme, chargeur dans sa poche, sinon là où l'on regarde.</summary>
        IEnumerator PutAway(HandSide h)
        {
            if (_rail.Carried(h) is Optic optic && _view && OpticRules.Fits(_loadout.Inventory.Get(_view.Item), optic))
            {
                var local = _view.MountPose(optic, WeaponCatalog.Get(_view.Id).RailDefault).position;
                yield return MoveHand(h, () =>
                {
                    var at = OnShownWeapon(h, local);
                    return new Pose(at.position - _rail.CarriedOffset(h), at.rotation);
                });
            }
            else if (_rail.Carried(h) is Optic spare && _bag.StoreOptic(spare)) { _rail.HandOff(h); Say(DesktopOverlay.NameOf(spare) + " : rangé"); }
            else if (_chest.Carries(h)) { var type = _chest.CarriedMag(h).Type; yield return MoveHand(h, () => OnBody(PouchPoint(type))); }
            else if (Target(out _) is Vector3 p) yield return MoveHand(h, () => new Pose(p + Vector3.up * 0.05f, Eye.rotation));
            _pad.SetGrip(h, false);
            yield return null;
            if (MainItem.HasValue) yield return Support();
        }

        /// <summary>T : retire le viseur de l'arme ; il reste dans la main libre.</summary>
        public void RemoveOptic()
        {
            if (!Later(RemoveOptic)) Begin(TakeOptic());
        }

        IEnumerator TakeOptic()
        {
            var optic = _view && _optics ? _optics.OpticOn(_view.Item) : null;
            if (!optic) { Say("Pas de viseur sur l'arme"); yield break; }
            var h = FreeHand;
            DropSupport();
            if (HoldsAnything(h)) yield break;
            var at = _view.transform.InverseTransformPoint(optic.LensCenter ? optic.LensCenter.position : optic.transform.position);
            yield return MoveHand(h, () => OnShownWeapon(h, at));
            _pad.SetGrip(h, true);
            yield return null;
            if (!_rail.Busy(h)) { _pad.SetGrip(h, false); Say("Viseur hors d'atteinte"); yield return Support(); yield break; }
            yield return MoveHand(h, () => OnShownWeapon(h, at + Vector3.up * 0.25f), 0.2f);
        }
    }
}
