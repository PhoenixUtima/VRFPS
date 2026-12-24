using System;

namespace VRFPS.Core
{
    /// <summary>Page Réglages du menu de démarrage : son, souris, qualité d'image ; valeurs toujours bornées.</summary>
    public readonly struct MenuChoices : IEquatable<MenuChoices>
    {
        public static readonly string[] QualityNames = { "Légère", "Équilibrée", "Belle" };
        public const int MaxVolume = 10, MinMouse = 1, MaxMouse = 20;
        public static readonly MenuChoices Default = new MenuChoices(10, 8, 1);

        public int Volume { get; }
        public int Mouse { get; }
        public int Quality { get; }

        public MenuChoices(int volume, int mouse, int quality)
        {
            Volume = Math.Clamp(volume, 0, MaxVolume);
            Mouse = Math.Clamp(mouse, MinMouse, MaxMouse);
            Quality = Math.Clamp(quality, 0, QualityNames.Length - 1);
        }

        public bool Equals(MenuChoices o) => Volume == o.Volume && Mouse == o.Mouse && Quality == o.Quality;
        public override bool Equals(object o) => o is MenuChoices c && Equals(c);
        public override int GetHashCode() => Volume * 1000 + Mouse * 10 + Quality;
    }
}
