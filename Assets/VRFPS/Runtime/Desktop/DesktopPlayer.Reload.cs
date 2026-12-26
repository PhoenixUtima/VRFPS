using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Desktop
{
    public enum ReloadStep { None, TakeOut, Insert, Action }

    /// <summary>
    /// Rechargement à la souris, avec les mêmes gestes qu'au casque : l'arme s'incline dans la main, on tire le chargeur dehors ; vide, il tombe,
    /// garni il reste en main, on voit ses balles : on le remet, ou on en amène un autre dans le puits, on tire la culasse, et l'arme reprend sa place d'elle-même. La main libre suit la souris ; les prises sont les vraies.
    /// </summary>
    public partial class DesktopPlayer
    {
        /// <summary>Pointeur sur l'image (pixels, y vers le bas) et bouton tenu : vue de près et rechargement.</summary>
        public Vector2 Pointer;
        public bool PointerHeld;

        public bool Reloading { get; private set; }
        /// <summary>Ce que le joueur doit faire maintenant.</summary>
        public ReloadStep Step { get; private set; }
        bool _stopReload;
        /// <summary>Course de culasse demandée par la souris, 0 à 1 (affichage).</summary>
        public float Pull { get; private set; }

        /// <summary>Distance à l'écran où un objet amené près de sa place y va seul (part de la hauteur).</summary>
        const float SnapShare = 0.085f;

        public void ReloadByHand()
        {
            if (Reloading) { StopReload(); return; }
            if (!_view || Later(ReloadByHand)) return;
            Begin(ReloadView());
        }

        /// <summary>Referme la vue, l'arme comme elle est.</summary>
        public void StopReload() => _stopReload = true;

        /// <summary>Balles des chargeurs qu'il reste (le premier est celui qu'on prendra), ou cartouches de la cartouchière, une entrée chacune.</summary>
        public List<int> Stock()
        {
            if (!LoadsShells) return StockMags().ConvertAll(m => m.rounds);
            var all = new List<int>();
            int n = Creative ? 8 : Mathf.Min(16, _mags.Mirror.ChestShells);
            for (int i = 0; i < n; i++) all.Add(1);
            return all;
        }

        /// <summary>Chargeurs qui vont dans cette arme, sorte et balles, les plus garnis d'abord (créatif : un de chaque, celui d'origine d'abord).</summary>
        public List<(AmmoType type, int rounds)> StockMags()
        {
            var all = new List<(AmmoType type, int rounds)>();
            if (!_view || LoadsShells) return all;
            foreach (var type in WeaponCatalog.MagazinesFor(_view.Id))
                if (Creative) all.Add((type, WeaponCatalog.MagazineCapacity(type)));
                else foreach (var m in _mags.Mirror.PouchMags(type)) all.Add((type, m.Rounds));
            if (!Creative) all.Sort((a, b) => b.rounds.CompareTo(a.rounds));
            return all;
        }

        /// <summary>Le chargeur qu'on prend sans choisir.</summary>
        AmmoType FirstMag()
        {
            var all = StockMags();
            return all.Count > 0 ? all[0].type : WeaponCatalog.Get(_view.Id).Ammo;
        }

        /// <summary>Celui que montre la souris dans la rangée ; à défaut, le premier.</summary>
        AmmoType PointedMag()
        {
            var all = StockMags();
            for (int i = 0; i < all.Count; i++)
            {
                var r = StockRect(i, all.Count, Cam.pixelWidth, Cam.pixelHeight);
                if (Pointer.x >= r.xMin - 3f && Pointer.x <= r.xMax + 3f) return all[i].type;
            }
            return FirstMag();
        }

        public bool LoadsShells => _view && WeaponCatalog.Get(_view.Id).Feed == FeedKind.TubeShells;

        /// <summary>Case d'un chargeur (ou d'une cartouche) à l'écran, y vers le bas.</summary>
        public static Rect StockRect(int index, int count, float width, float height)
        {
            float w = Mathf.Min(height * 0.085f, width * 0.8f / Mathf.Max(1, count)), h = height * 0.11f;
            return new Rect(width * 0.5f + (index - count * 0.5f) * w + 3f, height * 0.83f, w - 6f, h);
        }

        Camera Cam => _inputs.Head.GetComponent<Camera>();

        /// <summary>Pièce à attraper ou à viser à cette étape, à l'écran ; null : rien à y montrer.</summary>
        public Rect? StepRect()
        {
            if (!Reloading || !_view) return null;
            switch (Step)
            {
                case ReloadStep.TakeOut: return Grown(ScreenRect(_view.ShownMagazine ? _view.ShownMagazine.transform : _view.MagWell, 4f));
                case ReloadStep.Insert: return Grown(PointRect(LoadsShells ? _view.LoadingPort.position : _view.MagWell.position));
                case ReloadStep.Action: return Grown(LoadsShells || !_view.ActionZone ? PointRect(_view.transform.TransformPoint(_supportLocal)) : ZoneRect(_view.ActionZone));
                default: return null;
            }
        }

        /// <summary>Assez grande pour la souris, davantage pour un doigt.</summary>
        Rect? Grown(Rect? r)
        {
            if (!(r is Rect q)) return null;
            float least = Cam.pixelHeight * (TouchControls.Wanted ? 0.13f : 0.075f), w = Mathf.Max(q.width, least), h = Mathf.Max(q.height, least);
            return new Rect(q.center.x - w * 0.5f, q.center.y - h * 0.5f, w, h);
        }

        Rect? PointRect(Vector3 world)
        {
            var p = Cam.WorldToScreenPoint(world);
            return p.z <= 0f ? (Rect?)null : new Rect(p.x, Cam.pixelHeight - p.y, 0f, 0f);
        }

        Rect? ZoneRect(Collider zone)
        {
            Physics.SyncTransforms();
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            var b = zone.bounds;
            for (int i = 0; i < 8; i++)
            {
                var p = Cam.WorldToScreenPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                if (p.z <= 0f) return null;
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return new Rect(min.x, Cam.pixelHeight - max.y, max.x - min.x, max.y - min.y);
        }

        /// <summary>Point sous la souris, à la profondeur de cet endroit de l'arme.</summary>
        Vector3 UnderPointer(Vector3 weaponLocal)
        {
            var eye = Eye;
            float depth = Mathf.Max(0.2f, Vector3.Dot(_weapon.position + _weapon.rotation * weaponLocal - eye.position, eye.rotation * Vector3.forward));
            return Cam.ScreenToWorldPoint(new Vector3(Pointer.x, Cam.pixelHeight - Pointer.y, depth));
        }

        bool PointerNear(Vector3 weaponLocal)
        {
            var p = Cam.WorldToScreenPoint(_weapon.position + _rig.WallShift(_view) + _weapon.rotation * weaponLocal);
            return p.z > 0f && Vector2.Distance(p, new Vector2(Pointer.x, Cam.pixelHeight - Pointer.y)) < Cam.pixelHeight * SnapShare;
        }

        bool Going(WeaponView view) => !_stopReload && !_frozen && view && _view == view;

        /// <summary>La main libre attend en bas de l'image, sans cacher l'arme.</summary>
        void WaitBelow(HandSide h) => SetGoal(h, () =>
        {
            var eye = Eye;
            return new Pose(eye.position + eye.rotation * new Vector3(h == HandSide.Left ? -0.24f : 0.24f, -0.34f, 0.40f), Upright(h, eye.rotation * Quaternion.Euler(-35f, 0f, 0f)));
        }, 0.18f);

        /// <summary>Attend que la souris prenne ce qui est à cette place.</summary>
        IEnumerator Press(WeaponView view, Func<Rect?> where, Func<bool> or = null, bool held = false)
        {
            bool was = !held; // un bouton déjà tenu ne compte pas
            if (held && PointerHeld) yield break;
            while (Going(view) && !(or != null && or()))
            {
                if (PointerHeld && !was && where() is Rect r && r.Contains(Pointer)) yield break;
                was = PointerHeld;
                yield return null;
            }
        }

        IEnumerator ReloadView()
        {
            var view = _view;
            var item = view.Item;
            var h = FreeHand;
            bool tube = LoadsShells;
            _stopReload = false;
            DropSupport();
            if (HoldsAnything(h)) { Say("Main prise (E pour poser)"); yield return Support(); yield break; }
            if (Stock().Count == 0 && (tube || (_wells.IsInserted(item) && _mags.Mirror.LoadedRounds(item) == 0))) { Say(tube ? "Plus de cartouche" : "Plus de chargeur"); yield return Support(); yield break; }
            if (tube && Chamber != null && Chamber.TubeRounds >= MagazineLedger.TubeCapacity(view.Id) && Chamber.Chambered) { Say("Déjà plein"); yield return Support(); yield break; }
            Inspecting = false;
            Reloading = true;
            WaitBelow(h);
            yield return Until(() => _inspect >= 1f, 1f);
            if (tube) yield return ShellsByHand(view, h);
            else yield return MagazineByHand(view, h);
            yield return Until(() => Chamber == null || tube || !Chamber.Inserted.IsNone, 0.5f);
            while (Going(view) && Chamber != null && !Chamber.ReadyToFire && (tube ? Chamber.TubeRounds > 0 : !Chamber.Inserted.IsNone && _mags.Mirror.LoadedRounds(item) > 0))
                yield return PullByHand(view, h);
            Step = ReloadStep.None;
            Reloading = false;
            yield return Until(() => _inspect <= 0.1f, 0.4f);
            yield return Support();
        }

        IEnumerator MagazineByHand(WeaponView view, HandSide h)
        {
            var item = view.Item;
            AmmoType? chosen = null;
            while (Going(view) && _wells.IsInserted(item))
            {
                Step = ReloadStep.TakeOut;
                yield return Press(view, StepRect);
                if (!Going(view)) yield break;
                bool loaded = _mags.Mirror.LoadedRounds(item) > 0;
                var zone = MagazineBase(view);
                yield return MoveHand(h, () => OnShownWeapon(h, zone), 0.1f);
                yield return GripMagazine(h);
                if (!_chest.Carries(h)) { _pad.SetGrip(h, false); Say("Le chargeur ne sort pas"); WaitBelow(h); continue; }
                if (loaded)
                {
                    yield return MoveHand(h, () => OnShownWeapon(h, zone + Vector3.down * 0.14f), 0.14f);
                    yield return HoldMagazine(view, h, x => chosen = x);
                    if (_wells.IsInserted(item)) yield break; // le même est revenu : rien n'a changé
                    continue;
                }
                // Il sort du puits, puis suit la souris jusqu'à ce qu'on le lâche.
                var start = Pointer;
                SetGoal(h, () => new Pose(UnderPointer(zone), OnShownWeapon(h, zone).rotation), 0.06f);
                while (Going(view) && PointerHeld) yield return null;
                if (Vector2.Distance(start, Pointer) < Cam.pixelHeight * SnapShare) // simple clic : il tombe quand même droit dessous
                    yield return MoveHand(h, () => OnShownWeapon(h, zone + Vector3.down * 0.22f), 0.12f);
                _pad.SetGrip(h, false);
                yield return Until(() => !_chest.Carries(h) && _mags.Mirror.InHand(h) == null);
                WaitBelow(h);
            }
            while (Going(view) && !_wells.IsInserted(item))
            {
                Step = ReloadStep.Insert;
                if (Stock().Count == 0) { Say("Plus de chargeur"); _stopReload = true; yield break; }
                yield return Press(view, FirstStock, null, chosen.HasValue);
                if (!Going(view)) yield break;
                var ammo = chosen ?? PointedMag();
                bool quick = chosen.HasValue; // touché puis relâché pendant que l'autre se rangeait : celui-ci vient seul
                chosen = null;
                yield return MoveHand(h, () => OnBody(PouchPoint(ammo)), 0.12f);
                _pad.SetGrip(h, true);
                yield return Until(() => _chest.HandMagView(h), 0.5f);
                yield return null;
                var mag = _chest.HandMagView(h);
                if (!mag) { _pad.SetGrip(h, false); WaitBelow(h); continue; }
                yield return SlideIn(view, h, mag, quick && !PointerHeld);
                if (!_wells.IsInserted(item)) yield return MoveHand(h, () => OnBody(PouchPoint(ammo)), 0.15f); // lâché à côté : il retourne dans sa poche
                _pad.SetGrip(h, false);
                yield return Until(() => !_chest.Carries(h));
                WaitBelow(h);
            }
        }

        /// <summary>La main se ferme sur le chargeur engagé, pour le sortir.</summary>
        IEnumerator GripMagazine(HandSide h)
        {
            _wells.Wanted = _wells.Shut = true;
            _pad.SetGrip(h, true);
            yield return null;
            _wells.Wanted = false;
        }

        /// <summary>Talon du chargeur engagé (repère de l'arme) : c'est par là qu'on le tire.</summary>
        Vector3 MagazineBase(WeaponView view)
        {
            var type = _mags.Mirror.InsertedType(view.Item, view.Id) ?? WeaponCatalog.Get(view.Id).Ammo;
            float height = _chest.MagazinePrefabs[(int)type] ? _chest.MagazinePrefabs[(int)type].Height : 0.12f;
            if (view.ShownMagazine && view.ShownMagazine.GetComponentInChildren<MagazineWindow>(true))
                return view.transform.InverseTransformPoint(view.ShownMagazine.transform.TransformPoint(Vector3.down * (height - ChestRig.BaseHold)));
            Physics.SyncTransforms();
            var b = view.MagZone.bounds;
            return view.transform.InverseTransformPoint(b.center) + Quaternion.Inverse(view.transform.rotation) * view.MagWell.rotation * Vector3.down * 0.02f;
        }

        /// <summary>Droit sous la souris ; arrivé près du puits, il y entre.</summary>
        IEnumerator SlideIn(WeaponView view, HandSide h, MagazineView mag, bool now = false)
        {
            var item = view.Item;
            var below = MagazineAt(view, h, mag);
            var well = view.transform.InverseTransformPoint(view.MagWell.position);
            _wells.Shut = false;
            bool snapped = now;
            float since = Time.time;
            SetGoal(h, () =>
            {
                var seat = below(snapped ? Mathf.Lerp(0.09f, 0.01f, (Time.time - since) / 0.14f) : 0.09f);
                if (snapped) return seat;
                var free = below(0f);
                var mouth = _weapon.position + _rig.WallShift(view) + _weapon.rotation * well;
                return new Pose(free.position + UnderPointer(well) - mouth, free.rotation);
            }, 0.12f);
            while (Going(view) && PointerHeld && !snapped && !_wells.IsInserted(item))
            {
                if (PointerNear(well)) { snapped = true; since = Time.time; SetGoal(h, _reach[(int)h].Goal, 0.05f); }
                yield return null;
            }
            if (snapped) yield return Until(() => _wells.IsInserted(item), 0.6f);
        }

        /// <summary>Chargeur garni sorti, tenu devant soi par le talon, flanc vers soi (repère de l'œil ; x du côté de la main de tir).</summary>
        static readonly Vector3 ShownAt = new Vector3(-0.09f, 0.015f, 0.34f);

        /// <summary>Le chargeur sorti, à l'écran, tant qu'on le regarde ; null sinon.</summary>
        public Rect? HeldMagRect() => _lookingAt ? Grown(ScreenRect(_lookingAt.transform, 6f)) : null;
        MagazineView _lookingAt;

        /// <summary>
        /// On voit ses balles. Le toucher ou le glisser vers l'arme : il y retourne ; toucher un chargeur de la rangée : il va au plastron et
        /// l'autre vient. S'arrêter là : il retourne dans l'arme.
        /// </summary>
        IEnumerator HoldMagazine(WeaponView view, HandSide h, Action<AmmoType> choose)
        {
            var item = view.Item;
            var mag = _chest.HandMagView(h);
            if (!mag) yield break;
            var hand = _avatar.Hand(h);
            var rel = new Pose(Quaternion.Inverse(hand.rotation) * (mag.transform.position - hand.position), Quaternion.Inverse(hand.rotation) * mag.transform.rotation);
            float s = GunHand == HandSide.Right ? 1f : -1f;
            Pose Shown()
            {
                var eye = Eye;
                var rot = eye.rotation * Quaternion.Euler(6f, s > 0f ? 194f : -14f, 0f); // balles vers le canon, flanc vers soi
                var turn = rot * Quaternion.Inverse(rel.rotation);
                return new Pose(eye.position + eye.rotation * new Vector3(ShownAt.x * s, ShownAt.y + mag.Height * 0.5f, ShownAt.z) - turn * rel.position, turn);
            }
            Step = ReloadStep.Insert;
            _lookingAt = mag;
            SetGoal(h, Shown, 0.2f);
            bool was = true;
            while (Going(view) && !_wells.IsInserted(item) && _chest.Carries(h))
            {
                bool down = PointerHeld && !was;
                was = PointerHeld;
                if (down && Stock().Count > 0 && FirstStock() is Rect row && row.Contains(Pointer))
                {
                    var next = PointedMag();
                    var kind = _chest.CarriedMag(h).Type;
                    _lookingAt = null;
                    yield return MoveHand(h, () => OnBody(PouchPoint(kind)), 0.18f);
                    _pad.SetGrip(h, false);
                    yield return Until(() => !_chest.Carries(h) && _mags.Mirror.InHand(h) == null);
                    choose(next);
                    yield break;
                }
                if (down && ((HeldMagRect() is Rect m && m.Contains(Pointer)) || (StepRect() is Rect w && w.Contains(Pointer))))
                {
                    var start = Pointer;
                    while (Going(view) && PointerHeld && Vector2.Distance(start, Pointer) < Cam.pixelHeight * 0.02f) yield return null;
                    yield return SlideIn(view, h, mag, !PointerHeld); // touché sans glisser : il y va seul
                    if (!_wells.IsInserted(item)) { _wells.Shut = true; SetGoal(h, Shown, 0.15f); }
                    was = true;
                    continue;
                }
                yield return null;
            }
            _lookingAt = null;
            if (!_wells.IsInserted(item) && _chest.Carries(h))
            {
                if (_view == view && mag) yield return SlideIn(view, h, mag, true);
                if (!_wells.IsInserted(item) && _chest.CarriedMag(h) is MagazineState left) yield return MoveHand(h, () => OnBody(PouchPoint(left.Type)), 0.15f);
            }
            _pad.SetGrip(h, false);
            yield return Until(() => !_chest.Carries(h), 0.5f);
            WaitBelow(h);
        }

        Rect? FirstStock()
        {
            var cam = Cam;
            // Toute la rangée répond : celui qu'on touche (de cette sorte, le plus garni).
            int n = Stock().Count;
            if (n == 0) return null;
            Rect a = StockRect(0, n, cam.pixelWidth, cam.pixelHeight), b = StockRect(n - 1, n, cam.pixelWidth, cam.pixelHeight);
            return Rect.MinMaxRect(a.xMin, a.yMin, b.xMax, b.yMax);
        }

        IEnumerator ShellsByHand(WeaponView view, HandSide h)
        {
            int full = MagazineLedger.TubeCapacity(view.Id);
            var port = view.transform.InverseTransformPoint(view.LoadingPort.position);
            while (Going(view) && Chamber != null && Chamber.TubeRounds < full && Stock().Count > 0)
            {
                Step = ReloadStep.Insert;
                bool pump = false;
                // La pompe se prend à tout moment, dès qu'il y a une cartouche dans le tube.
                yield return Press(view, FirstStock, () =>
                {
                    pump = PointerHeld && Chamber != null && Chamber.TubeRounds > 0 && !Chamber.Chambered
                        && Grown(PointRect(view.transform.TransformPoint(_supportLocal))) is Rect r && r.Contains(Pointer);
                    return pump;
                });
                if (pump || !Going(view)) yield break;
                int before = Chamber.TubeRounds;
                yield return MoveHand(h, () => OnBody(_shells.BeltView ? _shells.BeltView.position : _avatar.Head.position), 0.1f);
                _pad.SetGrip(h, true);
                yield return Until(() => _mags.Mirror.ShellInHand(h), 0.5f);
                if (!_shells.Holds(h)) { _pad.SetGrip(h, false); WaitBelow(h); continue; }
                bool snapped = false;
                SetGoal(h, () => snapped ? OnShownWeapon(h, port) : new Pose(UnderPointer(port), OnShownWeapon(h, port).rotation), 0.1f);
                while (Going(view) && PointerHeld && !snapped) { if (PointerNear(port)) snapped = true; yield return null; }
                if (snapped)
                {
                    SetGoal(h, () => OnShownWeapon(h, port), 0.08f);
                    yield return Until(() => Chamber == null || Chamber.TubeRounds > before, 0.8f);
                }
                else yield return MoveHand(h, () => OnBody(_shells.BeltView ? _shells.BeltView.position : _avatar.Head.position), 0.15f);
                _pad.SetGrip(h, false);
                yield return Until(() => !_shells.Holds(h), 0.5f);
                WaitBelow(h);
            }
        }

        /// <summary>La souris prend la culasse (ou la pompe, le verrou) et la tire en arrière ; elle revient d'elle-même.</summary>
        IEnumerator PullByHand(WeaponView view, HandSide h)
        {
            Step = ReloadStep.Action;
            Pull = 0f;
            yield return Press(view, StepRect);
            if (!Going(view)) yield break;
            var rule = ActionRules.For(view.Id);
            bool bolt = ActionRules.BoltAction(view.Id), pump = ActionRules.CyclesByHand(view.Id) && !bolt;
            float k = 0f, length;
            Func<Pose> goal;
            if (pump)
            {
                yield return Support();
                length = rule.MaxTravel + ActionRules.PumpDeadZone + 0.01f;
                goal = () => OnWeapon(h, _supportLocal + Vector3.back * (k * length));
            }
            else
            {
                if (!view.ActionZone) { yield return WorkAction(); yield break; }
                Physics.SyncTransforms();
                var rest = view.transform.InverseTransformPoint(view.ActionZone.bounds.center);
                yield return MoveHand(h, () => OnShownWeapon(h, rest), 0.1f);
                _pad.SetGrip(h, true);
                yield return null;
                if (!_action.Holds(h)) { _pad.SetGrip(h, false); WaitBelow(h); yield break; }
                length = rule.MaxTravel + 0.02f;
                if (bolt)
                {
                    // D'abord le levier se lève, puis la culasse recule.
                    var axis = view.transform.InverseTransformPoint(view.BoltLift ? view.BoltLift.position : view.transform.position);
                    goal = () => OnShownWeapon(h, DesktopAim.BoltPalm(rest, axis, Mathf.Clamp01(k / 0.3f) * (rule.LiftDeg + 5f), Mathf.Clamp01((k - 0.3f) / 0.7f) * (rule.MaxTravel + 0.01f)));
                }
                else
                {
                    var axis = view.ActionAxis;
                    goal = () => OnShownWeapon(h, rest + axis * (k * length));
                }
            }
            SetGoal(h, goal, 0.05f);
            var grab = Pointer;
            // La souris parcourt au moins un bout d'écran visible, même pour une course de quelques centimètres.
            var back = (Vector2)(Cam.WorldToScreenPoint(view.transform.TransformPoint(Vector3.back * 0.1f)) - Cam.WorldToScreenPoint(view.transform.position));
            back = new Vector2(back.x, -back.y).normalized;
            float reach = Cam.pixelHeight * 0.13f;
            while (Going(view) && PointerHeld && k < 1f)
            {
                float wanted = Mathf.Clamp01(Vector2.Dot(Pointer - grab, back) / reach);
                k = Pull = Mathf.MoveTowards(k, wanted >= 0.97f ? 1f : wanted, Time.deltaTime / 0.10f);
                yield return null;
            }
            yield return null;
            yield return null;
            if (k < 1f || bolt || pump) // la culasse d'une arme automatique revient seule, la main ouverte
            {
                float from = k;
                yield return Sweep(k < 1f ? 0.08f : 0.22f, x => k = Pull = from * (1f - x));
                yield return null;
            }
            _pad.SetGrip(h, false);
            Pull = 0f;
            yield return Until(() => !_action.IsOpen(view.Item), 0.5f);
            if (!bolt && !pump && Chamber != null && Chamber.BoltLocked) BoltCatch();
            yield return Until(() => Chamber == null || Chamber.ReadyToFire, 0.4f);
            WaitBelow(h);
        }

        /// <summary>Pose de la main qui met le chargeur qu'elle tient à cette distance sous le puits, bien droit.</summary>
        Func<float, Pose> MagazineAt(WeaponView view, HandSide h, MagazineView mag)
        {
            // Le chargeur est fixe dans la main : la pose de la main s'en déduit.
            var hand = _avatar.Hand(h);
            var rel = new Pose(Quaternion.Inverse(hand.rotation) * (mag.transform.position - hand.position), Quaternion.Inverse(hand.rotation) * mag.transform.rotation);
            var well = view.transform.InverseTransformPoint(view.MagWell.position);
            var wellRot = Quaternion.Inverse(view.transform.rotation) * view.MagWell.rotation;
            return d =>
            {
                var rot = _weapon.rotation * wellRot;
                var handRot = rot * Quaternion.Inverse(rel.rotation);
                return new Pose(_weapon.position + _rig.WallShift(view) + _weapon.rotation * well - rot * Vector3.up * d - handRot * rel.position, handRot);
            };
        }
    }
}
