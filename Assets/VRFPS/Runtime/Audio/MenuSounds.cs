using UnityEngine;
using VRFPS.UI;

namespace VRFPS.Audio
{
    /// <summary>Sons des menus en rond (joués en 2D, chez le joueur local seulement : les menus sont locaux).</summary>
    public static class MenuSounds
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            RadialMenu.AnySound -= OnSound;
            RadialMenu.AnySound += OnSound;
        }

        public static SoundId For(RadialSound s) => s switch
        {
            RadialSound.Open => SoundId.MenuOpen,
            RadialSound.Close => SoundId.MenuClose,
            RadialSound.Hover => SoundId.MenuHover,
            RadialSound.Select => SoundId.MenuSelect,
            _ => SoundId.MenuDenied,
        };

        static void OnSound(RadialMenu menu, RadialSound s) => Sfx.Play2D(For(s), s == RadialSound.Hover ? 0.6f : 1f);
    }
}
