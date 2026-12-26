namespace VRFPS.Core
{
    public enum HandSide : byte { Left, Right }
    public enum GripPart : byte { None, Grip, Barrel, Free }
    /// <summary>None = mires de l'arme. Valeurs envoyées sur le réseau : n'ajouter qu'à la fin.</summary>
    public enum Optic : byte { None, RedDot, Holo, Scope4x, Scope8x, NightVision, Thermal,
        /// <summary>Silencieux : pris, porté et rangé comme un viseur, mais vissé au bout du canon (<see cref="WeaponState.Suppressed"/>).</summary>
        Suppressor,
        /// <summary>Accessoires de côté (<see cref="WeaponState.Side"/>) : un seul à la fois, en plus du viseur et du silencieux. Envoyé sur le réseau : ajouter à la fin.</summary>
        Flashlight, Laser }
    /// <summary>Où un accessoire se fixe sur une arme : sur le rail du dessus, au bout du canon, sur le côté du garde-main.</summary>
    public enum MountPlace : byte { Rail, Muzzle, Side }
    /// <summary>Safe = cran de sécurité du sélecteur A (ajouté en dernier : les octets déjà publiés ne bougent pas).</summary>
    public enum FireMode : byte { Semi, Burst, Auto, Safe }
    public enum WeaponId : byte { Pistol, Rifle, Shotgun, Sniper, Smg, Dmr, Carbine }
    /// <summary>Type de munition : un bac par type ; plusieurs armes pourront partager un type.</summary>
    /// <summary>
    /// Sorte de chargeur (ou de cartouche à l'unité pour les quatre premières). Plusieurs chargeurs peuvent prendre la même cartouche
    /// (<see cref="WeaponCatalog.RoundOf"/>), et une arme plusieurs chargeurs (<see cref="WeaponCatalog.Accepts"/>). Envoyé sur le réseau : ajouter à la fin.
    /// </summary>
    public enum AmmoType : byte { Pistol9, Rifle556, Shell12, Sniper308, Smg9, RifleShort, RifleDrum }
    /// <summary>Alimentation : chargeur amovible, ou tube chargé cartouche par cartouche (fusil à pompe).</summary>
    public enum FeedKind : byte { DetachableMag, TubeShells }
    /// <summary>Où se trouve un chargeur.</summary>
    public enum MagLocation : byte { InWeapon, Chest, Hand, Dropped, Bag }
    /// <summary>Réel (par défaut) : dotation limitée ; créatif : chargeurs infinis, rechargement quand même obligatoire.</summary>
    public enum GameMode : byte { Real, Creative }
    /// <summary>Sort des chargeurs lâchés au sol (réglage de l'hôte) : restent, disparaissent tout de suite, ou après un délai.</summary>
    public enum DroppedMagRule : byte { Stay, VanishNow, VanishAfter }
    /// <summary>Où se trouve une arme : en main, dans un étui (dos gauche / droit, cuisse), en réserve (menu X) ou au sol.</summary>
    public enum WeaponLocation : byte { HandLeft, HandRight, BackLeft, BackRight, Thigh }
    /// <summary>Qui a créé un objet (et choisi son numéro) : son propriétaire, ou l'hôte.</summary>
    public enum ItemCreator : byte { Owner, Host }
}
