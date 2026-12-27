using System;
using System.Collections.Generic;

namespace VRFPS.Core
{
    /// <summary>Réglage de cette machine (<see cref="MenuChoices"/>), les mêmes à l'accueil et dans le menu de la partie.</summary>
    public enum MachineSetting : byte { Volume, Mouse, Quality, Screen, Steady, Film, Ears, Words }

    /// <summary>Lignes « Réglages » du menu de la partie : nom, valeur écrite, effet de − et de +.</summary>
    public static class MachineRules
    {
        static readonly MachineSetting[] AtScreen = { MachineSetting.Volume, MachineSetting.Mouse, MachineSetting.Quality, MachineSetting.Screen, MachineSetting.Steady, MachineSetting.Film, MachineSetting.Ears, MachineSetting.Words };
        static readonly MachineSetting[] AtPhone = { MachineSetting.Volume, MachineSetting.Steady, MachineSetting.Film, MachineSetting.Ears, MachineSetting.Words };
        static readonly MachineSetting[] InHeadset = { MachineSetting.Volume, MachineSetting.Quality, MachineSetting.Steady, MachineSetting.Ears };

        /// <summary>Ce qui a un effet là où l'on joue : pas de souris au téléphone, pas de fenêtre au casque.</summary>
        public static IReadOnlyList<MachineSetting> Rows(bool touch, bool headset) => touch ? AtPhone : headset ? InHeadset : AtScreen;

        public static string Label(MachineSetting s)
        {
            switch (s)
            {
                case MachineSetting.Volume: return "Volume";
                case MachineSetting.Mouse: return "Vitesse de la souris";
                case MachineSetting.Quality: return "Image";
                case MachineSetting.Screen: return "Écran";
                case MachineSetting.Steady: return "Vue en marchant";
                case MachineSetting.Ears: return "Oreilles qui sifflent";
                case MachineSetting.Words: return "Sous-titres radio";
                default: return "Rendu";
            }
        }

        public static string Format(MachineSetting s, MenuChoices c)
        {
            switch (s)
            {
                case MachineSetting.Volume: return c.Volume * 10 + " %";
                case MachineSetting.Mouse: return c.Mouse.ToString();
                case MachineSetting.Quality: return MenuChoices.QualityNames[c.Quality];
                case MachineSetting.Screen: return c.Window ? "Fenêtre" : "Plein écran";
                case MachineSetting.Steady: return c.Steady ? "Stable" : "Vivante";
                case MachineSetting.Ears: return MenuChoices.EarsNames[c.Ears];
                case MachineSetting.Words: return c.Words ? "Oui" : "Non";
                default: return c.Film ? "Caméra" : "Net";
            }
        }

        /// <summary>Un cran : les nombres s'arrêtent à leurs bords, les listes tournent en boucle. Rien de changé : même valeur.</summary>
        public static MenuChoices Step(MachineSetting s, MenuChoices c, int delta)
        {
            int n = MenuChoices.QualityNames.Length;
            switch (s)
            {
                case MachineSetting.Volume: return new MenuChoices(c.Volume + delta, c.Mouse, c.Quality, c.Window, c.Steady, c.Film, c.Ears, c.Words);
                case MachineSetting.Mouse: return new MenuChoices(c.Volume, c.Mouse + delta, c.Quality, c.Window, c.Steady, c.Film, c.Ears, c.Words);
                case MachineSetting.Quality: return new MenuChoices(c.Volume, c.Mouse, ((c.Quality + delta) % n + n) % n, c.Window, c.Steady, c.Film, c.Ears, c.Words);
                case MachineSetting.Screen: return new MenuChoices(c.Volume, c.Mouse, c.Quality, !c.Window, c.Steady, c.Film, c.Ears, c.Words);
                case MachineSetting.Steady: return new MenuChoices(c.Volume, c.Mouse, c.Quality, c.Window, !c.Steady, c.Film, c.Ears, c.Words);
                case MachineSetting.Ears: return new MenuChoices(c.Volume, c.Mouse, c.Quality, c.Window, c.Steady, c.Film, ((c.Ears + delta) % 3 + 3) % 3, c.Words);
                case MachineSetting.Words: return new MenuChoices(c.Volume, c.Mouse, c.Quality, c.Window, c.Steady, c.Film, c.Ears, !c.Words);
                default: return new MenuChoices(c.Volume, c.Mouse, c.Quality, c.Window, c.Steady, !c.Film, c.Ears, c.Words);
            }
        }
    }

    /// <summary>
    /// Grésillement d'une case du menu quand on arrive dessus, et sauts d'image du menu, comme une bande qu'on relit : courts, jamais en boucle,
    /// et jamais au moment d'un clic. Ce qui se clique ne bouge jamais.
    /// </summary>
    public sealed class TapeCrackle
    {
        public const float Seconds = 0.22f, Rest = 0.5f, Beat = 0.055f;
        public const float JumpSeconds = 0.11f, JumpMin = 14f, JumpMax = 34f, AfterClick = 1.2f;

        readonly Random _dice;
        float _from = -10f, _jump = -1f;

        public TapeCrackle(int seed) => _dice = new Random(seed);

        /// <summary>Une case vient d'être survolée. Vrai : elle grésille (pas si une autre vient de le faire).</summary>
        public bool Enter(float now)
        {
            if (now - _from < Rest) return false;
            _from = now;
            return true;
        }

        /// <summary>Force du grésillement, 1 puis 0 en s'effaçant.</summary>
        public float Power(float now)
        {
            float t = (now - _from) / Seconds;
            return t < 0f || t >= 1f ? 0f : 1f - t * t;
        }

        /// <summary>Le dessin change à ce rythme, pas à chaque image.</summary>
        public int Step(float now) => (int)Math.Floor((now - _from) / Beat);

        /// <summary>Le menu s'ouvre, ou l'on vient de cliquer : le prochain saut est repoussé.</summary>
        public void Clicked(float now) => _jump = Math.Max(_jump, now + AfterClick);
        public void Opened(float now) => _jump = now + Next();

        float Next() => JumpMin + (float)_dice.NextDouble() * (JumpMax - JumpMin);

        /// <summary>L'image du menu saute en ce moment.</summary>
        public bool Jumping(float now)
        {
            if (now < _jump) return false;
            if (now < _jump + JumpSeconds) return true;
            _jump = now + Next();
            return false;
        }
    }
}
