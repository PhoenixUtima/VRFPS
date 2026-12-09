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

        public readonly NetworkVariable<GripNet> Grip = new NetworkVariable<GripNet>(
            GripNet.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>Prefab réseau de l'arme lâchée au sol (sans lui, une arme lâchée est rangée).</summary>
        public DroppedWeapon DroppedPrefab;

        public enum ReleaseOutcome { Holstered, Dropped, Stowed }

        /// <summary>Modèle local du propriétaire (recréé au spawn avec les numéros de ce joueur).</summary>
        public WeaponInventory Inventory { get; private set; } = new WeaponInventory();
        /// <summary>Numéros des exemplaires pris au râtelier (propriétaire), à partir de <see cref="ItemSerials.FirstFree"/>.</summary>
        public ItemIdAllocator Ids { get; private set; } = new ItemIdAllocator(0, ItemCreator.Owner, ItemSerials.FirstFree);
        public GripModel GripModel { get; } = new GripModel();

        /// <summary>Numéro de l'arme tenue s'il n'y en a qu'une, d'après l'état partagé (vrai chez tous les joueurs).</summary>
        public ItemId? SoleItem => Loadout.Value.Sole;
        /// <summary>Modèle de l'arme tenue s'il n'y en a qu'une, d'après l'état partagé.</summary>
        public WeaponId? SoleModel => SoleItem is ItemId i ? Loadout.Value.ModelOf(i) : (WeaponId?)null;

        static HandSide Other(HandSide hand) => hand == HandSide.Left ? HandSide.Right : HandSide.Left;

        /// <summary>
        /// Règle provisoire (jusqu'à la prise d'une arme par main) : une seule arme tenue. L'arme tenue libère la main
        /// visée le temps de la prise, puis va dans <paramref name="vacated"/> (l'étui que la nouvelle vient de quitter)
        /// s'il l'accepte, sinon dans un étui libre. Prise refusée → rien ne change.
        /// </summary>
        bool TakeOne(HandSide hand, WeaponLocation? vacated, Func<bool> take)
        {
            var prev = Inventory.Sole;
            bool moved = prev.HasValue && Inventory.InHand(hand) == prev && Inventory.SetHand(prev.Value, Other(hand));
            if (!take())
            {
                if (moved) Inventory.SetHand(prev.Value, hand);
                return false;
            }
            if (prev.HasValue) Inventory.Stow(prev.Value, vacated);
            return true;
        }

        public event Action Changed;

        /// <summary>Hôte : armes que ce joueur porte (ou vient de porter), d'après son état partagé.</summary>
        readonly CarryTracker _carried = new CarryTracker();

        public override void OnNetworkSpawn()
        {
            Loadout.OnValueChanged += OnAnyChanged;
            Grip.OnValueChanged += OnAnyChanged;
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
            Grip.OnValueChanged -= OnAnyChanged;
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
            if (item.IsNone || !item.CreatedFor(OwnerClientId) || item.Creator != ItemCreator.Owner
                || item.Serial < ItemSerials.FirstFree || !_seenRack.Add(item)) return;
            int copies = DroppedWeapon.On(NetworkManager).Count(w => w.Carrier == OwnerClientId && w.Id == e.Model);
            for (int i = 0; i < now.Count; i++) if (now.Entry(i).Model == e.Model) copies++;
            if (copies <= CopyLimit) return;
            Debug.LogWarning($"[VRFPS] exemplaire {item} de trop pour le joueur {OwnerClientId} : refusé");
            _refused.Add(item);
            ForgetAmmo(item);
            RackRefusedRpc(item.Value);
        }

        [Rpc(SendTo.Owner)]
        void RackRefusedRpc(uint item) => LoseWeapon(new ItemId(item));

        /// <summary>Hôte : exemplaire refusé (au-delà de la limite) — le registre ne le charge pas.</summary>
        public bool ServerRefused(ItemId item) => _refused.Contains(item);

        /// <summary>Propriétaire : l'arme quitte l'inventaire (et la main).</summary>
        void LoseWeapon(ItemId id)
        {
            if (!Inventory.Contains(id)) return;
            if (Inventory.IsHeld(id)) GripModel.Clear();
            Inventory.Remove(id);
            Publish();
        }

        /// <summary>Exemplaires par modèle et par joueur (réglage de partie).</summary>
        public int CopyLimit => SessionSettings.CurrentValues.Get(SettingId.CopiesPerModel);

        /// <summary>Exemplaires de ce modèle à ce joueur : portés + au sol dont il est le porteur.</summary>
        public int CopiesOf(WeaponId model) => Inventory.CountOf(model)
            + (IsSpawned ? DroppedWeapon.On(NetworkManager).Count(w => w.Carrier == OwnerClientId && w.Id == model) : 0);

        public bool CanTakeFromRack(WeaponId model) => RackRules.CanTake(CopiesOf(model), CopyLimit, Inventory.CanCarry(model));

        /// <summary>Propriétaire : prend un exemplaire neuf au râtelier, en main par la poignée.</summary>
        public bool TakeFromRack(WeaponId model, HandSide hand)
        {
            if (!IsOwner || !CanTakeFromRack(model)) return false;
            var state = WeaponState.CreateDefault(Ids.Next(), WeaponCatalog.Get(model));
            if (!TakeOne(hand, null, () => Inventory.TryAdd(state, hand))) return false;
            GripModel.ForceGrip(hand);
            Publish();
            return true;
        }

        /// <summary>
        /// Propriétaire : repose une arme au râtelier ; elle disparaît avec son viseur (les casiers en redonnent).
        /// </summary>
        public bool ReturnToRack(ItemId item)
        {
            if (!IsOwner || !Inventory.Contains(item)) return false;
            if (Inventory.IsHeld(item)) GripModel.Clear();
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
            if (!IsOwner || item.Kind != BagKind.Weapon || !CanTakeFromRack(item.Model)) return false;
            var state = WeaponState.CreateDefault(Ids.Next(), WeaponCatalog.Get(item.Model));
            state.Optic = item.Optic;
            state.RailPos = item.RailPos;
            if (!TakeOne(hand, null, () => Inventory.TryAdd(state, hand))) return false;
            GripModel.ForceGrip(hand);
            Publish();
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
            if (!IsOwner || !Inventory.Contains(item)) return false;
            var from = Inventory.Location(item);
            if (!TakeOne(hand, from, () => Inventory.TryTake(item, hand))) return false;
            GripModel.ForceGrip(hand);
            Publish();
            return true;
        }

        /// <summary>Propriétaire : la main tendue vers un étui dégaine l'arme qui s'y trouve.</summary>
        public bool Draw(WeaponLocation holster, HandSide hand)
        {
            if (!IsOwner || !TakeOne(hand, holster, () => Inventory.TryDraw(holster, hand, out ItemId _))) return false;
            GripModel.ForceGrip(hand);
            Publish();
            return true;
        }

        /// <summary>Armes lâchées en attente de leur apparition au sol (rendues si l'hôte refuse).</summary>
        readonly Dictionary<ItemId, WeaponState> _pendingDrops = new Dictionary<ItemId, WeaponState>();

        /// <summary>
        /// Propriétaire : la dernière main lâche l'arme. Dans un étui libre qui l'accepte → rangée ; ailleurs → elle
        /// sort de l'inventaire et tombe au sol avec la vitesse de la main.
        /// </summary>
        public ReleaseOutcome ReleaseHeld(WeaponLocation? holsterAtPalm, Pose weaponPose, Vector3 velocity, Vector3 angularVelocity)
        {
            var item = Inventory.Sole;
            if (item.HasValue && holsterAtPalm.HasValue && Inventory.TryHolster(item.Value, holsterAtPalm.Value))
            {
                GripModel.Clear();
                Publish();
                return ReleaseOutcome.Holstered;
            }
            if (!DroppedPrefab)
            {
                Stow();
                return ReleaseOutcome.Stowed;
            }
            var state = item.HasValue ? Inventory.Remove(item.Value) : null;
            GripModel.Clear();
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
        /// Hôte : accepte une arme au sol seulement si l'expéditeur la porte (ou vient de la porter), qu'aucun autre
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
            if (!DroppedPrefab || !AcceptDropRequest(id, _carried.Carried(id, Time.time), CarriedByOther(id),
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
            if (Inventory.TryStore(state) || Inventory.TryAdd(state, HandSide.Right) || Inventory.TryAdd(state, HandSide.Left))
            {
                if (WeaponInventory.HandOf(Inventory.Location(id)) is HandSide h) GripModel.ForceGrip(h);
                Publish();
            }
        }

        /// <summary>
        /// Propriétaire : ramasse une arme au sol, la sienne ou celle d'un autre — par la poignée, par le canon (elle
        /// pend depuis la main), ou n'importe où ailleurs (<see cref="GripPart.Free"/>) : tenue là où elle a été
        /// attrapée, sans bouger. Prise prédite ; l'hôte la réserve au premier preneur (<see cref="ClaimDroppedRpc"/>).
        /// </summary>
        public bool PickUp(DroppedWeapon weapon, HandSide hand, GripPart part)
        {
            if (!IsOwner || !weapon || !weapon.IsSpawned || part == GripPart.None) return false;
            var avatar = GetComponent<PlayerAvatar>();
            if (part == GripPart.Free && !avatar) part = GripPart.Grip;
            var picked = DroppedWeapon.StateFrom(weapon);
            if (!TakeOne(hand, null, () => Inventory.TryAdd(picked, hand))) return false;
            switch (part)
            {
                case GripPart.Barrel: GripModel.ForceBarrel(hand); break;
                case GripPart.Free:
                    var frame = avatar.GripFrame(hand);
                    var shown = weapon.View ? weapon.View.transform : weapon.transform;
                    GripModel.ForceFree(hand, GripModel.AnchorFrom(new Pose(frame.position, frame.rotation),
                        new Pose(shown.position, shown.rotation)));
                    break;
                default: GripModel.ForceGrip(hand); break;
            }
            Publish();
            weapon.Hide();
            ClaimDroppedRpc(weapon.NetworkObjectId, weapon.Item.Value, false);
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
            bool holster = Inventory.CanCarry(weapon.Id);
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
            ClaimDroppedRpc(weapon.NetworkObjectId, weapon.Item.Value, true);
            if (toBag) ReturnedToRackRpc(weapon.Item.Value); // après la prise : ses balles sont oubliées (exemplaire neuf à la sortie)
            return true;
        }

        /// <summary>
        /// Hôte : premier preneur servi. L'arme au sol disparaît ; ses balles passent du registre de l'ancien porteur
        /// à celui du preneur. Arme déjà prise ou disparue → refus.
        /// </summary>
        [Rpc(SendTo.Server)]
        void ClaimDroppedRpc(ulong networkObjectId, uint item, bool recall, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            var id = new ItemId(item);
            DroppedWeapon w = null;
            if (NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var no))
                w = no.GetComponent<DroppedWeapon>();
            if (!w || w.Item != id
                || recall && !RecallRules.ServerAccepts(Mode, w.Carrier, OwnerClientId, Vector3.Distance(HeadPosition, w.transform.position)))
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

        /// <summary>Propriétaire : range l'arme en main.</summary>
        public void Stow()
        {
            if (!IsOwner) return;
            if (Inventory.Sole is ItemId held) Inventory.Stow(held);
            GripModel.Clear();
            Publish();
        }

        /// <summary>Propriétaire : publie l'état local (arme en main, viseurs, modes, prise).</summary>
        public void Publish()
        {
            if (!IsOwner) return;
            Loadout.Value = LoadoutNet.FromInventory(Inventory);
            Grip.Value = GripNet.From(GripModel);
        }
    }
}
