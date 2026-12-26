using System.Collections;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.Desktop
{
    /// <summary>Chaque bras pour lui-même : une arme par main, prendre de la main qu'on veut, déplacer un bras sans tourner la tête.</summary>
    public partial class DesktopPlayer
    {
        /// <summary>Arme de la main de tir ; à défaut la seule tenue.</summary>
        ItemId? MainItem
        {
            get
            {
                if (_loadout.SoleItem is ItemId only) return only;
                return _loadout.Loadout.Value.InHand(GunHand);
            }
        }

        GripModel MainGrip
        {
            get
            {
                var held = _loadout.Held;
                return held.Items.Count == 1 ? held.For(held.Items[0]) : held.GrippedBy(GunHand) is ItemId i ? held.For(i) : null;
            }
        }

        // ---------- Seconde arme ----------

        /// <summary>Arme de l'autre main, tenue par sa poignée, et sa pose voulue.</summary>
        WeaponView _second;
        Pose _secondPose;

        public bool Armed => Ready && _loadout.Held.Items.Count > 0;
        /// <summary>Une arme dans chaque main : deux gâchettes, pas de visée.</summary>
        public bool TwoGuns => _second;
        public bool HasOptic => _view && _optics && _optics.OpticOn(_view.Item);
        public bool HasSide => _view && _view.Side;
        /// <summary>Allume ou éteint la lampe ou le laser de l'arme.</summary>
        public void SwitchSide() { if (!_view || !_loadout.SwitchSide(_view.Item)) Say("Ni lampe ni laser sur l'arme"); }
        public bool HasBoltCatch => _view && ActionRules.HasBoltCatch(_view.Id);
        public bool InHolster(WeaponLocation l) => Ready && _loadout.Inventory.At(l).HasValue;

        void PoseSecond()
        {
            var side = Other(GunHand);
            _second = _view && !_passing && _loadout.Held.GrippedBy(side) is ItemId i && i != _view.Item ? _rig.ViewOf(i) : null;
            if (!_second) return;
            _secondPose = DesktopAim.Hip(Eye, _second.GripPoint.localPosition, _second.transform.InverseTransformPoint(_second.Muzzle.position), side == HandSide.Right, LookPoint());
            _secondPose.position += ArmShift(side);
        }

        // ---------- Bras déplacés ----------

        /// <summary>Glissement demandé à chaque bras, main gauche puis droite (parts de la hauteur de l'image) ; null : le bras suit le regard.</summary>
        public readonly Vector2?[] Arms = new Vector2?[2];
        /// <summary>Course du bras pour un glissement de la hauteur de l'image, la plus longue, et l'avancée de la main qui s'écarte (m).</summary>
        const float ArmTravel = 1.6f, ArmLimit = 0.42f, ArmForward = 0.22f, ArmSpeed = 2.6f;
        readonly Vector3[] _armShift = new Vector3[2];
        readonly bool[] _armOut = new bool[2];

        /// <summary>Ce bras est déplacé, ou revient.</summary>
        bool ArmOut(HandSide h) => _armOut[(int)h] || _armShift[(int)h].sqrMagnitude > 1e-4f;
        Vector3 ArmShift(HandSide h) => Eye.rotation * _armShift[(int)h];

        void StepReach(float dt)
        {
            foreach (var h in Hands)
            {
                int i = (int)h;
                if (Pushing) { _armOut[i] = false; _armShift[i] = Vector3.zero; continue; }
                bool wanted = Ready && !_frozen && !Pointing && Arms[i].HasValue && (_armOut[i] || !Busy);
                var goal = Vector3.zero;
                if (wanted)
                {
                    goal = Vector2.ClampMagnitude(Arms[i].Value * ArmTravel, ArmLimit);
                    if (_loadout.Held.GrippedBy(h) == null) goal.z = ArmForward * goal.magnitude / ArmLimit; // main vide : elle va vers ce qu'elle veut toucher
                }
                _armShift[i] = Vector3.MoveTowards(_armShift[i], goal, ArmSpeed * dt);
                if (wanted == _armOut[i]) continue;
                _armOut[i] = wanted;
                if (!Ready) continue;
                if (wanted)
                {
                    if (_loadout.Held.GrippedBy(h) == null && !Busy && !CarriesObject(h) && AimedFurniture(out _) >= 0) { _armOut[i] = false; _armShift[i] = Vector3.zero; Begin(Push(h)); continue; }
                    if (_loadout.Held.GrippedBy(h) == null && !_loadout.HandFree(h)) _pad.SetGrip(h, false); // il lâche le garde-main
                    SetGoal(h, () => Resting(h), 0.12f);
                }
                else if (!HoldsAnything(h) && !Busy) Begin(CloseHere(h));
            }
        }

        /// <summary>Bras relâché : la main se ferme sur ce qu'elle touche ; sur rien, elle retourne à sa place.</summary>
        IEnumerator CloseHere(HandSide h)
        {
            var t = _inputs.Hand(h);
            var here = Local(new Pose(t.position, t.rotation));
            SetGoal(h, () => World(here), 0f);
            _pad.SetGrip(h, true);
            yield return null;
            yield return null;
            if (HoldsAnything(h)) { if (!_loadout.HandFree(h)) yield return TakeInHands(h); yield break; }
            _pad.SetGrip(h, false);
            if (MainItem.HasValue) yield return Support();
        }

        // ---------- Prendre, sortir, ranger d'une main ----------

        /// <summary>Cette main prend ce qui est au milieu de l'image, sans que l'autre lâche son arme ; déjà pleine, elle range ce qu'elle a.</summary>
        public void TakeWith(HandSide h)
        {
            if (!Ready || Later(() => TakeWith(h))) return;
            if (_loadout.HandFree(h) && HoldsAnything(h)) Begin(PutAway(h));
            else if (!_loadout.Held.GrippedBy(h).HasValue) Begin(ReachOut(h));
            else if (h == GunHand) Interact();
            else Begin(StowSecond(h));
        }

        /// <summary>Cette main sort l'arme de cet étui ; l'autre garde la sienne.</summary>
        public void DrawWith(HandSide h, WeaponLocation holster)
        {
            if (!Later(() => DrawWith(h, holster))) Begin(DrawOne(h, holster));
        }

        IEnumerator DrawOne(HandSide h, WeaponLocation holster)
        {
            if (!_loadout.Inventory.At(holster).HasValue) { Say("Étui vide"); yield break; }
            if (_loadout.Held.GrippedBy(h) == null && !_loadout.HandFree(h)) { _pad.SetGrip(h, false); yield return null; }
            if (HoldsAnything(h)) { Say("Main prise"); yield return Support(); yield break; }
            yield return ReachHolster(h, holster);
            _pad.SetGrip(h, true);
            yield return null;
            if (_loadout.HandFree(h)) { yield return Support(); yield break; }
            yield return BringOut(h, holster);
            yield return Support();
        }

        /// <summary>Seconde arme : à un étui libre qui lui va, sinon la main s'ouvre.</summary>
        IEnumerator StowSecond(HandSide h)
        {
            if (!(_loadout.Held.GrippedBy(h) is ItemId item)) yield break;
            var model = _loadout.Inventory.Get(item).Model;
            foreach (var l in new[] { WeaponLocation.Thigh, WeaponLocation.BackLeft, WeaponLocation.BackRight })
            {
                if (!WeaponInventory.Accepts(l, model) || _loadout.Inventory.At(l).HasValue) continue;
                yield return PutBack(h, l);
                break;
            }
            _pad.SetGrip(h, false);
            yield return Until(() => !_loadout.Held.Holds(item), 0.5f);
            yield return Support();
        }
    }
}
