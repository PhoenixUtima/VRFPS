using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Session;
using VRFPS.UI;
using VRFPS.Urban;

namespace VRFPS.Combat
{
    /// <summary>
    /// Mode de jeu de la partie. L'hôte fait tourner l'arbitre (<see cref="MatchGame"/>) : il lui dit où sont les combattants et qui
    /// tombe, remet debout ceux qui reviennent et partage le tout ; chacun l'affiche (<see cref="MatchHud"/>, <see cref="MatchScenery"/>).
    /// En combat libre, il ne fait rien.
    /// </summary>
    public class MatchDirector : NetworkBehaviour
    {
        /// <summary>Un nouveau venu attend un peu : le bot dont il prend la place part d'abord (s).</summary>
        const float JoinDelay = 0.6f;
        const float BurnEvery = 1f;
        /// <summary>Drapeau et retour, devant l'abri (m).</summary>
        const float BaseAhead = 2.4f;

        public static MatchDirector Current { get; private set; }

        readonly NetworkVariable<MatchStateNet> _state = new NetworkVariable<MatchStateNet>();
        readonly NetworkList<FighterNet> _fighters = new NetworkList<FighterNet>();
        readonly NetworkList<FlagNet> _flags = new NetworkList<FlagNet>();
        /// <summary>Salle de préparation : qui est là, son équipe voulue, s'il est prêt.</summary>
        readonly NetworkList<LobbyNet> _lobby = new NetworkList<LobbyNet>();

        MatchGame _game;
        CircleSchedule _circle;
        int _circleSeed;
        float _nextBurn;
        readonly Dictionary<ulong, float> _seen = new Dictionary<ulong, float>();
        /// <summary>Hôte : arme longue et viseur que chaque joueur portait au lancement ; null : pistolet seul.</summary>
        readonly Dictionary<ulong, (WeaponId? arm, Optic optic, bool quiet)> _arms = new Dictionary<ulong, (WeaponId?, Optic, bool)>();
        readonly Dictionary<ulong, byte> _sides = new Dictionary<ulong, byte>();
        /// <summary>Machine trop lente à construire la ville : la manche commence sans l'attendre davantage (s).</summary>
        const float SlowCity = 45f;
        float _launchAt = -1f;
        /// <summary>Arme de départ tant qu'on n'a rien choisi.</summary>
        public const WeaponId FirstArm = WeaponId.Rifle;
        readonly List<Vector3> _others = new List<Vector3>();

        // ---------- Tableau de fin de manche ----------

        readonly NetworkList<TallyNet> _tally = new NetworkList<TallyNet>();
        readonly Dictionary<ulong, RoundTally> _tallies = new Dictionary<ulong, RoundTally>();

        static RoundTally TallyOf(ICombatant who)
        {
            if (who == null || !Fighting) return null;
            if (!Current._tallies.TryGetValue(who.Id, out var t)) Current._tallies[who.Id] = t = new RoundTally();
            return t;
        }

        /// <summary>Hôte : un coup vient de partir ; une cartouche à plombs n'en fait qu'un.</summary>
        public static void ServerShot(ICombatant by, List<byte> kinds) => TallyOf(by)?.Shot(kinds.Contains((byte)Weapons.ImpactSurface.Body));

        /// <summary>Hôte : la manche finie, les comptes partent ; la suivante les efface.</summary>
        void Tell()
        {
            if (_game.Phase != GamePhase.Over) { if (_tally.Count > 0) _tally.Clear(); if (_game.Phase == GamePhase.Prepare) _tallies.Clear(); return; }
            foreach (var f in _game.Fighters)
            {
                if (!f.Here || (f.Bot && _game.Mode == MatchMode.Survival)) continue;
                if (!_tallies.TryGetValue(f.Id, out var t)) t = new RoundTally();
                byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);
                ushort S(float v) => (ushort)Mathf.Clamp(Mathf.RoundToInt(v), 0, 65535);
                _tally.Add(new TallyNet { Id = f.Id, Seat = (byte)f.Seat, Bot = f.Bot, Kills = B(f.Kills), Deaths = B(f.Deaths), Chain = B(t.Chain), ChainSeconds = B(t.ChainSeconds), Shots = S(t.Shots), Hits = S(t.Hits), Longest = S(t.Longest) });
            }
        }

        /// <summary>Tableau de la manche finie, le meilleur en haut ; vide pendant qu'on se bat.</summary>
        public void Board(List<TallyRow> into)
        {
            into.Clear();
            if (State.Phase != GamePhase.Over) return;
            ulong me = PlayerAvatar.Local ? PlayerAvatar.Local.NetworkObjectId : 0;
            for (int i = 0; i < _tally.Count; i++)
            {
                var t = _tally[i];
                into.Add(new TallyRow { Id = t.Id, Mine = t.Id == me, Name = t.Id == me ? "Toi" : (t.Bot ? "Bot " : "Joueur ") + (t.Seat + 1), Kills = t.Kills, Deaths = t.Deaths, Shots = t.Shots, Hits = t.Hits, Chain = t.Chain, ChainSeconds = t.ChainSeconds, Longest = t.Longest });
            }
            RoundBoard.Sort(into);
        }

        public MatchStateNet State => _state.Value;
        public NetworkList<FighterNet> Fighters => _fighters;
        public NetworkList<FlagNet> Flags => _flags;
        /// <summary>Arbitre de l'hôte ; null chez un invité ou en combat libre.</summary>
        public MatchGame Game => _game;
        public string News { get; private set; } = "";
        public float NewsUntil { get; private set; }

        /// <summary>Hôte : cette partie a un mode de jeu.</summary>
        public static bool Wanted => SessionSettings.Match.Mode != MatchMode.Free;
        /// <summary>Une manche existe, vue de n'importe quelle machine.</summary>
        public static bool Active => Current && Current.IsSpawned && Current.State.Phase != GamePhase.Off;
        /// <summary>La partie a un mode de jeu, vu de n'importe quelle machine, même avant la première manche.</summary>
        public static bool HasMode => Current && Current.IsSpawned && Current.State.Mode != MatchMode.Free;
        /// <summary>Hôte : on peut se blesser.</summary>
        public static bool Fighting => Current && Current._game != null && Current._game.Phase == GamePhase.Play;

        /// <summary>Hôte : en survie, les armes du centre sont sorties.</summary>
        public static bool ArmsOut => Current && Current._game != null && Current._game.ArmsOut;

        /// <summary>Celui qui tombe maintenant laisse ses armes au sol (vu de n'importe quelle machine).</summary>
        public static bool Drops => Active && Current.State.Phase == GamePhase.Play && MatchModes.DropsAll(Current.State.Mode);

        /// <summary>Heure de l'hôte (s).</summary>
        double Now => NetworkManager.ServerTime.Time;
        public float PhaseSeconds => Mathf.Max(0f, (float)(Now - State.Since));
        public float BreakSeconds => State.NextWaveAt > 0 ? Mathf.Max(0f, (float)(State.NextWaveAt - Now)) : 0f;

        public override void OnNetworkSpawn()
        {
            if (!Current || IsServer) Current = this;
            // Le mode tout de suite : l'abri d'un invité est vide dès son arrivée.
            if (IsServer && Wanted) _state.Value = new MatchStateNet { Mode = SessionSettings.Match.Mode, Opposition = SessionSettings.Match.Opposition };
            gameObject.AddComponent<MatchScenery>().Director = this;
            gameObject.AddComponent<MatchHud>().Director = this;
        }

        public override void OnNetworkDespawn()
        {
            if (Current == this) Current = null;
        }

        // ---------- Questions de tous ----------

        public bool Find(ulong id, out FighterNet fighter)
        {
            for (int i = 0; i < _fighters.Count; i++)
                if (_fighters[i].Id == id) { fighter = _fighters[i]; return true; }
            fighter = default;
            return false;
        }

        /// <summary>Où ce joueur-ci rapporte le drapeau : là où est (ou était) le sien, ou devant son abri en solo.</summary>
        public Vector3 BaseSeen(FighterNet me)
        {
            for (int i = 0; i < _flags.Count; i++) if (_flags[i].Side == me.Side) return _flags[i].Home;
            return VRFPS.Net.SessionBootstrap.LastPlace;
        }

        /// <summary>Joueur ou bot de ce numéro sur cette machine, ou null.</summary>
        public ICombatant Body(ulong id) =>
            NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(id, out var o) && o ? o.GetComponent<ICombatant>() : null;

        /// <summary>Son retour est loin ou n'aura pas lieu : autant regarder les autres.</summary>
        public bool LongWait(ulong id) => State.Phase == GamePhase.Play && Find(id, out var me) && me.Wait > 4;

        /// <summary>Combattant debout à regarder après celui-ci : un allié s'il y en a.</summary>
        public ICombatant NextToWatch(ulong me, ICombatant after)
        {
            Find(me, out var mine);
            foreach (bool allies in new[] { true, false })
            {
                int start = 0;
                for (int i = 0; i < _fighters.Count; i++) if (after != null && _fighters[i].Id == after.Id) start = i + 1;
                for (int i = 0; i < _fighters.Count; i++)
                {
                    var f = _fighters[(start + i) % _fighters.Count];
                    if (f.Id == me || !f.Up || (allies && f.Side != mine.Side)) continue;
                    var body = Body(f.Id);
                    if (body != null) return body;
                }
            }
            return null;
        }

        /// <summary>Cercle de la battle royale : maintenant, et le suivant.</summary>
        public bool Circle(out Circle now, out Circle next, out float movesIn)
        {
            now = next = default;
            movesIn = 0f;
            if (State.Mode != MatchMode.BattleRoyale || State.CircleSeed == 0) return false;
            if (_circle == null || _circleSeed != State.CircleSeed)
            {
                _circleSeed = State.CircleSeed;
                _circle = new CircleSchedule(_circleSeed, new Vector2(City.Center.x, City.Center.z));
            }
            float t = State.Phase == GamePhase.Prepare ? 0f : State.Phase == GamePhase.Play ? PhaseSeconds : CircleSchedule.TotalSeconds;
            now = _circle.At(t);
            next = _circle.Next(t);
            movesIn = _circle.SecondsToMove(t);
            return true;
        }

        // ---------- Questions de l'hôte (tirs, bots) ----------

        public static bool Enemies(ICombatant a, ICombatant b)
        {
            if (!Fighting) return false;
            var g = Current._game;
            Fighter fa = g.Find(a.Id), fb = g.Find(b.Id);
            return fa != null && fb != null && MatchGame.Enemies(fa.Side, fb.Side);
        }

        /// <summary>Même camp, soi compris. Hors d'une manche (stand, salle de préparation) : tous ceux qui ne se battent pas entre eux.</summary>
        public static bool SameSide(ICombatant a, ICombatant b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (!Wanted) return !Ballistics.Enemies(a, b);
            if (!Current || Current._game == null) return true;
            Fighter fa = Current._game.Find(a.Id), fb = Current._game.Find(b.Id);
            return fa != null && fb != null && !MatchGame.Enemies(fa.Side, fb.Side);
        }

        public static void ServerDown(ICombatant who, ICombatant shooter)
        {
            PlayerHealth.ServerConfirm(shooter, who);
            if (shooter != null && !ReferenceEquals(shooter, who) && Enemies(shooter, who)) TallyOf(shooter)?.Kill(Time.time, Vector3.Distance(shooter.Eyes.position, who.Eyes.position));
            if (!Current || Current._game == null) return;
            // Où il est, tout de suite ; tombé en l'air : au sol dessous.
            var feet = new Vector3(who.Eyes.position.x, who.FeetY, who.Eyes.position.z);
            if (Ballistics.Scenery(feet + Vector3.up * 0.5f, Vector3.down, 30f, out var ground)) feet.y = ground.point.y;
            if (Current._game.Find(who.Id) is Fighter f) f.At = feet;
            Current._game.Down(who.Id, shooter?.Id);
        }

        /// <summary>Ce point est encore dans le jeu (battle royale : dans le prochain cercle).</summary>
        public static bool Allows(Vector3 p) => !Current || !Current.IsSpawned || !Current.Circle(out _, out var next, out _) || next.Radius < 1f || next.Contains(p);

        /// <summary>Il a mieux à faire que se battre sur place : il porte un drapeau, ou le cercle le rattrape.</summary>
        public static bool Hurries(ICombatant who)
        {
            if (!Fighting) return false;
            foreach (var flag in Current._game.Flags) if (flag.Carrier != null && flag.Carrier.Id == who.Id) return true;
            return Current.Circle(out var now, out _, out _) && !now.Contains(who.Eyes.position);
        }

        /// <summary>Battle royale : ce point reste dans le cercle d'aujourd'hui et le prochain. Ailleurs : toujours vrai.</summary>
        public static bool InsideCircle(Vector3 p) => !Fighting || !Current.Circle(out var now, out var next, out _) || (now.Contains(p) && next.Contains(p));

        /// <summary>
        /// Jusqu'où ce bot irait chercher une arme (m) ; 0 : pas maintenant. En survie, les deux premières vagues viennent au pistolet, et les
        /// suivantes ne font qu'un détour.
        /// </summary>
        public static float ArmSearch(ICombatant who) => !Fighting || Hurries(who) ? 0f
            : Current._game.Mode != MatchMode.Survival ? 400f : Current._game.Wave > 2 ? 60f : 0f;

        /// <summary>Où ce bot doit aller ; null : il se promène.</summary>
        public static Vector3? GoalFor(ICombatant who)
        {
            if (!Fighting) return null;
            var g = Current._game;
            var me = g.Find(who.Id);
            if (me == null) return null;
            Vector3 Around(Vector3 p, float r)
            {
                var off = Random.insideUnitCircle * r;
                return OnGround(new Vector3(p.x + off.x, p.y, p.z + off.y));
            }
            switch (g.Mode)
            {
                case MatchMode.Hold: return me.Seat % 4 == 3 ? (Vector3?)null : Around(g.Zone, MatchGame.ZoneRadius * 0.75f);
                case MatchMode.FlagSolo: case MatchMode.FlagTeams:
                    Flag own = null, other = null;
                    foreach (var flag in g.Flags)
                    {
                        if (flag.Carrier == me) return g.Base(me);
                        if (flag.Side == me.Side) own = flag; else other = flag;
                    }
                    if (own != null && !own.AtHome && me.Seat % 3 != 0) return own.At; // le reprendre
                    if (me.Seat % 4 == 3) return own != null ? Around(own.Home, 12f) : (Vector3?)null; // il garde, ou il rôde
                    return other?.At;
                case MatchMode.Survival:
                    Fighter near = null;
                    foreach (var f in g.Fighters)
                        if (f.Up && f.Side != me.Side && (near == null || (f.At - me.At).sqrMagnitude < (near.At - me.At).sqrMagnitude)) near = f;
                    if (near == null) return null;
                    float stays = who is Bot b ? BotKinds.Stays(b.Kind) : 9f;
                    if (stays <= 9f) return Around(near.At, stays);
                    var apart = Vector3.ProjectOnPlane(me.At - near.At, Vector3.up); // tireur : à sa distance, de son côté
                    return Around(near.At + (apart.sqrMagnitude > 1f ? apart.normalized : Vector3.forward) * stays, 8f);
                case MatchMode.BattleRoyale:
                    if (!Current.Circle(out _, out var next, out _) || next.Contains(me.At)) return null;
                    return Around(new Vector3(next.Center.x, 0f, next.Center.y), next.Radius * 0.7f);
                default: return null;
            }
        }

        static Vector3 OnGround(Vector3 p)
        {
            if (City.Playing) p.y = City.Center.y + City.Current.Plan.Terrain.Height(p.x - City.Center.x, p.z - City.Center.z);
            return p;
        }

        // ---------- L'hôte arbitre ----------

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            if (City.Current && City.Current.IsLobby) { Prepare(); return; }
            if (!Wanted || !City.Playing || !BotDirector.Ready || !LootDirector.Current || !LootDirector.Current.Placed) return;
            Sync();
            if (_game.Phase == GamePhase.Off)
            {
                if (_game.Fighters.Count < Ballistics.Combatants.Count) return; // tous à leur place d'abord
                _game.Start();
            }
            HelpAll(Time.deltaTime);
            _game.Tick(Time.deltaTime);
            if (_game.Ended) { BackToLobby(); return; }
            Burn();
            Publish();
        }

        /// <summary>Chez tous : un corps qu'on traîne suit sa place.</summary>
        void LateUpdate()
        {
            if (!IsSpawned || !Active) return;
            for (int i = 0; i < _fighters.Count; i++)
            {
                var f = _fighters[i];
                if (f.Up || f.Rescue == 0) continue;
                var body = Body(f.Id);
                var fallen = body is PlayerHealth p ? p.Fallen : body is Bot b ? b.Fallen : null;
                if (fallen) fallen.Lies(f.Fell);
            }
        }

        /// <summary>Joueurs (par leur numéro de machine) qui ont la main sur un allié à terre.</summary>
        readonly Dictionary<ulong, ulong> _helping = new Dictionary<ulong, ulong>();

        /// <summary>Celui-ci a la main sur cet allié à terre ; 0 : il l'a ôtée.</summary>
        [Rpc(SendTo.Server)]
        public void HelpRpc(ulong id, RpcParams rpc = default)
        {
            if (id == 0) _helping.Remove(rpc.Receive.SenderClientId); else _helping[rpc.Receive.SenderClientId] = id;
        }

        readonly Dictionary<ulong, ulong> _hauling = new Dictionary<ulong, ulong>();

        /// <summary>Celui-ci traîne cet allié à terre ; 0 : il l'a lâché.</summary>
        [Rpc(SendTo.Server)]
        public void HaulRpc(ulong id, RpcParams rpc = default)
        {
            if (id == 0) _hauling.Remove(rpc.Receive.SenderClientId); else _hauling[rpc.Receive.SenderClientId] = id;
        }

        /// <summary>Là où l'on peut tenir debout : celui qu'on relève ne se retrouve pas dans un mur.</summary>
        static Vector3 Floor(Vector3 at) => UnityEngine.AI.NavMesh.SamplePosition(at, out var hit, 0.7f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : at;

        void HelpAll(float dt)
        {
            foreach (var h in _hauling)
                if (NetworkManager.ConnectedClients.TryGetValue(h.Key, out var who) && who.PlayerObject) _game.Haul(who.PlayerObject.NetworkObjectId, h.Value, dt);
            foreach (var h in _helping)
                if (NetworkManager.ConnectedClients.TryGetValue(h.Key, out var client) && client.PlayerObject) _game.Help(client.PlayerObject.NetworkObjectId, h.Value, dt);
        }

        void Create()
        {
            _helping.Clear();
            _hauling.Clear();
            var setup = SessionSettings.Match;
            _game = new MatchGame(setup.Mode, setup.Opposition, setup.Returns) { Base = BaseOf, Place = PlaceOf, Once = City.FromLobby, Ground = Floor };
            _game.RoundStarted += PlaceEveryone;
            _game.Returned += Return;
            _game.Raised += f => Body(f.Id)?.ServerReturn(new Pose(f.Fell, Quaternion.Euler(0f, Body(f.Id).Eyes.rotation.eulerAngles.y, 0f)), RescueRules.Health);
            _game.Lost += f => { if (Drops && LootDirector.Current && Body(f.Id) is ICombatant c) LootDirector.Current.ServerDrop(c, f.Fell); };
            _game.SideChanged += f => Body(f.Id)?.ServerReturn(ShelterOf(f));
            _game.Said += s => SayRpc(new FixedString64Bytes(s));
            _game.PhaseChanged += Tell;
            _game.PhaseChanged += () => Debug.Log($"[VRFPS] manche {_game.Round} ({_game.Mode}) : {_game.Phase}"
                + (_game.Phase == GamePhase.Over ? $", gagne {_game.Winner}, après {_lastPhase:F0} s" : ""));
        }

        // ---------- Salle de préparation ----------

        public NetworkList<LobbyNet> LobbyPlayers => _lobby;

        public bool LobbyFind(ulong id, out LobbyNet found)
        {
            for (int i = 0; i < _lobby.Count; i++) if (_lobby[i].Id == id) { found = _lobby[i]; return true; }
            found = default;
            return false;
        }

        /// <summary>Hôte : tient la liste à jour ; chacun reçoit de quoi choisir (pistolet, et une arme à changer au râtelier).</summary>
        void Prepare()
        {
            if (City.Current.Ready) return; // la ville d'avant s'efface
            var all = Ballistics.Combatants;
            for (int i = _lobby.Count - 1; i >= 0; i--) if (!Present(_lobby[i].Id)) _lobby.RemoveAt(i);
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].IsBot || LobbyFind(all[i].Id, out _)) continue;
                if (!_seen.TryGetValue(all[i].Id, out float since)) _seen[all[i].Id] = since = Time.time;
                if (Time.time < since + JoinDelay) continue;
                var body = (NetworkBehaviour)all[i];
                _lobby.Add(new LobbyNet
                {
                    Id = all[i].Id, Spot = (byte)body.GetComponent<PlayerAvatar>().Spot, Host = body.OwnerClientId == NetworkManager.ServerClientId,
                    Side = _sides.TryGetValue(all[i].Id, out byte side) ? side : MatchModes.Nobody,
                });
                if (!MatchModes.ChoosesWeapon(SessionSettings.Match.Mode)) continue;
                var (arm, optic, quiet) = _arms.TryGetValue(all[i].Id, out var before) ? before : (FirstArm, Optic.None, false);
                body.GetComponent<Weapons.PlayerLoadout>().ServerStartKit(arm ?? WeaponId.Pistol, optic, quiet);
            }
            if (DesktopMode.Launch.Lobby is int wait && wait > 0 && _lobby.Count > 0)
            {
                if (_launchAt < 0f) _launchAt = Time.time + wait;
                else if (Time.time >= _launchAt) Launch();
            }
        }

        /// <summary>Hôte : tout le monde part en ville avec ce qu'il porte.</summary>
        public void Launch()
        {
            if (!IsServer || !City.InLobby || _lobby.Count == 0) return;
            _launchAt = -1f;
            _arms.Clear();
            _sides.Clear();
            for (int i = 0; i < _lobby.Count; i++)
            {
                var p = _lobby[i];
                _sides[p.Id] = p.Side;
                if (Body(p.Id) is Component body && body.TryGetComponent(out Weapons.PlayerLoadout loadout))
                {
                    StartArm(loadout, out var arm, out var optic, out bool quiet);
                    _arms[p.Id] = (arm, optic, quiet);
                }
                if (p.Ready) { p.Ready = false; _lobby[i] = p; }
            }
            _seen.Clear();
            City.Current.ServerLaunch();
        }

        /// <summary>Arme longue avec laquelle ce joueur partirait : celle en main, sinon au dos à droite, sinon à gauche.</summary>
        public static void StartArm(Weapons.PlayerLoadout loadout, out WeaponId? arm, out Optic optic, out bool quiet)
        {
            arm = null;
            optic = Optic.None;
            quiet = false;
            int best = 9;
            var net = loadout.Loadout.Value;
            for (int i = 0; i < net.Count; i++)
            {
                var e = net.Entry(i);
                if (!WeaponCatalog.Get(e.Model).LongGun) continue;
                int rank = WeaponInventory.IsHand(e.Location) ? 0 : e.Location == WeaponLocation.BackRight ? 1 : 2;
                if (rank >= best) continue;
                best = rank;
                arm = e.Model;
                optic = e.Slot.Optic;
                quiet = e.Slot.Suppressed;
            }
        }

        /// <summary>La manche est finie : tout le monde revient se préparer.</summary>
        void BackToLobby()
        {
            _game = null;
            _circleSeed = 0;
            _seen.Clear();
            _fighters.Clear();
            _flags.Clear();
            _lobby.Clear();
            _state.Value = new MatchStateNet { Mode = SessionSettings.Match.Mode, Opposition = SessionSettings.Match.Opposition };
            var all = Ballistics.Combatants;
            for (int i = all.Count - 1; i >= 0; i--)
                if (all[i] is PlayerHealth p) p.ServerReturn(SessionBootstrap.Stand(p.GetComponent<PlayerAvatar>().Spot));
            City.Current.ServerBack();
        }

        [Rpc(SendTo.Server)]
        void ChooseRpc(byte side, bool ready, RpcParams rpc = default)
        {
            if (!NetworkManager.ConnectedClients.TryGetValue(rpc.Receive.SenderClientId, out var client) || !client.PlayerObject) return;
            for (int i = 0; i < _lobby.Count; i++)
            {
                var p = _lobby[i];
                if (p.Id != client.PlayerObject.NetworkObjectId) continue;
                p.Side = side;
                p.Ready = ready;
                _lobby[i] = p;
            }
        }

        public void ChooseSide(byte side) { if (LobbyFind(PlayerAvatar.Local.NetworkObjectId, out var me)) ChooseRpc(side, me.Ready); }
        public void SayReady(bool on) { if (LobbyFind(PlayerAvatar.Local.NetworkObjectId, out var me)) ChooseRpc(me.Side, on); }

        float _lastPhase;

        /// <summary>Arrivées et départs, positions.</summary>
        void Sync()
        {
            if (_game == null) Create();
            _lastPhase = _game.PhaseSeconds;
            var all = Ballistics.Combatants;
            for (int i = _game.Fighters.Count - 1; i >= 0; i--)
            {
                var f = _game.Fighters[i];
                if (f.Here && !Present(f.Id)) _game.Leave(f.Id);
            }
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i];
                var f = _game.Find(c.Id);
                if (f == null)
                {
                    if (!_seen.TryGetValue(c.Id, out float since)) _seen[c.Id] = since = Time.time;
                    if (!c.IsBot && _game.Phase != GamePhase.Off && Time.time < since + JoinDelay) continue;
                    // Sa ville n'est pas encore debout : il tomberait dans le vide.
                    if (c is NetworkBehaviour player && !c.IsBot && !City.Current.StandsFor(player.OwnerClientId) && Time.time < since + SlowCity) continue;
                    f = _game.Join(c.Id, c.IsBot);
                    if (_sides.TryGetValue(c.Id, out byte side)) f.Wanted = side;
                    // Un joueur entre toujours debout ; un bot prend l'état de la place qu'il reprend.
                    if (!c.IsBot) f.Up = true;
                    if (_game.Phase == GamePhase.Off) continue;
                    Equip(c);
                    if (f.Up) c.ServerReturn(ReturnPlace(f)); else if (c is Bot b) b.ServerBench();
                }
                f.At = new Vector3(c.Eyes.position.x, c.FeetY, c.Eyes.position.z);
            }
        }

        static bool Present(ulong id)
        {
            var all = Ballistics.Combatants;
            for (int i = 0; i < all.Count; i++) if (all[i].Id == id) return true;
            return false;
        }

        void PlaceEveryone()
        {
            _circleSeed = 0;
            LootDirector.Current.ServerRenew();
            CityOpenings.ServerRenew();
            FurnitureMover.ServerRenew();
            Barricades.ServerRenew();
            _waveSeen = _waveNumber = 0;
            foreach (var f in _game.Fighters)
            {
                var c = Body(f.Id);
                Equip(c);
                if (f.Up) c?.ServerReturn(ShelterOf(f)); else (c as Bot)?.ServerBench();
            }
        }

        /// <summary>Départ de manche, ou retour : un pistolet, et l'arme choisie si le mode en laisse choisir une.</summary>
        void Equip(ICombatant c)
        {
            if (c is Bot bot) { bot.ServerStartKit(); return; }
            if (!(c is Component player)) return;
            var (arm, optic, quiet) = !MatchModes.ChoosesWeapon(_game.Mode) ? (null, Optic.None, false) : _arms.TryGetValue(c.Id, out var kit) ? kit : (FirstArm, Optic.None, false);
            player.GetComponent<Weapons.PlayerLoadout>().ServerStartKit(arm ?? WeaponId.Pistol, optic, quiet);
        }

        void Return(Fighter f)
        {
            var c = Body(f.Id);
            if (c == null) return;
            if (MatchModes.DropsAll(_game.Mode)) Equip(c); // ses affaires sont restées où il est tombé
            else if (!c.IsBot) // au moins de quoi tirer
            {
                var mags = ((Component)c).GetComponent<Weapons.PlayerMagazines>();
                if (mags.Server != null && mags.Server.PouchCount(AmmoType.Pistol9) == 0) mags.ServerGiveMag(AmmoType.Pistol9);
            }
            if (!c.IsBot) ((Component)c).GetComponent<Weapons.PlayerCare>().ServerSpare();
            if (c is Bot soldier && _game.Mode == MatchMode.Survival)
            {
                if (_waveSeen != _game.Wave) (_waveSeen, _waveNumber) = (_game.Wave, 0);
                soldier.ServerBecome(BotKinds.At(_game.Wave, _waveNumber++));
            }
            c.ServerReturn(ReturnPlace(f));
        }

        /// <summary>Survie : combien de cette vague sont déjà arrivés.</summary>
        int _waveSeen, _waveNumber;

        /// <summary>
        /// Hôte : allié à terre que ce bot peut aller relever, pas plus loin que ça ; null : aucun, ou un autre bot y va. Joueurs d'abord.
        /// </summary>
        public static Fighter FallenAlly(Bot who, float within)
        {
            if (!Fighting || !(Current._game.Find(who.Id) is Fighter me)) return null;
            Fighter best = null;
            float least = float.PositiveInfinity;
            var all = Current._game.Fighters;
            for (int i = 0; i < all.Count; i++) // pas de foreach : appelé à chaque image
            {
                var f = all[i];
                if (f == me || !f.Here || f.Up || f.Rescue <= 0f || f.Side != me.Side) continue;
                float far = Vector3.Distance(f.Fell, me.At);
                if (far > within || !InsideCircle(f.Fell) || Bot.Rescued(f.Id, who)) continue;
                if (f.Bot) far += 1000f;
                if (far < least) { least = far; best = f; }
            }
            return best;
        }

        /// <summary>Hôte : ce bot a la main sur cet allié à terre.</summary>
        public static void ServerHelp(Bot who, ulong id, float dt) => Current._game.Help(who.Id, id, dt);

        // ---------- Lieux ----------

        /// <summary>
        /// Départ d'un combattant. En équipe : une place dans la base commune. Chacun pour soi : un abri à lui pour toute la manche, et pour le
        /// drapeau du centre, un de ceux qui en sont tous à la même distance.
        /// </summary>
        Pose ShelterOf(Fighter f)
        {
            // Survie : tous au milieu des armes tant que la vague suivante n'est pas là.
            if (!f.Bot && _game.ArmsOut && LootDirector.Current.ArmoryPlace(f.Seat) is Pose among) return among;
            if (f.Side >= MatchModes.FirstSolo)
                return City.Current.Spawn((f.Seat + _game.Round * 3) % (_game.Mode == MatchMode.FlagSolo ? CityPlan.RingCount : CityPlan.SpawnCount));
            int rank = 0;
            foreach (var o in _game.Fighters) if (o != f && o.Side == f.Side && o.Seat < f.Seat) rank++;
            return City.Current.BasePlace(f.Side, rank);
        }

        Pose ReturnPlace(Fighter f)
        {
            if (_game.Mode == MatchMode.Survival && f.Bot || _game.Mode == MatchMode.LastStanding && f.Bot)
                return new Pose(BotDirector.FreeSpot(Body(f.Id) as Bot), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (_game.Mode != MatchMode.LastStanding) return ShelterOf(f);
            _others.Clear();
            foreach (var o in _game.Fighters) if (o != f && o.Up) _others.Add(o.At);
            return City.Current.FarthestSpawn(_others);
        }

        Vector3 BaseOf(Fighter f)
        {
            bool team = f.Side < MatchModes.FirstSolo;
            var home = team ? City.Current.Base(f.Side) : ShelterOf(f);
            var p = OnGround(home.position + home.rotation * (team ? CityShelter.BaseFlag : Vector3.forward * BaseAhead));
            return NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas) ? hit.position : home.position;
        }

        /// <summary>
        /// Lieu disputé : à ciel ouvert, où l'on peut aller à pied. Drapeau du centre : le milieu exact. Zone : aussi loin d'une base que de l'autre.
        /// </summary>
        Vector3 PlaceOf(int number)
        {
            var from = City.Current.Spawn(0).position;
            var path = new NavMeshPath();
            var plan = City.Current.Plan;
            if (_game.Mode == MatchMode.FlagSolo) return OnGround(City.Center + plan.Middle);
            var across = Vector3.Cross(plan.Bases[1].Position - plan.Bases[0].Position, Vector3.up).normalized;
            for (int i = 0; i < 120; i++)
            {
                var off = Random.insideUnitCircle * (15f + i * 0.5f);
                if (_game.Mode == MatchMode.Hold)
                {
                    var on = plan.Middle + across * Random.Range(-75f, 75f);
                    off = new Vector2(on.x, on.z);
                    if (!plan.Edge.Contains(off, MatchGame.ZoneRadius)) continue;
                }
                var p = OnGround(City.Center + new Vector3(off.x, 0f, off.y));
                if (!NavMesh.SamplePosition(p, out var hit, 1f, NavMesh.AllAreas)) continue;
                if (Physics.Raycast(hit.position + Vector3.up * 0.5f, Vector3.up, 60f)) continue;
                if (City.Current.Plan.Terrain.Normal(off.x, off.y, 3f).y < 0.95f) continue; // à plat : on doit pouvoir s'y tenir
                if (NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) return hit.position;
            }
            return OnGround(City.Center + plan.Middle);
        }

        // ---------- Cercle ----------

        void Burn()
        {
            if (_game.Mode != MatchMode.BattleRoyale || _game.Phase != GamePhase.Play || Time.time < _nextBurn) return;
            _nextBurn = Time.time + BurnEvery;
            if (!Circle(out var now, out _, out _)) return;
            var all = Ballistics.Combatants;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var c = all[i];
                if (c.Alive && !now.Contains(c.Eyes.position)) c.ServerHit(_circle.DamagePerSecond(PhaseSeconds) * BurnEvery, c.Eyes.position);
            }
        }

        // ---------- Partage ----------

        void Publish()
        {
            var s = _state.Value;
            var next = new MatchStateNet
            {
                Mode = _game.Mode, Opposition = _game.Opposition, Phase = _game.Phase, Winner = _game.Winner, Wave = (byte)_game.Wave,
                ZoneSide = _game.ZoneSide, Round = (ushort)_game.Round, WaveLeft = (ushort)_game.WaveLeft, Lonely = _game.Lonely, Prepare = _game.Prepare, Zone = _game.Zone,
                Since = s.Phase == _game.Phase && s.Round == _game.Round ? s.Since : Now - _game.PhaseSeconds,
                NextWaveAt = _game.Break <= 0f ? 0 : s.NextWaveAt > 0 ? s.NextWaveAt : Now + _game.Break,
                CircleSeed = _game.Mode != MatchMode.BattleRoyale ? 0 : s.Round == _game.Round ? s.CircleSeed : Random.Range(1, int.MaxValue),
            };
            if (!next.Equals(s)) _state.Value = next;

            int n = 0;
            foreach (var f in _game.Fighters)
            {
                if (!f.Here) continue;
                var net = FighterNet.Of(f, _game.Points(f.Side));
                if (n >= _fighters.Count) _fighters.Add(net);
                else if (!_fighters[n].Equals(net)) _fighters[n] = net;
                n++;
            }
            while (_fighters.Count > n) _fighters.RemoveAt(_fighters.Count - 1);

            n = 0;
            foreach (var f in _game.Flags)
            {
                // Porté : chacun le pose sur le porteur, inutile d'envoyer son trajet.
                var net = new FlagNet { Side = f.Side, Carrier = f.Carrier?.Id ?? 0, Home = f.Home, At = f.Carrier == null ? f.At : f.Home };
                if (n >= _flags.Count) _flags.Add(net);
                else if (!_flags[n].Equals(net)) _flags[n] = net;
                n++;
            }
            while (_flags.Count > n) _flags.RemoveAt(_flags.Count - 1);
        }

        /// <summary>Annonce chez ce joueur seulement.</summary>
        public void Tell(string text)
        {
            News = text;
            NewsUntil = Time.time + 2f;
        }

        [Rpc(SendTo.Everyone)]
        void SayRpc(FixedString64Bytes text)
        {
            News = text.ToString();
            NewsUntil = Time.time + 3.5f;
        }
    }
}
