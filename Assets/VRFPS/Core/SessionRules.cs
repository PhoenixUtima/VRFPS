using System;

namespace VRFPS.Core
{
    /// <summary>Réglages du menu ≡. Tous sont ceux de la partie (hôte seul), sauf <see cref="LeftHanded"/>, propre à chaque joueur.</summary>
    public enum SettingId : byte
    {
        Time, Casings, Mode, PistolMags, RifleMags, SniperMags, Shells, DroppedMags, DroppedDelay, CopiesPerModel,
        DetachedOptics, Bots, Map, LeftHanded
    }

    /// <summary>Valeurs de tous les réglages, un octet chacun, toujours bornées.</summary>
    public readonly struct SessionValues : IEquatable<SessionValues>
    {
        public const int Count = (int)SettingId.LeftHanded + 1;

        // Pas de tableau : la structure reste une valeur copiable sans allocation (NetworkVariable).
        readonly byte _time, _casings, _mode, _pistol, _rifle, _sniper, _shells, _dropped, _delay, _copies, _optics, _bots, _map, _left;

        SessionValues(byte[] v)
        {
            _time = v[0]; _casings = v[1]; _mode = v[2]; _pistol = v[3]; _rifle = v[4]; _sniper = v[5]; _shells = v[6];
            _dropped = v[7]; _delay = v[8]; _copies = v[9]; _optics = v[10]; _bots = v[11]; _map = v[12]; _left = v[13];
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
        static readonly string[] MapNames = { "Stand extérieur" };
        static readonly string[] HandNames = { "Droitier", "Gaucher" };

        static string[] Names(SettingId id)
        {
            switch (id)
            {
                case SettingId.Time: return TimeNames;
                case SettingId.Casings: return CasingNames;
                case SettingId.Mode: return ModeNames;
                case SettingId.DroppedMags: return DroppedNames;
                case SettingId.DroppedDelay: return DelayNames;
                case SettingId.Bots: return NoYes;
                case SettingId.Map: return MapNames;
                case SettingId.LeftHanded: return HandNames;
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
                default: return 0;
            }
        }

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
                case SettingId.LeftHanded: return true;
                default: return false;
            }
        }

        /// <summary>Réglage propre à chaque joueur (chacun le change), pas un réglage de la partie (hôte seul).</summary>
        public static bool IsPersonal(SettingId id) => id == SettingId.LeftHanded;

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
                default: return id.ToString();
            }
        }

        public static string Format(SettingId id, int value)
        {
            var names = Names(id);
            return names != null ? names[Clamp(id, value) - Min(id)] : Clamp(id, value).ToString();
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
