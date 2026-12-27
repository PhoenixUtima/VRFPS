using UnityEngine;
using VRFPS.Core;

namespace VRFPS.Weapons
{
    /// <summary>Points de repère d'un modèle d'arme (sur chaque prefab d'arme).</summary>
    public class WeaponView : MonoBehaviour
    {
        public WeaponId Id;
        /// <summary>Numéro de l'exemplaire affiché (posé à l'exécution par celui qui crée la copie).</summary>
        [System.NonSerialized] public ItemId Item;
        public Transform GripPoint;
        public Transform BarrelPoint;
        public Transform Muzzle;
        public Transform RailStart;
        public Transform RailEnd;
        /// <summary>Face d'appui d'une lampe ou d'un laser ; l'accessoire s'étend vers son +X.</summary>
        public Transform SidePoint;
        [Tooltip("Sélecteur de tir, ou sûreté.")]
        public FireSelector Selector;
        [Tooltip("Volet de la fenêtre d'éjection, s'il y en a un.")]
        public PortCover Cover;
        public GameObject IronSights;
        /// <summary>Zones qui épousent la poignée et le garde-main : on n'attrape que si la paume les touche.</summary>
        public Collider GripZone;
        public Collider BarrelZone;
        /// <summary>Enveloppe (E12) : pavés qui épousent l'arme, repère de l'arme, sans marge (générés avec le prefab).</summary>
        public Bounds[] BodyParts;
        public GameObject MuzzleFlash;
        /// <summary>Face avant de la queue de détente, là où se pose la pulpe de l'index.</summary>
        public Transform TriggerPoint;
        /// <summary>Pose crosse calée sur cette poignée (générée avec le prefab).</summary>
        public CrosseFit HandFit;

        [System.Serializable]
        public struct GripForm { public Mesh Mesh; public CrosseFit Fit; }
        /// <summary>Autres poignées (GripShape 1, 2, 3) : le corps entier avec cette poignée, et la main calée dessus. Vide : une seule forme.</summary>
        public GripForm[] GripForms = new GripForm[0];
        public MeshFilter GripBody;
        /// <summary>Dessous du garde-main, juste devant la main qui soutient ; zéro : pas de petite poignée ici.</summary>
        public Vector3 ForeAt;
        /// <summary>
        /// Entrée du puits de chargeur : up = sens d'insertion (vers l'intérieur de l'arme), right = avant du chargeur.
        /// Null pour le fusil à pompe (tube).
        /// </summary>
        public Transform MagWell;
        /// <summary>Zone (déclencheur) autour de la partie visible du chargeur, où la main le saisit pour le sortir.</summary>
        public Collider MagZone;
        /// <summary>Chargeur engagé de l'arme (maillage à part), caché quand aucun chargeur n'est engagé.</summary>
        public GameObject Magazine;
        /// <summary>Autres chargeurs que l'arme peut porter (tambour, petit chargeur), un modèle chacun, éteints.</summary>
        public MagazineVariant[] OtherMagazines = new MagazineVariant[0];

        [System.Serializable]
        public struct MagazineVariant { public AmmoType Type; public GameObject Model; }

        /// <summary>Le chargeur qu'on voit dans l'arme ; à défaut, celui d'origine.</summary>
        public GameObject ShownMagazine
        {
            get
            {
                foreach (var o in OtherMagazines) if (o.Model && o.Model.activeSelf) return o.Model;
                return Magazine;
            }
        }

        /// <summary>Montre le chargeur engagé, ou aucun (null).</summary>
        public void ShowMagazine(AmmoType? type)
        {
            bool other = false;
            foreach (var o in OtherMagazines)
            {
                if (!o.Model) continue;
                bool on = type == o.Type;
                other |= on;
                if (o.Model.activeSelf != on) o.Model.SetActive(on);
            }
            bool own = type.HasValue && !other;
            if (Magazine && Magazine.activeSelf != own) Magazine.SetActive(own);
        }

        /// <summary>Balles visibles par la bande transparente du chargeur engagé.</summary>
        public void ShowRounds(int rounds)
        {
            var mag = ShownMagazine;
            if (!mag || !mag.activeSelf) return;
            if (mag != _windowOf) { _windowOf = mag; _window = mag.GetComponentInChildren<MagazineWindow>(true); }
            if (_window) _window.Show(rounds);
        }
        GameObject _windowOf;
        MagazineWindow _window;

        /// <summary>Surbrillance de l'entrée du puits (Holo), allumée quand un chargeur compatible approche.</summary>
        public GameObject MagWellGlow;

        /// <summary>
        /// Pièce qui recule (glissière du pistolet ; nulle pour les autres armes pour l'instant), au repos à l'origine :
        /// pose = <see cref="ActionAxis"/> × course.
        /// </summary>
        public Transform ActionMoving;

        /// <summary>
        /// Canon basculant du pistolet (étape 2) : enfant de l'arme (pas de la glissière), pivot près de la bouche ;
        /// posé d'après la course par <see cref="VRFPS.Core.BarrelTilt"/>. Nul pour les autres armes.
        /// </summary>
        public Transform TiltingBarrel;
        /// <summary>Position locale de repos de <see cref="TiltingBarrel"/> (son pivot).</summary>
        public Vector3 BarrelRest;
        /// <summary>Direction du recul de la pièce, dans le repère de l'arme (normalisée).</summary>
        public Vector3 ActionAxis = Vector3.back;
        /// <summary>
        /// Zone où la main libre attrape la pièce mobile, portée par elle. Les autres colliders du même objet en font
        /// partie (verrou : levier et manchon arrière), voir <see cref="ActionDistance"/>.
        /// </summary>
        public Collider ActionZone;
        /// <summary>
        /// Verrou (fusil de précision, E9) : levier et corps du verrou, enfant de <see cref="ActionMoving"/>, pivot sur
        /// l'axe du canon ; levée = rotation sur z (vers le haut, côté droit). Nul pour les autres armes.
        /// </summary>
        public Transform BoltLift;
        /// <summary>
        /// Levier d'armement (fusil d'assaut, E10) : <see cref="ActionMoving"/> ne suit que la main ; au tir et culasse
        /// bloquée, seule la culasse vue dans la fenêtre (<see cref="EjectionBolt"/>) recule.
        /// </summary>
        public bool HandleStaysForward;
        /// <summary>
        /// Fenêtre où l'on glisse une cartouche à la main (E11), côté droit ; null pour le fusil à pompe (il a sa fenêtre
        /// de chargement).
        /// </summary>
        public Transform ChamberPort;
        /// <summary>Balle dans la chambre (fixe, dans le canon), montrée quand on entrouvre la glissière (contrôle de chambre).</summary>
        public GameObject ChamberRound;
        /// <summary>
        /// Pistolet : centre du poing de la main de soutien, sous le talon de la poignée (pose
        /// <see cref="VRFPS.Core.HandPoseSnap.UnderGrip"/>). Nul : la main de soutien se colle au garde-main.
        /// </summary>
        public Transform SupportHold;
        /// <summary>
        /// Fenêtre de chargement du tube (fusil à pompe), sous la boîte de culasse : up = sens d'entrée de la cartouche.
        /// Nulle pour les armes à chargeur.
        /// </summary>
        public Transform LoadingPort;
        /// <summary>
        /// Armes longues : repère fixe de la fenêtre d'éjection (côté droit), origine à l'arrière de la fenêtre. La culasse
        /// qu'on y voit est son enfant <see cref="EjectionBoltBody"/>.
        /// </summary>
        public Transform EjectionBolt;
        /// <summary>
        /// Culasse vue par la fenêtre, enfant de <see cref="EjectionBolt"/> : recule de la course par translation (ses
        /// détails ne se tassent pas) ; celle du précision tourne aussi avec le levier, autour de l'axe du canon.
        /// </summary>
        public Transform EjectionBoltBody;
        /// <summary>
        /// Pose de repos de <see cref="ChamberRound"/> (armes longues) : au contrôle de chambre, la balle se tient un jour
        /// devant la face de la culasse (<see cref="VRFPS.Core.EjectionPort.RoundShift"/>).
        /// </summary>
        public Vector3 ChamberRoundRest;
        /// <summary>Longueur de la fenêtre d'éjection (m).</summary>
        public float EjectionPortLength;

        /// <summary>Silencieux vissé sur cette arme affichée, viseur posé sur son rail ; null sans.</summary>
        [System.NonSerialized] public VRFPS.Sights.OpticView Suppressor, Sight, Side;
        Vector3? _muzzleRest;

        /// <summary>Bout du canon nu (repère de l'arme) : là où se visse un silencieux.</summary>
        public Vector3 BarrelEnd => _muzzleRest ?? Muzzle.localPosition;

        /// <summary>Visse (ou retire, null) ce silencieux : les balles partent de son bout.</summary>
        public void Screw(VRFPS.Sights.OpticView suppressor)
        {
            _muzzleRest = BarrelEnd;
            Suppressor = suppressor;
            Muzzle.localPosition = BarrelEnd + Vector3.forward * (suppressor ? suppressor.TubeLength : 0f);
            if (!suppressor) return;
            suppressor.transform.SetParent(transform, false);
            suppressor.transform.localPosition = BarrelEnd;
            suppressor.transform.localRotation = Quaternion.identity;
        }

        /// <summary>Fixe (ou retire, null) cette lampe ou ce laser sur le côté.</summary>
        public void Fix(VRFPS.Sights.OpticView side)
        {
            Side = side;
            if (!side) return;
            var at = MountPose(side.Type, 0f);
            side.transform.SetParent(transform, false);
            side.transform.localPosition = at.position;
            side.transform.localRotation = at.rotation;
        }

        /// <summary>Où cet accessoire se fixe (repère de l'arme) : sur le rail à cette position, au bout du canon, ou sur le côté.</summary>
        public Pose MountPose(VRFPS.Core.Optic optic, float railPos)
        {
            switch (VRFPS.Core.OpticRules.PlaceOf(optic))
            {
                case VRFPS.Core.MountPlace.Muzzle: return new Pose(BarrelEnd, Quaternion.identity);
                case VRFPS.Core.MountPlace.Side: return SidePoint ? new Pose(SidePoint.localPosition, SidePoint.localRotation) : new Pose(BarrelEnd, Quaternion.identity);
                default: return new Pose(VRFPS.Sights.OpticMount.RailLocalPosition(this, railPos), Quaternion.identity);
            }
        }

        /// <summary>Crosse d'épaule : l'arme dépasse d'au moins cette longueur derrière sa poignée (m) ; le pistolet, non.</summary>
        const float StockLength = 0.15f;

        /// <summary>
        /// Plaque de couche d'une arme longue, tirée de son enveloppe (<see cref="BodyParts"/>) : centre de la face arrière
        /// (monde) et demi-hauteur. Faux pour une arme sans crosse d'épaule.
        /// </summary>
        public bool TryGetButt(out Vector3 butt, out float halfHeight)
        {
            butt = default;
            halfHeight = 0f;
            if (BodyParts == null || BodyParts.Length == 0 || !GripPoint) return false;
            var rear = BodyParts[0];
            foreach (var b in BodyParts) if (b.min.z < rear.min.z) rear = b;
            if (transform.InverseTransformPoint(GripPoint.position).z - rear.min.z < StockLength) return false;
            butt = transform.TransformPoint(new Vector3(rear.center.x, rear.center.y, rear.min.z));
            halfHeight = rear.extents.y;
            return true;
        }

        /// <summary>Distance paume → la plus proche des zones de la pièce mobile (∞ sans zone).</summary>
        public float ActionDistance(Vector3 palm)
        {
            if (!ActionZone) return float.PositiveInfinity;
            float best = float.PositiveInfinity;
            foreach (var c in ActionZone.GetComponents<Collider>())
                if (c.enabled) best = Mathf.Min(best, SurfaceDistance(c, palm));
            return best;
        }

        /// <summary>Distance paume → surface de la zone (0 si la paume est dedans).</summary>
        public static float SurfaceDistance(Collider zone, Vector3 palm) =>
            zone ? Vector3.Distance(zone.ClosestPoint(palm), palm) : float.PositiveInfinity;
    }
}
