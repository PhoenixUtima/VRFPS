using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.Sights
{
    /// <summary>
    /// Viseurs à la main (propriétaire). Une main libre attrape l'optique montée : près du rail elle glisse
    /// (RailPos), éloignée du rail elle se détache et reste tenue. Une optique tenue près du rail d'une arme
    /// compatible affiche un fantôme à la position d'accroche ; lâchée là, elle se monte. Tout passe par LoadoutNet.
    /// </summary>
    public class RailMount : MonoBehaviour
    {
        public const float GrabReach = 0.05f;
        /// <summary>Du pied du silencieux tenu au bout du canon (ou de la lampe tenue à sa place) : à moins, il s'y fixe (m).</summary>
        public const float ScrewReach = 0.09f;
        public Material GhostMaterial;

        enum Mode { None, Sliding, Carrying }

        class HandState
        {
            public Mode Mode;
            public Optic Optic;
            public Vector3 Offset;
            public OpticView Visual;
            public OpticView Ghost;
            public bool SnapValid;
            public float SnapPos;
        }

        readonly HandState[] _hands = { new HandState(), new HandState() };
        PlayerLoadout _loadout;
        PlayerAvatar _avatar;
        WeaponRig _rig;
        OpticMount _mount;
        OpticDrops _drops;

        void Awake()
        {
            _drops = GetComponent<OpticDrops>();
            _loadout = GetComponent<PlayerLoadout>();
            _avatar = GetComponent<PlayerAvatar>();
            _rig = GetComponent<WeaponRig>();
            _mount = GetComponent<OpticMount>();
        }

        public Optic? Carried(HandSide hand)
        {
            var s = _hands[(int)hand];
            return s.Mode == Mode.Carrying ? s.Optic : (Optic?)null;
        }

        public bool GhostVisible(HandSide hand)
        {
            var s = _hands[(int)hand];
            return s.Mode == Mode.Carrying && s.SnapValid;
        }

        public bool Busy(HandSide hand) => _hands[(int)hand].Mode != Mode.None;

        /// <summary>Du creux de la main au pied du viseur tenu (monde), selon l'endroit où il a été saisi.</summary>
        public Vector3 CarriedOffset(HandSide hand) => _hands[(int)hand].Offset;

        /// <summary>Distance paume → corps de l'optique (pied + axe de visée sur la longueur du tube).</summary>
        public static float Distance(OpticView optic, Vector3 palm)
        {
            float d = Vector3.Distance(palm, optic.transform.position);
            if (!optic.LensCenter) return d;
            var a = optic.LensCenter.position;
            var b = a + optic.LensCenter.forward * Mathf.Max(optic.TubeLength, 0.03f);
            var ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(palm - a, ab) / ab.sqrMagnitude);
            return Mathf.Min(d, Vector3.Distance(palm, a + ab * t));
        }

        public bool TryGrabMounted(HandSide hand, Vector3 palm)
        {
            var s = _hands[(int)hand];
            if (s.Mode != Mode.None || !_loadout.HandFree(hand)) return false;
            foreach (var part in new[] { _mount.CurrentSuppressor, _mount.CurrentSide })
            {
                if (!part || !(Distance(part, palm) is float far) || far > GrabReach || _rig.BarrelDistance(hand) < far || !(_loadout.Inventory.Sole is ItemId gun)) continue;
                var type = part.Type;
                var from = part.transform.position;
                if (OpticRules.TakeOff(_loadout.Inventory.Get(gun), OpticRules.PlaceOf(type)) == Optic.None) continue;
                _loadout.Publish();
                BeginCarry(hand, type);
                s.Offset = from - palm;
                return true;
            }
            var optic = _mount.Current;
            if (!optic || !_rig.Current) return false;
            float d = Distance(optic, palm);
            if (d > GrabReach || _rig.BarrelDistance(hand) < d) return false;
            s.Mode = Mode.Sliding;
            s.Optic = optic.Type;
            s.Offset = optic.transform.position - palm;
            Haptics.Pulse(hand, 0.15f, 0.02f);
            return true;
        }

        public void BeginCarry(HandSide hand, Optic optic)
        {
            var s = _hands[(int)hand];
            Clear(s);
            s.Mode = Mode.Carrying;
            s.Optic = optic;
            s.Offset = Vector3.zero;
            Haptics.Pulse(hand, 0.15f, 0.02f);
        }

        /// <summary>
        /// Relâchement de la gâchette latérale ; renvoie vrai si cette main tenait une optique. Tenue : devant le rail
        /// libre d'une arme compatible → montée ; devant la case de son type d'un casier → rangée (disparaît) ;
        /// ailleurs → elle tombe (avec la vitesse de la main).
        /// </summary>
        public bool Release(HandSide hand, Vector3 velocity)
        {
            var s = _hands[(int)hand];
            if (s.Mode == Mode.None) return false;
            if (s.Mode == Mode.Carrying)
            {
                if (s.SnapValid && _loadout.Inventory.Sole is ItemId id
                    && OpticRules.TryAttach(_loadout.Inventory.Get(id), s.Optic, s.SnapPos))
                {
                    _loadout.Publish();
                    Haptics.Pulse(hand, 0.3f, 0.04f);
                }
                else if (VRFPS.Range.OpticLocker.AnyNear(_avatar.Hand(hand).position, s.Optic, RackRules.ReturnReach))
                    Haptics.Pulse(hand, 0.3f, 0.04f); // rangé dans sa case : il disparaît
                else if (_drops)
                {
                    _drops.Drop(s.Optic, CarriedPose(hand, s), velocity, Vector3.zero);
                    Haptics.Pulse(hand, 0.15f, 0.02f);
                }
            }
            Clear(s);
            return true;
        }

        /// <summary>Pose du viseur tenu (son visuel s'il existe, sinon la main).</summary>
        Pose CarriedPose(HandSide hand, HandState s)
        {
            if (s.Visual) return new Pose(s.Visual.transform.position, s.Visual.transform.rotation);
            var h = _avatar.Hand(hand);
            return new Pose(h.position + s.Offset, h.rotation);
        }

        /// <summary>R4 : la main lâche le viseur qu'elle porte sans rien faire tomber (rangé dans le sac) ; renvoie lequel.</summary>
        public Optic? HandOff(HandSide hand)
        {
            var s = _hands[(int)hand];
            if (s.Mode != Mode.Carrying) return null;
            var optic = s.Optic;
            Clear(s);
            return optic;
        }

        /// <summary>Prise refusée par l'hôte : la main lâche le viseur sans rien faire tomber.</summary>
        public void CancelCarry(HandSide hand)
        {
            var s = _hands[(int)hand];
            if (s.Mode == Mode.Carrying) Clear(s);
        }

        void Clear(HandState s)
        {
            if (s.Visual) Destroy(s.Visual.gameObject);
            if (s.Ghost) Destroy(s.Ghost.gameObject);
            s.Visual = s.Ghost = null;
            s.Mode = Mode.None;
            s.SnapValid = false;
        }

        void Update()
        {
            for (int i = 0; i < 2; i++)
            {
                var s = _hands[i];
                if (s.Mode == Mode.None) continue;
                var hand = _avatar.Hand((HandSide)i);
                var point = hand.position + s.Offset;
                var view = _rig.Current;

                if (s.Mode == Mode.Sliding)
                {
                    var inHand = _loadout.Inventory.Sole;
                    if (!view || !inHand.HasValue || _loadout.Inventory.Get(inHand.Value).Optic != s.Optic)
                    {
                        Clear(s);
                        continue;
                    }
                    var state = _loadout.Inventory.Get(inHand.Value);
                    if (RailMath.TrySnap(point, view.RailStart.position, view.RailEnd.position, out float pos))
                    {
                        var spec = WeaponCatalog.Get(state.Model);
                        pos = Mathf.Clamp(pos, spec.RailMin, spec.RailMax);
                        if (Mathf.Abs(pos - state.RailPos) > 0.001f)
                        {
                            state.RailPos = pos;
                            _loadout.Publish();
                        }
                        continue;
                    }
                    OpticRules.Detach(state);
                    _loadout.Publish();
                    s.Mode = Mode.Carrying;
                    Haptics.Pulse((HandSide)i, 0.25f, 0.03f);
                }

                // Portée en main : le visuel suit la main, le fantôme montre l'accroche possible.
                if (!s.Visual) s.Visual = Spawn(s.Optic, false);
                if (s.Visual) s.Visual.transform.SetPositionAndRotation(point, hand.rotation);

                var held = _loadout.Inventory.Sole;
                bool rail = OpticRules.PlaceOf(s.Optic) == MountPlace.Rail;
                s.SnapValid = view && held.HasValue && OpticRules.Fits(_loadout.Inventory.Get(held.Value), s.Optic) // place libre
                              && (!rail ? Vector3.Distance(point, view.transform.TransformPoint(view.MountPose(s.Optic, 0f).position)) <= ScrewReach
                                  : RailMath.TrySnap(point, view.RailStart.position, view.RailEnd.position, out s.SnapPos));
                if (s.SnapValid)
                {
                    var spec = WeaponCatalog.Get(view.Id);
                    s.SnapPos = Mathf.Clamp(s.SnapPos, spec.RailMin, spec.RailMax);
                    if (!s.Ghost) s.Ghost = Spawn(s.Optic, true);
                    if (s.Ghost)
                    {
                        s.Ghost.gameObject.SetActive(true);
                        s.Ghost.transform.SetParent(view.transform, false);
                        var at = view.MountPose(s.Optic, s.SnapPos);
                        s.Ghost.transform.localPosition = at.position;
                        s.Ghost.transform.localRotation = at.rotation;
                    }
                }
                else if (s.Ghost) s.Ghost.gameObject.SetActive(false);
            }
        }

        OpticView Spawn(Optic optic, bool ghost)
        {
            var prefab = (int)optic < _mount.Prefabs.Length ? _mount.Prefabs[(int)optic] : null;
            if (!prefab) return null;
            var v = Instantiate(prefab);
            v.name = prefab.name + (ghost ? " (fantôme)" : " (en main)");
            if (ghost && GhostMaterial)
                foreach (var r in v.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int m = 0; m < mats.Length; m++) mats[m] = GhostMaterial;
                    r.sharedMaterials = mats;
                }
            return v;
        }

        void OnDestroy()
        {
            foreach (var s in _hands) Clear(s);
        }
    }
}
