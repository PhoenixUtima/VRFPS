using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using VRFPS.Core;
using VRFPS.Net;
using VRFPS.Session;

namespace VRFPS.Weapons
{
    /// <summary>
    /// État des armes du joueur. Le propriétaire tient le modèle complet (inventaires, prise) et publie
    /// l'état visible ; les munitions font foi côté hôte.
    /// </summary>
    public class PlayerLoadout : NetworkBehaviour
    {
        public readonly NetworkVariable<LoadoutNet> Loadout = new NetworkVariable<LoadoutNet>(
            LoadoutNet.Default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>Prise de chaque arme tenue, sous sa main principale.</summary>
        public readonly NetworkVariable<HandsNet> Hands = new NetworkVariable<HandsNet>(
            HandsNet.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>Prefab réseau de l'arme lâchée au sol (sans lui, une arme lâchée est rangée).</summary>
        public DroppedWeapon DroppedPrefab;

        public enum ReleaseOutcome { Holstered, Dropped, Stowed }

        /// <summary>Modèle local du propriétaire (recréé au spawn avec les numéros de ce joueur).</summary>
        public WeaponInventory Inventory { get; private set; } = new WeaponInventory();
        /// <summary>Numéros des exemplaires pris au râtelier (propriétaire), à partir de <see cref="ItemSerials.FirstFree"/>.</summary>
        public ItemIdAllocator Ids { get; private set; } = new ItemIdAllocator(0, ItemCreator.Owner, ItemSerials.FirstFree);
        /// <summary>Armes tenues et leur prise (propriétaire) : une arme au plus par main.</summary>
        public HeldWeapons Held { get; } = new HeldWeapons();

        /// <summary>Propriétaire : cette main ne touche aucune arme.</summary>
        public bool HandFree(HandSide hand) => Held.HandFree(hand);

        /// <summary>Prise de l'arme tenue s'il n'y en a qu'une (propriétaire), sinon null.</summary>
        public GripModel SoleGrip => Held.Items.Count == 1 ? Held.For(Held.Items[0]) : null;

        /// <summary>Arme que cette main touche, d'après l'état partagé (vrai chez tous les joueurs).</summary>
        public ItemId? ItemTouchedBy(HandSide hand)
        {
            foreach (var p in BothHands.Sides) if (Hands.Value.For(p).Holds(hand)) return Loadout.Value.InHand(p);
            return null;
        }

        /// <summary>Numéro de l'arme tenue s'il n'y en a qu'une, d'après l'état partagé (vrai chez tous les joueurs).</summary>
        public ItemId? SoleItem => Loadout.Value.Sole;
        /// <summary>Modèle de l'arme tenue s'il n'y en a qu'une, d'après l'état partagé.</summary>
        public WeaponId? SoleModel => SoleItem is ItemId i ? Loadout.Value.ModelOf(i) : (WeaponId?)null;

        /// <summary>Arme arrivée dans l'inventaire à cette main : tenue par cette pièce, puis publiée.</summary>
        void Hold(ItemId item, HandSide hand, GripPart part = GripPart.Grip, Pose anchor = default)
        {
            Held.TryTake(item, hand, part, anchor);
            Publish();
        }

        public event Action Changed;

        /// <summary>Hôte : armes que ce joueur porte (ou vient de porter), d'après son état partagé.</summary>
        readonly CarryTracker _carried = new CarryTracker();

        public override void OnNetworkSpawn()
        {
            Loadout.OnValueChanged += OnAnyChanged;
            Hands.OnValueChanged += OnAnyChanged;
            if (IsServer)
            {
                Loadout.OnValueChanged += ObserveCarried;
                ObserveCarried(default, Loadout.Value);
            }
            if (IsOwner && Inventory.Owner != OwnerClientId)
            {
                Inventory = new WeaponInventory(OwnerClientId);
                Ids = new ItemIdAllocator(OwnerClientId, ItemCreator.Owner, ItemSerials.FirstFree);
                Publish();
            }
        }

        public override void OnNetworkDespawn()
        {
            Loadout.OnValueChanged -= OnAnyChanged;
            Hands.OnValueChanged -= OnAnyChanged;
            Loadout.OnValueChanged -= ObserveCarried;
            if (!IsServer) return;
            foreach (var w in DroppedWeapon.On(NetworkManager).ToArray())
                if (w.Carrier == OwnerClientId) w.NetworkObject.Despawn(true);
        }

        void OnAnyChanged<T>(T _, T __) => Changed?.Invoke();

        void ObserveCarried(LoadoutNet before, LoadoutNet now)
        {
            var items = new List<ItemId>(now.Count);
            for (int i = 0; i < now.Count; i++) items.Add(now.Entry(i).Item);
            _carried.Observe(items, Time.time);
            for (int i = 0; i < before.Count; i++)
            {
                var gone = before.Entry(i).Item;
                if (_refused.Contains(gone) && now.Location(gone) == null) ForgetAmmo(gone);
            }
            for (int i = 0; i < now.Count; i++) CheckRackCopy(now, now.Entry(i));
        }

        /// <summary>Hôte : oublie les balles d'une arme dans le registre de ce joueur.</summary>
        void ForgetAmmo(ItemId item)
        {
            var mags = GetComponent<PlayerMagazines>();
            if (mags) mags.ServerForget(item);
        }

        /// <summary>Exemplaires pris au râtelier déjà vus par l'hôte, et ceux qu'il a refusés.</summary>
        readonly HashSet<ItemId> _seenRack = new HashSet<ItemId>(), _refused = new HashSet<ItemId>();

        /// <summary>
        /// Hôte : un exemplaire neuf de ce joueur (numéro de râtelier, jamais vu) qui fait dépasser la limite est
        /// refusé ; le propriétaire le perd.
        /// </summary>
        void CheckRackCopy(LoadoutNet now, WeaponEntryNet e)
        {
            var item = e.Item;
            if (!IsRackNumber(item) || !_seenRack.Add(item)) return;
            if (ServerCopies(now, e.Model) <= CopyLimit) return;
            Debug.LogWarning($"[VRFPS] exemplaire {item} de trop pour le joueur {OwnerClientId} : refusé");
            _refused.Add(item);
            ForgetAmmo(item);
            RackRefusedRpc(item.Value);
        }

        /// <summary>Numéro d'un exemplaire neuf créé par ce joueur (râtelier ou sac).</summary>
        bool IsRackNumber(ItemId item) => !item.IsNone && item.CreatedFor(OwnerClientId)
            && item.Creator == ItemCreator.Owner && item.Serial >= ItemSerials.FirstFree;

        /// <summary>Hôte : exemplaires de ce modèle à ce joueur, portés d'après cet état partagé + au sol.</summary>
        int ServerCopies(LoadoutNet now, WeaponId model)
        {
            int copies = DroppedWeapon.CountOf(NetworkManager, OwnerClientId, model);
            for (int i = 0; i < now.Count; i++) if (now.Entry(i).Model == model) copies++;
            return copies;
        }

        /// <summary>
        /// Hôte : exemplaire neuf pris puis lâché avant que l'état partagé ne l'ait montré (moins d'un échange réseau).
        /// Mêmes conditions qu'à la prise (numéro jamais vu, limite d'exemplaires) ; il est alors vu et chargé ici.
        /// </summary>
        bool AdmitUnseenRackCopy(ItemId item, WeaponId model)
        {
            if (!IsRackNumber(item) || _seenRack.Contains(item) || !Enum.IsDefined(typeof(WeaponId), model)
                || ServerCopies(Loadout.Value, model) >= CopyLimit) return false;
            _seenRack.Add(item);
            var mags = GetComponent<PlayerMagazines>();
            if (mags) mags.ServerLoadNew(item, model);
            return true;
        }

        [Rpc(SendTo.Owner)]
        void RackRefusedRpc(uint item) => LoseWeapon(new ItemId(item));

        /// <summary>Hôte : arme trouvée qu'un autre avait déjà prise ; le propriétaire la perd.</summary>
        public void ServerTakeBack(ItemId item)
        {
            _refused.Add(item);
            ForgetAmmo(item);
            RackRefusedRpc(item.Value);
        }

        /// <summary>
        /// Hôte, début de manche : ce joueur n'a plus qu'un pistolet à l'étui, sans viseur, et dans le dos l'arme choisie
        /// (<paramref name="main"/>) avec le sien, et de quoi la recharger.
        /// </summary>
        public void ServerStartKit(WeaponId main = WeaponId.Pistol, Optic optic = Optic.None, bool suppressed = false)
        {
            foreach (var w in DroppedWeapon.On(NetworkManager).ToArray())
                if (w.Carrier == OwnerClientId) { ForgetAmmo(w.Item); w.NetworkObject.Despawn(true); }
            foreach (var o in VRFPS.Sights.DroppedOptic.On(NetworkManager).ToArray())
                if (o.OwnerPlayer == OwnerClientId) o.NetworkObject.Despawn(true);
            var mags = GetComponent<PlayerMagazines>();
            if (mags) mags.ServerStartKit();
            if (TryGetComponent<PlayerGrenades>(out var grenades)) grenades.ServerStartKit();
            if (TryGetComponent<PlayerCare>(out var care)) care.ServerStartKit();
            if (TryGetComponent<PlayerBoards>(out var boards)) boards.ServerStartKit();
            StartKitRpc((byte)main, (byte)optic, suppressed);
            if (TryGetComponent<VRFPS.Shop.PlayerStyle>(out var style)) style.ServerStartKit();
            if (!mags || main == WeaponId.Pistol) return;
            var ammo = WeaponCatalog.Get(main).Ammo;
            if (ammo == AmmoType.Shell12) mags.ServerGiveShells(BandolierLayout.Capacity);
            else for (int i = 0; i < 2; i++) mags.ServerGiveMag(ammo);
            mags.ServerGiveMag(AmmoType.Pistol9);
        }

        /// <summary>Équipements de départ reçus : le joueur à l'écran sort son arme quand ce nombre change.</summary>
        public int KitsGiven { get; private set; }

        [Rpc(SendTo.Owner)]
        void StartKitRpc(byte main, byte optic, bool suppressed)
        {
            var rail = GetComponent<VRFPS.Sights.RailMount>();
            foreach (var h in BothHands.Sides) if (rail && rail.Carried(h).HasValue) rail.CancelCarry(h);
            GetComponent<VRFPS.Player.PlayerBag>()?.DropOptics();
            var kit = main == (byte)WeaponId.Pistol ? new[] { WeaponId.Pistol } : new[] { WeaponId.Pistol, (WeaponId)main };
            var kept = kit.Select(Inventory.FindModel).ToArray();
            foreach (var item in Inventory.All.ToArray())
            {
                Held.Remove(item);
                if (!kept.Contains(item)) { Inventory.Remove(item); ReturnedToRackRpc(item.Value); }
                else Inventory.Stow(item);
            }
            for (int i = 0; i < kit.Length; i++)
            {
                if (!kept[i].HasValue)
                {
                    var made = WeaponState.CreateDefault(Ids.Next(), WeaponCatalog.Get(kit[i]));
                    Inventory.TryAdd(made, HandSide.Right);
                    Inventory.Stow(made.Item);
                    kept[i] = made.Item;
                }
                var state = Inventory.Get(kept[i].Value);
                state.Optic = Optic.None;
                state.Suppressed = i == 1 && suppressed;
                OpticRules.TakeOff(state, MountPlace.Side);
                if (i == 1 && optic != (byte)Optic.None) OpticRules.TryAttach(state, (Optic)optic, WeaponCatalog.Get(kit[i]).RailDefault);
            }
            KitsGiven++;
            Publish();
        }

        /// <summary>Hôte : exemplaire refusé (au-delà de la limite) — le registre ne le charge pas.</summary>
        public bool ServerRefused(ItemId item) => _refused.Contains(item);

        /// <summary>Propriétaire : l'arme quitte l'inventaire (et la main).</summary>
        void LoseWeapon(ItemId id)
        {
            if (!Inventory.Contains(id)) return;
            Held.Remove(id);
            Inventory.Remove(id);
            Publish();
        }

        /// <summary>Exemplaires par modèle et par joueur (réglage de partie).</summary>
        public int CopyLimit => SessionSettings.CurrentValues.Get(SettingId.CopiesPerModel);

        /// <summary>Exemplaires de ce modèle à ce joueur : portés + au sol dont il est le porteur.</summary>
        public int CopiesOf(WeaponId model) => Inventory.CountOf(model)
            + (IsSpawned ? DroppedWeapon.CountOf(NetworkManager, OwnerClientId, model) : 0);

        /// <summary>Limite d'exemplaires pas atteinte et une main libre (les étuis pleins n'empêchent pas de tenir).</summary>
        public bool CanTakeFromRack(WeaponId model) => RoomFor(model);

        /// <summary>Propriétaire : allume ou éteint la lampe ou le laser de cette arme ; faux sans l'un ni l'autre.</summary>
        public bool SwitchSide(ItemId item)
        {
            if (!IsOwner || !Inventory.Contains(item) || !OpticRules.Switch(Inventory.Get(item))) return false;
            Publish();
            return true;
        }

        bool RoomFor(WeaponId model) => RackRules.CanTake(CopiesOf(model), CopyLimit, HandFree(HandSide.Left) || HandFree(HandSide.Right));

        /// <summary>Propriétaire : prend un exemplaire neuf au râtelier, en main par la poignée.</summary>
        public bool TakeFromRack(WeaponId model, HandSide hand)
        {
            if (!IsOwner || !HandFree(hand) || !CanTakeFromRack(model)) return false;
            var state = WeaponState.CreateDefault(Ids.Next(), WeaponCatalog.Get(model));
            if (!Inventory.TryAdd(state, hand)) return false;
            Hold(state.Item, hand);
            return true;
        }

        /// <summary>
        /// Propriétaire : repose une arme au râtelier ; elle disparaît avec son viseur (les casiers en redonnent).
        /// </summary>
        public bool ReturnToRack(ItemId item)
        {
            if (!IsOwner || !Inventory.Contains(item)) return false;
            Held.Remove(item);
            Inventory.Remove(item);
            Publish();
            ReturnedToRackRpc(item.Value);
            return true;
        }

        /// <summary>
        /// Propriétaire (R4, créatif) : l'arme entre au sac — elle quitte l'inventaire comme au râtelier (balles oubliées
        /// chez l'hôte). Renvoie son état (modèle, viseur, position sur le rail), ou null.
        /// </summary>
        public WeaponState StoreInBag(ItemId item)
        {
            if (!IsOwner || !Inventory.Contains(item)) return null;
            var state = Inventory.Get(item);
            return ReturnToRack(item) ? state : null;
        }

        /// <summary>
        /// Propriétaire (R4, créatif) : sort du sac un exemplaire neuf de cette arme, avec son viseur et sa position sur le
        /// rail, en main par la poignée. Limite d'exemplaires du râtelier.
        /// </summary>
        public bool TakeFromBag(BagItem item, HandSide hand)
        {
            if (!IsOwner || item.Kind != BagKind.Weapon || !HandFree(hand) || !RoomFor(item.Model)) return false;
            var state = WeaponState.CreateDefault(Ids.Next(), WeaponCatalog.Get(item.Model));
            state.Optic = item.Optic;
            state.RailPos = item.RailPos;
            state.Suppressed = item.Suppressed;
            state.Side = item.Side;
            if (!Inventory.TryAdd(state, hand)) return false;
            Hold(state.Item, hand);
            return true;
        }

        /// <summary>Hôte : arme reposée — ses balles et son suivi sont oubliés (sauf si elle est au sol).</summary>
        [Rpc(SendTo.Server)]
        void ReturnedToRackRpc(uint item, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            var id = new ItemId(item);
            if (DroppedWeapon.On(NetworkManager).Any(w => w.Item == id)) return;
            _carried.Forget(id);
            ForgetAmmo(id);
        }

        /// <summary>Hôte : un autre joueur porte cette arme d'après son état partagé.</summary>
        bool CarriedByOther(ItemId item)
        {
            foreach (var l in FindObjectsByType<PlayerLoadout>(FindObjectsSortMode.None))
                if (l != this && l.IsSpawned && l.NetworkManager == NetworkManager && l.Loadout.Value.Location(item) != null)
                    return true;
            return false;
        }

        /// <summary>Lève <see cref="Changed"/> (munitions du miroir reprises dans l'inventaire, par PlayerMagazines).</summary>
        public void RaiseChanged() => Changed?.Invoke();

        /// <summary>Propriétaire : sort une arme de l'inventaire dans cette main (par la poignée).</summary>
        public bool Equip(ItemId item, HandSide hand)
        {
            if (!IsOwner || !HandFree(hand) || !Inventory.TryTake(item, hand)) return false;
            Hold(item, hand);
            return true;
        }

        /// <summary>Propriétaire : la main tendue vers un étui dégaine l'arme qui s'y trouve.</summary>
        public bool Draw(WeaponLocation holster, HandSide hand)
        {
            if (!IsOwner || !HandFree(hand) || !Inventory.TryDraw(holster, hand, out ItemId item)) return false;
            Hold(item, hand);
            return true;
        }

        /// <summary>Armes lâchées en attente de leur apparition au sol (rendues si l'hôte refuse).</summary>
        readonly Dictionary<ItemId, WeaponState> _pendingDrops = new Dictionary<ItemId, WeaponState>();

        /// <summary>
        /// Propriétaire : la dernière main de l'arme de cette main la lâche (l'autre arme ne bouge pas). Dans un étui
        /// libre qui l'accepte → rangée ; ailleurs → elle sort de l'inventaire et tombe au sol avec la vitesse de la main.
        /// </summary>
        public ReleaseOutcome ReleaseHeld(HandSide hand, WeaponLocation? holsterAtPalm, Pose weaponPose, Vector3 velocity, Vector3 angularVelocity)
        {
            var item = Inventory.InHand(hand);
            if (!item.HasValue) return ReleaseOutcome.Stowed;
            Held.Remove(item.Value);
            if (holsterAtPalm.HasValue && Inventory.TryHolster(item.Value, holsterAtPalm.Value))
            {
                Publish();
                return ReleaseOutcome.Holstered;
            }
            if (!DroppedPrefab)
            {
                Stow(item.Value);
                return ReleaseOutcome.Stowed;
            }
            var state = Inventory.Remove(item.Value);
            Publish();
            if (state != null)
            {
                _pendingDrops[state.Item] = state;
                SpawnDroppedRpc(state.Item.Value, (byte)state.Model, WeaponSlotNet.From(state), weaponPose.position,
                    weaponPose.rotation, velocity, angularVelocity);
            }
            return ReleaseOutcome.Dropped;
        }

        /// <summary>
        /// Hôte : accepte une arme au sol seulement si l'expéditeur la porte (ou vient de la porter, ou vient de la
        /// prendre au râtelier sans que l'hôte l'ait encore vue : <see cref="AdmitUnseenRackCopy"/>), qu'aucun autre
        /// joueur ne la porte et qu'elle n'est pas déjà au sol (numéro forgé, repris par un autre ou double lâcher en
        /// réseau → refusé sans effet).
        /// </summary>
        public static bool AcceptDropRequest(ItemId item, bool carriedBySender, bool carriedByOther,
            IEnumerable<ItemId> alreadyOnGround) =>
            !item.IsNone && carriedBySender && !carriedByOther && !alreadyOnGround.Contains(item);

        [Rpc(SendTo.Server)]
        void SpawnDroppedRpc(uint item, byte model, WeaponSlotNet slot, Vector3 position, Quaternion rotation, Vector3 velocity,
            Vector3 angular, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return; // seul le propriétaire lâche ses armes
            var id = new ItemId(item);
            if (!DroppedPrefab || !AcceptDropRequest(id,
                    _carried.Carried(id, Time.time) || AdmitUnseenRackCopy(id, (WeaponId)model), CarriedByOther(id),
                    DroppedWeapon.On(NetworkManager).Select(w => w.Item)))
            {
                DropRefusedRpc(item);
                return;
            }
            _carried.Forget(id);
            var w = Instantiate(DroppedPrefab, position, rotation);
            w.Init(id, (WeaponId)model, OwnerClientId, slot, velocity, angular);
            w.NetworkObject.Spawn(true);
            DropAcceptedRpc(item);
        }

        [Rpc(SendTo.Owner)]
        void DropAcceptedRpc(uint item) => _pendingDrops.Remove(new ItemId(item));

        /// <summary>
        /// Propriétaire : l'hôte a refusé le lâcher. Sans copie de ce numéro au sol, l'arme serait perdue : elle
        /// revient dans un étui libre, sinon en main.
        /// </summary>
        [Rpc(SendTo.Owner)]
        void DropRefusedRpc(uint item)
        {
            var id = new ItemId(item);
            if (!_pendingDrops.Remove(id, out var state)) return;
            if (DroppedWeapon.On(NetworkManager).Any(w => w.Item == id)) return;
            Debug.LogWarning($"[VRFPS] lâcher de {id} refusé par l'hôte : arme rangée");
            if (Inventory.TryStore(state) || (HandFree(HandSide.Right) && Inventory.TryAdd(state, HandSide.Right))
                || (HandFree(HandSide.Left) && Inventory.TryAdd(state, HandSide.Left)))
            {
                if (WeaponInventory.HandOf(Inventory.Location(id)) is HandSide h) Held.TryTake(id, h, GripPart.Grip, Pose.identity);
                Publish();
            }
        }

        /// <summary>
        /// Propriétaire : ramasse une arme au sol, la sienne ou celle d'un autre — par la poignée, par le canon (elle
        /// pend depuis la main), ou n'importe où ailleurs (<see cref="GripPart.Free"/>) : tenue là où elle a été
        /// attrapée, sans bouger. Prise prédite ; l'hôte la réserve au premier preneur, main à portée (<see cref="ClaimDroppedRpc"/>).
        /// </summary>
        public bool PickUp(DroppedWeapon weapon, HandSide hand, GripPart part)
        {
            if (!IsOwner || !weapon || !weapon.IsSpawned || part == GripPart.None || !HandFree(hand)) return false;
            var avatar = GetComponent<PlayerAvatar>();
            if (part == GripPart.Free && !avatar) part = GripPart.Grip;
            var picked = DroppedWeapon.StateFrom(weapon);
            if (!Inventory.TryAdd(picked, hand)) return false;
            var anchor = Pose.identity;
            if (part == GripPart.Free)
            {
                var frame = avatar.GripFrame(hand);
                var shown = weapon.View ? weapon.View.transform : weapon.transform;
                anchor = GripModel.AnchorFrom(new Pose(frame.position, frame.rotation), new Pose(shown.position, shown.rotation));
            }
            Hold(picked.Item, hand, part, anchor);
            weapon.Hide();
            ClaimDroppedRpc(weapon.NetworkObjectId, weapon.Item.Value, false, (byte)hand);
            return true;
        }

        /// <summary>Mode de la partie, tel que l'hôte le publie.</summary>
        GameMode Mode
        {
            get
            {
                var mags = GetComponent<PlayerMagazines>();
                return mags ? (GameMode)mags.Mode.Value : GameMode.Real;
            }
        }

        /// <summary>Tête du joueur (diffusée par son propriétaire), ou à défaut sa racine.</summary>
        Vector3 HeadPosition
        {
            get
            {
                var avatar = GetComponent<PlayerAvatar>();
                return avatar && avatar.Head ? avatar.Head.position : transform.position;
            }
        }

        /// <summary>
        /// Propriétaire, en créatif : rappelle une de ses armes au sol à plus de 10 m, dans un étui libre qui l'accepte
        /// (<see cref="RecallRules"/>), sinon dans le sac (R4 ; balles oubliées comme au râtelier). Prédit comme une
        /// prise ; l'hôte revérifie mode, porteur et distance.
        /// </summary>
        public bool Recall(DroppedWeapon weapon)
        {
            if (!IsOwner || !weapon || !weapon.IsSpawned || Inventory.Contains(weapon.Item)) return false;
            float distance = Vector3.Distance(HeadPosition, weapon.transform.position);
            bool holster = Inventory.HasFreeHolster(weapon.Id);
            var bag = GetComponent<VRFPS.Player.PlayerBag>();
            bool toBag = !holster && bag && bag.AcceptsRecall;
            if (!RecallRules.CanRecall(Mode, weapon.Carrier, OwnerClientId, distance, holster || toBag)) return false;
            var state = DroppedWeapon.StateFrom(weapon);
            if (toBag) bag.StoreRecalled(state);
            else
            {
                if (!Inventory.TryStore(state)) return false;
                Publish();
            }
            weapon.Hide();
            ClaimDroppedRpc(weapon.NetworkObjectId, weapon.Item.Value, true, 0);
            if (toBag) ReturnedToRackRpc(weapon.Item.Value); // après la prise : ses balles sont oubliées (exemplaire neuf à la sortie)
            return true;
        }

        /// <summary>
        /// Hôte : premier preneur servi. L'arme au sol disparaît ; ses balles passent du registre de l'ancien porteur
        /// à celui du preneur. Arme déjà prise ou disparue, ou (ramassage) main déclarée hors de portée → refus.
        /// </summary>
        [Rpc(SendTo.Server)]
        void ClaimDroppedRpc(ulong networkObjectId, uint item, bool recall, byte hand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            var id = new ItemId(item);
            DroppedWeapon w = null;
            if (NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var no))
                w = no.GetComponent<DroppedWeapon>();
            if (!w || w.Item != id
                || recall && !RecallRules.ServerAccepts(Mode, w.Carrier, OwnerClientId, Vector3.Distance(HeadPosition, w.transform.position))
                || !recall && !HandInReach(w, hand))
            {
                ClaimRefusedRpc(item);
                return;
            }
            if (w.Carrier != OwnerClientId)
            {
                var from = FindObjectsByType<PlayerMagazines>(FindObjectsSortMode.None)
                    .FirstOrDefault(m => m.IsSpawned && m.NetworkManager == NetworkManager && m.OwnerClientId == w.Carrier);
                if (from) from.ServerHandOver(id, GetComponent<PlayerMagazines>());
            }
            no.Despawn(true);
        }

        /// <summary>Hôte : la main déclarée (vue par l'hôte) est à portée de l'arme au sol.</summary>
        bool HandInReach(DroppedWeapon w, byte hand)
        {
            if (hand > (byte)HandSide.Right) return false;
            var avatar = GetComponent<PlayerAvatar>();
            var palm = avatar ? avatar.Hand((HandSide)hand) : null;
            return palm && w.ServerInReach(palm.position);
        }

        /// <summary>Propriétaire : prise refusée (un autre l'a eue d'abord) — l'arme quitte la main, la copie réapparaît.</summary>
        [Rpc(SendTo.Owner)]
        void ClaimRefusedRpc(uint item)
        {
            var id = new ItemId(item);
            var bag = GetComponent<VRFPS.Player.PlayerBag>();
            bool inBag = bag && bag.ForgetRecalled(id);
            if (!inBag && !Inventory.Contains(id)) return;
            if (!inBag) LoseWeapon(id);
            var copy = DroppedWeapon.On(NetworkManager).FirstOrDefault(w => w.Item == id);
            if (copy) copy.Show();
        }

        /// <summary>
        /// Propriétaire : range cette arme tenue dans un étui libre, sans toucher à l'autre. Aucun étui libre : elle reste
        /// tenue (sinon l'inventaire la garderait en main, main déclarée libre : plus aucune prise de cette main).
        /// </summary>
        public void Stow(ItemId item)
        {
            if (!IsOwner) return;
            if (!Inventory.Stow(item) && Inventory.IsHeld(item)) return;
            Held.Remove(item);
            Publish();
        }

        /// <summary>
        /// Propriétaire : publie l'état local (armes en main, viseurs, modes, prises). Chaque arme tenue prend pour
        /// emplacement sa main principale (poignée, sinon soutien) : un passage de relais la change de main.
        /// </summary>
        public void Publish()
        {
            if (!IsOwner) return;
            foreach (var item in Held.Items)
                if (Held.PrincipalHand(item) is HandSide p && Inventory.Contains(item)) Inventory.SetHand(item, p);
            Loadout.Value = LoadoutNet.FromInventory(Inventory);
            Hands.Value = HandsNet.From(Held);
        }
    }
}
