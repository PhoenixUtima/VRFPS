using System;

namespace VRFPS.Core
{
    /// <summary>
    /// Réglages du menu ≡. Tous sont ceux de la partie (hôte seul), sauf ceux des pages Joueur et Équipement (main forte,
    /// plastron, étui, cartouchière, apparence), propres à chaque joueur (<see cref="SessionRules.IsPersonal"/>).
    /// Un nouveau réglage s'ajoute toujours à la fin (les réglages gardés sur la machine sont rangés par nom).
    /// </summary>
    public enum SettingId : byte
    {
        Time, Casings, Mode, PistolMags, RifleMags, SniperMags, Shells, DroppedMags, DroppedDelay, CopiesPerModel,
        DetachedOptics, Bots, Map, LeftHanded, ChestHeight, ChestDistance, ChestReach, ThighHeight, ThighSide, ThighReach,
        BeltHeight, BeltSide, BeltReach,
        // Apparence de l'avatar (étape 3b) : toujours ajoutés à la fin (les anciens numéros ne bougent pas).
        OutfitColor, Helmet, BodyShown, Figure,
        // Temps qu'il fait (hôte) : pris en compte à la prochaine ville.
        Weather,
        // Rendu caméra au casque : propre à chaque joueur, changé à tout moment.
        Immersion,
        // Voix de proximité : propre à chaque joueur ; micro éteint au départ.
        Voice,
        // Adresse des bots (hôte) : changée à tout moment.
        BotLevel
    }

    /// <summary>Valeurs de tous les réglages, un octet chacun, toujours bornées.</summary>
    public readonly struct SessionValues : IEquatable<SessionValues>
    {
        public const int Count = (int)SettingId.BotLevel + 1;

        // Pas de tableau : la structure reste une valeur copiable sans allocation (NetworkVariable).
        readonly byte _time, _casings, _mode, _pistol, _rifle, _sniper, _shells, _dropped, _delay, _copies, _optics, _bots, _map, _left,
            _chestHeight, _chestDistance, _chestReach, _thighHeight, _thighSide, _thighReach, _beltHeight, _beltSide, _beltReach,
            _outfit, _helmet, _bodyShown, _figure, _weather, _immersion, _voice, _botLevel;

        SessionValues(byte[] v)
        {
            _time = v[0]; _casings = v[1]; _mode = v[2]; _pistol = v[3]; _rifle = v[4]; _sniper = v[5]; _shells = v[6];
            _dropped = v[7]; _delay = v[8]; _copies = v[9]; _optics = v[10]; _bots = v[11]; _map = v[12]; _left = v[13];
            _chestHeight = v[14]; _chestDistance = v[15]; _chestReach = v[16]; _thighHeight = v[17]; _thighSide = v[18]; _thighReach = v[19];
            _beltHeight = v[20]; _beltSide = v[21]; _beltReach = v[22];
            _outfit = v[23]; _helmet = v[24]; _bodyShown = v[25]; _figure = v[26]; _weather = v[27]; _immersion = v[28]; _voice = v[29]; _botLevel = v[30];
        }

        public static SessionValues Defaults
        {
            get
            {
                var v = new byte[Count];
                for (int i = 0; i < Count; i++) v[i] = (byte)SessionRules.Default((SettingId)i);
                return new SessionValues(v);
            }
        }

        /// <summary>Valeurs données dans l'ordre de <see cref="SettingId"/>, chacune bornée.</summary>
        public static SessionValues FromRaw(Func<SettingId, int> raw)
        {
            var v = new byte[Count];
            for (int i = 0; i < Count; i++) v[i] = (byte)SessionRules.Clamp((SettingId)i, raw((SettingId)i));
            return new SessionValues(v);
        }

        public int Get(SettingId id)
        {
            switch (id)
            {
                case SettingId.Time: return _time;
                case SettingId.Casings: return _casings;
                case SettingId.Mode: return _mode;
                case SettingId.PistolMags: return _pistol;
                case SettingId.RifleMags: return _rifle;
                case SettingId.SniperMags: return _sniper;
                case SettingId.Shells: return _shells;
                case SettingId.DroppedMags: return _dropped;
                case SettingId.DroppedDelay: return _delay;
                case SettingId.CopiesPerModel: return _copies;
                case SettingId.DetachedOptics: return _optics;
                case SettingId.Bots: return _bots;
                case SettingId.Map: return _map;
                case SettingId.LeftHanded: return _left;
                case SettingId.ChestHeight: return _chestHeight;
                case SettingId.ChestDistance: return _chestDistance;
                case SettingId.ChestReach: return _chestReach;
                case SettingId.ThighHeight: return _thighHeight;
                case SettingId.ThighSide: return _thighSide;
                case SettingId.ThighReach: return _thighReach;
                case SettingId.BeltHeight: return _beltHeight;
                case SettingId.BeltSide: return _beltSide;
                case SettingId.BeltReach: return _beltReach;
                case SettingId.OutfitColor: return _outfit;
                case SettingId.Helmet: return _helmet;
                case SettingId.BodyShown: return _bodyShown;
                case SettingId.Figure: return _figure;
                case SettingId.Weather: return _weather;
                case SettingId.Immersion: return _immersion;
                case SettingId.Voice: return _voice;
                case SettingId.BotLevel: return _botLevel;
                default: return 0;
            }
        }

        /// <summary>Copie avec ce réglage changé (valeur bornée).</summary>
        public SessionValues With(SettingId id, int value)
        {
            var self = this;
            return FromRaw(s => s == id ? value : self.Get(s));
        }

        public bool Equals(SessionValues o)
        {
            for (int i = 0; i < Count; i++)
                if (Get((SettingId)i) != o.Get((SettingId)i)) return false;
            return true;
        }

        public override bool Equals(object obj) => obj is SessionValues o && Equals(o);

        public override int GetHashCode()
        {
            int h = 17;
            for (int i = 0; i < Count; i++) h = h * 31 + Get((SettingId)i);
            return h;
        }

        public static bool operator ==(SessionValues a, SessionValues b) => a.Equals(b);
        public static bool operator !=(SessionValues a, SessionValues b) => !a.Equals(b);
    }

    /// <summary>Bornes, défauts, pas, libellés et état (actif, personnel) des réglages.</summary>
    public static class SessionRules
    {
        static readonly string[] TimeNames = { "Aube", "Midi", "Après-midi", "Crépuscule", "Nuit de lune", "Nuit noire" };
        static readonly string[] CasingNames = { "Tout de suite", "10 s", "45 s", "2 min", "Toujours" };
        static readonly float[] CasingSeconds = { 1.5f, 10f, 45f, 120f, float.PositiveInfinity };
        static readonly string[] ModeNames = { "Réel", "Créatif" };
        static readonly string[] DroppedNames = { "Restent", "Disparaissent", "Disparaissent après délai" };
        static readonly string[] DelayNames = { "10 s", "30 s", "60 s", "2 min" };
        static readonly float[] DelaySeconds = { 10f, 30f, 60f, 120f };
        static readonly string[] NoYes = { "Non", "Oui" };
        static readonly string[] BotCounts = { "Non", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        public static readonly string[] LevelNames = { "Facile", "Normal", "Difficile" };
        static readonly string[] MapNames = { "Stand extérieur" };
        static readonly string[] HandNames = { "Droitier", "Gaucher" };
        static readonly string[] BodyShownNames = { "Corps entier", "Mains seules" };
        static readonly string[] FigureNames = { "Homme", "Femme" };
        /// <summary>Rendu caméra au casque : aucun par défaut, il peut gêner certains.</summary>
        static readonly string[] VoiceNames = { "Sans voix", "Éteint, j'écoute", "En appuyant", "Toujours" };
        public static readonly string[] ImmersionNames = { "Net", "Léger", "Complet" };

        static string[] Names(SettingId id)
        {
            switch (id)
            {
                case SettingId.Time: return TimeNames;
                case SettingId.Casings: return CasingNames;
                case SettingId.Mode: return ModeNames;
                case SettingId.DroppedMags: return DroppedNames;
                case SettingId.DroppedDelay: return DelayNames;
                case SettingId.Bots: return BotCounts;
                case SettingId.Map: return MapNames;
                case SettingId.LeftHanded: return HandNames;
                case SettingId.OutfitColor: return Wardrobe.Names;
                case SettingId.Helmet: return NoYes;
                case SettingId.BodyShown: return BodyShownNames;
                case SettingId.Figure: return FigureNames;
                case SettingId.Weather: return WeatherRules.Names;
                case SettingId.Immersion: return ImmersionNames;
                case SettingId.Voice: return VoiceNames;
                case SettingId.BotLevel: return LevelNames;
                default: return null;
            }
        }

        /// <summary>Listes (on tourne en boucle) par opposition aux nombres (bornés).</summary>
        public static bool Cycles(SettingId id) => Names(id) != null;

        public static int Min(SettingId id)
        {
            switch (id)
            {
                case SettingId.CopiesPerModel:
                case SettingId.DetachedOptics: return 1;
                case SettingId.ChestReach: return 3;
                case SettingId.ThighSide: return 10;
                case SettingId.ThighReach: return 3;
                case SettingId.BeltSide: return 10;
                case SettingId.BeltReach: return 3;
                default: return 0;
            }
        }

        // Décalages (hauteur, distance) : 0 à 20 par pas de 2 cm, 10 = position d'origine.
        const int OffsetCentre = 10, OffsetStepCm = 2, OffsetMax = 20;

        static bool IsOffset(SettingId id) =>
            id == SettingId.ChestHeight || id == SettingId.ChestDistance || id == SettingId.ThighHeight || id == SettingId.BeltHeight;

        /// <summary>Décalage en mètres d'un réglage de hauteur ou de distance (0 = position d'origine).</summary>
        public static float OffsetMeters(SettingId id, int value) => (Clamp(id, value) - OffsetCentre) * OffsetStepCm * 0.01f;

        /// <summary>Distance (m) d'un réglage de portée ou d'écart.</summary>
        public static float Meters(SettingId id, int value) =>
            Clamp(id, value) * (id == SettingId.ThighReach || id == SettingId.BeltReach ? 2 : 1) * 0.01f;

        public static int Max(SettingId id)
        {
            var names = Names(id);
            if (names != null) return names.Length - 1;
            switch (id)
            {
                case SettingId.PistolMags:
                case SettingId.RifleMags:
                case SettingId.SniperMags: return AmmoSettings.MaxMagsPerType;
                case SettingId.Shells: return 16;
                case SettingId.CopiesPerModel: return 5;
                case SettingId.DetachedOptics: return 8;
                case SettingId.ChestHeight:
                case SettingId.ChestDistance:
                case SettingId.ThighHeight:
                case SettingId.BeltHeight: return OffsetMax;
                case SettingId.ChestReach: return 10;
                case SettingId.ThighSide: return 30;
                case SettingId.ThighReach: return 15; // ×2 cm : 30 cm
                case SettingId.BeltSide: return 30;
                case SettingId.BeltReach: return 15;  // ×2 cm : 30 cm
                default: return 0;
            }
        }

        public static int Default(SettingId id)
        {
            switch (id)
            {
                case SettingId.Time: return (int)SunMath.Default;
                case SettingId.Casings: return 2;
                case SettingId.Mode: return (int)GameMode.Real;
                case SettingId.PistolMags: return 2;
                case SettingId.RifleMags: return 3;
                case SettingId.SniperMags: return 3;
                case SettingId.Shells: return 8;
                case SettingId.DroppedMags: return (int)DroppedMagRule.Stay;
                case SettingId.DroppedDelay: return 2;
                case SettingId.CopiesPerModel: return 2;
                case SettingId.DetachedOptics: return 4;
                case SettingId.ChestHeight:
                case SettingId.ChestDistance:
                case SettingId.ThighHeight:
                case SettingId.BeltHeight: return OffsetCentre;
                case SettingId.ChestReach: return 5;   // ChestLayout.PouchReach
                case SettingId.ThighSide: return 20;   // écart d'origine de l'étui
                case SettingId.ThighReach: return 10;  // 20 cm, HolsterLayout.ThighReach
                case SettingId.BeltSide: return 18;    // cartouchière sur la hanche, côté main faible
                case SettingId.BeltReach: return 6;    // 12 cm
                case SettingId.BotLevel: return (int)BotLevel.Normal;
                case SettingId.Voice: return (int)VoiceChoice.Listen; // on entend les autres, micro éteint
                case SettingId.OutfitColor: return Wardrobe.Default;
                case SettingId.Helmet: return 1;       // casque porté ; corps entier (0)
                default: return 0;
            }
        }

        public static int Clamp(SettingId id, int value) => Math.Max(Min(id), Math.Min(Max(id), value));

        /// <summary>Valeur suivante (+1) ou précédente (−1) : en boucle pour une liste, bornée pour un nombre.</summary>
        public static int Step(SettingId id, int value, int delta)
        {
            if (!Cycles(id)) return Clamp(id, value + delta);
            int n = Max(id) - Min(id) + 1;
            int i = ((Clamp(id, value) - Min(id) + delta) % n + n) % n;
            return Min(id) + i;
        }

        /// <summary>Réglage branché sur le jeu (sinon affiché grisé, « bientôt »).</summary>
        public static bool IsActive(SettingId id)
        {
            switch (id)
            {
                case SettingId.Time:
                case SettingId.Casings:
                case SettingId.Mode:
                case SettingId.PistolMags:
                case SettingId.RifleMags:
                case SettingId.SniperMags:
                case SettingId.Shells:
                case SettingId.DroppedMags:
                case SettingId.DroppedDelay:
                case SettingId.DetachedOptics:
                case SettingId.Bots:
                case SettingId.LeftHanded:
                case SettingId.ChestHeight:
                case SettingId.ChestDistance:
                case SettingId.ChestReach:
                case SettingId.ThighHeight:
                case SettingId.ThighSide:
                case SettingId.ThighReach:
                case SettingId.BeltHeight:
                case SettingId.BeltSide:
                case SettingId.BeltReach:
                case SettingId.OutfitColor:
                case SettingId.Helmet:
                case SettingId.BodyShown:
                case SettingId.Figure:
                case SettingId.Weather:
                case SettingId.Immersion:
                case SettingId.Voice:
                case SettingId.BotLevel: return true;
                default: return false;
            }
        }

        /// <summary>Réglage propre à chaque joueur (chacun le change), pas un réglage de la partie (hôte seul).</summary>
        public static bool IsPersonal(SettingId id) => id >= SettingId.LeftHanded && id != SettingId.Weather && id != SettingId.BotLevel;

        public static string Label(SettingId id)
        {
            switch (id)
            {
                case SettingId.Time: return "Heure";
                case SettingId.Casings: return "Douilles au sol";
                case SettingId.Mode: return "Mode";
                case SettingId.PistolMags: return "Chargeurs pistolet";
                case SettingId.RifleMags: return "Chargeurs fusil";
                case SettingId.SniperMags: return "Chargeurs précision";
                case SettingId.Shells: return "Cartouches";
                case SettingId.DroppedMags: return "Chargeurs au sol";
                case SettingId.DroppedDelay: return "Délai";
                case SettingId.CopiesPerModel: return "Exemplaires par arme";
                case SettingId.DetachedOptics: return "Viseurs détachés";
                case SettingId.Bots: return "Bots";
                case SettingId.Map: return "Carte";
                case SettingId.LeftHanded: return "Main forte";
                case SettingId.ChestHeight: return "Plastron : hauteur";
                case SettingId.ChestDistance: return "Plastron : distance";
                case SettingId.ChestReach: return "Plastron : sensibilité";
                case SettingId.ThighHeight: return "Étui : hauteur";
                case SettingId.ThighSide: return "Étui : écart";
                case SettingId.ThighReach: return "Étui : sensibilité";
                case SettingId.BeltHeight: return "Cartouchière : hauteur";
                case SettingId.BeltSide: return "Cartouchière : écart";
                case SettingId.BeltReach: return "Cartouchière : sensibilité";
                case SettingId.OutfitColor: return "Tenue";
                case SettingId.Helmet: return "Casque";
                case SettingId.BodyShown: return "Corps (chez soi)";
                case SettingId.Figure: return "Silhouette";
                case SettingId.Weather: return "Météo";
                case SettingId.Immersion: return "Caméra au casque";
                case SettingId.Voice: return "Micro";
                case SettingId.BotLevel: return "Niveau des bots";
                default: return id.ToString();
            }
        }

        public static string Format(SettingId id, int value)
        {
            var names = Names(id);
            if (names != null) return names[Clamp(id, value) - Min(id)];
            if (IsOffset(id))
            {
                int cm = (Clamp(id, value) - OffsetCentre) * OffsetStepCm;
                return cm == 0 ? "0 cm" : (cm > 0 ? "+" : "−") + Math.Abs(cm) + " cm";
            }
            if (id == SettingId.ChestReach || id == SettingId.ThighSide || id == SettingId.ThighReach
                || id == SettingId.BeltSide || id == SettingId.BeltReach)
                return Math.Round(Meters(id, value) * 100f) + " cm";
            return Clamp(id, value).ToString();
        }

        public static float CasingLifeSeconds(int casingsValue) => CasingSeconds[Clamp(SettingId.Casings, casingsValue)];

        public static float DroppedDelaySeconds(int delayValue) => DelaySeconds[Clamp(SettingId.DroppedDelay, delayValue)];

        /// <summary>Réglages des munitions (mode, dotation, chargeurs au sol) tirés des réglages de la partie.</summary>
        public static AmmoSettings ToAmmo(SessionValues v) => new AmmoSettings
        {
            Mode = (GameMode)v.Get(SettingId.Mode),
            PistolMags = v.Get(SettingId.PistolMags),
            RifleMags = v.Get(SettingId.RifleMags),
            SniperMags = v.Get(SettingId.SniperMags),
            StartShells = v.Get(SettingId.Shells),
            DroppedMags = (DroppedMagRule)v.Get(SettingId.DroppedMags),
            DroppedVanishSeconds = DroppedDelaySeconds(v.Get(SettingId.DroppedDelay)),
        };
    }
}
