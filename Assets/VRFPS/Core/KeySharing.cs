namespace VRFPS.Core
{
    /// <summary>Deux commandes sur la même touche : rien à dire, sans gêne (jaune), ou elles se gênent (rouge).</summary>
    public enum KeyClash : byte { None, Fine, Bad }

    /// <summary>
    /// Même touche deux fois (docs/preparation/touches-partagees.md). Rouge, sauf si le jeu sait choisir une seule des deux commandes selon la situation :
    /// ces paires-là sont tranchées par DesktopControls.Read.
    /// </summary>
    public static class KeySharing
    {
        static bool Is(GameKey a, GameKey b, GameKey x, GameKey y) => a == x && b == y || a == y && b == x;

        /// <param name="pushToTalk">Le micro s'ouvre en appuyant : sinon la touche Parler ne sert à rien et ne gêne personne.</param>
        public static KeyClash Between(GameKey a, GameKey b, bool pushToTalk)
        {
            if (a == b) return KeyClash.None;
            if (!pushToTalk && (a == GameKey.Talk || b == GameKey.Talk)) return KeyClash.Fine;
            return Is(a, b, GameKey.Bandage, GameKey.Plate) || Is(a, b, GameKey.BoltCatch, GameKey.Cycle) || Is(a, b, GameKey.BoltCatch, GameKey.Reload) || Is(a, b, GameKey.Slot1, GameKey.Slot2)
                ? KeyClash.Fine : KeyClash.Bad;
        }

        /// <summary>Pire rencontre de cette commande, et avec laquelle (elle-même : aucune).</summary>
        public static (KeyClash clash, GameKey with) Of(GameKey k, System.Func<int, int> codeOf, bool pushToTalk)
        {
            var worst = (KeyClash.None, k);
            for (int i = 0; i < KeyChoices.Count; i++)
            {
                if (i == (int)k || codeOf(i) != codeOf((int)k)) continue;
                var c = Between(k, (GameKey)i, pushToTalk);
                if (c > worst.Item1) worst = (c, (GameKey)i);
            }
            return worst;
        }

        static bool Walk(GameKey k) => k <= GameKey.Right;
        static bool Throw(GameKey k) => k == GameKey.Frag || k == GameKey.Smoke || k == GameKey.Molotov;

        /// <summary>Pourquoi elles se gênent, en une phrase courte.</summary>
        public static string Why(GameKey a, GameKey b)
        {
            bool Has(GameKey k) => a == k || b == k;
            if (Is(a, b, GameKey.Left, GameKey.Right)) return "on ne bouge plus de côté.";
            if (Is(a, b, GameKey.Forward, GameKey.Back)) return "on ne bouge plus.";
            if (Is(a, b, GameKey.LeanLeft, GameKey.LeanRight)) return "on ne se penche plus.";
            if (Is(a, b, GameKey.Fire, GameKey.Aim)) return "impossible de viser sans tirer.";
            if (Has(GameKey.Fire)) return "un coup part sans qu'on le veuille.";
            if (Has(GameKey.Drop)) return "l'arme tombe.";
            if (Walk(a) || Walk(b)) return "l'action part à chaque pas.";
            if (Throw(a) && Throw(b)) return "une seule des deux part.";
            if (Throw(a) || Throw(b)) return "la grenade sort sans qu'on le veuille.";
            if (Has(GameKey.Strike)) return "le coup part sans qu'on le veuille.";
            if (Has(GameKey.Talk)) return "le micro s'ouvre sans qu'on le veuille.";
            if (Is(a, b, GameKey.Interact, GameKey.LeftHand)) return "les deux mains partent ensemble.";
            if (Is(a, b, GameKey.Reload, GameKey.Interact)) return "on recharge en ouvrant une porte.";
            if (Is(a, b, GameKey.Run, GameKey.Crouch)) return "on s'accroupit en partant courir.";
            if (Is(a, b, GameKey.Optic, GameKey.Inspect)) return "on perd son viseur en regardant l'arme.";
            return "les deux partent ensemble.";
        }
    }
}
