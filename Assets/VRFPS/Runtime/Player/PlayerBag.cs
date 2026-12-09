using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Player
{
    /// <summary>
    /// Sac d'inventaire (R4), visible chez son seul propriétaire. Une main vide gardée <see cref="HoldSeconds"/> derrière
    /// le bas du dos, gâchette latérale relâchée, l'ouvre devant soi (un anneau se remplit autour de la main) ; il suit le
    /// joueur jusqu'à ce qu'on le ferme : sa poignée attrapée, ou le même geste.
    /// Ranger : lâcher au-dessus du sac ouvert un chargeur, une cartouche de chasse ou un viseur. Prendre : gâchette
    /// latérale sur l'objet, main libre. Chargeurs et cartouches comptés par l'hôte (registre des munitions), le reste
    /// (viseurs, places) est local ; le contenu se réaligne sur le registre, prises et rangements en route compris.
    /// Repère de la vue : celui de <see cref="BagLayout.BagPose"/> ; quadrillage sous <see cref="Grid"/> (origine au coin
    /// du haut à gauche, x = colonnes, −z = rangées, +y vers le joueur).
    /// </summary>
    [DefaultExecutionOrder(112)]
    public class PlayerBag : NetworkBehaviour
    {
        /// <summary>Main à moins de 8 cm de la poignée : elle ferme le sac.</summary>
        public const float HandleReach = 0.08f;
        /// <summary>Anneau du geste : rayon (m).</summary>
        public const float RingRadius = 0.035f;
        /// <summary>Lâcher à moins de 12 cm du fond, dans son cadre : rangé.</summary>
        public const float StoreReach = 0.12f;
        /// <summary>Prendre : paume à moins de 6 cm du fond, sur une case occupée.</summary>
        public const float TakeReach = 0.06f;
        /// <summary>Rangement ou prise envoyé à l'hôte et pas encore vu au miroir : compté comme fait pendant ce délai.</summary>
        public const float PendingTimeout = 1.5f;
        /// <summary>Marge laissée autour d'une copie dans son rectangle.</summary>
        const float SlotFill = 0.85f;

        /// <summary>Modèle du sac ouvert (fond, parois, rabat, poignée), posé dans le repère de la vue.</summary>
        public GameObject BagPrefab;
        /// <summary>Durée du geste (les tests la raccourcissent).</summary>
        public float HoldSeconds = BagGesture.HoldSeconds;

        public InventoryBag Contents { get; private set; } = new InventoryBag(GameMode.Real);

        PlayerAvatar _avatar;
        HolsterRig _holsters;
        PlayerLoadout _loadout;
        PlayerMagazines _mags;
        ChestRig _chest;
        ShellBandolier _shells;
        LooseRounds _rounds;
        RailMount _rail;
        OpticMount _optics;
        CasingHands _casings;
        HandInteraction _hands;
        readonly BagGesture[] _gestures = { new BagGesture(), new BagGesture() };
        readonly LineRenderer[] _rings = new LineRenderer[2];
        Material _ringMaterial;
        Transform _view, _grid, _handle;

        struct PendingMag { public bool Store; public AmmoType Type; public float Since; public HandSide Hand; }
        readonly Dictionary<ItemId, PendingMag> _pendingMags = new Dictionary<ItemId, PendingMag>();
        struct PendingShell { public int Delta; public float Since; public HandSide Hand; }
        readonly List<PendingShell> _pendingShells = new List<PendingShell>();
        int _lastBagShells;

        /// <summary>Copie affichée de chaque objet du sac, par numéro.</summary>
        readonly Dictionary<int, GameObject> _slotViews = new Dictionary<int, GameObject>();

        public bool IsOpen => _view && _view.gameObject.activeSelf;
        public Transform View => IsOpen ? _view : null;
        public Transform Grid => IsOpen ? _grid : null;
        public Transform Handle => IsOpen ? _handle : null;

        /// <summary>Largeur et hauteur du quadrillage (m).</summary>
        public static Vector2 GridSize => new Vector2(InventoryBag.Columns, InventoryBag.Rows) * BagLayout.CellSize;

        public float RingProgress(HandSide hand) => _gestures[(int)hand].Progress;

        /// <summary>Copie affichée de cet objet (tests), ou null.</summary>
        public GameObject SlotView(int serial) => _slotViews.TryGetValue(serial, out var v) && v ? v : null;

        /// <summary>Centre du rectangle de cet objet sur le fond du sac ouvert, ou null.</summary>
        public Vector3? SlotCenter(int serial)
        {
            if (!IsOpen) return null;
            var cell = Contents.CellOf(serial);
            return cell.HasValue ? _grid.TransformPoint(RectCenter(cell.Value)) : (Vector3?)null;
        }

        /// <summary>Centre d'un rectangle de places, dans le repère du quadrillage.</summary>
        public static Vector3 RectCenter(RectInt r) =>
            new Vector3((r.x + r.width * 0.5f) * BagLayout.CellSize, 0f, -(r.y + r.height * 0.5f) * BagLayout.CellSize);

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _holsters = GetComponent<HolsterRig>();
            _loadout = GetComponent<PlayerLoadout>();
            _mags = GetComponent<PlayerMagazines>();
            _chest = GetComponent<ChestRig>();
            _shells = GetComponent<ShellBandolier>();
            _rounds = GetComponent<LooseRounds>();
            _rail = GetComponent<RailMount>();
            _optics = GetComponent<OpticMount>();
            _casings = GetComponent<CasingHands>();
            _hands = GetComponent<HandInteraction>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner || !_mags) return;
            _mags.Changed += Resync;
            _mags.BagTakeRefused += OnTakeRefused;
            _lastBagShells = _mags.Mirror.BagShells;
            Resync();
        }

        public override void OnNetworkDespawn()
        {
            if (_mags)
            {
                _mags.Changed -= Resync;
                _mags.BagTakeRefused -= OnTakeRefused;
            }
            if (_view) Destroy(_view.gameObject);
            foreach (var r in _rings) if (r) Destroy(r.gameObject);
            if (_ringMaterial) Destroy(_ringMaterial);
        }

        Quaternion BodyYaw() =>
            _holsters ? _holsters.BodyYaw : Quaternion.Euler(0f, HolsterLayout.HeadYaw(_avatar.Head.rotation), 0f);

        /// <summary>La main ne tient rien (arme, chargeur, cartouche, viseur, douille).</summary>
        public bool HandEmpty(HandSide hand) =>
            !(_loadout && _loadout.Grip.Value.Holds(hand)) && !(_chest && _chest.Carries(hand)) && !(_shells && _shells.Holds(hand))
            && !(_rounds && _rounds.Holds(hand)) && !(_rail && _rail.Busy(hand)) && !(_casings && _casings.Shown(hand));

        void Update()
        {
            if (!IsSpawned || !IsOwner || !_avatar || !_avatar.Head) return;
            var head = _avatar.Head.position;
            var yaw = BodyYaw();
            for (int i = 0; i < 2; i++)
            {
                var hand = (HandSide)i;
                var palm = _avatar.Hand(hand);
                bool eligible = palm && BagLayout.InZone(palm.position, head, yaw) && HandEmpty(hand)
                    && !(_hands && _hands.GripHeld(hand));
                if (_gestures[i].Tick(eligible, Time.deltaTime, HoldSeconds))
                {
                    if (IsOpen) Close(); else Open();
                    Haptics.Pulse(hand, 0.4f, 0.06f);
                }
                ShowRing(hand, palm, head);
            }
            if (HasExpired()) Resync();
        }

        void LateUpdate()
        {
            if (!IsOpen || !_avatar.Head) return;
            var pose = BagLayout.BagPose(_avatar.Head.position, BodyYaw());
            _view.SetPositionAndRotation(pose.position, pose.rotation);
        }

        public void Open()
        {
            if (!IsOwner) return;
            EnsureView();
            _view.gameObject.SetActive(true);
            RefreshViews();
            LateUpdate();
        }

        public void Close()
        {
            if (_view) _view.gameObject.SetActive(false);
        }

        // ───────────── prendre ─────────────

        /// <summary>
        /// Propriétaire : gâchette latérale sur la poignée du sac ouvert → il se ferme ; main libre sur un objet → elle le
        /// prend (affiché tout de suite, l'hôte confirme pour un chargeur ou une cartouche).
        /// </summary>
        public bool TryGrab(HandSide hand, Vector3 palm)
        {
            if (!IsOwner || !IsOpen) return false;
            if (Vector3.Distance(palm, _handle.position) <= HandleReach)
            {
                Close();
                Haptics.Pulse(hand, 0.3f, 0.04f);
                return true;
            }
            if (!HandEmpty(hand)) return false;
            var cell = CellUnder(palm, TakeReach);
            if (!cell.HasValue) return false;
            var serial = Contents.SerialAt(cell.Value.x, cell.Value.y);
            if (!serial.HasValue) return false;
            var item = Contents.Remove(serial.Value).Value;
            switch (item.Kind)
            {
                case BagKind.Magazine:
                    var mag = _mags.Mirror.Magazine(item.Mag) ?? new MagazineState(item.Mag, item.Ammo, 0);
                    _chest.ShowInHand(hand, mag, palm);
                    _pendingMags[item.Mag] = new PendingMag { Store = false, Type = item.Ammo, Since = Time.time, Hand = hand };
                    _mags.RequestTakeFromBag(item.Mag, hand);
                    break;
                case BagKind.Shell:
                    _shells.HoldPicked(hand);
                    _pendingShells.Add(new PendingShell { Delta = -1, Since = Time.time, Hand = hand });
                    _mags.RequestTakeShellFromBag(hand);
                    break;
                case BagKind.Optic:
                    _rail.BeginCarry(hand, item.Optic);
                    break;
                default:
                    Contents.TryAdd(ref item); // armes : tâche suivante (créatif)
                    return false;
            }
            RefreshViews();
            Haptics.Pulse(hand, 0.3f, 0.03f);
            ManeuverSounds.Play(this, SoundId.WeaponGrab, palm, 0.4f);
            return true;
        }

        /// <summary>Prise refusée par l'hôte (déjà retirée) : la main se vide ; le réalignement remet le sac d'accord.</summary>
        void OnTakeRefused(HandSide hand)
        {
            // La prise en route a pu être effacée déjà (l'hôte a retiré l'objet, vu au miroir avant le refus) : on vide la
            // main de ce qu'elle montre sans que le miroir le lui donne.
            foreach (var id in _pendingMags.Where(kv => !kv.Value.Store && kv.Value.Hand == hand).Select(kv => kv.Key).ToList())
                _pendingMags.Remove(id);
            _pendingShells.RemoveAll(s => s.Delta < 0 && s.Hand == hand);
            var shown = _chest ? _chest.CarriedMag(hand) : null;
            if (shown != null && _mags.Mirror.InHand(hand)?.Id != shown.Id) _chest.HandOff(hand);
            if (_shells && _shells.Holds(hand) && !_mags.Mirror.ShellInHand(hand)) _shells.HandOff(hand);
            Resync();
        }

        // ───────────── ranger ─────────────

        /// <summary>
        /// Propriétaire : la main relâche au-dessus du sac ouvert un chargeur, une cartouche de chasse ou un viseur. Place
        /// libre : rangé tout de suite (l'hôte confirme les munitions). Pas de place : vibration, l'objet reste en main
        /// (vrai). Autre chose (arme, balle d'arme à chargeur) ou ailleurs : faux, le lâcher suit son cours.
        /// </summary>
        public bool Release(HandSide hand, Vector3 velocity)
        {
            if (!IsOwner || !IsOpen || !_avatar.Hand(hand)) return false;
            var palm = _avatar.Hand(hand).position;
            if (!OverGrid(palm, StoreReach)) return false;
            BagItem item;
            var mag = _chest ? _chest.CarriedMag(hand) : null;
            if (mag != null) item = BagItem.OfMag(mag.Id, mag.Type);
            else if (_shells && _shells.Holds(hand)) item = BagItem.OfShell();
            else if (_rail && _rail.Carried(hand) is Optic optic) item = BagItem.OfOptic(optic);
            else return false;

            if (!Contents.TryAdd(ref item))
            {
                Haptics.Pulse(hand, 0.1f, 0.02f);
                return true;
            }
            switch (item.Kind)
            {
                case BagKind.Magazine:
                    _chest.HandOff(hand);
                    _pendingMags[item.Mag] = new PendingMag { Store = true, Type = item.Ammo, Since = Time.time, Hand = hand };
                    _mags.RequestStoreInBag(hand);
                    break;
                case BagKind.Shell:
                    _shells.HandOff(hand);
                    _pendingShells.Add(new PendingShell { Delta = 1, Since = Time.time, Hand = hand });
                    _mags.RequestStoreShellInBag(hand);
                    break;
                case BagKind.Optic:
                    _rail.HandOff(hand);
                    break;
            }
            RefreshViews();
            Haptics.Pulse(hand, 0.25f, 0.03f);
            ManeuverSounds.Play(this, SoundId.WeaponRelease, palm, 0.4f);
            return true;
        }

        // ───────────── réalignement sur le registre ─────────────

        bool HasExpired()
        {
            float now = Time.time;
            foreach (var p in _pendingMags.Values) if (now - p.Since > PendingTimeout) return true;
            foreach (var p in _pendingShells) if (now - p.Since > PendingTimeout) return true;
            return false;
        }

        /// <summary>
        /// Chargeurs et cartouches du sac = ceux du miroir, plus les rangements en route, moins les prises en route.
        /// Ce qui est vu au miroir, ou trop ancien, n'est plus en route.
        /// </summary>
        void Resync()
        {
            if (!_mags) return;
            var mirror = _mags.Mirror;
            var inBag = mirror.BagMags().Select(m => (m.Id, m.Type)).ToList();
            float now = Time.time;
            foreach (var kv in _pendingMags.ToList())
            {
                bool seen = kv.Value.Store == inBag.Any(m => m.Id == kv.Key);
                if (seen || now - kv.Value.Since > PendingTimeout) _pendingMags.Remove(kv.Key);
            }
            var wanted = inBag.Where(m => !(_pendingMags.TryGetValue(m.Id, out var p) && !p.Store)).ToList();
            foreach (var kv in _pendingMags)
                if (kv.Value.Store && !wanted.Any(m => m.Id == kv.Key)) wanted.Add((kv.Key, kv.Value.Type));

            int diff = mirror.BagShells - _lastBagShells;
            _lastBagShells = mirror.BagShells;
            for (; diff > 0; diff--) { int k = _pendingShells.FindIndex(s => s.Delta > 0); if (k < 0) break; _pendingShells.RemoveAt(k); }
            for (; diff < 0; diff++) { int k = _pendingShells.FindIndex(s => s.Delta < 0); if (k < 0) break; _pendingShells.RemoveAt(k); }
            _pendingShells.RemoveAll(s => now - s.Since > PendingTimeout);
            int shells = Mathf.Max(0, mirror.BagShells + _pendingShells.Sum(s => s.Delta));

            Contents.SyncAmmo(wanted, shells);
            RefreshViews();
        }

        // ───────────── vue ─────────────

        /// <summary>Point dans le repère du quadrillage (vue créée).</summary>
        Vector3 GridLocal(Vector3 world) => _grid.InverseTransformPoint(world);

        bool OverGrid(Vector3 palm, float reach)
        {
            var l = GridLocal(palm);
            var size = GridSize;
            return Mathf.Abs(l.y) <= reach && l.x >= 0f && l.x <= size.x && l.z <= 0f && l.z >= -size.y;
        }

        Vector2Int? CellUnder(Vector3 palm, float reach)
        {
            if (!OverGrid(palm, reach)) return null;
            var l = GridLocal(palm);
            int col = Mathf.Clamp(Mathf.FloorToInt(l.x / BagLayout.CellSize), 0, InventoryBag.Columns - 1);
            int row = Mathf.Clamp(Mathf.FloorToInt(-l.z / BagLayout.CellSize), 0, InventoryBag.Rows - 1);
            return new Vector2Int(col, row);
        }

        /// <summary>Une copie réduite par objet rangé, centrée dans son rectangle (sac ouvert seulement).</summary>
        void RefreshViews()
        {
            if (!_grid) return;
            var present = new HashSet<int>(Contents.Items.Select(i => i.Serial));
            foreach (var serial in _slotViews.Keys.Where(s => !present.Contains(s)).ToList())
            {
                if (_slotViews[serial]) Destroy(_slotViews[serial]);
                _slotViews.Remove(serial);
            }
            foreach (var item in Contents.Items)
            {
                var cell = Contents.CellOf(item.Serial);
                if (!cell.HasValue) continue;
                if (!_slotViews.TryGetValue(item.Serial, out var view) || !view)
                    _slotViews[item.Serial] = view = BuildSlotView(item);
                var r = cell.Value;
                view.transform.localPosition = RectCenter(r);
                view.transform.localRotation = Quaternion.identity;
                FitInto(view.transform, new Vector2(r.width, r.height) * BagLayout.CellSize);
            }
        }

        GameObject BuildSlotView(BagItem item)
        {
            var holder = new GameObject($"Slot {item.Kind} {item.Serial}");
            holder.transform.SetParent(_grid, false);
            GameObject model = null;
            switch (item.Kind)
            {
                case BagKind.Magazine:
                    var mp = _chest && (int)item.Ammo < _chest.MagazinePrefabs.Length ? _chest.MagazinePrefabs[(int)item.Ammo] : null;
                    if (mp)
                    {
                        var mv = Instantiate(mp, holder.transform, false);
                        var state = _mags.Mirror.Magazine(item.Mag);
                        if (state != null) mv.ShowRounds(state.Rounds);
                        model = mv.gameObject;
                    }
                    break;
                case BagKind.Shell:
                    if (_shells && _shells.Shell) model = Instantiate(_shells.Shell, holder.transform, false);
                    break;
                case BagKind.Optic:
                    var op = _optics && _optics.Prefabs != null && (int)item.Optic < _optics.Prefabs.Length ? _optics.Prefabs[(int)item.Optic] : null;
                    if (op) model = WeaponDisplay.BuildOpticCopy(op, holder.transform).gameObject;
                    break;
            }
            if (model)
            {
                model.name = "Model";
                model.SetActive(true);
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var rb in model.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
            }
            return holder;
        }

        /// <summary>
        /// Couche la copie à plat, axe long le long des rangées (z du quadrillage), puis la réduit pour tenir dans son
        /// rectangle, centrée, posée sur le fond.
        /// </summary>
        public static void FitInto(Transform holder, Vector2 rect)
        {
            if (holder.childCount == 0) return;
            var model = holder.GetChild(0);
            model.localScale = Vector3.one;
            model.localRotation = Quaternion.identity;
            model.localPosition = Vector3.zero;
            var b = WeaponDisplay.LocalBounds(model, model);
            var s = b.size;
            if (s.sqrMagnitude < 1e-8f) return;
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            var order = new[] { 0, 1, 2 }.OrderByDescending(i => s[i]).ToArray();
            model.localRotation = Quaternion.Inverse(Quaternion.LookRotation(axes[order[0]], axes[order[2]]));
            b = WeaponDisplay.LocalBounds(model, holder);
            float scale = Mathf.Min(1f, rect.x * SlotFill / Mathf.Max(b.size.x, 1e-4f), rect.y * SlotFill / Mathf.Max(b.size.z, 1e-4f));
            model.localScale = Vector3.one * scale;
            b = WeaponDisplay.LocalBounds(model, holder);
            model.localPosition = new Vector3(-b.center.x, -b.min.y + 0.002f, -b.center.z);
        }

        void EnsureView()
        {
            if (_view) return;
            _view = new GameObject("InventoryBag").transform;
            if (BagPrefab)
            {
                var model = Instantiate(BagPrefab, _view, false);
                model.name = "Model";
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
            }
            var size = GridSize;
            _grid = new GameObject("Grid").transform;
            _grid.SetParent(_view, false);
            _grid.localPosition = new Vector3(-size.x * 0.5f, 0.004f, size.y * 0.5f);
            _handle = new GameObject("Handle").transform;
            _handle.SetParent(_view, false);
            _handle.localPosition = HandleLocal;
            _view.gameObject.SetActive(false);
        }

        /// <summary>Poignée : au-dessus du bord du haut du sac (loin du joueur).</summary>
        public static Vector3 HandleLocal => new Vector3(0f, 0.07f, GridSize.y * 0.5f + 0.045f);

        // ───────────── anneau du geste ─────────────

        void ShowRing(HandSide hand, Transform palm, Vector3 head)
        {
            int i = (int)hand;
            float p = _gestures[i].Progress;
            if (p <= 0f || !palm)
            {
                if (_rings[i]) _rings[i].gameObject.SetActive(false);
                return;
            }
            var ring = Ring(i);
            ring.gameObject.SetActive(true);
            int n = Mathf.Max(2, Mathf.CeilToInt(p * 32f) + 1);
            ring.positionCount = n;
            var center = palm.position;
            var normal = (head - center).normalized;
            var right = Vector3.Cross(Vector3.up, normal);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            right.Normalize();
            var up = Vector3.Cross(normal, right);
            for (int k = 0; k < n; k++)
            {
                float a = p * Mathf.PI * 2f * k / (n - 1);
                ring.SetPosition(k, center + (up * Mathf.Cos(a) + right * Mathf.Sin(a)) * RingRadius);
            }
        }

        LineRenderer Ring(int i)
        {
            if (_rings[i]) return _rings[i];
            if (!_ringMaterial)
            {
                var shader = Shader.Find("VRFPS/Panel");
                _ringMaterial = shader ? new Material(shader) : null;
                if (_ringMaterial)
                {
                    _ringMaterial.SetColor("_Color", new Color(0.55f, 0.85f, 0.45f, 0.9f));
                    _ringMaterial.SetFloat("_Edge", 0f);
                    _ringMaterial.SetFloat("_EdgeGlow", 0f);
                }
            }
            var line = new GameObject("BagRing " + (HandSide)i).AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.startWidth = line.endWidth = 0.004f;
            line.sharedMaterial = _ringMaterial;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            _rings[i] = line;
            return line;
        }
    }
}
