using System;
using System.Linq;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Weapons
{
    /// <summary>
    /// Munitions d'un joueur par chargeurs numérotés. L'hôte tient le ledger qui fait foi et le publie dans des
    /// listes lues par tous ; chaque machine en reconstruit un miroir (le propriétaire y prédit ses tirs).
    /// </summary>
    public class PlayerMagazines : NetworkBehaviour
    {
        /// <summary>Réglages des munitions des prochains joueurs, tenus par l'hôte (écrits par SessionSettings depuis le menu).</summary>
        public static AmmoSettings DefaultSettings = new AmmoSettings();

        /// <summary>Prefab réseau d'un chargeur lâché au sol.</summary>
        public DroppedMagazine DroppedPrefab;

        public readonly NetworkList<MagazineNet> Magazines = new NetworkList<MagazineNet>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkList<ChamberNet> Chambers = new NetworkList<ChamberNet>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Mode de jeu de l'hôte : le miroir de chaque machine applique les mêmes règles.</summary>
        public readonly NetworkVariable<byte> Mode = new NetworkVariable<byte>(
            (byte)GameMode.Real, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Dernier numéro de tir du propriétaire traité par l'hôte (accepté ou refusé).</summary>
        public readonly NetworkVariable<uint> LastShotSeq = new NetworkVariable<uint>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<byte> ChestShells = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Mains qui tiennent une cartouche de fusil à pompe (bit 1 = gauche, bit 2 = droite).</summary>
        public readonly NetworkVariable<byte> ShellHands = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Cartouches tenues à l'unité (E11) : 4 bits par main, type + 1.</summary>
        public readonly NetworkVariable<byte> RoundHands = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Cartouches de fusil à pompe rangées dans le sac (R4).</summary>
        public readonly NetworkVariable<byte> BagShells = new NetworkVariable<byte>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Miroir de l'état publié, sur chaque machine.</summary>
        public MagazineLedger Mirror { get; private set; } = new MagazineLedger(new AmmoSettings(), null);

        /// <summary>Ledger qui fait foi (hôte seulement ; null ailleurs).</summary>
        public MagazineLedger Server { get; private set; }

        /// <summary>Levé après chaque reconstruction du miroir.</summary>
        public event Action Changed;

        PlayerLoadout _loadout;
        bool _dirty;
        IReadOnlyList<ChestPouch> _pouches = Array.Empty<ChestPouch>();
        bool _pouchesDirty = true;

        /// <summary>
        /// Poches du plastron, sur chaque machine : types des armes portées et des chargeurs possédés (en poche ou en
        /// main) d'après le miroir. Même instance tant que rien ne change.
        /// </summary>
        public IReadOnlyList<ChestPouch> Pouches
        {
            get
            {
                if (_pouchesDirty) RecomputePouches();
                return _pouches;
            }
        }
        readonly PendingShots _pending = new PendingShots();

        public override void OnNetworkSpawn()
        {
            _loadout = GetComponent<PlayerLoadout>();
            Magazines.OnListChanged += OnMagazinesChanged;
            Chambers.OnListChanged += OnChambersChanged;
            ChestShells.OnValueChanged += OnShellsChanged;
            ShellHands.OnValueChanged += OnShellsChanged;
            RoundHands.OnValueChanged += OnShellsChanged;
            BagShells.OnValueChanged += OnShellsChanged;
            LastShotSeq.OnValueChanged += OnShotAcked;
            Mode.OnValueChanged += OnModeChanged;
            if (_loadout) _loadout.Loadout.OnValueChanged += OnLoadoutChanged;
            if (IsServer)
            {
                Server = new MagazineLedger(DefaultSettings.Clone(), new ItemIdAllocator(OwnerClientId, ItemCreator.Host));
                Mode.Value = (byte)Server.Settings.Mode;
                EnsureWeapons();
                Server.FillChest();
                ServerPublish();
            }
            AdoptServer();
        }

        public override void OnNetworkDespawn()
        {
            Magazines.OnListChanged -= OnMagazinesChanged;
            Chambers.OnListChanged -= OnChambersChanged;
            ChestShells.OnValueChanged -= OnShellsChanged;
            ShellHands.OnValueChanged -= OnShellsChanged;
            RoundHands.OnValueChanged -= OnShellsChanged;
            BagShells.OnValueChanged -= OnShellsChanged;
            LastShotSeq.OnValueChanged -= OnShotAcked;
            Mode.OnValueChanged -= OnModeChanged;
            if (_loadout) _loadout.Loadout.OnValueChanged -= OnLoadoutChanged;
        }

        void OnMagazinesChanged(NetworkListEvent<MagazineNet> _) => _dirty = true;
        void OnChambersChanged(NetworkListEvent<ChamberNet> _) => _dirty = true;
        void OnShellsChanged(byte _, byte __) => _dirty = true;
        void OnShotAcked(uint _, uint __) => _dirty = true;
        void OnModeChanged(byte _, byte __) => _dirty = true;

        void OnLoadoutChanged(LoadoutNet _, LoadoutNet __)
        {
            _pouchesDirty = true;
            if (Server == null) return;
            int before = Server.Chambers.Count;
            EnsureWeapons();
            if (Server.Chambers.Count != before) ServerPublish();
        }

        void Update()
        {
            if (!_dirty) return;
            AdoptServer();
        }

        /// <summary>Reconstruit le miroir depuis les listes publiées.</summary>
        public void AdoptServer()
        {
            _dirty = false;
            if (!IsSpawned) return;
            var mags = new List<MagazineState>(Magazines.Count);
            foreach (var m in Magazines) mags.Add(m.ToState());
            var chambers = new List<ChamberState>(Chambers.Count);
            foreach (var c in Chambers) chambers.Add(c.ToState());
            var mode = (GameMode)Mode.Value;
            var settings = Server != null ? Server.Settings
                : Mirror.Settings.Mode == mode ? Mirror.Settings : new AmmoSettings { Mode = mode };
            if (!ReferenceEquals(Mirror.Settings, settings)) Mirror = new MagazineLedger(settings, null);
            Mirror.Restore(mags, chambers, ChestShells.Value, ShellHands.Value, RoundHands.Value, BagShells.Value);
            _pouchesDirty = true;
            if (IsOwner)
            {
                _pending.Ack(LastShotSeq.Value);
                _pending.Replay(Mirror); // tirs prédits que l'hôte n'a pas encore traités
            }
            if (IsOwner && _loadout)
            {
                foreach (var item in _loadout.Inventory.All)
                    if (Mirror.Chamber(item) != null) _loadout.Inventory.Get(item).Ammo = Mirror.View(item);
                _loadout.RaiseChanged();
            }
            Changed?.Invoke();
        }

        void RecomputePouches()
        {
            _pouchesDirty = false;
            var carried = new List<WeaponId>();
            if (_loadout)
            {
                var net = _loadout.Loadout.Value;
                for (int i = 0; i < net.Count; i++)
                    if (ChestLayout.IsCarried(net.Entry(i).Location)) carried.Add(net.Entry(i).Model);
            }
            var owned = new List<AmmoType>();
            bool creative = Mirror.Settings.Mode == GameMode.Creative;
            foreach (var m in Mirror.Magazines)
            {
                // En créatif, il y a de tout : les chargeurs particuliers n'ont une poche que si une arme portée les prend.
                if (creative && m.Where == MagLocation.Chest && m.Type > AmmoType.Sniper308 && !carried.Exists(w => WeaponCatalog.Accepts(w, m.Type))) continue;
                if (m.Where == MagLocation.Chest || m.Where == MagLocation.Hand) owned.Add(m.Type);
            }
            var pouches = ChestLayout.Pouches(ChestLayout.TypesShown(carried, owned));
            if (!SamePouches(pouches, _pouches)) _pouches = pouches;
        }

        static bool SamePouches(IReadOnlyList<ChestPouch> a, IReadOnlyList<ChestPouch> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (!a[i].Equals(b[i])) return false;
            return true;
        }

        /// <summary>Vue d'affichage d'une arme d'après le miroir.</summary>
        public AmmoState View(ItemId weapon) => Mirror.View(weapon);

        /// <summary>
        /// Hôte : charge les armes du LoadoutNet que le ledger ne connaît pas encore — sauf celles connues d'un autre
        /// registre ou posées au sol : leurs balles arrivent avec la prise (<see cref="ServerHandOver"/>), pas de
        /// chargeur neuf gratuit.
        /// </summary>
        void EnsureWeapons()
        {
            if (Server == null || !_loadout) return;
            var loadout = _loadout.Loadout.Value;
            for (int i = 0; i < loadout.Count; i++)
            {
                var e = loadout.Entry(i);
                if (e.Item.IsNone || Server.Chamber(e.Item) != null || _loadout.ServerRefused(e.Item) || KnownElsewhere(e.Item)) continue;
                Server.EnsureWeapon(e.Item, e.Model);
            }
        }

        bool KnownElsewhere(ItemId weapon)
        {
            if (DroppedWeapon.On(NetworkManager).Any(w => w.Item == weapon)) return true;
            foreach (var m in FindObjectsByType<PlayerMagazines>(FindObjectsSortMode.None))
                if (m != this && m.IsSpawned && m.NetworkManager == NetworkManager && m.Server?.Chamber(weapon) != null)
                    return true;
            return false;
        }

        /// <summary>Hôte : l'arme passe à un autre joueur avec sa chambre et son chargeur inséré.</summary>
        public bool ServerHandOver(ItemId weapon, PlayerMagazines to)
        {
            if (Server == null || !to || to.Server == null || to == this) return false;
            var (chamber, inserted) = Server.DetachWeapon(weapon);
            if (chamber == null) return false;
            to.Server.AttachWeapon(chamber, inserted);
            ServerPublish();
            to.ServerPublish();
            return true;
        }

        /// <summary>Hôte : charge un exemplaire neuf que l'état partagé n'a pas (encore) montré, lâché aussitôt pris.</summary>
        public void ServerLoadNew(ItemId weapon, WeaponId model)
        {
            if (Server == null || Server.Chamber(weapon) != null || KnownElsewhere(weapon)) return;
            Server.EnsureWeapon(weapon, model);
            ServerPublish();
        }

        /// <summary>Hôte : oublie une arme disparue (sa chambre et son chargeur inséré).</summary>
        public void ServerForget(ItemId weapon)
        {
            if (Server == null) return;
            Server.ForgetWeapon(weapon);
            ServerPublish();
        }

        bool ServerApply(Func<MagazineLedger, bool> rule)
        {
            if (Server == null) return false;
            EnsureWeapons();
            bool ok = rule(Server);
            ServerPublish();
            return ok;
        }

        public bool ServerConsumeShot(ItemId weapon) => ServerApply(l => l.ConsumeShot(weapon));
        public void ServerRefillAll()
        {
            ServerApply(l => { l.RefillAll(); return true; });
            if (IsSpawned) RoundsClearedRpc(); // les cartouches tombées disparaissent avec le remplissage (E11)
        }

        /// <summary>Hôte, début de manche : chargeurs au sol de ce joueur ôtés, armes comme neuves, plus rien en réserve.</summary>
        public void ServerStartKit()
        {
            foreach (var m in DroppedMagazine.On(NetworkManager).ToArray())
                if (m.OwnerPlayer == OwnerClientId) m.NetworkObject.Despawn(true);
            ServerApply(l => { l.StartKit(); return true; });
            if (IsSpawned) RoundsClearedRpc();
        }

        public bool ServerGiveMag(AmmoType type, bool bagRoom = false, int rounds = -1) => ServerApply(l => l.GiveMag(type, bagRoom, rounds));
        /// <summary>Hôte : une cartouche sortie d'une boîte, dans cette main.</summary>
        public bool ServerBoxRound(HandSide hand, AmmoType type) => !HandHoldsWeapon(hand) && ServerApply(l => l.BoxRound(hand, type));
        public bool ServerGiveShells(int count, int bagRoom = 0) => ServerApply(l => l.GiveShells(count, bagRoom));

        /// <summary>Hôte : nouveaux réglages du menu. Mode et chargeurs au sol valent tout de suite, la dotation au prochain remplissage.</summary>
        public void ServerApplySettings(AmmoSettings s)
        {
            if (Server == null) return;
            Server.Settings.CopyFrom(s);
            Mode.Value = (byte)Server.Settings.Mode;
            _dirty = true;
        }
        public void ServerForceState(ItemId weapon, int loadedRounds, bool chambered) =>
            ServerApply(l => { l.ForceState(weapon, loadedRounds, chambered); return true; });

        /// <summary>Hôte : aligne les listes sur le ledger (remplace ce qui diffère, ajoute ou retire en fin).</summary>
        public void ServerPublish()
        {
            if (Server == null || !IsSpawned) return;
            Sync(Magazines, Server.Magazines, MagazineNet.From);
            Sync(Chambers, Server.Chambers, ChamberNet.From);
            byte shells = (byte)Math.Clamp(Server.ChestShells, 0, 255);
            if (ChestShells.Value != shells) ChestShells.Value = shells;
            byte hands = (byte)Server.ShellHands;
            if (ShellHands.Value != hands) ShellHands.Value = hands;
            byte rounds = (byte)Server.RoundHands;
            if (RoundHands.Value != rounds) RoundHands.Value = rounds;
            byte bag = (byte)Math.Clamp(Server.BagShells, 0, 255);
            if (BagShells.Value != bag) BagShells.Value = bag;
        }

        static void Sync<TNet, TState>(NetworkList<TNet> list, IReadOnlyList<TState> states, Func<TState, TNet> convert)
            where TNet : unmanaged, IEquatable<TNet>
        {
            for (int i = 0; i < states.Count; i++)
            {
                var v = convert(states[i]);
                if (i < list.Count) { if (!list[i].Equals(v)) list[i] = v; }
                else list.Add(v);
            }
            while (list.Count > states.Count) list.RemoveAt(list.Count - 1);
        }

        /// <summary>Hôte : le tir numéro <paramref name="seq"/> du propriétaire est traité (accepté ou refusé).</summary>
        public void ServerAckShot(uint seq)
        {
            if (IsServer && seq > LastShotSeq.Value) LastShotSeq.Value = seq;
        }

        /// <summary>
        /// Propriétaire : prédit le tir numéro <paramref name="seq"/> dans le miroir. Il y est rejoué à chaque
        /// reconstruction jusqu'à ce que l'hôte l'ait traité.
        /// </summary>
        public bool PredictShot(ItemId weapon, uint seq)
        {
            if (!Mirror.ConsumeShot(weapon)) return false;
            _pending.Add(seq, weapon);
            if (_loadout && _loadout.Inventory.Contains(weapon)) _loadout.Inventory.Get(weapon).Ammo = Mirror.View(weapon);
            return true;
        }
    
        // ---------- E3 : intentions par main (propriétaire → hôte), chargeurs au sol ----------

        /// <summary>Propriétaire : cette main prend un chargeur dans la poche de ce type.</summary>
        /// <param name="wanted">Ce chargeur-là ; aucun : le plus plein.</param>
        public void RequestTake(AmmoType type, HandSide hand, ItemId wanted = default)
        {
            if (IsOwner) TakeFromChestRpc((byte)type, (byte)hand, wanted.Value);
        }

        /// <summary>
        /// Propriétaire : cette main relâche son chargeur, sur la plaque (<paramref name="onChest"/>) ou ailleurs. Il
        /// porte sur le chargeur que l'hôte lui a donné, même si sa confirmation n'est pas encore arrivée.
        /// </summary>
        public void RequestRelease(HandSide hand, bool onChest, Pose pose, Vector3 velocity, Vector3 angular)
        {
            if (IsOwner) ReleaseMagRpc((byte)hand, onChest, pose.position, pose.rotation, velocity, angular);
        }

        /// <summary>Propriétaire : cette main ramasse ce chargeur au sol.</summary>
        public void RequestPickUp(DroppedMagazine m, HandSide hand)
        {
            if (IsOwner && m) PickUpMagRpc(m.NetworkObjectId, (byte)hand);
        }

        /// <summary>Propriétaire : cette main prend un chargeur plein au râtelier, ou y remet le sien.</summary>
        public void RequestRackTake(AmmoType type, HandSide hand) { if (IsOwner) RackTakeRpc((byte)type, (byte)hand); }
        public void RequestRackReturn(HandSide hand) { if (IsOwner) RackReturnRpc((byte)hand); }

        [Rpc(SendTo.Server)]
        void RackTakeRpc(byte type, byte hand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId == OwnerClientId) ServerRackTake((AmmoType)type, (HandSide)hand);
        }

        [Rpc(SendTo.Server)]
        void RackReturnRpc(byte hand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId == OwnerClientId && Server != null) ServerApply(l => l.ReturnToRack((HandSide)hand));
        }

        /// <summary>Hôte : un chargeur du râtelier. En ville avec un mode de jeu, il n'y a pas de râtelier : refusé.</summary>
        public bool ServerRackTake(AmmoType type, HandSide hand)
        {
            if (Server == null || HandHoldsWeapon(hand) || System.Array.IndexOf(VRFPS.Range.MagazineRack.Types, type) < 0) return false;
            if (Combat.MatchDirector.HasMode && !Urban.City.InLobby) return false;
            return ServerApply(l => l.TakeFromRack(type, hand));
        }

        [Rpc(SendTo.Server)]
        void TakeFromChestRpc(byte type, byte hand, uint wanted, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerTake((AmmoType)type, (HandSide)hand, new ItemId(wanted));
        }

        [Rpc(SendTo.Server)]
        void ReleaseMagRpc(byte hand, bool onChest, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angular,
            RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerRelease((HandSide)hand, onChest, new Pose(position, rotation), velocity, angular);
        }

        [Rpc(SendTo.Server)]
        void PickUpMagRpc(ulong networkObjectId, byte hand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var no)) return;
            ServerPickUp(no.GetComponent<DroppedMagazine>(), (HandSide)hand);
        }

        bool HandHoldsWeapon(HandSide hand) => _loadout && _loadout.Hands.Value.Holds(hand);

        /// <summary>Hôte : la main prend un chargeur de ce type. Refusé si elle tient l'arme, un chargeur, ou poche vide.</summary>
        public bool ServerTake(AmmoType type, HandSide hand, ItemId wanted = default)
        {
            if (Server == null || HandHoldsWeapon(hand)) return false;
            return ServerApply(l => l.TakeFromChest(type, hand, wanted));
        }

        /// <summary>
        /// Hôte : la main relâche son chargeur. Sur la plaque, et poche pas pleine → rangé ; sinon il tombe (ou disparaît
        /// selon le réglage), et au-delà du plafond par joueur le plus ancien au sol disparaît. Faux sans chargeur.
        /// </summary>
        public bool ServerRelease(HandSide hand, bool onChest, Pose pose, Vector3 velocity, Vector3 angular)
        {
            if (Server == null || Server.InHand(hand) == null) return false;
            if (onChest && Server.StoreInChest(hand)) { ServerPublish(); return true; }
            var m = Server.Drop(hand);
            if (Server.Settings.DroppedMags == DroppedMagRule.VanishNow || !DroppedPrefab) Server.Remove(m.Id);
            else
            {
                var d = Instantiate(DroppedPrefab, pose.position, pose.rotation);
                d.Init(m.Id, m.Type, OwnerClientId, velocity, angular);
                d.NetworkObject.Spawn(true);
            }
            var dropped = Server.DroppedOldestFirst();
            for (int i = 0; i < dropped.Count - AmmoSettings.MaxDroppedPerPlayer; i++) VanishFromWorld(dropped[i].Id);
            ServerPublish();
            return true;
        }

        /// <summary>Hôte : la main ramasse ce chargeur. Refusé s'il est à un autre joueur ou si la main tient l'arme.</summary>
        public bool ServerPickUp(DroppedMagazine m, HandSide hand)
        {
            if (Server == null || !m || !m.IsSpawned || m.OwnerPlayer != OwnerClientId || HandHoldsWeapon(hand)) return false;
            if (!Server.PickUp(m.Mag, hand)) return false;
            m.NetworkObject.Despawn(true);
            ServerPublish();
            return true;
        }

        /// <summary>Hôte : ce chargeur disparaît, avec ses balles (au sol : l'objet aussi).</summary>
        public void ServerVanish(ItemId mag)
        {
            if (Server == null) return;
            VanishFromWorld(mag);
            ServerPublish();
        }

        void VanishFromWorld(ItemId mag)
        {
            Server.Remove(mag);
            var d = DroppedMagazine.Find(NetworkManager, mag);
            if (d) d.NetworkObject.Despawn(true);
        }

        // ---------- E4 : retirer et insérer à la main ----------

        /// <summary>Propriétaire : cette main sort le chargeur engagé dans l'arme tenue par l'autre main.</summary>
        public void RequestTakeFromWeapon(ItemId weapon, HandSide hand)
        {
            if (IsOwner) TakeFromWeaponRpc(weapon.Value, (byte)hand);
        }

        /// <summary>Chez les autres joueurs : une manœuvre du propriétaire a éjecté la balle chambrée de cette arme.</summary>
        public event Action<ItemId, bool> RackEjected;

        /// <summary>Propriétaire : la culasse de cette arme a été tirée au-delà du seuil puis est revenue en place.</summary>
        /// <param name="ejectId">Numéro de la balle éjectée déjà montrée chez le propriétaire (0 : aucune).</param>
        public void RequestRack(ItemId weapon, ushort ejectId = 0)
        {
            if (IsOwner) RackRpc(weapon.Value, ejectId, PredictManeuver(weapon, PendingOp.Rack));
        }

        [Rpc(SendTo.Server)]
        void RackRpc(uint weapon, ushort ejectId, uint seq, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerRack(new ItemId(weapon), ejectId);
            ServerAckShot(seq);
        }

        /// <summary>Numéro croissant des tirs et manœuvres prédits par ce propriétaire (acquittés par l'hôte).</summary>
        public uint NextSeq() => ++_seq;
        uint _seq;

        /// <summary>
        /// Propriétaire : joue la manœuvre dans le miroir sans attendre l'hôte (compteur, culasse bloquée), et la garde
        /// à rejouer jusqu'à l'acquittement. Renvoie son numéro, à envoyer avec la demande.
        /// </summary>
        uint PredictManeuver(ItemId weapon, PendingOp op)
        {
            uint seq = NextSeq();
            if (Mirror.Chamber(weapon) == null) return seq;
            PendingShots.Apply(Mirror, weapon, op);
            _pending.Add(seq, weapon, op);
            if (_loadout && _loadout.Inventory.Contains(weapon)) _loadout.Inventory.Get(weapon).Ammo = Mirror.View(weapon);
            Changed?.Invoke();
            return seq;
        }

        /// <summary>
        /// Hôte : manœuvre de la culasse d'une arme du joueur (en main ou rangée en pleine manœuvre : le ressort la
        /// ramène). Arme inconnue : refusé. Une balle éjectée est montrée aux autres.
        /// </summary>
        public bool ServerRack(ItemId weapon, ushort ejectId = 0)
        {
            var r = default(RackResult);
            bool ok = ServerApply(l =>
            {
                if (l.Chamber(weapon) == null) return false;
                r = l.Rack(weapon);
                return true;
            });
            if (ok) AnnounceEjection(weapon, r, ejectId);
            return ok;
        }

        /// <summary>
        /// Hôte : montre une éjection. Balle chambrée (sauf pompe) : cartouche à l'unité, partout (E11), sous le numéro
        /// du propriétaire s'il l'a déjà montrée, sinon un numéro de l'hôte ; douille ou cartouche de chasse : effet seul.
        /// </summary>
        void AnnounceEjection(ItemId weapon, RackResult r, ushort ejectId)
        {
            if (!IsSpawned || !(r.EjectedLive || r.EjectedSpent)) return;
            var c = Server.Chamber(weapon);
            var spec = c != null ? WeaponCatalog.Get(c.Model) : null;
            if (r.EjectedLive && spec != null)
            {
                if (ejectId == 0) ejectId = _hostEjectId++;
                if (_hostEjectId == 0) _hostEjectId = HostEjectIds;
                RoundEjectedRpc(weapon.Value, ejectId, (byte)WeaponCatalog.RoundOf(spec.Ammo));
                return;
            }
            RackFxRpc(weapon.Value, r.EjectedSpent && !r.EjectedLive);
        }

        /// <summary>Numéros des cartouches éjectées décidées par l'hôte : plage à part de ceux du propriétaire.</summary>
        public const ushort HostEjectIds = 0x8000;
        ushort _hostEjectId = HostEjectIds;

        /// <summary>Partout : une balle chambrée éjectée de cette arme devient la cartouche tombée numéro id (E11).</summary>
        public event Action<ItemId, ushort, AmmoType> RoundEjected;

        [Rpc(SendTo.Everyone)]
        void RoundEjectedRpc(uint weapon, ushort id, byte type) => RoundEjected?.Invoke(new ItemId(weapon), id, (AmmoType)type);

        [Rpc(SendTo.NotOwner)]
        void RackFxRpc(uint weapon, bool spent) => RackEjected?.Invoke(new ItemId(weapon), spent);

        // ---------- E11 : cartouches à l'unité ----------

        /// <summary>Partout : une cartouche tombe (numéro du propriétaire, munition, position, vitesse).</summary>
        public event Action<ushort, AmmoType, Vector3, Vector3> RoundFell;
        /// <summary>Partout : cette cartouche tombée a été ramassée (déjà retirée chez le propriétaire qui l'a prise).</summary>
        public event Action<ushort> RoundPicked;
        /// <summary>Partout : toutes les cartouches tombées disparaissent (remplissage).</summary>
        public event Action RoundsCleared;

        public void RequestStripRound(HandSide hand, ushort id, Vector3 position, Vector3 velocity)
        {
            if (IsOwner) StripRoundRpc((byte)hand, id, position, velocity);
        }

        public void RequestPickRound(HandSide hand, AmmoType type, ushort id)
        {
            if (IsOwner) PickRoundRpc((byte)hand, (byte)type, id);
        }

        public void RequestChamberRound(ItemId weapon, HandSide hand)
        {
            if (IsOwner) ChamberRoundRpc(weapon.Value, (byte)hand);
        }

        public void RequestReturnRound(HandSide hand, HandSide magHand)
        {
            if (IsOwner) ReturnRoundRpc((byte)hand, (byte)magHand);
        }

        public void RequestDropRound(HandSide hand, ushort id, Vector3 position, Vector3 velocity)
        {
            if (IsOwner) DropRoundRpc((byte)hand, id, position, velocity);
        }

        [Rpc(SendTo.Server)]
        void StripRoundRpc(byte hand, ushort id, Vector3 position, Vector3 velocity, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerStripRound((HandSide)hand, id, position, velocity);
        }

        [Rpc(SendTo.Server)]
        void PickRoundRpc(byte hand, byte type, ushort id, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerPickRound((HandSide)hand, (AmmoType)type, id);
        }

        [Rpc(SendTo.Server)]
        void ChamberRoundRpc(uint weapon, byte hand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerChamberRound(new ItemId(weapon), (HandSide)hand);
        }

        [Rpc(SendTo.Server)]
        void ReturnRoundRpc(byte hand, byte magHand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerReturnRound((HandSide)hand, (HandSide)magHand);
        }

        [Rpc(SendTo.Server)]
        void DropRoundRpc(byte hand, ushort id, Vector3 position, Vector3 velocity, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerDropRound((HandSide)hand, id, position, velocity);
        }

        /// <summary>Hôte : la cartouche du dessus du chargeur de cette main tombe (montrée chez tous).</summary>
        public bool ServerStripRound(HandSide hand, ushort id, Vector3 position, Vector3 velocity)
        {
            AmmoType type = default;
            bool ok = ServerApply(l => l.StripRound(hand, out type));
            if (ok && IsSpawned) RoundFellRpc(id, (byte)type, position, velocity);
            // Refusée (état désynchronisé) : la cartouche déjà montrée chez le tireur disparaît (même message qu'un ramassage).
            else if (!ok && IsSpawned && id != 0) RoundPickedRpc(id);
            return ok;
        }

        /// <summary>Hôte : la main ramasse la cartouche tombée numéro <paramref name="id"/> (retirée chez les autres).</summary>
        public bool ServerPickRound(HandSide hand, AmmoType type, ushort id)
        {
            bool ok = ServerApply(l => l.PickRound(hand, type));
            if (ok && IsSpawned) RoundPickedRpc(id);
            return ok;
        }

        public bool ServerChamberRound(ItemId weapon, HandSide hand) => ServerApply(l => l.ChamberRound(weapon, hand));

        public bool ServerReturnRound(HandSide hand, HandSide magHand) => ServerApply(l => l.ReturnRound(hand, magHand));

        /// <summary>Hôte : la cartouche de cette main retombe (montrée chez tous).</summary>
        public bool ServerDropRound(HandSide hand, ushort id, Vector3 position, Vector3 velocity)
        {
            AmmoType type = default;
            bool ok = ServerApply(l => l.DropRound(hand, out type));
            if (ok && IsSpawned) RoundFellRpc(id, (byte)type, position, velocity);
            return ok;
        }

        [Rpc(SendTo.Everyone)]
        void RoundFellRpc(ushort id, byte type, Vector3 position, Vector3 velocity) => RoundFell?.Invoke(id, (AmmoType)type, position, velocity);

        [Rpc(SendTo.Everyone)]
        void RoundPickedRpc(ushort id) => RoundPicked?.Invoke(id);

        [Rpc(SendTo.Everyone)]
        void RoundsClearedRpc() => RoundsCleared?.Invoke();

        /// <summary>Propriétaire : B, culasse tirée → bloquée ouverte (arrêtoir, E10).</summary>
        public void RequestLockOpen(ItemId weapon, ushort ejectId = 0)
        {
            if (IsOwner) LockOpenRpc(weapon.Value, ejectId, PredictManeuver(weapon, PendingOp.LockOpen));
        }

        /// <summary>Propriétaire : B, culasse bloquée → libérée (arrêtoir, E10).</summary>
        public void RequestReleaseLock(ItemId weapon)
        {
            if (IsOwner) ReleaseLockRpc(weapon.Value, PredictManeuver(weapon, PendingOp.ReleaseLock));
        }

        [Rpc(SendTo.Server)]
        void LockOpenRpc(uint weapon, ushort ejectId, uint seq, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerLockOpen(new ItemId(weapon), ejectId);
            ServerAckShot(seq);
        }

        [Rpc(SendTo.Server)]
        void ReleaseLockRpc(uint weapon, uint seq, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerReleaseLock(new ItemId(weapon));
            ServerAckShot(seq);
        }

        /// <summary>Hôte : bloque la culasse ouverte (la balle chambrée part, montrée aux autres). Arme sans arrêtoir : refusé.</summary>
        public bool ServerLockOpen(ItemId weapon, ushort ejectId = 0)
        {
            var r = default(RackResult);
            bool ok = ServerApply(l =>
            {
                var c = l.Chamber(weapon);
                if (c == null || !ActionRules.HasBoltCatch(c.Model)) return false;
                r = l.LockOpen(weapon);
                return true;
            });
            if (ok) AnnounceEjection(weapon, r, ejectId);
            return ok;
        }

        /// <summary>Hôte : libère la culasse bloquée (elle avance et chambre). Pas bloquée ou sans arrêtoir : refusé.</summary>
        public bool ServerReleaseLock(ItemId weapon) => ServerApply(l =>
        {
            var c = l.Chamber(weapon);
            if (c == null || !c.BoltLocked || !ActionRules.HasBoltCatch(c.Model)) return false;
            l.ReleaseLock(weapon);
            return true;
        });

        /// <summary>Propriétaire : le chargeur de cette main s'engage dans l'arme tenue par l'autre main.</summary>
        public void RequestInsert(ItemId weapon, HandSide hand)
        {
            if (IsOwner) InsertRpc(weapon.Value, (byte)hand);
        }

        [Rpc(SendTo.Server)]
        void TakeFromWeaponRpc(uint weapon, byte hand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerTakeFromWeapon(new ItemId(weapon), (HandSide)hand);
        }

        [Rpc(SendTo.Server)]
        void InsertRpc(uint weapon, byte hand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerInsert(new ItemId(weapon), (HandSide)hand);
        }

        /// <summary>L'arme est celle que le joueur tient en main, et ce n'est pas cette main qui la tient.</summary>
        bool WeaponInOtherHand(ItemId weapon, HandSide hand, out WeaponEntryNet entry)
        {
            entry = default;
            if (Server == null || !_loadout || HandHoldsWeapon(hand)) return false;
            var net = _loadout.Loadout.Value;
            return net.IsHeld(weapon) && net.TryFind(weapon, out entry);
        }

        /// <summary>
        /// Hôte : la main sort le chargeur de l'arme en main. Refusé si l'arme n'est pas en main ou si cette main la
        /// tient ; s'il reste des balles, l'arme doit être en SÉCU (mode publié par le propriétaire).
        /// </summary>
        public bool ServerTakeFromWeapon(ItemId weapon, HandSide hand)
        {
            if (!WeaponInOtherHand(weapon, hand, out var entry)) return false;
            bool safe = entry.Slot.Mode == FireMode.Safe;
            return ServerApply(l => l.TakeFromWeapon(weapon, hand, safe));
        }

        /// <summary>Hôte : le chargeur de cette main s'engage dans l'arme en main (mêmes contrôles d'arme et de main).</summary>
        public bool ServerInsert(ItemId weapon, HandSide hand)
        {
            if (!WeaponInOtherHand(weapon, hand, out _)) return false;
            return ServerApply(l => l.Insert(weapon, hand));
        }

        // ---------- E8 : cartouches du fusil à pompe, une par main ----------

        /// <summary>Partout : une cartouche relâchée hors de la bande tombe (effet de chute, elle est perdue).</summary>
        /// <summary>Propriétaire : cette main prend une cartouche dans la cartouchière.</summary>
        public void RequestTakeShell(HandSide hand)
        {
            if (IsOwner) TakeShellRpc((byte)hand);
        }

        /// <summary>Propriétaire : la cartouche de cette main entre dans le tube de l'arme tenue par l'autre main.</summary>
        public void RequestLoadShell(ItemId weapon, HandSide hand)
        {
            if (IsOwner) LoadShellRpc(weapon.Value, (byte)hand);
        }

        /// <summary>Propriétaire : cette main relâche sa cartouche, sur la bande (<paramref name="onBelt"/>) ou ailleurs.</summary>
        public void RequestReleaseShell(HandSide hand, bool onBelt, ushort id, Vector3 position, Vector3 velocity)
        {
            if (IsOwner) ReleaseShellRpc((byte)hand, onBelt, id, position, velocity);
        }

        [Rpc(SendTo.Server)]
        void TakeShellRpc(byte hand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerTakeShell((HandSide)hand);
        }

        [Rpc(SendTo.Server)]
        void LoadShellRpc(uint weapon, byte hand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerLoadShell(new ItemId(weapon), (HandSide)hand);
        }

        [Rpc(SendTo.Server)]
        void ReleaseShellRpc(byte hand, bool onBelt, ushort id, Vector3 position, Vector3 velocity, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            ServerReleaseShell((HandSide)hand, onBelt, id, position, velocity);
        }

        /// <summary>Hôte : la main prend une cartouche. Refusé si elle tient l'arme, un chargeur, une cartouche, ou bande vide.</summary>
        public bool ServerTakeShell(HandSide hand)
        {
            if (Server == null || HandHoldsWeapon(hand)) return false;
            return ServerApply(l => l.TakeShell(hand));
        }

        /// <summary>Hôte : la cartouche de cette main entre dans le tube de l'arme en main, tenue par l'autre main.</summary>
        public bool ServerLoadShell(ItemId weapon, HandSide hand)
        {
            if (!WeaponInOtherHand(weapon, hand, out _)) return false;
            return ServerApply(l => l.LoadShell(weapon, hand));
        }

        /// <summary>Hôte : la main relâche sa cartouche : rendue sur la bande, ou perdue (chute vue par tous). Faux sans cartouche.</summary>
        public bool ServerReleaseShell(HandSide hand, bool onBelt, ushort id, Vector3 position, Vector3 velocity)
        {
            if (Server == null || !Server.ShellInHand(hand)) return false;
            bool ok = ServerApply(l => { if (onBelt) l.ReturnShell(hand); else l.DropShell(hand); return true; });
            if (ok && !onBelt && IsSpawned)
            {
                if (id == 0) { id = _hostEjectId++; if (_hostEjectId == 0) _hostEjectId = HostEjectIds; }
                RoundFellRpc(id, (byte)AmmoType.Shell12, position, velocity); // au sol chez tous, ramassable
            }
            return ok;
        }

        // ---------- R4 : sac d'inventaire ----------

        /// <summary>Propriétaire : une prise dans le sac refusée par l'hôte (la main doit se vider).</summary>
        public event Action<HandSide> BagTakeRefused;

        public void RequestStoreInBag(HandSide hand) { if (IsOwner) StoreInBagRpc((byte)hand); }
        public void RequestTakeFromBag(ItemId mag, HandSide hand) { if (IsOwner) TakeFromBagRpc(mag.Value, (byte)hand); }
        public void RequestStoreShellInBag(HandSide hand) { if (IsOwner) StoreShellInBagRpc((byte)hand); }
        public void RequestTakeShellFromBag(HandSide hand) { if (IsOwner) TakeShellFromBagRpc((byte)hand); }

        public void RequestDiscardFromBag(ItemId[] mags, int shells)
        {
            if (!IsOwner) return;
            var raw = new uint[mags.Length];
            for (int i = 0; i < mags.Length; i++) raw[i] = mags[i].Value;
            DiscardFromBagRpc(raw, shells);
        }

        [Rpc(SendTo.Server)]
        void StoreInBagRpc(byte hand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId == OwnerClientId) ServerStoreInBag((HandSide)hand);
        }

        [Rpc(SendTo.Server)]
        void TakeFromBagRpc(uint mag, byte hand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            if (!ServerTakeFromBag(new ItemId(mag), (HandSide)hand)) BagTakeRefusedRpc(hand);
        }

        [Rpc(SendTo.Server)]
        void StoreShellInBagRpc(byte hand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId == OwnerClientId) ServerStoreShellInBag((HandSide)hand);
        }

        [Rpc(SendTo.Server)]
        void TakeShellFromBagRpc(byte hand, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            if (!ServerTakeShellFromBag((HandSide)hand)) BagTakeRefusedRpc(hand);
        }

        [Rpc(SendTo.Server)]
        void DiscardFromBagRpc(uint[] mags, int shells, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            var ids = new ItemId[mags.Length];
            for (int i = 0; i < mags.Length; i++) ids[i] = new ItemId(mags[i]);
            ServerDiscardFromBag(ids, shells);
        }

        [Rpc(SendTo.Owner)]
        void BagTakeRefusedRpc(byte hand) => BagTakeRefused?.Invoke((HandSide)hand);

        /// <summary>Hôte : le chargeur de cette main va dans le sac.</summary>
        public bool ServerStoreInBag(HandSide hand) => ServerApply(l => l.StoreInBag(hand));

        /// <summary>Hôte : la main reprend ce chargeur du sac (refusé si elle tient l'arme ou autre chose).</summary>
        public bool ServerTakeFromBag(ItemId mag, HandSide hand) =>
            Server != null && !HandHoldsWeapon(hand) && ServerApply(l => l.TakeFromBag(mag, hand));

        /// <summary>Hôte : la cartouche de cette main va dans le sac.</summary>
        public bool ServerStoreShellInBag(HandSide hand) => ServerApply(l => l.StoreShellInBag(hand));

        /// <summary>Hôte : la main reprend une cartouche du sac.</summary>
        public bool ServerTakeShellFromBag(HandSide hand) =>
            Server != null && !HandHoldsWeapon(hand) && ServerApply(l => l.TakeShellFromBag(hand));

        /// <summary>Hôte : passage créatif → réel, ce qui n'entre plus dans le sac disparaît.</summary>
        public void ServerDiscardFromBag(ItemId[] mags, int shells) =>
            ServerApply(l => { l.DiscardFromBag(mags, shells); return true; });

        /// <summary>Hôte (tests, diagnostic) : range le chargeur de cette main sur la plaque, puis publie.</summary>
        public bool ServerStore(HandSide hand) => ServerApply(l => l.StoreInChest(hand));

        /// <summary>Hôte (tests, diagnostic) : fixe les balles du chargeur de cette main, puis publie.</summary>
        public void ServerForceMagRounds(HandSide hand, int rounds)
        {
            var m = Server?.InHand(hand);
            if (m == null) return;
            m.Rounds = Mathf.Clamp(rounds, 0, m.Capacity);
            ServerPublish();
        }
    }
}
