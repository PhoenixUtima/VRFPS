using System;

namespace VRFPS.Core
{
    /// <summary>Page Réglages du menu de démarrage : son, souris, qualité d'image ; valeurs toujours bornées.</summary>
    public readonly struct MenuChoices : IEquatable<MenuChoices>
    {
        public static readonly string[] QualityNames = { "Légère", "Équilibrée", "Belle" }, EarsNames = { "Non", "Doux", "Normal" }; // avant Default, qui s'en sert
        public const int MaxVolume = 10, MinMouse = 1, MaxMouse = 20;
        public static readonly MenuChoices Default = new MenuChoices(10, 8, 1);

        public int Volume { get; }
        public int Mouse { get; }
        public int Quality { get; }
        /// <summary>Dans une fenêtre, au lieu de tout l'écran.</summary>
        public bool Window { get; }
        /// <summary>Image stable en marchant : elle ne suit pas le balancement des pas.</summary>
        public bool Steady { get; }
        /// <summary>Image d'une caméra portée (bords courbés, grain, franges) : PC et téléphone, jamais au casque.</summary>
        public bool Film { get; }

        /// <summary>Après une explosion toute proche, son étouffé et sifflement : 0 non, 1 doux, 2 normal.</summary>
        public int Ears { get; }

        /// <summary>« Ennemi abattu » écrit en bas de l'image, quand la radio le dit.</summary>
        public bool Words { get; }

        public MenuChoices(int volume, int mouse, int quality, bool window = false, bool steady = false, bool film = true, int ears = 2, bool words = false)
        {
            Words = words;
            Ears = Math.Clamp(ears, 0, EarsNames.Length - 1);
            Film = film;
            Steady = steady;
            Window = window;
            Volume = Math.Clamp(volume, 0, MaxVolume);
            Mouse = Math.Clamp(mouse, MinMouse, MaxMouse);
            Quality = Math.Clamp(quality, 0, QualityNames.Length - 1);
        }

        public bool Equals(MenuChoices o) => Volume == o.Volume && Mouse == o.Mouse && Quality == o.Quality && Window == o.Window && Steady == o.Steady && Film == o.Film && Ears == o.Ears && Words == o.Words;
        public override bool Equals(object o) => o is MenuChoices c && Equals(c);
        public override int GetHashCode() => Volume * 1000 + Mouse * 10 + Quality + (Window ? 100000 : 0) + (Steady ? 200000 : 0) + (Film ? 400000 : 0) + Ears * 1000000 + (Words ? 8000000 : 0);
    }
}
