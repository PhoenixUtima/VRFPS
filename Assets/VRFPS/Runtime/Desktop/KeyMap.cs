using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using VRFPS.Core;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Touches choisies sur cette machine (Réglages, page « Touches »). Un numéro est une <see cref="Key"/> (une place sur le clavier : ZQSD en
    /// français), ou <see cref="MouseBase"/> + un bouton de souris. Échap ouvre toujours le menu, F11 change la fenêtre.
    /// </summary>
    public static class KeyMap
    {
        const string PrefKey = "VRFPS.Touches";
        public const int MouseBase = 1000;
        static readonly string[] MouseNames = { "Clic gauche", "Clic droit", "Molette", "Souris 4", "Souris 5" };

        public static readonly int[] Defaults =
        {
            (int)Key.W, (int)Key.S, (int)Key.A, (int)Key.D, (int)Key.LeftShift, (int)Key.C, MouseBase, MouseBase + 1, (int)Key.R, (int)Key.F,
            (int)Key.Digit1, (int)Key.Digit2, (int)Key.Digit3, (int)Key.E, (int)Key.G, (int)Key.Q, (int)Key.I, (int)Key.T, (int)Key.V, (int)Key.B,
            (int)Key.X, (int)Key.Digit4, (int)Key.Digit5, (int)Key.H, (int)Key.J, (int)Key.N, (int)Key.L, (int)Key.LeftCtrl, (int)Key.Space,
            (int)Key.Z, (int)Key.Tab, (int)Key.Digit6,
        };

        static KeyChoices s_now;
        public static KeyChoices Now => s_now ??= KeyChoices.Parse(PlayerPrefs.GetString(PrefKey, ""), Defaults);

        public static void Set(GameKey k, int code)
        {
            Now.Set(k, code);
            PlayerPrefs.SetString(PrefKey, Now.ToString());
            PlayerPrefs.Save();
        }

        public static void Reset()
        {
            PlayerPrefs.DeleteKey(PrefKey);
            PlayerPrefs.Save();
            s_now = null;
        }

        /// <summary>Le micro s'ouvre-t-il en appuyant ? (réglage « Micro » de ce joueur)</summary>
        public static bool PushToTalk => PlayerPrefs.GetInt(Weapons.HolsterRig.PrefKey(SettingId.Voice), (int)VoiceChoice.Listen) == (int)VoiceChoice.Press;

        /// <summary>Cette commande partage-t-elle sa touche, avec laquelle, et se gênent-elles ?</summary>
        public static (KeyClash clash, GameKey with) ClashOf(GameKey k) => KeySharing.Of(k, i => Now[(GameKey)i], PushToTalk);

        /// <summary>Première paire de commandes qui se gênent, avec la raison.</summary>
        public static bool Trouble(out string text)
        {
            for (int i = 0; i < KeyChoices.Count; i++)
            {
                var (clash, with) = ClashOf((GameKey)i);
                if (clash != KeyClash.Bad) continue;
                text = $"{KeyChoices.Names[i]} + {KeyChoices.Names[(int)with].ToLower()} : {KeySharing.Why((GameKey)i, with)}";
                return true;
            }
            text = null;
            return false;
        }

        /// <summary>Changée par le joueur : écrite à la main sur la feuille.</summary>
        public static bool Moved(GameKey k) => Now[k] != Defaults[(int)k];

        static ButtonControl Button(Mouse mouse, int i) =>
            i switch { 0 => mouse.leftButton, 1 => mouse.rightButton, 2 => mouse.middleButton, 3 => mouse.backButton, _ => mouse.forwardButton };

        static ButtonControl Control(int code, Keyboard keys, Mouse mouse) =>
            code >= MouseBase ? Button(mouse, code - MouseBase) : keys[(Key)code];

        public static bool Held(GameKey k, Keyboard keys, Mouse mouse) => Control(Now[k], keys, mouse).isPressed;
        public static bool Pressed(GameKey k, Keyboard keys, Mouse mouse) => Control(Now[k], keys, mouse).wasPressedThisFrame;

        /// <summary>La molette ouvre aussi l'arme de près, tant qu'on ne lui a rien donné d'autre à faire.</summary>
        public static bool SpareWheel(Mouse mouse) => !Now.Uses(MouseBase + 2) && mouse.middleButton.wasPressedThisFrame;

        /// <summary>Touche ou bouton qu'on vient d'enfoncer, ou 0. Échap et F11 sont réservées.</summary>
        public static int Heard(Keyboard keys, Mouse mouse)
        {
            if (keys != null)
                foreach (var k in keys.allKeys)
                    if (k != null && k.wasPressedThisFrame && k.keyCode != Key.Escape && k.keyCode != Key.F11 && k.keyCode != Key.None) return (int)k.keyCode;
            if (mouse != null)
                for (int i = 0; i < MouseNames.Length; i++)
                    if (Button(mouse, i).wasPressedThisFrame) return MouseBase + i;
            return 0;
        }

        public static string NameOf(GameKey k) => NameOf(Now[k], Keyboard.current);

        /// <summary>Nom à l'écran : la lettre gravée sur ce clavier, le chiffre plutôt que son accent.</summary>
        public static string NameOf(int code, Keyboard keys)
        {
            if (code >= MouseBase) return MouseNames[Mathf.Clamp(code - MouseBase, 0, MouseNames.Length - 1)];
            var key = (Key)code;
            if (key >= Key.Digit1 && key <= Key.Digit0) return key == Key.Digit0 ? "0" : (1 + (int)key - (int)Key.Digit1).ToString();
            switch (key)
            {
                case Key.LeftShift: return "Maj gauche";
                case Key.RightShift: return "Maj droite";
                case Key.LeftCtrl: return "Ctrl gauche";
                case Key.RightCtrl: return "Ctrl droite";
                case Key.LeftAlt: return "Alt";
                case Key.RightAlt: return "Alt Gr";
                case Key.Space: return "Espace";
                case Key.Tab: return "Tab";
                case Key.CapsLock: return "Verr. maj";
                case Key.Enter: return "Entrée";
                case Key.Backspace: return "Retour arrière";
                case Key.Delete: return "Suppr";
                case Key.UpArrow: return "Flèche haut";
                case Key.DownArrow: return "Flèche bas";
                case Key.LeftArrow: return "Flèche gauche";
                case Key.RightArrow: return "Flèche droite";
            }
            var name = keys != null ? keys[key].displayName : null;
            return string.IsNullOrEmpty(name) ? key.ToString() : name.ToUpperInvariant();
        }
    }
}
