namespace VRFPS.Core
{
    /// <summary>Sorte de bot en survie. Voyage par numéro : ajouter à la fin.</summary>
    public enum BotKind : byte { Soldier, Runner, Marksman, Heavy }

    /// <summary>Adresse des bots, choisie par l'hôte. Jamais leur santé ni leurs balles : une touche garde le même effet.</summary>
    public enum BotLevel : byte { Easy, Normal, Hard }

    /// <summary>Ce qui change d'une sorte à l'autre, et qui vient à quelle vague (calculs purs).</summary>
    public static class BotKinds
    {
        /// <summary>Le combattant numéro tant de cette vague. Un même numéro donne toujours la même sorte : les vagues se préparent.</summary>
        public static BotKind At(int wave, int number)
        {
            if (wave >= 4 && number % 5 == 4) return BotKind.Heavy;
            if (wave >= 3 && number % 6 == 3) return BotKind.Marksman;
            if (wave >= 2 && number % 3 == 1) return BotKind.Runner;
            return BotKind.Soldier;
        }

        public static float Health(BotKind k) => k == BotKind.Runner ? 60f : Vitality.Max;
        public static int Plates(BotKind k) => k == BotKind.Heavy ? 2 : 0;
        public static float Pace(BotKind k) => k == BotKind.Runner ? 1.45f : k == BotKind.Heavy ? 0.8f : 1f;
        public static float KickFactor(BotKind k) => k == BotKind.Heavy ? 2f : 1f;
        /// <summary>À quelle distance d'un joueur il cherche à se tenir (m).</summary>
        public static float Stays(BotKind k) => k == BotKind.Runner ? 3f : k == BotKind.Marksman ? 32f : 9f;
        /// <summary>Arme avec laquelle il arrive ; soldat : pistolet, il cherchera mieux.</summary>
        public static WeaponId Arm(BotKind k) => k == BotKind.Runner ? WeaponId.Smg : k == BotKind.Marksman ? WeaponId.Sniper : k == BotKind.Heavy ? WeaponId.Shotgun : WeaponId.Pistol;
        /// <summary>Tenue (<see cref="OutfitPalette"/>) ; −1 : celle de son numéro.</summary>
        public static int Outfit(BotKind k) => k == BotKind.Runner ? 7 : k == BotKind.Marksman ? 1 : k == BotKind.Heavy ? 4 : -1;

        public static BotSkill Skill(BotKind k, BotLevel level = BotLevel.Normal)
        {
            var s = new BotSkill();
            if (k == BotKind.Runner) { s.FirstError = 6f; s.SettledError = 3f; s.BurstMin = 3; s.BurstMax = 6; s.Sight = 45f; }
            else if (k == BotKind.Marksman)
            {
                // Un tir rare et précis : on a le temps de se mettre à l'abri entre deux.
                s.Reaction = 1.5f; s.FirstError = 3f; s.SettledError = 0.7f; s.SettleSeconds = 4f; s.BurstMin = s.BurstMax = 1; s.PauseMin = 2.6f; s.PauseMax = 4f;
                s.Sight = 90f; s.SideSight = 25f; s.NoticeFar = 2f;
            }
            else if (k == BotKind.Heavy) { s.Reaction = 0.8f; s.BurstMin = 1; s.BurstMax = 2; s.PauseMin = 1f; s.HearDistance = 4f; }
            if (level == BotLevel.Easy) { Tune(s, 1.7f, 1.8f, 1.5f, 0.8f); s.Glare = 4f; }
            else if (level == BotLevel.Hard) { Tune(s, 0.65f, 0.6f, 0.7f, 1.15f); s.Glare = 2f; }
            return s;
        }

        static void Tune(BotSkill s, float slower, float wider, float calmer, float sight)
        {
            s.Reaction *= slower; s.NoticeNear *= slower; s.NoticeFar *= slower;
            s.FirstError *= wider; s.SettledError *= wider;
            s.SettleSeconds *= calmer; s.PauseMin *= calmer; s.PauseMax *= calmer;
            s.Sight *= sight; s.SideSight *= sight; s.HearShot *= sight;
        }
    }

    /// <summary>Priorités d'un bot (calculs purs).</summary>
    public static class BotNeeds
    {
        /// <summary>Allié à terre qu'il va relever, et bruit qu'il va voir avant de penser à autre chose (m).</summary>
        public const float RescueWithin = 25f, NoiseWithin = 25f;
        /// <summary>Il se soigne sous ce seuil, si personne ne lui a tiré dessus depuis un moment ; une fois par vie.</summary>
        public const float HealUnder = 40f, HealAfter = 3f, HealSeconds = 3f, HealTo = 80f;

        /// <summary>Il n'avance plus : moins que cela (m) pendant ce temps (s) ; détours avant d'être replacé, leur durée ; hors du sol, plus vite.</summary>
        public const float StillWithin = 0.6f, StuckAfter = 6f, ThereWithin = 2.5f, DetourSeconds = 2.5f, LostAfter = 1.5f;
        public const int Detours = 3;

        public static bool Heals(float health, bool already, float sinceHurt) => !already && health < HealUnder && sinceHurt > HealAfter;
    }
}
