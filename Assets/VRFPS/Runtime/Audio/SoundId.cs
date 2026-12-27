namespace VRFPS.Audio
{
    /// <summary>
    /// Identifiants des sons de la banque. Valeurs explicites : elles sont sérialisées dans SoundBank.asset,
    /// ne pas les renuméroter (ajouter les nouveaux sons à la fin de leur groupe avec une valeur libre).
    /// </summary>
    public enum SoundId
    {
        // Tirs (proches, avec écho des buttes) et versions lointaines (pour les tireurs éloignés).
        ShotPistol = 0, ShotRifle = 1, ShotShotgun = 2, ShotSniper = 3, ShotSmg = 4,
        ShotPistolFar = 10, ShotRifleFar = 11, ShotShotgunFar = 12, ShotSniperFar = 13, ShotSmgFar = 17,
        // Avec un silencieux : une seule version, qui porte peu.
        ShotPistolQuiet = 14, ShotRifleQuiet = 15, ShotSniperQuiet = 16,

        // Mécanique des armes.
        MagOutPistol = 20, MagInPistol = 21, SlideRelease = 22,
        MagOutRifle = 23, MagInRifle = 24, ChargingHandle = 25,
        ShellInsert = 26, PumpRack = 27,
        MagOutSniper = 28, MagInSniper = 29, BoltOpen = 30, BoltClose = 31,
        DryFire = 32, FireSelector = 33, CasingBrass = 34, CasingShell = 35,

        // Cibles et impacts.
        SteelDing = 40, TargetFall = 41, TargetRaise = 42, ImpactDirt = 43,
        /// <summary>Balle qui frôle la tête.</summary>
        BulletCrack = 44,
        /// <summary>Défi de 60 secondes : bip court, bip de départ, bip de fin.</summary>
        RangeBeep = 45, RangeGo = 46, RangeEnd = 47,

        // Bande du menu de la partie.
        MenuTape = 49,

        // Interface (menus en rond, viseurs, prise de l'arme).
        MenuOpen = 50, MenuClose = 51, MenuHover = 52, MenuSelect = 53, MenuDenied = 54,
        OpticAttach = 55, OpticDetach = 56, WeaponGrab = 57, WeaponRelease = 58, Confirm = 59,

        // Comptoir du magasin.
        Stamp = 90, TicketPrint = 91,
        // Établi de peinture : tapis qui avance, jet de peinture, cuve fermée.
        BeltRun = 92, PaintSpray = 93, TankShut = 94,
        // Feuille des touches : stylo qui raye ou écrit, pinceau du correcteur.
        PenStroke = 95, Corrector = 96,
        /// <summary>Cassette ramassée : la caméra grésille.</summary>
        TapeBurst = 97,

        // Ambiance.
        WindLoop = 60, BirdCall = 61, FootstepGravel = 62,
        DogBark = 63, CrowCall = 64, DistantBattle = 65, NightLoop = 66, RainLoop = 67,
        /// <summary>Volée d'oiseaux qui part.</summary>
        WingBurst = 68,

        // Portes et fenêtres.
        DoorOpen = 70, DoorClose = 71, GlassBreak = 72, WoodBreak = 73,
        /// <summary>Armoire électrique qui saute.</summary>
        PowerCut = 74,

        // Ciel : avions, combat aérien, chute.
        JetPass = 80, PlaneDrone = 81, AirGuns = 82, Explosion = 83, FireLoop = 84, Thunder = 85,
    }
}
