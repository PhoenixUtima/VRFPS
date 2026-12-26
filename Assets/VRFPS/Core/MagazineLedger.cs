using System.Collections.Generic;
using System.Linq;

namespace VRFPS.Core
{
    /// <summary>
    /// Toutes les règles des munitions d'un joueur. Le ledger de l'hôte fait foi ; chaque machine tient un miroir
    /// (sans allocateur : il ne crée jamais de chargeur) reconstruit depuis l'état publié.
    /// L'état d'une arme est indexé par son numéro (jamais par joueur et modèle) : il la suivra quand elle changera
    /// de porteur.
    /// </summary>
    public sealed class MagazineLedger
    {
        readonly ItemIdAllocator _ids;
        readonly List<MagazineState> _mags = new List<MagazineState>();
        readonly List<ChamberState> _chambers = new List<ChamberState>();
        /// <summary>Ordre des lâchers (hôte seulement, non publié) : le plus ancien disparaît le premier.</summary>
        readonly Dictionary<ItemId, long> _droppedAt = new Dictionary<ItemId, long>();
        long _dropCount;

        public AmmoSettings Settings { get; }
        public ReadList<MagazineState> Magazines => _mags;
        public ReadList<ChamberState> Chambers => _chambers;
        /// <summary>Cartouches de fusil à pompe sur la cartouchière.</summary>
        public int ChestShells { get; private set; }
        /// <summary>Mains qui tiennent une cartouche de fusil à pompe : bit 1 = gauche, bit 2 = droite.</summary>
        public int ShellHands { get; private set; }
        /// <summary>Cartouches tenues à l'unité (E11) : 4 bits par main (gauche bas, droite haut), type + 1, 0 = rien.</summary>
        public int RoundHands { get; private set; }
        /// <summary>Cartouches de fusil à pompe rangées dans le sac (R4), comptées à part de la cartouchière.</summary>
        public int BagShells { get; private set; }
        /// <summary>Cartouches tombées au sol, par type (hôte seulement, non publié) : de quoi en ramasser.</summary>
        readonly int[] _loose = new int[4];

        public MagazineLedger(AmmoSettings settings, ItemIdAllocator ids)
        {
            Settings = settings ?? new AmmoSettings();
            _ids = ids;
        }

        public ChamberState Chamber(ItemId weapon)
        {
            foreach (var c in _chambers) if (c.Weapon == weapon) return c;
            return null;
        }

        MagazineState Mag(ItemId id)
        {
            if (id.IsNone) return null;
            foreach (var m in _mags) if (m.Id == id) return m;
            return null;
        }

        MagazineState NewMag(AmmoType type, int rounds)
        {
            var m = new MagazineState(_ids.Next(), type, rounds);
            _mags.Add(m);
            return m;
        }

        /// <summary>Arme connue, ou neuve : chargeur plein inséré et armé (tube plein et armé pour le fusil à pompe).</summary>
        public ChamberState EnsureWeapon(ItemId weapon, WeaponId model)
        {
            var c = Chamber(weapon);
            if (c != null) return c;
            c = new ChamberState(weapon, model);
            _chambers.Add(c);
            LoadNew(c);
            return c;
        }

        /// <summary>
        /// Retire une arme du registre avec sa chambre et son chargeur inséré (null, null si inconnue) : elle passe
        /// au registre d'un autre joueur.
        /// </summary>
        public (ChamberState chamber, MagazineState inserted) DetachWeapon(ItemId weapon)
        {
            var c = Chamber(weapon);
            if (c == null) return (null, null);
            _chambers.Remove(c);
            var m = Mag(c.Inserted);
            if (m != null) _mags.Remove(m);
            return (c, m);
        }

        /// <summary>Reçoit une arme d'un autre registre ; remplace tout état déjà présent pour cette arme.</summary>
        public void AttachWeapon(ChamberState chamber, MagazineState inserted)
        {
            if (chamber == null) return;
            ForgetWeapon(chamber.Weapon);
            _chambers.Add(chamber);
            if (inserted == null) return;
            inserted.Where = MagLocation.InWeapon;
            inserted.Weapon = chamber.Weapon;
            chamber.Inserted = inserted.Id;
            _mags.Add(inserted);
        }

        /// <summary>Oublie une arme : sa chambre et son chargeur inséré (le reste ne bouge pas).</summary>
        public void ForgetWeapon(ItemId weapon) => DetachWeapon(weapon);

        /// <summary>Arme comme neuve : chargeur plein (ou tube plein) inséré, puis armé.</summary>
        void LoadNew(ChamberState c)
        {
            var spec = WeaponCatalog.Get(c.Model);
            if (spec.Feed == FeedKind.TubeShells)
                c.TubeRounds = TubeCapacity(c.Model);
            else if (_ids != null)
            {
                var m = NewMag(spec.Ammo, spec.MagazineSize - 1);
                m.Where = MagLocation.InWeapon;
                m.Weapon = c.Weapon;
                c.Inserted = m.Id;
            }
            c.Chambered = true;
            c.BoltLocked = false;
            c.Spent = false;
        }

        /// <summary>Vide les poches et la cartouchière, puis applique la dotation de départ (rangs 0..n-1 par type).</summary>
        public void FillChest()
        {
            _mags.RemoveAll(m => m.Where == MagLocation.Chest);
            ChestShells = Settings.StartShells;
            if (_ids == null) return;
            foreach (AmmoType type in System.Enum.GetValues(typeof(AmmoType)))
            {
                int n = Settings.StartMags(type);
                // Arme qu'on n'a pas au départ : ses chargeurs seulement si on la porte (créatif : de tout).
                if (type > AmmoType.Sniper308 && Settings.Mode != GameMode.Creative && !_chambers.Exists(c => WeaponCatalog.Accepts(c.Model, type))) n = 0;
                int capacity = n > 0 ? WeaponCatalog.MagazineCapacity(type) : 0;
                for (int i = 0; i < n; i++)
                {
                    var m = NewMag(type, capacity);
                    m.Where = MagLocation.Chest;
                    m.Slot = i;
                }
            }
        }

        /// <summary>Balles dans le chargeur inséré ou le tube, hors chambre (0 si l'arme est inconnue).</summary>
        public int LoadedRounds(ItemId weapon)
        {
            var c = Chamber(weapon);
            if (c == null) return 0;
            if (WeaponCatalog.Get(c.Model).Feed == FeedKind.TubeShells) return c.TubeRounds;
            return Mag(c.Inserted)?.Rounds ?? 0;
        }

        /// <summary>Balles en poche de ce type (cartouches de la cartouchière pour Shell12).</summary>
        public int ChestRounds(AmmoType type)
        {
            if (type == AmmoType.Shell12) return ChestShells;
            int n = 0;
            foreach (var m in _mags) if (m.Where == MagLocation.Chest && m.Type == type) n += m.Rounds;
            return n;
        }

        /// <summary>Sorte du chargeur engagé dans cette arme ; null sans chargeur, celui d'origine pour une arme inconnue.</summary>
        public AmmoType? InsertedType(ItemId weapon, WeaponId model)
        {
            var c = Chamber(weapon);
            if (c == null) return WeaponCatalog.Get(model).Ammo;
            return Mag(c.Inserted)?.Type ?? (c.Inserted.IsNone ? (AmmoType?)null : WeaponCatalog.Get(model).Ammo);
        }

        bool IsTube(ChamberState c) => WeaponCatalog.Get(c.Model).Feed == FeedKind.TubeShells;

        /// <summary>Reprend une balle du chargeur inséré ou du tube dans la chambre vide ; sinon la culasse se bloque.</summary>
        void Feed(ChamberState c)
        {
            if (IsTube(c))
            {
                if (c.TubeRounds > 0) { c.TubeRounds--; c.Chambered = true; }
            }
            else
            {
                var m = Mag(c.Inserted);
                if (m != null && m.Rounds > 0) { m.Rounds--; c.Chambered = true; }
            }
            c.BoltLocked = !c.Chambered && !ActionRules.CyclesByHand(c.Model); // pompe, verrou : jamais bloqués
        }

        /// <summary>
        /// Un tir : refusé si l'arme est inconnue, sa chambre vide ou sa culasse ouverte (balle posée à la main, culasse
        /// encore bloquée en arrière). Sinon la chambre se vide, puis une balle est
        /// reprise du chargeur ou du tube ; à vide, la culasse reste bloquée. Arme à manœuvrer après chaque tir
        /// (<see cref="ActionRules.CyclesByHand"/>) : la douille reste dans la chambre, rien n'est repris.
        /// </summary>
        public bool ConsumeShot(ItemId weapon)
        {
            var c = Chamber(weapon);
            if (c == null || !c.Chambered || c.BoltLocked) return false;
            c.Chambered = false;
            if (ActionRules.CyclesByHand(c.Model))
            {
                c.Spent = true;
                c.BoltLocked = false;
                return true;
            }
            Feed(c);
            return true;
        }

        /// <summary>
        /// Culasse (ou pompe) tirée au-delà du seuil puis revenue : éjecte la balle chambrée (perdue) ou la douille, puis
        /// reprend une balle du chargeur ou du tube ; à vide, la culasse reste bloquée ouverte, sans chargeur elle se
        /// referme. Le fusil à pompe ne reste jamais bloqué. Arme inconnue : rien.
        /// </summary>
        public RackResult Rack(ItemId weapon)
        {
            var c = Chamber(weapon);
            if (c == null) return default;
            if (c.BoltLocked && c.Chambered)
            {
                // Culasse déjà en arrière, balle posée à la main : elle se ferme dessus, rien n'est extrait.
                c.BoltLocked = false;
                return new RackResult(false, false, true);
            }
            bool live = c.Chambered, spent = c.Spent;
            c.Chambered = false;
            c.Spent = false;
            if (live) EjectLoose(c);
            Feed(c);
            if (IsTube(c) || c.Inserted.IsNone) c.BoltLocked = false;
            return new RackResult(live, spent, c.Chambered);
        }

        /// <summary>
        /// Arrêtoir (B, culasse tirée) : la balle chambrée (ou la douille) part, la culasse reste bloquée ouverte, rien
        /// ne remonte. Refusé (rien) pour les armes sans arrêtoir (<see cref="ActionRules.HasBoltCatch"/>) ou inconnues.
        /// </summary>
        public RackResult LockOpen(ItemId weapon)
        {
            var c = Chamber(weapon);
            if (c == null || !ActionRules.HasBoltCatch(c.Model)) return default;
            if (c.BoltLocked) return new RackResult(false, false, c.Chambered); // déjà bloquée : la balle posée reste
            bool live = c.Chambered, spent = c.Spent;
            c.Chambered = false;
            c.Spent = false;
            if (live) EjectLoose(c);
            c.BoltLocked = true;
            return new RackResult(live, spent, false);
        }

        /// <summary>Balle chambrée éjectée par une manœuvre : cartouche au sol, ramassable (E11, pompe comprise).</summary>
        void EjectLoose(ChamberState c)
        {
            _loose[(int)WeaponCatalog.RoundOf(WeaponCatalog.Get(c.Model).Ammo)]++;
        }

        /// <summary>
        /// Arrêtoir (B, culasse bloquée) : la culasse avance et reprend une balle ; chargeur vide ou absent, elle avance
        /// à vide. Culasse pas bloquée, arme inconnue ou sans arrêtoir : rien.
        /// </summary>
        public RackResult ReleaseLock(ItemId weapon)
        {
            var c = Chamber(weapon);
            if (c == null || !c.BoltLocked || !ActionRules.HasBoltCatch(c.Model)) return default;
            if (!c.Chambered) Feed(c);
            c.BoltLocked = false;
            return new RackResult(false, false, c.Chambered);
        }

        /// <summary>Tests et diagnostic : fixe les balles du chargeur inséré (ou du tube) et la chambre.</summary>
        public void ForceState(ItemId weapon, int loadedRounds, bool chambered)
        {
            var c = Chamber(weapon);
            if (c == null) return;
            if (IsTube(c)) c.TubeRounds = loadedRounds;
            else if (Mag(c.Inserted) is MagazineState m) m.Rounds = loadedRounds;
            c.Chambered = chambered;
            c.BoltLocked = !chambered && loadedRounds == 0 && !ActionRules.CyclesByHand(c.Model);
        }

        /// <summary>Cartouches que contient le tube plein : MagazineSize − 1 (la dernière est chambrée), soit 7 + 1.</summary>
        public static int TubeCapacity(WeaponId model) => WeaponCatalog.Get(model).MagazineSize - 1;

        // ---------- E4 : retirer et insérer à la main ----------

        /// <summary>
        /// La main sort le chargeur engagé dans cette arme. Refusé si l'arme est inconnue ou à tube, sans chargeur
        /// engagé, si la main tient déjà un chargeur, ou s'il reste des balles et que l'arme n'est pas en SÉCU
        /// (<paramref name="safe"/>). La chambre ne change pas (rechargement tactique).
        /// </summary>
        public bool TakeFromWeapon(ItemId weapon, HandSide hand, bool safe)
        {
            var c = Chamber(weapon);
            if (c == null || IsTube(c) || InHand(hand) != null || RoundInHand(hand).HasValue) return false;
            var m = Mag(c.Inserted);
            if (m == null || (m.Rounds > 0 && !safe)) return false;
            PutInHand(m, hand);
            c.Inserted = ItemId.None;
            return true;
        }

        /// <summary>
        /// Le chargeur de cette main s'engage dans l'arme. Refusé sans chargeur en main, pour une arme inconnue ou à
        /// tube, si un chargeur est déjà engagé, ou si le type de munition diffère. Provisoire sauf pour le pistolet
        /// (<see cref="ActionRules.ByHand"/>, culasse à armer) : une chambre vide reprend une balle toute seule.
        /// </summary>
        public bool Insert(ItemId weapon, HandSide hand)
        {
            var m = InHand(hand);
            var c = Chamber(weapon);
            if (m == null || c == null || IsTube(c) || !c.Inserted.IsNone) return false;
            if (!WeaponCatalog.Accepts(c.Model, m.Type)) return false;
            m.Where = MagLocation.InWeapon;
            m.Weapon = weapon;
            m.Slot = 0;
            c.Inserted = m.Id;
            if (!c.Chambered && !ActionRules.ByHand(c.Model)) Feed(c); // pistolet, verrou : à la main (ActionGrip)
            return true;
        }

        /// <summary>Bac bouche-trou : chaque arme redevient neuve (chargeur plein armé), puis dotation de départ.</summary>
        public void RefillAll()
        {
            foreach (var c in _chambers)
            {
                var inserted = Mag(c.Inserted);
                if (inserted != null) _mags.Remove(inserted);
                c.Inserted = ItemId.None;
                LoadNew(c);
            }
            FillChest();
            System.Array.Clear(_loose, 0, _loose.Length);
        }

        /// <summary>Début de manche : les armes connues comme neuves, et rien d'autre (ni poche, ni sac, ni main, ni sol).</summary>
        public void StartKit()
        {
            _mags.Clear();
            foreach (var c in _chambers)
            {
                c.Inserted = ItemId.None;
                LoadNew(c);
            }
            ChestShells = ShellHands = RoundHands = BagShells = 0;
            _droppedAt.Clear();
            System.Array.Clear(_loose, 0, _loose.Length);
        }

        /// <summary>Un chargeur plein trouvé va dans sa poche ; poche pleine : dans le sac s'il y a la place, sinon refusé. Créatif : rien à ranger.</summary>
        /// <param name="rounds">Balles dedans ; moins de 0 : plein.</param>
        public bool GiveMag(AmmoType type, bool bagRoom = false, int rounds = -1)
        {
            if (Settings.Mode == GameMode.Creative) return true;
            int n = PouchCount(type);
            bool full = n >= ChestLayout.PouchCapacity;
            if (_ids == null || (full && !bagRoom)) return false;
            int whole = WeaponCatalog.MagazineCapacity(type);
            var m = NewMag(type, rounds < 0 ? whole : System.Math.Min(rounds, whole));
            m.Where = full ? MagLocation.Bag : MagLocation.Chest;
            m.Slot = full ? 0 : n;
            return true;
        }

        /// <summary>Cartouches trouvées : complètent la cartouchière, le reste va dans les places libres du sac ; refusées si rien n'entre.</summary>
        public bool GiveShells(int count, int bagRoom = 0)
        {
            if (Settings.Mode == GameMode.Creative) return true;
            int chest = System.Math.Min(count, BandolierLayout.Capacity - ChestShells), bag = System.Math.Min(count - System.Math.Max(0, chest), bagRoom);
            chest = System.Math.Max(0, chest);
            if (chest + bag <= 0) return false;
            ChestShells += chest;
            BagShells += System.Math.Max(0, bag);
            return true;
        }

        /// <summary>Remplace tout l'état (miroir reconstruit depuis l'état publié par l'hôte).</summary>
        public void Restore(IEnumerable<MagazineState> magazines, IEnumerable<ChamberState> chambers, int chestShells,
            int shellHands = 0, int roundHands = 0, int bagShells = 0)
        {
            BagShells = bagShells;
            RoundHands = roundHands & 0xFF;
            _mags.Clear();
            _mags.AddRange(magazines);
            _chambers.Clear();
            _chambers.AddRange(chambers);
            ChestShells = chestShells;
            ShellHands = shellHands & 3;
        }

        // ---------- E8 : cartouches de fusil à pompe tenues en main ----------

        static int Bit(HandSide hand) => hand == HandSide.Left ? 1 : 2;

        /// <summary>Cette main tient une cartouche de fusil à pompe.</summary>
        public bool ShellInHand(HandSide hand) => (ShellHands & Bit(hand)) != 0;

        /// <summary>
        /// La main prend une cartouche sur la cartouchière (créatif : sans en retirer). Refusé si elle tient déjà une
        /// cartouche ou un chargeur, ou si la cartouchière est vide.
        /// </summary>
        public bool TakeShell(HandSide hand)
        {
            if (ShellInHand(hand) || InHand(hand) != null || RoundInHand(hand).HasValue) return false;
            bool creative = Settings.Mode == GameMode.Creative;
            if (!creative && ChestShells <= 0) return false;
            if (!creative) ChestShells--;
            ShellHands |= Bit(hand);
            return true;
        }

        /// <summary>
        /// La cartouche de cette main entre dans le tube de l'arme. Refusé si l'arme est inconnue ou sans tube, si le
        /// tube est plein ou si la main n'a pas de cartouche. La pompe peut être ouverte ou fermée.
        /// </summary>
        public bool LoadShell(ItemId weapon, HandSide hand)
        {
            var c = Chamber(weapon);
            if (c == null || !IsTube(c) || !ShellInHand(hand) || c.TubeRounds >= TubeCapacity(c.Model)) return false;
            c.TubeRounds++;
            ShellHands &= ~Bit(hand);
            return true;
        }

        /// <summary>La cartouche de cette main retourne sur la cartouchière (créatif : elle disparaît).</summary>
        public bool ReturnShell(HandSide hand)
        {
            if (!ShellInHand(hand)) return false;
            ShellHands &= ~Bit(hand);
            if (Settings.Mode != GameMode.Creative) ChestShells++;
            return true;
        }

        /// <summary>La cartouche de cette main tombe au sol : ramassable, comme une cartouche éjectée.</summary>
        public bool DropShell(HandSide hand)
        {
            if (!ShellInHand(hand)) return false;
            ShellHands &= ~Bit(hand);
            _loose[(int)AmmoType.Shell12]++;
            return true;
        }

        // ---------- E11 : cartouches à l'unité ----------

        static int Shift(HandSide hand) => hand == HandSide.Left ? 0 : 4;

        /// <summary>Type de la cartouche tenue par cette main, ou null.</summary>
        public AmmoType? RoundInHand(HandSide hand)
        {
            int v = (RoundHands >> Shift(hand)) & 0xF;
            return v == 0 ? (AmmoType?)null : (AmmoType)(v - 1);
        }

        void SetRound(HandSide hand, AmmoType? type)
        {
            RoundHands &= ~(0xF << Shift(hand));
            if (type.HasValue) RoundHands |= ((int)type.Value + 1) << Shift(hand);
        }

        /// <summary>Cartouches de ce type tombées au sol (hôte).</summary>
        public int LooseRounds(AmmoType type) => _loose[(int)type];

        /// <summary>Chargeur tenu par cette main + B : la cartouche du dessus sort et tombe. Refusé sans chargeur ou vide.</summary>
        public bool StripRound(HandSide hand, out AmmoType type)
        {
            var m = InHand(hand);
            type = m != null ? WeaponCatalog.RoundOf(m.Type) : default;
            if (m == null || m.Rounds <= 0) return false;
            m.Rounds--;
            _loose[(int)type]++;
            return true;
        }

        /// <summary>
        /// La main ramasse une cartouche tombée de ce type. Refusé si elle tient déjà quelque chose ou s'il n'y en a pas.
        /// Une cartouche de chasse est ensuite tenue comme celle de la cartouchière (<see cref="ShellInHand"/>).
        /// </summary>
        public bool PickRound(HandSide hand, AmmoType type)
        {
            if (InHand(hand) != null || ShellInHand(hand) || RoundInHand(hand).HasValue || _loose[(int)type] <= 0) return false;
            _loose[(int)type]--;
            if (type == AmmoType.Shell12) ShellHands |= Bit(hand);
            else SetRound(hand, type);
            return true;
        }

        /// <summary>
        /// La cartouche de cette main entre dans la chambre d'une arme à chargeur, sans chargeur engagé, chambre vide, même
        /// munition, culasse ouverte : bloquée en arrière (arrêtoir), ou verrou tenu ouvert (fusil de précision, vérifié
        /// chez le joueur). La culasse reste ouverte (<see cref="ChamberState.BoltLocked"/>) : il faut la relâcher
        /// (<see cref="ReleaseLock"/>, <see cref="Rack"/>) avant de tirer. Sinon refusé (elle reste en main).
        /// </summary>
        public bool ChamberRound(ItemId weapon, HandSide hand)
        {
            var c = Chamber(weapon);
            var t = RoundInHand(hand);
            if (c == null || !t.HasValue || IsTube(c) || !c.Inserted.IsNone || c.Chambered) return false;
            if (WeaponCatalog.RoundOf(WeaponCatalog.Get(c.Model).Ammo) != t.Value) return false;
            if (ActionRules.HasBoltCatch(c.Model) && !c.BoltLocked) return false;
            c.Chambered = true;
            c.Spent = false;
            c.BoltLocked = true;
            SetRound(hand, null);
            return true;
        }

        /// <summary>La cartouche de cette main retourne dans le chargeur que tient l'autre main (même munition, pas plein).</summary>
        public bool ReturnRound(HandSide hand, HandSide magHand)
        {
            var t = RoundInHand(hand);
            var m = InHand(magHand);
            if (!t.HasValue || m == null || WeaponCatalog.RoundOf(m.Type) != t.Value || m.Rounds >= m.Capacity) return false;
            m.Rounds++;
            SetRound(hand, null);
            return true;
        }

        /// <summary>La cartouche de cette main retombe au sol (toujours ramassable).</summary>
        public bool DropRound(HandSide hand, out AmmoType type)
        {
            var t = RoundInHand(hand);
            type = t ?? default;
            if (!t.HasValue) return false;
            SetRound(hand, null);
            _loose[(int)type]++;
            return true;
        }

        /// <summary>Vue d'affichage d'une arme : balles chargées, chambre, balles en poche du même type.</summary>
        public AmmoState View(ItemId weapon)
        {
            var c = Chamber(weapon);
            if (c == null) return default;
            int reserve = 0;
            foreach (var type in WeaponCatalog.MagazinesFor(c.Model)) reserve += ChestRounds(type);
            return new AmmoState(LoadedRounds(weapon), c.Chambered, reserve);
        }

        // ---------- E3 : plastron, main, sol ----------

        /// <summary>Chargeur de ce numéro, où qu'il soit, ou null.</summary>
        public MagazineState Magazine(ItemId id) => Mag(id);

        /// <summary>Chargeur tenu par cette main, ou null.</summary>
        public MagazineState InHand(HandSide hand)
        {
            foreach (var m in _mags) if (m.Where == MagLocation.Hand && m.Slot == (int)hand) return m;
            return null;
        }

        /// <summary>Chargeurs de la poche de ce type, par rang.</summary>
        public IReadOnlyList<MagazineState> PouchMags(AmmoType type) =>
            _mags.Where(m => m.Where == MagLocation.Chest && m.Type == type).OrderBy(m => m.Slot).ToList();

        /// <summary>Nombre de chargeurs dans la poche de ce type.</summary>
        public int PouchCount(AmmoType type)
        {
            int n = 0;
            foreach (var m in _mags) if (m.Where == MagLocation.Chest && m.Type == type) n++;
            return n;
        }

        /// <summary>
        /// Chargeur que la main prendrait dans la poche de ce type : le plus plein, à égalité le plus petit rang, sans
        /// compter ces deux-là (déjà pris, en attente de l'hôte) ; null si la poche est vide.
        /// </summary>
        public MagazineState Fullest(AmmoType type, ItemId except, ItemId exceptToo)
        {
            MagazineState best = null;
            foreach (var m in _mags)
            {
                if (m.Where != MagLocation.Chest || m.Type != type || m.Id == except || m.Id == exceptToo) continue;
                if (best == null || m.Rounds > best.Rounds || (m.Rounds == best.Rounds && m.Slot < best.Slot)) best = m;
            }
            return best;
        }

        /// <summary>
        /// Chargeur à garnir dans cette poche : le plus avancé de ceux qui ne sont pas pleins (on finit celui qu'on a commencé), à égalité le
        /// plus petit rang ; null s'ils sont tous pleins.
        /// </summary>
        public MagazineState ToFill(AmmoType type, ItemId except = default, ItemId exceptToo = default)
        {
            MagazineState best = null;
            foreach (var m in _mags)
            {
                if (m.Where != MagLocation.Chest || m.Type != type || m.Rounds >= m.Capacity || (!m.Id.IsNone && (m.Id == except || m.Id == exceptToo))) continue;
                if (best == null || m.Rounds > best.Rounds || (m.Rounds == best.Rounds && m.Slot < best.Slot)) best = m;
            }
            return best;
        }

        /// <summary>Une cartouche sortie d'une boîte, dans cette main. Refusé si elle tient déjà quelque chose.</summary>
        public bool BoxRound(HandSide hand, AmmoType type)
        {
            if (InHand(hand) != null || ShellInHand(hand) || RoundInHand(hand).HasValue) return false;
            if (type == AmmoType.Shell12) ShellHands |= Bit(hand);
            else SetRound(hand, type);
            return true;
        }

        void CompactPouch(AmmoType type)
        {
            var pouch = PouchMags(type);
            for (int i = 0; i < pouch.Count; i++) pouch[i].Slot = i;
        }

        static void PutInHand(MagazineState m, HandSide hand)
        {
            m.Where = MagLocation.Hand;
            m.Weapon = ItemId.None;
            m.Slot = (int)hand;
        }

        /// <summary>
        /// La main prend un chargeur dans la poche de ce type. Réel : le plus plein (à égalité le plus petit rang),
        /// rangs restants renumérotés. Créatif : un chargeur plein neuf, la poche ne bouge pas (refusé au miroir).
        /// Refusé si la main tient déjà un chargeur ou si la poche est vide.
        /// </summary>
        /// <param name="wanted">Ce chargeur-là s'il est encore dans la poche (pour le garnir).</param>
        public bool TakeFromChest(AmmoType type, HandSide hand, ItemId wanted = default)
        {
            if (InHand(hand) != null || ShellInHand(hand) || RoundInHand(hand).HasValue) return false;
            var pouch = PouchMags(type);
            if (pouch.Count == 0) return false;
            if (Settings.Mode == GameMode.Creative)
            {
                if (_ids == null) return false;
                PutInHand(NewMag(type, WeaponCatalog.MagazineCapacity(type)), hand);
                return true;
            }
            var best = pouch[0];
            foreach (var m in pouch) if (m.Rounds > best.Rounds) best = m;
            if (!wanted.IsNone) foreach (var m in pouch) if (m.Id == wanted) best = m;
            PutInHand(best, hand);
            CompactPouch(type);
            return true;
        }

        /// <summary>Le râtelier peut donner un chargeur de cette sorte à cette main : elle est vide, et le joueur n'en porte pas déjà trop.</summary>
        public bool CanTakeFromRack(AmmoType type, HandSide hand)
        {
            if (type == AmmoType.Shell12 || InHand(hand) != null || ShellInHand(hand) || RoundInHand(hand).HasValue) return false;
            if (Settings.Mode == GameMode.Creative) return true;
            int carried = 0;
            foreach (var m in _mags) if (m.Type == type && (m.Where == MagLocation.Chest || m.Where == MagLocation.Hand || m.Where == MagLocation.Bag)) carried++;
            return carried < RackRules.MagLimit;
        }

        /// <summary>La main prend un chargeur plein au râtelier.</summary>
        public bool TakeFromRack(AmmoType type, HandSide hand)
        {
            if (_ids == null || !CanTakeFromRack(type, hand)) return false;
            PutInHand(NewMag(type, WeaponCatalog.MagazineCapacity(type)), hand);
            return true;
        }

        /// <summary>Le chargeur de cette main retourne au râtelier : il disparaît, avec ses balles.</summary>
        public bool ReturnToRack(HandSide hand)
        {
            var m = InHand(hand);
            return m != null && _mags.Remove(m);
        }

        /// <summary>
        /// Range le chargeur de cette main dans la poche de son type, au dernier rang, avec ses balles. Refusé sans
        /// chargeur ou poche pleine (<see cref="ChestLayout.PouchCapacity"/>). Créatif : le chargeur disparaît.
        /// </summary>
        public bool StoreInChest(HandSide hand)
        {
            var m = InHand(hand);
            if (m == null) return false;
            if (Settings.Mode == GameMode.Creative) { _mags.Remove(m); return true; }
            int n = PouchCount(m.Type);
            if (n >= ChestLayout.PouchCapacity) return false;
            m.Where = MagLocation.Chest;
            m.Slot = n;
            return true;
        }

        /// <summary>Le chargeur de cette main tombe au sol (renvoyé), ou null sans chargeur.</summary>
        public MagazineState Drop(HandSide hand)
        {
            var m = InHand(hand);
            if (m == null) return null;
            m.Where = MagLocation.Dropped;
            m.Slot = 0;
            _droppedAt[m.Id] = ++_dropCount;
            return m;
        }

        /// <summary>La main ramasse ce chargeur au sol. Refusé si elle en tient déjà un ou s'il n'est pas au sol.</summary>
        public bool PickUp(ItemId mag, HandSide hand)
        {
            var m = Mag(mag);
            if (m == null || m.Where != MagLocation.Dropped || InHand(hand) != null || ShellInHand(hand)
                || RoundInHand(hand).HasValue) return false;
            _droppedAt.Remove(m.Id);
            PutInHand(m, hand);
            return true;
        }

        /// <summary>Retire un chargeur (disparition au sol), avec ses balles.</summary>
        public bool Remove(ItemId mag)
        {
            var m = Mag(mag);
            if (m == null) return false;
            if (m.Where == MagLocation.InWeapon)
                foreach (var c in _chambers) if (c.Inserted == m.Id) c.Inserted = ItemId.None;
            _droppedAt.Remove(m.Id);
            return _mags.Remove(m);
        }

        // ---------- R4 : sac d'inventaire ----------

        /// <summary>Chargeurs rangés dans le sac.</summary>
        public IReadOnlyList<MagazineState> BagMags() => _mags.Where(m => m.Where == MagLocation.Bag).ToList();

        /// <summary>
        /// Le chargeur de cette main va dans le sac, avec ses balles (créatif compris : le sac le garde). Refusé sans
        /// chargeur. La place dans le quadrillage est l'affaire du propriétaire.
        /// </summary>
        public bool StoreInBag(HandSide hand)
        {
            var m = InHand(hand);
            if (m == null) return false;
            m.Where = MagLocation.Bag;
            m.Slot = 0;
            return true;
        }

        /// <summary>La main reprend ce chargeur du sac. Refusé si elle tient déjà quelque chose ou s'il n'y est pas.</summary>
        public bool TakeFromBag(ItemId mag, HandSide hand)
        {
            var m = Mag(mag);
            if (m == null || m.Where != MagLocation.Bag || InHand(hand) != null || ShellInHand(hand)
                || RoundInHand(hand).HasValue) return false;
            PutInHand(m, hand);
            return true;
        }

        /// <summary>La cartouche de chasse de cette main va dans le sac.</summary>
        public bool StoreShellInBag(HandSide hand)
        {
            if (!ShellInHand(hand)) return false;
            ShellHands &= ~Bit(hand);
            BagShells++;
            return true;
        }

        /// <summary>La main reprend une cartouche de chasse du sac. Refusé si elle tient déjà quelque chose ou sac vide.</summary>
        public bool TakeShellFromBag(HandSide hand)
        {
            if (BagShells <= 0 || ShellInHand(hand) || InHand(hand) != null || RoundInHand(hand).HasValue) return false;
            BagShells--;
            ShellHands |= Bit(hand);
            return true;
        }

        /// <summary>Passage créatif → réel : ces chargeurs (s'ils sont dans le sac) et ce nombre de cartouches disparaissent.</summary>
        public void DiscardFromBag(IEnumerable<ItemId> mags, int shells)
        {
            foreach (var id in mags)
            {
                var m = Mag(id);
                if (m != null && m.Where == MagLocation.Bag) _mags.Remove(m);
            }
            BagShells = System.Math.Max(0, BagShells - System.Math.Max(0, shells));
        }

        /// <summary>Chargeurs au sol, du plus anciennement lâché au plus récent.</summary>
        public IReadOnlyList<MagazineState> DroppedOldestFirst() =>
            _mags.Where(m => m.Where == MagLocation.Dropped)
                .OrderBy(m => _droppedAt.TryGetValue(m.Id, out var t) ? t : 0L).ToList();
    }
}
