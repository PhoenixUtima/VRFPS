namespace VRFPS.Core
{
    /// <summary>Ce qu'une touche peut commander au clavier-souris, dans l'ordre de la page « Touches ». Gardé sur la machine par numéro : ajouter à la fin.</summary>
    public enum GameKey : byte
    {
        Forward, Back, Left, Right, Run, Crouch, Fire, Aim, Reload, Cycle,
        Slot1, Slot2, Slot3, Interact, Drop, Bag, Inspect, Optic, Mode, BoltCatch, LeftHand, Frag, Smoke, Bandage, Plate, Talk, Light, LeanLeft, LeanRight, Strike, Mark, Molotov,
    }

    /// <summary>Une touche par commande. Deux commandes peuvent garder la même : <see cref="KeySharing"/> dit si elles se gênent.</summary>
    public sealed class KeyChoices
    {
        public const int Count = 32;
        public static readonly string[] Names =
        {
            "Avancer", "Reculer", "Aller à gauche", "Aller à droite", "Courir", "S'accroupir", "Tirer", "Viser", "Recharger", "Actionner la culasse",
            "Arme du dos, droite", "Arme du dos, gauche", "Pistolet", "Prendre à droite", "Lâcher", "Inventaire", "Voir l'arme de près", "Ôter le viseur", "Mode de tir", "Arrêtoir de culasse", "Prendre à gauche", "Lancer une grenade", "Fumigène, aveuglante", "Poser un bandage", "Poser une plaque", "Parler", "Lampe ou laser", "Se pencher à gauche", "Se pencher à droite", "Coup de crosse", "Signaler un lieu", "Lancer un molotov",
        };

        /// <summary>Numéro de la touche A (Key.A).</summary>
        const int FirstLetter = 15;
        readonly int[] _codes;

        public KeyChoices(int[] codes) => _codes = (int[])codes.Clone();

        public int this[GameKey k] => _codes[(int)k];

        public void Set(GameKey k, int code)
        {
            _codes[(int)k] = code;
        }

        public bool Shared(GameKey a, GameKey b) => this[a] == this[b];

        public bool Uses(int code) => System.Array.IndexOf(_codes, code) >= 0;

        public override string ToString() => string.Join(",", _codes);

        /// <summary>Relit des touches gardées ; illisibles : celles d'origine. Une commande ajoutée depuis prend sa touche d'origine si elle est libre.</summary>
        public static KeyChoices Parse(string text, int[] defaults)
        {
            var parts = string.IsNullOrEmpty(text) ? new string[0] : text.Split(',');
            var codes = (int[])defaults.Clone();
            for (int i = 0; i < parts.Length && i < codes.Length; i++)
                if (!int.TryParse(parts[i], out codes[i]) || codes[i] <= 0) return new KeyChoices(defaults);
            for (int i = parts.Length; i < codes.Length; i++) // sa touche d'origine est prise : la première lettre libre
                for (int c = FirstLetter; System.Array.IndexOf(codes, codes[i]) != i && c < FirstLetter + 26; c++)
                    if (System.Array.IndexOf(codes, c) < 0) codes[i] = c;
            return new KeyChoices(codes);
        }
    }
}
