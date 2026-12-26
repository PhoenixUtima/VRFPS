using System.Collections.Generic;
using System.Linq;
using TMPro;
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
    /// En créatif : sans limite, armes comprises, en pages ARMES / CHARGEURS / VISEURS de 4 × 3 tuiles
    /// (<see cref="CreativeBagLayout"/>), onglets et flèches pressés à la gâchette latérale.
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
        /// <summary>Ouvert par la main derrière le dos (casque). Faux au clavier et au doigt : les bras y pendent, une touche l'ouvre.</summary>
        public bool ByGesture = true;
        /// <summary>Où tenir le sac ouvert ; null : devant et sous les yeux (<see cref="BagLayout.BagPose"/>).</summary>
        public System.Func<Pose> Place;

        public InventoryBag Contents { get; private set; } = new InventoryBag(GameMode.Real);

        PlayerAvatar _avatar;
        WeaponRig _rig;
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

        /// <summary>Chargeur rangé ou pris, prédit, en attente du registre de l'hôte.</summary>
        public struct PendingMag { public bool Store; public AmmoType Type; public float Since; public HandSide Hand; }
        readonly Dictionary<ItemId, PendingMag> _pendingMags = new Dictionary<ItemId, PendingMag>();
        struct PendingShell { public int Delta; public float Since; public HandSide Hand; }
        readonly List<PendingShell> _pendingShells = new List<PendingShell>();
        int _lastBagShells;
        /// <summary>Numéros des chargeurs du sac au dernier réalignement (pour reconnaître un vrai numéro qui arrive).</summary>
        readonly HashSet<ItemId> _knownBag = new HashSet<ItemId>();

        /// <summary>Copie affichée de chaque objet du sac, par numéro.</summary>
        readonly Dictionary<int, GameObject> _slotViews = new Dictionary<int, GameObject>();

        /// <summary>Créatif : page affichée et rang de la page (◀ ▶).</summary>
        public BagPage CurrentPage { get; private set; } = BagPage.Weapons;
        public int PageIndex { get; private set; }
        public int PageCount => CreativeBagLayout.PageCount(Contents.Page(CurrentPage).Count, CurrentPage);
        /// <summary>Copies affichées (tests).</summary>
        public int ShownCount => _slotViews.Values.Count(v => v);

        Transform _creativeUi;
        readonly Renderer[] _tabPlates = new Renderer[3];
        TextMeshPro _pageLabel;
        Material _tabIdle, _tabActive;
        static readonly string[] TabNames = { "ARMES", "CHARGEURS", "VISEURS" };

        public bool IsOpen => _view && _view.gameObject.activeSelf;

        // Ouvert ou fermé, vu par les autres joueurs (la musette au dos de l'avatar se cache sac ouvert).
        readonly NetworkVariable<bool> _openShared = new NetworkVariable<bool>(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        /// <summary>Sac ouvert : chez le propriétaire, son sac ; chez les autres, l'état partagé.</summary>
        public bool SeenOpen => IsSpawned && !IsOwner ? _openShared.Value : IsOpen;

        void PublishOpen()
        {
            if (IsSpawned && IsOwner && _openShared.Value != IsOpen) _openShared.Value = IsOpen;
        }
        public Transform View => IsOpen ? _view : null;
        public Transform Grid => IsOpen ? _grid : null;
        public Transform Handle => IsOpen ? _handle : null;

        /// <summary>Largeur et hauteur du quadrillage (m).</summary>
        public static Vector2 GridSize => new Vector2(InventoryBag.Columns, InventoryBag.Rows) * BagLayout.CellSize;

        public float RingProgress(HandSide hand) => _gestures[(int)hand].Progress;

        /// <summary>Copie affichée de cet objet (tests), ou null.</summary>
        public GameObject SlotView(int serial) => _slotViews.TryGetValue(serial, out var v) && v ? v : null;

        /// <summary>Centre du rectangle (réel) ou de la tuile affichée (créatif) de cet objet, sac ouvert ; sinon null.</summary>
        public Vector3? SlotCenter(int serial)
        {
            if (!IsOpen) return null;
            if (Contents.Mode == GameMode.Creative)
            {
                int k = ShownItems().FindIndex(i => i.Serial == serial);
                return k >= 0 ? FromLayout(CreativeBagLayout.Tile(k, CurrentPage).center) : (Vector3?)null;
            }
            var cell = Contents.CellOf(serial);
            return cell.HasValue ? _grid.TransformPoint(RectCenter(cell.Value)) : (Vector3?)null;
        }

        /// <summary>Créatif : centre de l'onglet de cette page / d'une flèche, sur le fond du sac ouvert.</summary>
        public Vector3 TabCenter(BagPage page) => FromLayout(CreativeBagLayout.Tab((int)page).center);
        public Vector3 ArrowCenter(bool next) => FromLayout((next ? CreativeBagLayout.Next : CreativeBagLayout.Previous).center);

        /// <summary>Point de la disposition créative (x à droite, y vers le bas) → monde.</summary>
        Vector3 FromLayout(Vector2 p) => _grid.TransformPoint(new Vector3(p.x, 0f, -p.y));

        /// <summary>Créatif : objets de la page affichée, au rang affiché.</summary>
        List<BagItem> ShownItems() =>
            Contents.Page(CurrentPage).Skip(PageIndex * CreativeBagLayout.TilesPerPageOf(CurrentPage))
                .Take(CreativeBagLayout.TilesPerPageOf(CurrentPage)).ToList();

        /// <summary>Centre d'un rectangle de places, dans le repère du quadrillage.</summary>
        public static Vector3 RectCenter(RectInt r) =>
            new Vector3((r.x + r.width * 0.5f) * BagLayout.CellSize, 0f, -(r.y + r.height * 0.5f) * BagLayout.CellSize);

        void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _rig = GetComponent<WeaponRig>();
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
            SyncMode();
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
            if (_tabIdle) Destroy(_tabIdle);
            if (_tabActive) Destroy(_tabActive);
        }

        Quaternion BodyYaw() =>
            _holsters ? _holsters.BodyYaw : Quaternion.Euler(0f, HolsterLayout.HeadYaw(_avatar.Head.rotation), 0f);

        /// <summary>La main ne tient rien (arme, chargeur, cartouche, viseur, douille).</summary>
        public bool HandEmpty(HandSide hand) =>
            !(_loadout && _loadout.Hands.Value.Holds(hand)) && !(_chest && _chest.Carries(hand)) && !(_shells && _shells.Holds(hand))
            && !(_rounds && _rounds.Holds(hand)) && !(_rail && _rail.Busy(hand)) && !(_casings && _casings.Shown(hand));

        void Update()
        {
            PublishOpen();
            if (!IsSpawned || !IsOwner || !_avatar || !_avatar.Head) return;
            var head = _avatar.Head.position;
            var yaw = BodyYaw();
            for (int i = 0; i < 2; i++)
            {
                var hand = (HandSide)i;
                var palm = _avatar.Hand(hand);
                bool eligible = ByGesture && palm && BagLayout.InZone(palm.position, head, yaw) && HandEmpty(hand)
                    && !(_hands && _hands.GripHeld(hand));
                if (_gestures[i].Tick(eligible, Time.deltaTime, HoldSeconds))
                {
                    if (IsOpen) Close(); else Open();
                    Haptics.Pulse(hand, 0.4f, 0.06f);
                }
                ShowRing(hand, palm, head);
            }
            SyncMode();
            if (HasExpired()) Resync();
        }

        void LateUpdate()
        {
            if (!IsOpen || !_avatar.Head) return;
            var pose = Place?.Invoke() ?? BagLayout.BagPose(_avatar.Head.position, BodyYaw());
            _view.SetPositionAndRotation(pose.position, pose.rotation);
        }

        public void Open()
        {
            if (!IsOwner) return;
            EnsureView();
            _view.gameObject.SetActive(true);
            if (Place != null && !_lamp) _lamp = Lamp(_view);
            RefreshViews();
            LateUpdate();
            PublishOpen();
        }

        Light _lamp;

        /// <summary>À l'écran, le fond du sac se lit même à l'ombre.</summary>
        static Light Lamp(Transform view)
        {
            var l = new GameObject("Lamp").AddComponent<Light>();
            l.transform.SetParent(view, false);
            l.transform.localPosition = new Vector3(0f, 0.32f, 0.05f);
            l.type = LightType.Point;
            l.range = 0.8f;
            l.intensity = 0.16f;
            l.color = new Color(1f, 0.93f, 0.82f);
            l.shadows = LightShadows.None;
            return l;
        }

        public void Close()
        {
            if (_view) _view.gameObject.SetActive(false);
            PublishOpen();
        }

        // ───────────── viser à la souris ─────────────

        /// <summary>Point du fond (sac ouvert) sur ce rayon.</summary>
        public Vector3 Point(Ray ray) => new Plane(_grid.up, _grid.position).Raycast(ray, out float d) ? ray.GetPoint(d) : ray.origin;

        public bool Over(Ray ray) => IsOpen && OverGrid(Point(ray), 0.01f);

        /// <summary>Ce qu'une main prendrait sous ce rayon : où poser la paume, et l'objet (null : onglet ou flèche) ; null s'il n'y a rien.</summary>
        public Vector3? Target(Ray ray, out BagItem? item)
        {
            item = null;
            if (!Over(ray)) return null;
            var l = GridLocal(Point(ray));
            int? serial = null;
            if (Contents.Mode == GameMode.Creative)
            {
                var hit = CreativeBagLayout.Hit(new Vector2(l.x, -l.z), CurrentPage);
                if (hit.Kind == CreativeHitKind.Tab) return TabCenter((BagPage)hit.Index);
                if (hit.Kind == CreativeHitKind.Previous || hit.Kind == CreativeHitKind.Next) return ArrowCenter(hit.Kind == CreativeHitKind.Next);
                var shown = ShownItems();
                if (hit.Kind == CreativeHitKind.Tile && hit.Index < shown.Count) serial = shown[hit.Index].Serial;
            }
            else if (CellUnder(Point(ray), TakeReach) is Vector2Int cell) serial = Contents.SerialAt(cell.x, cell.y);
            if (!serial.HasValue) return null;
            item = Contents.Items.First(i => i.Serial == serial.Value);
            return SlotCenter(serial.Value);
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
            if (Contents.Mode == GameMode.Creative) return TryGrabCreative(hand, palm);
            var cell = CellUnder(palm, TakeReach);
            if (!cell.HasValue) return false;
            var serial = Contents.SerialAt(cell.Value.x, cell.Value.y);
            return serial.HasValue && Take(hand, palm, serial.Value);
        }

        /// <summary>Créatif : onglet → sa page ; flèche → page voisine ; tuile → l'objet.</summary>
        bool TryGrabCreative(HandSide hand, Vector3 palm)
        {
            var l = GridLocal(palm);
            if (Mathf.Abs(l.y) > TakeReach) return false;
            var hit = CreativeBagLayout.Hit(new Vector2(l.x, -l.z), CurrentPage);
            switch (hit.Kind)
            {
                case CreativeHitKind.Tab:
                    CurrentPage = (BagPage)hit.Index;
                    PageIndex = 0;
                    break;
                case CreativeHitKind.Previous:
                case CreativeHitKind.Next:
                    PageIndex = Mathf.Clamp(PageIndex + (hit.Kind == CreativeHitKind.Next ? 1 : -1), 0, PageCount - 1);
                    break;
                case CreativeHitKind.Tile:
                    var shown = ShownItems();
                    return hit.Index < shown.Count && Take(hand, palm, shown[hit.Index].Serial);
                default:
                    return false;
            }
            RefreshViews();
            Haptics.Pulse(hand, 0.15f, 0.02f);
            return true;
        }

        /// <summary>La main prend cet objet du sac : il sort tout de suite ; l'hôte confirme chargeurs et cartouches.</summary>
        bool Take(HandSide hand, Vector3 palm, int serial)
        {
            var item = Contents.Items.First(i => i.Serial == serial);
            if (item.Kind == BagKind.Weapon && !(_loadout && _loadout.CanTakeFromRack(item.Model)))
            {
                Haptics.Pulse(hand, 0.1f, 0.02f); // limite d'exemplaires (ou plus de place) : l'arme reste dans le sac
                return true;
            }
            Contents.Remove(serial);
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
                case BagKind.Weapon:
                    if (!_loadout.TakeFromBag(item, hand))
                    {
                        Contents.TryAdd(ref item);
                        Haptics.Pulse(hand, 0.1f, 0.02f);
                        RefreshViews();
                        return true;
                    }
                    break;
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
            return OverGrid(palm, StoreReach) && Store(hand, palm);
        }

        /// <summary>Propriétaire : le sac, ouvert ou non, a la place d'un chargeur de cette sorte.</summary>
        public bool RoomFor(AmmoType type) => Contents.CanAdd(BagItem.OfMag(default, type));

        /// <summary>Propriétaire : poche du plastron pleine, le chargeur de cette main va dans le sac, ouvert ou non ; faux s'il n'y entre pas.</summary>
        public bool StoreHeldMag(HandSide hand)
        {
            var mag = IsOwner && _chest ? _chest.CarriedMag(hand) : null;
            return mag != null && RoomFor(mag.Type) && _avatar.Hand(hand) && Store(hand, _avatar.Hand(hand).position);
        }

        bool Store(HandSide hand, Vector3 palm)
        {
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
            if (IsOpen) { ShowPageOf(item); RefreshViews(); }
            Haptics.Pulse(hand, 0.25f, 0.03f);
            ManeuverSounds.Play(this, SoundId.WeaponRelease, palm, 0.4f);
            return true;
        }

        /// <summary>Propriétaire : range ce viseur, sac ouvert ou non ; faux s'il n'y a plus de place.</summary>
        public bool StoreOptic(Optic optic)
        {
            var item = BagItem.OfOptic(optic);
            if (!IsOwner || optic == Optic.None || !Contents.TryAdd(ref item)) return false;
            if (IsOpen) RefreshViews();
            return true;
        }

        /// <summary>Propriétaire : sort un viseur de cette sorte ; faux s'il n'y en a pas.</summary>
        public bool TakeOptic(Optic optic)
        {
            foreach (var i in Contents.Items)
            {
                if (i.Kind != BagKind.Optic || i.Optic != optic) continue;
                Contents.Remove(i.Serial);
                if (IsOpen) RefreshViews();
                return true;
            }
            return false;
        }

        /// <summary>Début de manche ou retour : plus aucun viseur rangé.</summary>
        public void DropOptics()
        {
            foreach (var i in Contents.Items.Where(i => i.Kind == BagKind.Optic).ToArray()) Contents.Remove(i.Serial);
            if (IsOpen) RefreshViews();
        }

        /// <summary>Créatif : la page de l'objet rangé s'affiche, à son dernier rang (là où il vient d'arriver).</summary>
        void ShowPageOf(BagItem item)
        {
            if (Contents.Mode != GameMode.Creative) return;
            CurrentPage = InventoryBag.PageOf(item);
            PageIndex = PageCount - 1;
        }

        /// <summary>
        /// Propriétaire, arme lâchée par sa dernière main (la main ou la poignée au-dessus du sac ouvert). Créatif : elle
        /// quitte l'inventaire comme au râtelier et entre au sac avec son viseur et sa position sur le rail (vrai). Réel :
        /// vibration de refus, faux (elle tombe normalement).
        /// </summary>
        public bool TryStoreWeapon(HandSide hand, Vector3 palm, Vector3? grip, ItemId weapon)
        {
            if (!IsOwner || !IsOpen || !_loadout) return false;
            if (!OverGrid(palm, StoreReach) && !(grip.HasValue && OverGrid(grip.Value, StoreReach))) return false;
            if (Contents.Mode != GameMode.Creative)
            {
                Haptics.Pulse(hand, 0.1f, 0.02f);
                return false;
            }
            var state = _loadout.StoreInBag(weapon);
            if (state == null) return false;
            var item = BagItem.OfWeapon(state.Model, state.Optic, state.RailPos, weapon, state.Suppressed, state.Side);
            Contents.TryAdd(ref item);
            ShowPageOf(item);
            RefreshViews();
            Haptics.Pulse(hand, 0.5f, 0.05f);
            return true;
        }

        /// <summary>Le rappel créatif peut passer par le sac (aucun étui libre).</summary>
        public bool AcceptsRecall => IsOwner && Contents.Mode == GameMode.Creative;

        /// <summary>Propriétaire : l'arme rappelée entre au sac (prédit ; <see cref="ForgetRecalled"/> si l'hôte refuse).</summary>
        public void StoreRecalled(WeaponState state)
        {
            var item = BagItem.OfWeapon(state.Model, state.Optic, state.RailPos, state.Item, state.Suppressed, state.Side);
            Contents.TryAdd(ref item);
            RefreshViews();
        }

        /// <summary>Rappel refusé par l'hôte : l'arme venue de cette source quitte le sac. Vrai si elle y était.</summary>
        public bool ForgetRecalled(ItemId source)
        {
            var found = Contents.Items.Where(i => i.Kind == BagKind.Weapon && i.Source == source).Select(i => i.Serial).ToList();
            foreach (var serial in found) Contents.Remove(serial);
            if (found.Count > 0) RefreshViews();
            return found.Count > 0;
        }

        /// <summary>
        /// Le mode de partie vu par le propriétaire a changé : le sac passe dans ce mode. Ce qui en sort (armes ; en réel,
        /// ce qui ne rentre plus) disparaît, l'hôte retire les chargeurs et cartouches concernés.
        /// </summary>
        void SyncMode()
        {
            if (!_mags) return;
            var mode = (GameMode)_mags.Mode.Value;
            if (mode == Contents.Mode) return;
            var gone = Contents.SetMode(mode);
            var mags = gone.Where(i => i.Kind == BagKind.Magazine).Select(i => i.Mag).ToArray();
            int shells = gone.Count(i => i.Kind == BagKind.Shell);
            float now = Time.time;
            foreach (var g in gone.Where(i => i.Kind == BagKind.Magazine))
                _pendingMags[g.Mag] = new PendingMag { Store = false, Type = g.Ammo, Since = now };
            for (int k = 0; k < shells; k++) _pendingShells.Add(new PendingShell { Delta = -1, Since = now });
            if (mags.Length > 0 || shells > 0) _mags.RequestDiscardFromBag(mags, shells);
            PageIndex = 0;
            if (_creativeUi) _creativeUi.gameObject.SetActive(mode == GameMode.Creative);
            RefreshViews();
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
            var wanted = ShownMags(inBag, _pendingMags, _knownBag, now);
            _knownBag.Clear();
            foreach (var m in inBag) _knownBag.Add(m.Item1);

            int diff = mirror.BagShells - _lastBagShells;
            _lastBagShells = mirror.BagShells;
            for (; diff > 0; diff--) { int k = _pendingShells.FindIndex(s => s.Delta > 0); if (k < 0) break; _pendingShells.RemoveAt(k); }
            for (; diff < 0; diff++) { int k = _pendingShells.FindIndex(s => s.Delta < 0); if (k < 0) break; _pendingShells.RemoveAt(k); }
            _pendingShells.RemoveAll(s => now - s.Since > PendingTimeout);
            int shells = Mathf.Max(0, mirror.BagShells + _pendingShells.Sum(s => s.Delta));

            Contents.SyncAmmo(wanted, shells);
            RefreshViews();
        }

        /// <summary>Numéro provisoire d'un chargeur pris au plastron en créatif (avant celui de l'hôte).</summary>
        public static bool IsProvisional(ItemId id) => id.Value >= uint.MaxValue - 1u;

        /// <summary>
        /// Chargeurs à montrer : ceux du registre (<paramref name="inBag"/>), moins les prises en route, plus les
        /// rangements en route. Un rangement en route est fini quand le registre le montre, ou trop ancien ; un rangement
        /// sous numéro provisoire est fini dès qu'un chargeur du même type arrive sous un numéro nouveau (pas dans
        /// <paramref name="known"/>) : sinon il s'affichait en double jusqu'à <see cref="PendingTimeout"/>.
        /// </summary>
        public static List<(ItemId, AmmoType)> ShownMags(List<(ItemId, AmmoType)> inBag, Dictionary<ItemId, PendingMag> pending,
            HashSet<ItemId> known, float now)
        {
            var fresh = inBag.Where(m => !known.Contains(m.Item1) && !pending.ContainsKey(m.Item1)).ToList();
            foreach (var kv in pending.ToList())
            {
                bool seen = kv.Value.Store == inBag.Any(m => m.Item1 == kv.Key);
                if (!seen && kv.Value.Store && IsProvisional(kv.Key))
                {
                    int i = fresh.FindIndex(m => m.Item2 == kv.Value.Type);
                    if (i >= 0) { fresh.RemoveAt(i); seen = true; }
                }
                if (seen || now - kv.Value.Since > PendingTimeout) pending.Remove(kv.Key);
            }
            var wanted = inBag.Where(m => !(pending.TryGetValue(m.Item1, out var p) && !p.Store)).ToList();
            foreach (var kv in pending)
                if (kv.Value.Store && !wanted.Any(m => m.Item1 == kv.Key)) wanted.Add((kv.Key, kv.Value.Type));
            return wanted;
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

        /// <summary>
        /// Une copie réduite par objet rangé, sac ouvert : centrée dans son rectangle (réel), ou dans sa tuile pour la page
        /// affichée (créatif).
        /// </summary>
        void RefreshViews()
        {
            if (!_grid) return;
            bool creative = Contents.Mode == GameMode.Creative;
            if (creative) PageIndex = Mathf.Clamp(PageIndex, 0, PageCount - 1);
            var shown = creative ? ShownItems() : Contents.Items.ToList();
            var present = new HashSet<int>(shown.Select(i => i.Serial));
            foreach (var serial in _slotViews.Keys.Where(k => !present.Contains(k)).ToList())
            {
                if (_slotViews[serial]) Destroy(_slotViews[serial]);
                _slotViews.Remove(serial);
            }
            for (int k = 0; k < shown.Count; k++)
            {
                var item = shown[k];
                Vector3 center;
                Vector2 rect;
                if (creative)
                {
                    var tile = CreativeBagLayout.Tile(k, CurrentPage);
                    center = new Vector3(tile.center.x, 0f, -tile.center.y);
                    rect = tile.size;
                }
                else
                {
                    var cell = Contents.CellOf(item.Serial);
                    if (!cell.HasValue) continue;
                    center = RectCenter(cell.Value);
                    rect = new Vector2(cell.Value.width, cell.Value.height) * BagLayout.CellSize;
                }
                if (!_slotViews.TryGetValue(item.Serial, out var view) || !view)
                    _slotViews[item.Serial] = view = BuildSlotView(item);
                view.transform.localPosition = center;
                view.transform.localRotation = Quaternion.identity;
                FitInto(view.transform, rect, longAlongRows: !creative);
            }
            RefreshCreativeUi();
        }

        void RefreshCreativeUi()
        {
            if (!_creativeUi) return;
            bool creative = Contents.Mode == GameMode.Creative;
            _creativeUi.gameObject.SetActive(creative);
            if (!creative) return;
            for (int i = 0; i < 3; i++)
                if (_tabPlates[i] && _tabIdle) _tabPlates[i].sharedMaterial = i == (int)CurrentPage ? _tabActive : _tabIdle;
            if (_pageLabel) _pageLabel.text = PageCount > 1 ? $"{PageIndex + 1}/{PageCount}" : "";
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
                case BagKind.Weapon:
                    var wp = _rig && _rig.Prefabs != null && (int)item.Model < _rig.Prefabs.Length ? _rig.Prefabs[(int)item.Model] : null;
                    if (wp)
                        model = WeaponDisplay.BuildCopy(wp, _optics ? _optics.Prefabs : null,
                            new WeaponSlotNet(item.Optic, item.RailPos, FireMode.Semi, item.Suppressed, item.Side), holder.transform, false).gameObject;
                    break;
            }
            if (model)
            {
                model.name = "Model";
                model.SetActive(true);
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var rb in model.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
                foreach (var b in model.GetComponentsInChildren<MonoBehaviour>(true)) b.enabled = false;
            }
            return holder;
        }

        /// <summary>
        /// Couche la copie à plat, axe long le long des rangées (z du quadrillage ; sinon le long des colonnes, x), puis la
        /// réduit pour tenir dans son rectangle (x × z), centrée, posée sur le fond.
        /// </summary>
        public static void FitInto(Transform holder, Vector2 rect, bool longAlongRows = true)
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
            var longest = axes[order[0]];
            var thinnest = axes[order[2]];
            model.localRotation = Quaternion.Inverse(longAlongRows
                ? Quaternion.LookRotation(longest, thinnest)
                : Quaternion.LookRotation(Vector3.Cross(longest, thinnest), thinnest));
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
            BuildCreativeUi();
            _view.gameObject.SetActive(false);
        }

        void BuildCreativeUi()
        {
            var shader = Shader.Find("VRFPS/Panel");
            if (shader)
            {
                _tabIdle = TabMaterial(shader, false);
                _tabActive = TabMaterial(shader, true);
            }
            _creativeUi = CreateCreativeUi(_grid, _tabIdle, _tabPlates, out _pageLabel);
            _creativeUi.gameObject.SetActive(false);
        }

        /// <summary>Matériau d'une plaque d'onglet ou de flèche (page affichée : plus claire).</summary>
        public static Material TabMaterial(Shader panel, bool active)
        {
            var m = new Material(panel);
            m.SetColor("_Color", active ? new Color(0.42f, 0.5f, 0.3f, 0.95f) : new Color(0.18f, 0.21f, 0.14f, 0.95f));
            m.SetFloat("_Edge", 0f);
            m.SetFloat("_EdgeGlow", 0f);
            return m;
        }

        /// <summary>
        /// Onglets (plaques et noms), flèches et numéro de page, posés à plat sur le fond du sac créatif, sous
        /// <paramref name="grid"/>. <paramref name="plates"/> reçoit les trois plaques d'onglet.
        /// </summary>
        public static Transform CreateCreativeUi(Transform grid, Material idle, Renderer[] plates, out TextMeshPro pageLabel)
        {
            var root = new GameObject("Creative").transform;
            root.SetParent(grid, false);
            for (int i = 0; i < 3; i++)
            {
                var r = CreativeBagLayout.Tab(i);
                plates[i] = Plate(root, $"Tab {TabNames[i]}", r, idle);
                Label(root, TabNames[i], r, 0.16f);
            }
            Plate(root, "Previous", CreativeBagLayout.Previous, idle);
            Label(root, "<", CreativeBagLayout.Previous, 0.3f);
            Plate(root, "Next", CreativeBagLayout.Next, idle);
            Label(root, ">", CreativeBagLayout.Next, 0.3f);
            var mid = new Rect(CreativeBagLayout.Previous.xMax, CreativeBagLayout.Previous.y,
                CreativeBagLayout.Next.xMin - CreativeBagLayout.Previous.xMax, CreativeBagLayout.ArrowHeight);
            pageLabel = Label(root, "", mid, 0.2f);
            return root;
        }

        static Renderer Plate(Transform parent, string name, Rect r, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var col = go.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(col); else DestroyImmediate(col);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(r.center.x, 0.0015f, -r.center.y);
            go.transform.localScale = new Vector3(r.width - 0.006f, 0.003f, r.height - 0.006f);
            var rend = go.GetComponent<Renderer>();
            if (mat) rend.sharedMaterial = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return rend;
        }

        static TextMeshPro Label(Transform parent, string text, Rect r, float size)
        {
            var t = new GameObject("Label " + text).AddComponent<TextMeshPro>();
            t.transform.SetParent(parent, false);
            t.transform.localPosition = new Vector3(r.center.x, 0.0035f, -r.center.y);
            t.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            t.rectTransform.sizeDelta = r.size;
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = new Color(0.92f, 0.9f, 0.82f);
            t.text = text;
            return t;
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
