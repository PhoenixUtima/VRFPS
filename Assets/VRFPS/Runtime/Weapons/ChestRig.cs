using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Plaque porte-chargeurs sur la poitrine, visible chez tous les joueurs d'après le miroir des munitions : une poche
    /// par type (<see cref="PlayerMagazines.Pouches"/>), le chargeur que la main prendrait dans chacune avec un compteur,
    /// et les chargeurs tenus en main. Placée comme les étuis, d'après la tête et le cap du corps.
    /// Chez le propriétaire : prendre, ranger, ramasser à la main (affiché tout de suite, l'hôte confirme), poche visée
    /// en surbrillance, balles du chargeur tenu.
    /// </summary>
    [DefaultExecutionOrder(111)]
    public class ChestRig : NetworkBehaviour
    {
        /// <summary>Largeur du modèle de la plaque (m), mise à l'échelle selon le nombre de poches.</summary>
        public const float PlateWidth = 0.30f;
        /// <summary>Radio au bord du plastron : elle garde sa taille quand il s'élargit.</summary>
        public const string RadioName = "Radio";
        /// <summary>Prise affichée sans confirmation de l'hôte au-delà de ce délai : abandonnée (refus).</summary>
        public const float PendingTimeout = 0.5f;
        /// <summary>Chargeur relâché encore tenu dans le miroir au-delà de ce délai : réaffiché.</summary>
        public const float ReleaseTimeout = 1f;

        public GameObject Plate;
        /// <summary>
        /// Poche (origine : là où se pose le haut du chargeur, un peu au-dessus de l'ouverture), avec un enfant « Glow »
        /// inactif.
        /// </summary>
        public GameObject Pouch;
        /// <summary>Modèles de chargeur, par <see cref="AmmoType"/> (Shell12 reste vide).</summary>
        public MagazineView[] MagazinePrefabs = new MagazineView[System.Enum.GetValues(typeof(AmmoType)).Length];

        PlayerAvatar _avatar;
        HolsterRig _holsters;
        PlayerMagazines _mags;
        PlayerLoadout _loadout;
        VRFPS.Player.HandInteraction _hands;
        ShellBandolier _shells;

        /// <summary>Prise envoyée à l'hôte, pas encore confirmée par le miroir.</summary>
        struct Pending { public MagazineState Mag; public float Since; }
        readonly Pending?[] _pending = new Pending?[2];
        /// <summary>Chargeur relâché, encore en main dans le miroir : caché en attendant l'hôte.</summary>
        readonly ItemId[] _released = { ItemId.None, ItemId.None };
        readonly float[] _releasedAt = new float[2];
        readonly AmmoType?[] _litBy = new AmmoType?[2];
        readonly TextMeshPro[] _heldLabels = new TextMeshPro[2];
        Transform _plate;
        IReadOnlyList<ChestPouch> _builtFor;

        struct PouchShown { public AmmoType Type; public Transform View; public TextMeshPro Label; public GameObject Glow; }
        readonly List<PouchShown> _pouches = new List<PouchShown>();
        readonly Dictionary<ItemId, MagazineView> _magViews = new Dictionary<ItemId, MagazineView>();
        readonly HashSet<ItemId> _wanted = new HashSet<ItemId>();
        readonly List<ItemId> _gone = new List<ItemId>();

        public Transform PlateView => _plate;
        public int PouchViewCount => _pouches.Count;

        public Transform PouchView(AmmoType t)
        {
            foreach (var p in _pouches) if (p.Type == t) return p.View;
            return null;
        }

        /// <summary>Chargeur affiché dans la poche : celui que la main prendrait (le plus plein).</summary>
        public MagazineView PouchMagView(AmmoType t)
        {
            var m = Shown(t);
            return m != null && _magViews.TryGetValue(m.Id, out var v) ? v : null;
        }

        public MagazineView HandMagView(HandSide hand)
        {
            var m = Carried(hand);
            return m != null && _magViews.TryGetValue(m.Id, out var v) ? v : null;
        }

        /// <summary>Poche allumée par une main (propriétaire).</summary>
        public bool IsLit(AmmoType t) => _litBy[0] == t || _litBy[1] == t;

        /// <summary>Balles du chargeur porté par cette main (propriétaire), ou null.</summary>
        public string HeldLabel(HandSide hand)
        {
            if (!IsOwner) return null;
            var m = Carried(hand);
            return m == null ? null : CountText.Plain(m.Rounds);
        }

        /// <summary>
        /// Chargeur porté par cette main, tel qu'affiché : celui du miroir (sauf s'il vient d'être relâché), sinon la prise
        /// en attente.
        /// </summary>
        MagazineState Carried(HandSide hand)
        {
            if (!_mags) return null;
            int i = (int)hand;
            var inHand = _mags.Mirror.InHand(hand);
            if (inHand != null)
            {
                if (inHand.Id == _released[i] && Time.time - _releasedAt[i] < ReleaseTimeout) return null;
                return inHand;
            }
            return _pending[i]?.Mag;
        }

        bool HandHoldsWeapon(HandSide hand) => _loadout && _loadout.Hands.Value.Holds(hand);

        /// <summary>La main tient l'arme ou une cartouche (E8) : elle ne prend pas de chargeur.</summary>
        bool HandBusy(HandSide hand) => HandHoldsWeapon(hand) || (_shells && _shells.Holds(hand));

        bool HasMag(AmmoType t) => Shown(t) != null;

        /// <summary>Poche pleine (jamais en créatif : le chargeur rangé disparaît).</summary>
        bool PouchFull(AmmoType t) =>
            _mags.Mirror.Settings.Mode != GameMode.Creative && _mags.Mirror.PouchCount(t) >= ChestLayout.PouchCapacity;

        static readonly System.Func<AmmoType, bool> s_never = _ => false;
        System.Func<AmmoType, bool> _hasMag, _pouchFull; // gardés : demandés à chaque image

        /// <summary>Type de chargeur de l'arme tenue par l'autre main (P6), s'il est amovible.</summary>
        AmmoType? PreferredType(HandSide hand)
        {
            var other = hand == HandSide.Left ? HandSide.Right : HandSide.Left;
            var weapon = _loadout ? _loadout.ItemTouchedBy(other) : null;
            var model = weapon.HasValue ? _loadout.Loadout.Value.ModelOf(weapon.Value) : (WeaponId?)null;
            if (!model.HasValue) return null;
            var spec = WeaponCatalog.Get(model.Value);
            return spec.Feed == FeedKind.DetachableMag ? spec.Ammo : (AmmoType?)null;
        }

        BodyFit Fit => _holsters ? _holsters.Fit : BodyFit.Default;

        /// <summary>Repère attaché au buste, décalé du réglage du plastron (hauteur, distance) : toute la plaque se pose d'après lui.</summary>
        Pose ChestOrigin()
        {
            var chest = _holsters ? _holsters.Anchors.Chest
                : new Pose(_avatar.Head.position, Quaternion.Euler(0f, HolsterLayout.HeadYaw(_avatar.Head.rotation), 0f));
            return new Pose(chest.position + chest.rotation * Fit.ChestOffset, chest.rotation);
        }

        /// <summary>
        /// Propriétaire : la main prend un chargeur sur la plaque (celui de l'arme tenue par l'autre main, sinon la poche
        /// la plus proche). Affiché tout de suite ; l'hôte confirme.
        /// </summary>
        public bool TryTake(HandSide hand, Vector3 palm)
        {
            if (!IsOwner || !IsSpawned || !_mags || !_avatar.Head || HandBusy(hand) || Carried(hand) != null) return false;
            var pouches = _mags.Pouches;
            var chest = ChestOrigin();
            int i = ChestLayout.TakeTarget(palm, chest.position, chest.rotation, pouches, _hasMag, PreferredType(hand),
                Fit.PouchReach);
            if (i < 0) return false;
            var type = pouches[i].Type;
            MagazineState mag;
            if (_mags.Mirror.Settings.Mode == GameMode.Creative)
                mag = new MagazineState(new ItemId(uint.MaxValue - (uint)hand), type, WeaponCatalog.MagazineCapacity(type));
            else
            {
                mag = Shown(type);
                if (mag == null) return false;
            }
            Grabbed(hand, mag, palm);
            _mags.RequestTake(type, hand, _mags.Mirror.Settings.Mode == GameMode.Creative ? ItemId.None : mag.Id);
            return true;
        }

        /// <summary>Propriétaire : la main prend un chargeur plein au râtelier de sa sorte.</summary>
        public bool TryTakeFromRack(HandSide hand, Vector3 palm)
        {
            if (!IsOwner || !IsSpawned || !_mags || HandBusy(hand) || Carried(hand) != null) return false;
            if (!(Range.MagazineRack.AnySlotAt(palm, RackRules.GrabReach) is AmmoType type)) return false;
            if (!_mags.Mirror.CanTakeFromRack(type, hand)) { Haptics.Pulse(hand, 0.1f, 0.02f); return false; } // déjà bien assez
            Grabbed(hand, new MagazineState(new ItemId(uint.MaxValue - (uint)hand), type, WeaponCatalog.MagazineCapacity(type)), palm);
            _mags.RequestRackTake(type, hand);
            return true;
        }

        /// <summary>Propriétaire : la main ramasse un de ses chargeurs au sol, au contact.</summary>
        public bool TryPickUp(HandSide hand, Vector3 palm)
        {
            if (!IsOwner || !IsSpawned || !_mags || HandBusy(hand) || Carried(hand) != null) return false;
            DroppedMagazine best = null;
            float bestD = GripModel.ContactTolerance;
            foreach (var d in DroppedMagazine.On(NetworkManager))
            {
                if (d.OwnerPlayer != OwnerClientId) continue;
                float dist = d.Distance(palm);
                if (dist <= bestD) { best = d; bestD = dist; }
            }
            if (!best) return false;
            MagazineState mag = null;
            foreach (var m in _mags.Mirror.Magazines) if (m.Id == best.Mag) mag = m;
            mag ??= new MagazineState(best.Mag, best.Type, 0);
            best.Hide();
            Grabbed(hand, mag, palm);
            _mags.RequestPickUp(best, hand);
            return true;
        }

        void Grabbed(HandSide hand, MagazineState mag, Vector3 palm, bool feedback = true)
        {
            int i = (int)hand;
            _pending[i] = new Pending { Mag = mag, Since = Time.time };
            _released[i] = ItemId.None;
            var v = ViewFor(mag);
            if (v) HoldAt(v, _avatar.GripFrame(hand));
            if (!feedback) return;
            Haptics.Pulse(hand, 0.3f, 0.03f);
            ManeuverSounds.Play(this, SoundId.WeaponGrab, palm, 0.5f);
        }

        /// <summary>La main porte un chargeur (miroir ou prise en attente, propriétaire).</summary>
        public bool Carries(HandSide hand) => Carried(hand) != null;

        /// <summary>Chargeur porté par cette main (miroir ou prise en attente, propriétaire), ou null.</summary>
        public MagazineState CarriedMag(HandSide hand) => Carried(hand);

        /// <summary>
        /// Propriétaire (E4) : affiche tout de suite ce chargeur dans la main, pris ailleurs que sur la plaque (sorti de
        /// l'arme) ; l'hôte confirme comme pour une prise sur la plaque. Sans vibration ni son (l'appelant s'en charge).
        /// </summary>
        public void ShowInHand(HandSide hand, MagazineState mag, Vector3 palm)
        {
            if (IsOwner && mag != null) Grabbed(hand, mag, palm, feedback: false);
        }

        /// <summary>
        /// Propriétaire (E4) : la main lâche son chargeur ailleurs que par <see cref="Release"/> (emboîté dans l'arme) :
        /// la vue disparaît tout de suite, sans message à l'hôte (l'appelant envoie le sien). Renvoie le chargeur, ou null.
        /// </summary>
        public MagazineState HandOff(HandSide hand)
        {
            if (!IsOwner) return null;
            var m = Carried(hand);
            if (m == null) return null;
            int i = (int)hand;
            _pending[i] = null;
            _released[i] = m.Id;
            _releasedAt[i] = Time.time;
            if (_magViews.TryGetValue(m.Id, out var v))
            {
                if (v) Destroy(v.gameObject);
                _magViews.Remove(m.Id);
            }
            return m;
        }

        /// <summary>
        /// Propriétaire : la main relâche son chargeur. Sur la plaque → rangé dans sa poche ; ailleurs → il tombe avec
        /// l'élan de la main. Faux si la main ne porte rien.
        /// </summary>
        public bool Release(HandSide hand, Vector3 velocity)
        {
            if (!IsOwner || !_mags) return false;
            var m = Carried(hand);
            if (m == null) return false;
            int i = (int)hand;
            var palm = _avatar.Hand(hand) ? _avatar.Hand(hand).position : transform.position;
            var chest = _avatar.Head ? ChestOrigin() : default;
            bool onChest = _avatar.Head && ChestLayout.StoreTarget(palm, chest.position, chest.rotation, _mags.Pouches, m.Type, _pouchFull) >= 0;
            // Sa poche est pleine : le chargeur continue dans le sac.
            if (!onChest && _avatar.Head && PouchFull(m.Type) && ChestLayout.StoreTarget(palm, chest.position, chest.rotation, _mags.Pouches, m.Type, s_never) >= 0
                && TryGetComponent<Player.PlayerBag>(out var bag) && bag.StoreHeldMag(hand))
            {
                if (Combat.MatchDirector.Current) Combat.MatchDirector.Current.Tell(WeaponCatalog.MagazineName(m.Type) + " : dans l'inventaire");
                return true;
            }
            var pose = _magViews.TryGetValue(m.Id, out var v) && v
                ? new Pose(v.transform.position, v.transform.rotation)
                : new Pose(palm, _avatar.GripFrame(hand).rotation);
            if (!onChest && Range.MagazineRack.AnyNear(palm, m.Type, RackRules.ReturnReach)) _mags.RequestRackReturn(hand);
            else _mags.RequestRelease(hand, onChest, pose, velocity, Vector3.zero);
            _pending[i] = null;
            _released[i] = m.Id;
            _releasedAt[i] = Time.time;
            if (v) { Destroy(v.gameObject); _magViews.Remove(m.Id); }
            Haptics.Pulse(hand, 0.25f, 0.03f);
            ManeuverSounds.Play(this, SoundId.WeaponRelease, palm, 0.5f);
            return true;
        }

        /// <summary>« ×n » à partir de deux chargeurs, « ∞ » en créatif, sinon null.</summary>
        public string PouchLabel(AmmoType t)
        {
            if (!_mags || PouchView(t) == null) return null;
            if (_mags.Mirror.Settings.Mode == GameMode.Creative) return "∞";
            int n = _mags.Mirror.PouchCount(t);
            return n >= 2 ? CountText.Times(n) : null;
        }

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _holsters = GetComponent<HolsterRig>();
            _mags = GetComponent<PlayerMagazines>();
            _loadout = GetComponent<PlayerLoadout>();
            _shells = GetComponent<ShellBandolier>();
            _loose = GetComponent<LooseRounds>();
            _hasMag = HasMag;
            _pouchFull = PouchFull;
        }

        LooseRounds _loose;

        /// <summary>Propriétaire, près d'une boîte ouverte : ses cartouches. Les poches donnent alors le chargeur à garnir, pas le plus plein.</summary>
        public AmmoType? Filling { get; private set; }
        float _nextFilling;

        /// <summary>Chargeur de la poche que la main prendrait : le plus plein, à égalité le plus petit rang.</summary>
        MagazineState Shown(AmmoType t)
        {
            if (!_mags) return null;
            ItemId a = _pending[0]?.Mag.Id ?? ItemId.None, b = _pending[1]?.Mag.Id ?? ItemId.None;
            return (Filling == WeaponCatalog.RoundOf(t) ? _mags.Mirror.ToFill(t, a, b) : null) ?? _mags.Mirror.Fullest(t, a, b);
        }

        void LateUpdate()
        {
            if (!IsSpawned || !_avatar.Head || !_mags) return;
            var eyes = _avatar.Head.position;
            var chest = ChestOrigin();
            var head = chest.position;
            var yaw = chest.rotation;
            if (IsOwner && Time.time >= _nextFilling)
            {
                _nextFilling = Time.time + 0.2f;
                Filling = Urban.LootDirector.BoxNear(eyes);
            }
            if (IsOwner) UpdateHands(head, yaw);
            var pouches = _mags.Pouches;
            if (!ReferenceEquals(pouches, _builtFor)) RebuildPouches(pouches);
            PosePlate(head, yaw, pouches.Count);

            _wanted.Clear();
            for (int i = 0; i < _pouches.Count; i++)
            {
                var p = _pouches[i];
                var pose = ChestLayout.PouchPose(pouches[i], head, yaw);
                p.View.SetPositionAndRotation(pose.position, pose.rotation);
                if (p.Glow) p.Glow.SetActive(IsOwner && IsLit(p.Type));
                if (p.Label) p.Label.text = PouchLabel(p.Type) ?? "";
                var m = Shown(p.Type);
                if (m == null) continue;
                var v = ViewFor(m);
                if (v) { v.transform.SetPositionAndRotation(pose.position, pose.rotation); v.ShowRounds(m.Rounds); }
            }
            foreach (HandSide hand in BothHands.Sides)
            {
                var m = Carried(hand);
                var v = m != null ? ViewFor(m) : null;
                if (v) { HoldAt(v, _avatar.GripFrame(hand)); v.ShowRounds(m.Rounds - (_loose ? _loose.PendingStrips(hand, m.Rounds) : 0)); }
                if (IsOwner) PoseHeldLabel(hand, v, m, eyes);
            }
            _gone.Clear();
            foreach (var kv in _magViews) if (!_wanted.Contains(kv.Key)) _gone.Add(kv.Key);
            foreach (var id in _gone)
            {
                if (_magViews[id]) Destroy(_magViews[id].gameObject);
                _magViews.Remove(id);
            }
        }

        /// <summary>Copie affichée de ce chargeur (réutilisée par numéro), ou null sans modèle.</summary>
        MagazineView ViewFor(MagazineState m)
        {
            _wanted.Add(m.Id);
            if (_magViews.TryGetValue(m.Id, out var v) && v && v.Type == m.Type) return v;
            if (v) Destroy(v.gameObject);
            var prefab = (int)m.Type < MagazinePrefabs.Length ? MagazinePrefabs[(int)m.Type] : null;
            if (!prefab) { _magViews.Remove(m.Id); return null; }
            v = Instantiate(prefab, transform);
            v.name = $"Magazine {m.Type} {m.Id}";
            v.Item = m.Id;
            StripColliders(v.gameObject);
            _magViews[m.Id] = v;
            return v;
        }

        /// <summary>Écran et doigt : la main tient le chargeur par le talon, on voit ses balles.</summary>
        public bool HoldByTheBase;
        /// <summary>Milieu de la main par rapport au bas du chargeur (m) : pris du bout des doigts.</summary>
        public const float BaseHold = -0.012f;

        /// <summary>Le point de prise du chargeur sur le repère de prise de la main.</summary>
        void HoldAt(MagazineView v, Transform frame)
        {
            var root = v.transform;
            if (!v.GripPoint) { root.SetPositionAndRotation(frame.position, frame.rotation); return; }
            var localRot = Quaternion.Inverse(root.rotation) * v.GripPoint.rotation;
            var localPos = root.InverseTransformPoint(v.GripPoint.position);
            if (HoldByTheBase && IsOwner) localPos.y = -v.Height + BaseHold;
            var rot = frame.rotation * Quaternion.Inverse(localRot);
            root.SetPositionAndRotation(frame.position - rot * Vector3.Scale(root.lossyScale, localPos), rot);
        }

        void PosePlate(Vector3 head, Quaternion yaw, int pouchCount)
        {
            if (!Plate) return;
            if (!_plate)
            {
                _plate = Instantiate(Plate, transform).transform;
                _plate.name = "ChestPlate";
                StripColliders(_plate.gameObject);
            }
            var center = head + yaw * ChestLayout.PlateCenter;
            _plate.SetPositionAndRotation(center, yaw);
            float width = Mathf.Max(2, pouchCount) * ChestLayout.PouchPitch + 0.075f;
            _plate.localScale = new Vector3(width / PlateWidth, 1f, 1f);
            var radio = _plate.Find(RadioName);
            if (!radio) return;
            radio.localScale = new Vector3(PlateWidth / width, 1f, 1f);
            radio.localPosition = new Vector3((-width / 2f - 0.024f) * PlateWidth / width, radio.localPosition.y, radio.localPosition.z);
        }

        void RebuildPouches(IReadOnlyList<ChestPouch> pouches)
        {
            _builtFor = pouches;
            foreach (var p in _pouches) if (p.View) Destroy(p.View.gameObject);
            _pouches.Clear();
            if (!Pouch) return;
            foreach (var cp in pouches)
            {
                var view = Instantiate(Pouch, transform).transform;
                view.name = "Pouch " + cp.Type;
                StripColliders(view.gameObject);
                var glow = view.Find("Glow");
                _pouches.Add(new PouchShown { Type = cp.Type, View = view, Label = CreateLabel(view), Glow = glow ? glow.gameObject : null });
            }
        }

        /// <summary>
        /// Propriétaire : prises confirmées ou abandonnées, relâchers confirmés, puis poche visée par chaque main libre
        /// (où ranger si elle porte un chargeur, sinon où prendre), avec une petite vibration quand elle change.
        /// </summary>
        void UpdateHands(Vector3 head, Quaternion yaw)
        {
            var pouches = _mags.Pouches;
            for (int i = 0; i < 2; i++)
            {
                var hand = (HandSide)i;
                var inHand = _mags.Mirror.InHand(hand);
                if (_pending[i].HasValue && (inHand != null || Time.time - _pending[i].Value.Since > PendingTimeout))
                    _pending[i] = null;
                if (!_released[i].IsNone && (inHand == null || inHand.Id != _released[i] || Time.time - _releasedAt[i] >= ReleaseTimeout))
                    _released[i] = ItemId.None;

                AmmoType? lit = null;
                var palmT = _avatar.Hand(hand);
                if (palmT && !HandHoldsWeapon(hand))
                {
                    var carried = Carried(hand);
                    int p = carried != null
                        ? ChestLayout.StoreTarget(palmT.position, head, yaw, pouches, carried.Type, _pouchFull)
                        : ChestLayout.TakeTarget(palmT.position, head, yaw, pouches, _hasMag, PreferredType(hand), Fit.PouchReach);
                    if (p >= 0) lit = pouches[p].Type;
                }
                if (lit.HasValue && lit != _litBy[i]) Haptics.Pulse(hand, 0.1f, 0.015f);
                _litBy[i] = lit;
            }
        }

        /// <summary>Balles du chargeur tenu, au-dessus de lui, tournées vers les yeux (propriétaire seul).</summary>
        void PoseHeldLabel(HandSide hand, MagazineView v, MagazineState m, Vector3 head)
        {
            int i = (int)hand;
            if (!v || m == null || HoldByTheBase) // écran et doigt : on compte les balles à travers la bande
            {
                if (_heldLabels[i]) _heldLabels[i].gameObject.SetActive(false);
                return;
            }
            if (!_heldLabels[i])
            {
                _heldLabels[i] = CreateLabel(transform);
                _heldLabels[i].name = "HeldCount " + hand;
            }
            var label = _heldLabels[i];
            label.gameObject.SetActive(true);
            label.text = CountText.Plain(m.Rounds);
            var pos = v.transform.position + Vector3.up * 0.035f;
            label.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - head, Vector3.up));
        }

        /// <summary>Compteur sur le bord avant de la poche, tourné vers les yeux du porteur qui baisse la tête.</summary>
        static TextMeshPro CreateLabel(Transform pouch)
        {
            var text = new GameObject("Count").AddComponent<TextMeshPro>();
            text.transform.SetParent(pouch, false);
            text.transform.localPosition = new Vector3(0f, -0.035f, 0.024f);
            text.transform.localRotation = Quaternion.Euler(72f, 0f, 0f);
            text.rectTransform.sizeDelta = new Vector2(0.06f, 0.03f);
            text.fontSize = 0.2f;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = new Color(0.92f, 0.9f, 0.82f);
            return text;
        }

        static void StripColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
        }

        public override void OnNetworkDespawn()
        {
            if (_plate) Destroy(_plate.gameObject);
            _plate = null;
            foreach (var p in _pouches) if (p.View) Destroy(p.View.gameObject);
            _pouches.Clear();
            foreach (var v in _magViews.Values) if (v) Destroy(v.gameObject);
            _magViews.Clear();
            foreach (var l in _heldLabels) if (l) Destroy(l.gameObject);
            _builtFor = null;
        }
    }
}
