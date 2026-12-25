using System.Collections;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Player;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Inventaire à l'écran : une touche l'ouvre et le ferme (jamais la main derrière la hanche, réservée au casque), la souris y prend. Un clic
    /// équipe l'objet ; tenu, il suit la souris et se range à nouveau s'il est relâché sur le sac. La main fait les vraies prises du sac.
    /// </summary>
    public partial class DesktopPlayer
    {
        /// <summary>Sac ouvert, par rapport aux yeux : un peu à gauche, l'arme abaissée à droite.</summary>
        static readonly Vector3 BagAt = new Vector3(-0.03f, -0.02f, 0.54f);
        const float BagLean = 75f;
        /// <summary>Un clic plus court que cela sans bouger équipe ; sinon on glisse.</summary>
        const float ClickSeconds = 0.35f;

        /// <summary>L'inventaire est ouvert : la souris est libre.</summary>
        public bool Bagging => _bag && _bag.IsOpen;
        /// <summary>La souris ou le doigt attrape des objets au lieu de regarder et de tirer.</summary>
        public bool HandsOn => Inspecting || Reloading || Bagging || Filling;

        /// <summary>Referme ce qui est ouvert.</summary>
        public void LeaveHands()
        {
            if (Filling) { StopFilling(); return; }
            if (Bagging) CloseBag();
            else if (Reloading) StopReload();
            else Inspecting = false;
        }

        public bool BagEmpty => _bag && _bag.Contents.Items.Count == 0;
        bool _closeBag;

        void UseBagByKey()
        {
            if (!_bag) return;
            _bag.ByGesture = false;
            _bag.Place = () => new Pose(Eye.position + Eye.rotation * BagAt, Eye.rotation * Quaternion.Euler(-BagLean, 0f, 0f));
        }

        public void ToggleBag()
        {
            if (Bagging) { CloseBag(); return; }
            if (_frozen || !_bag || Later(ToggleBag)) return;
            Inspecting = false;
            Begin(BagView());
        }

        void CloseBag()
        {
            _closeBag = true;
            if (_bag) _bag.Close();
        }

        Ray PointerRay => Cam.ScreenPointToRay(new Vector3(Pointer.x, Cam.pixelHeight - Pointer.y, 0f));

        /// <summary>Nom de l'objet sous la souris, ou null.</summary>
        public string BagLabel
        {
            get
            {
                if (!Bagging || PointerHeld || !_bag.Target(PointerRay, out var item).HasValue || !(item is BagItem i)) return null;
                switch (i.Kind)
                {
                    case BagKind.Weapon: return WeaponCatalog.Get(i.Model).DisplayName;
                    case BagKind.Magazine: return _mags.Mirror.Magazine(i.Mag) is MagazineState m ? $"Chargeur, {m.Rounds} balles" : "Chargeur";
                    case BagKind.Shell: return "Cartouche";
                    default: return DesktopOverlay.NameOf(i.Optic);
                }
            }
        }

        /// <summary>Main à ce point du sac : retenu par rapport aux yeux, comme le sac.</summary>
        IEnumerator ReachBag(HandSide h, Vector3 world)
        {
            var at = Quaternion.Inverse(Eye.rotation) * (world - Eye.position);
            yield return MoveHand(h, () => new Pose(Eye.position + Eye.rotation * at, Upright(h, Eye.rotation)), 0.12f);
        }

        IEnumerator BagView()
        {
            var hand = MainItem.HasValue ? FreeHand : GunHand;
            _closeBag = false;
            DropSupport();
            _bag.Open();
            if (HoldsAnything(hand)) // ce qu'on portait y va
            {
                yield return ReachBag(hand, _bag.Grid.TransformPoint(new Vector3(PlayerBag.GridSize.x * 0.5f, 0.03f, -PlayerBag.GridSize.y * 0.5f)));
                _pad.SetGrip(hand, false);
                yield return null;
                if (HoldsAnything(hand)) { Say("Inventaire plein"); CloseBag(); }
            }
            bool was = true;
            while (Bagging && !_closeBag && !_frozen)
            {
                hand = MainItem.HasValue ? FreeHand : GunHand;
                WaitBelow(hand);
                Vector3? at = null;
                BagItem? item = null;
                while (Bagging && !_closeBag && !_frozen)
                {
                    bool pressed = PointerHeld && !was;
                    was = PointerHeld;
                    if (pressed && (at = _bag.Target(PointerRay, out item)).HasValue) break;
                    yield return null;
                }
                if (!at.HasValue || !Bagging) break;
                if (item?.Kind == BagKind.Weapon && MainItem.HasValue)
                {
                    yield return Stow();
                    if (MainItem.HasValue || !Bagging) continue; // aucun étui libre : dit à l'écran
                    hand = GunHand;
                }
                var from = Pointer;
                float since = Time.time;
                yield return ReachBag(hand, at.Value);
                _pad.SetGrip(hand, true);
                yield return null;
                if (!item.HasValue) { _pad.SetGrip(hand, false); continue; } // onglet ou flèche
                if (!_loadout.HandFree(hand)) // une arme : on ferme, elle vient devant soi
                {
                    _home = null;
                    _homeOf = ItemId.None;
                    _bag.Close();
                    yield return TakeInHands(hand);
                    yield break;
                }
                yield return Until(() => CarriesObject(hand), 0.3f);
                if (!CarriesObject(hand)) { _pad.SetGrip(hand, false); Say("Impossible à prendre"); continue; }
                SetGoal(hand, () => new Pose(PointerRay.GetPoint(BagAt.z - 0.05f), Upright(hand, Eye.rotation)), 0.06f);
                while (Bagging && !_frozen && PointerHeld) yield return null;
                yield return null;
                bool click = Time.time - since < ClickSeconds && Vector2.Distance(from, Pointer) < Cam.pixelHeight * 0.02f;
                if (!click && Bagging && _bag.Over(PointerRay))
                {
                    yield return ReachBag(hand, _bag.Point(PointerRay) + Eye.rotation * Vector3.back * 0.03f);
                    _pad.SetGrip(hand, false);
                    yield return null;
                    continue;
                }
                yield return Equip(hand);
                was = PointerHeld;
            }
            _bag.Close();
            yield return Support();
        }

        /// <summary>L'objet pris au sac va à sa place : viseur sur l'arme (celui qui y était rentre au sac), munitions sur le plastron.</summary>
        IEnumerator Equip(HandSide h)
        {
            if (_rail.Carried(h) is Optic optic)
            {
                bool fits = _view && WeaponCatalog.IsCompatible(_view.Id, optic);
                _rail.HandOff(h);
                _bag.StoreOptic(optic);
                if (fits) { MountOptic(optic); Say(DesktopOverlay.NameOf(optic) + " monté"); }
                else Say(_view ? "Ce viseur ne va pas sur cette arme" : "Prends d'abord une arme en main");
            }
            else if (_chest.CarriedMag(h) is MagazineState mag) yield return MoveHand(h, () => OnBody(PouchPoint(mag.Type)));
            else if (_shells.Holds(h) && _shells.BeltView) yield return MoveHand(h, () => OnBody(_shells.BeltView.position));
            _pad.SetGrip(h, false);
            yield return null;
        }
    }
}
