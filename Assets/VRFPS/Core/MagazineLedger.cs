using System.Collections.Generic;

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

        public AmmoSettings Settings { get; }
        public IReadOnlyList<MagazineState> Magazines => _mags;
        public IReadOnlyList<ChamberState> Chambers => _chambers;
        /// <summary>Cartouches de fusil à pompe sur la cartouchière.</summary>
        public int ChestShells { get; private set; }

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
            c.BoltLocked = !c.Chambered;
        }

        /// <summary>
        /// Un tir : refusé si l'arme est inconnue ou sa chambre vide. Sinon la chambre se vide, puis une balle est
        /// reprise du chargeur ou du tube ; à vide, la culasse reste bloquée.
        /// </summary>
        public bool ConsumeShot(ItemId weapon)
        {
            var c = Chamber(weapon);
            if (c == null || !c.Chambered) return false;
            c.Chambered = false;
            Feed(c);
            return true;
        }

        /// <summary>Tests et diagnostic : fixe les balles du chargeur inséré (ou du tube) et la chambre.</summary>
        public void ForceState(ItemId weapon, int loadedRounds, bool chambered)
        {
            var c = Chamber(weapon);
            if (c == null) return;
            if (IsTube(c)) c.TubeRounds = loadedRounds;
            else if (Mag(c.Inserted) is MagazineState m) m.Rounds = loadedRounds;
            c.Chambered = chambered;
            c.BoltLocked = !chambered && loadedRounds == 0;
        }

        /// <summary>Chargeur du plastron que B insérerait (réel) : le plus plein du type, s'il l'est plus que l'inséré.</summary>
        MagazineState SwapCandidate(ChamberState c, MagazineState inserted)
        {
            var type = WeaponCatalog.Get(c.Model).Ammo;
            MagazineState best = null;
            foreach (var m in _mags)
                if (m.Where == MagLocation.Chest && m.Type == type
                    && (best == null || m.Rounds > best.Rounds || (m.Rounds == best.Rounds && m.Slot < best.Slot)))
                    best = m;
            int current = inserted?.Rounds ?? 0;
            return best != null && best.Rounds > current ? best : null;
        }

        /// <summary>Cartouches que contient le tube plein : MagazineSize − 1 (la dernière est chambrée), soit 7 + 1.</summary>
        public static int TubeCapacity(WeaponId model) => WeaponCatalog.Get(model).MagazineSize - 1;

        int ShellsToLoad(ChamberState c)
        {
            int room = TubeCapacity(c.Model) - c.TubeRounds;
            return System.Math.Max(0, Settings.Mode == GameMode.Creative ? room : System.Math.Min(room, ChestShells));
        }

        /// <summary>B possible : voir <see cref="QuickSwap"/>.</summary>
        public bool CanQuickSwap(ItemId weapon)
        {
            var c = Chamber(weapon);
            if (c == null) return false;
            if (IsTube(c)) return ShellsToLoad(c) > 0;
            var inserted = Mag(c.Inserted);
            if (Settings.Mode == GameMode.Creative) return inserted == null || inserted.Rounds < inserted.Capacity;
            return SwapCandidate(c, inserted) != null;
        }

        /// <summary>
        /// Échange provisoire (B), jusqu'à l'étape 4, qui garde exactement le compte des balles. Réel : le chargeur le
        /// plus plein du plastron (plus plein que l'inséré) est inséré, l'inséré prend la poche libérée avec ses
        /// balles. Créatif : un chargeur plein neuf remplace l'inséré, qui disparaît. Tube : cartouches de la
        /// cartouchière. Puis armement automatique si la chambre est vide.
        /// </summary>
        public bool QuickSwap(ItemId weapon)
        {
            if (!CanQuickSwap(weapon)) return false;
            var c = Chamber(weapon);
            if (Settings.Mode == GameMode.Creative && !IsTube(c) && _ids == null) return false; // miroir : seul l'hôte crée des chargeurs
            if (IsTube(c))
            {
                int n = ShellsToLoad(c);
                c.TubeRounds += n;
                if (Settings.Mode != GameMode.Creative) ChestShells -= n;
            }
            else
            {
                var inserted = Mag(c.Inserted);
                if (Settings.Mode == GameMode.Creative)
                {
                    if (inserted != null) _mags.Remove(inserted);
                    var spec = WeaponCatalog.Get(c.Model);
                    var fresh = NewMag(spec.Ammo, spec.MagazineSize);
                    fresh.Where = MagLocation.InWeapon;
                    fresh.Weapon = weapon;
                    c.Inserted = fresh.Id;
                }
                else
                {
                    var taken = SwapCandidate(c, inserted);
                    int pouch = taken.Slot;
                    taken.Where = MagLocation.InWeapon;
                    taken.Weapon = weapon;
                    taken.Slot = 0;
                    c.Inserted = taken.Id;
                    if (inserted != null)
                    {
                        inserted.Where = MagLocation.Chest;
                        inserted.Weapon = ItemId.None;
                        inserted.Slot = pouch;
                    }
                }
            }
            if (!c.Chambered) Feed(c);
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
        }

        /// <summary>Remplace tout l'état (miroir reconstruit depuis l'état publié par l'hôte).</summary>
        public void Restore(IEnumerable<MagazineState> magazines, IEnumerable<ChamberState> chambers, int chestShells)
        {
            _mags.Clear();
            _mags.AddRange(magazines);
            _chambers.Clear();
            _chambers.AddRange(chambers);
            ChestShells = chestShells;
        }

        /// <summary>Vue d'affichage d'une arme : balles chargées, chambre, balles en poche du même type.</summary>
        public AmmoState View(ItemId weapon)
        {
            var c = Chamber(weapon);
            if (c == null) return default;
            return new AmmoState(LoadedRounds(weapon), c.Chambered, ChestRounds(WeaponCatalog.Get(c.Model).Ammo));
        }
    }
}
