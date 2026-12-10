using Unity.Netcode.Components;
using UnityEngine;
using VRFPS.Weapons;

namespace VRFPS.Net
{
    /// <summary>Construit le contenu du prefab joueur (utilisé par l'éditeur et par les tests).</summary>
    public static class PlayerPrefabFactory
    {
        public static void Populate(GameObject root)
        {
            var avatar = root.AddComponent<PlayerAvatar>();
            root.AddComponent<PlayerLoadout>();
            root.AddComponent<PlayerMagazines>();
            root.AddComponent<WeaponRig>();
            root.AddComponent<VRFPS.Player.BodyHeight>(); // taille mesurée une fois : étuis, plastron et avatar la lisent
            root.AddComponent<HolsterRig>();
            root.AddComponent<ChestRig>();
            root.AddComponent<ShellBandolier>();
            root.AddComponent<LooseRounds>();
            root.AddComponent<MagWellHands>();
            root.AddComponent<ActionGrip>();
            root.AddComponent<ManeuverSounds>();
            root.AddComponent<ActionAnimator>();
            root.AddComponent<WeaponFiring>();
            root.AddComponent<VRFPS.Sights.OpticMount>();
            root.AddComponent<VRFPS.Sights.RailMount>();
            root.AddComponent<VRFPS.Sights.SightTuning>();
            root.AddComponent<VRFPS.Sights.PlayerHeat>();
            root.AddComponent<VRFPS.Player.PlayerBag>();
            root.AddComponent<VRFPS.Player.HandInteraction>();
            root.AddComponent<VRFPS.Player.CasingHands>();
            root.AddComponent<VRFPS.Player.MenuHands>();
            root.AddComponent<VRFPS.Sights.OpticDrops>();
            root.AddComponent<VRFPS.Player.ScreenPointer>();
            root.AddComponent<VRFPS.UI.AimHud>();
            root.AddComponent<VRFPS.UI.ShellCounter>();

            avatar.Head = Tracked(root.transform, "Head");
            avatar.HeadVisual = Visual(avatar.Head, "HeadVisual", PrimitiveType.Cube,
                new Vector3(0.18f, 0.22f, 0.22f), new Vector3(0f, 0f, -0.05f));
            avatar.LeftHand = Tracked(root.transform, "LeftHand");
            avatar.RightHand = Tracked(root.transform, "RightHand");
            avatar.LeftGrip = GripFrame(avatar.LeftHand, "LeftGrip");
            avatar.RightGrip = GripFrame(avatar.RightHand, "RightGrip");
            // Mains gantées articulées, placées dans le repère de prise ; flexion des doigts synchronisée.
            root.AddComponent<VRFPS.Player.Hands.HandPoseSync>();
            VRFPS.Player.Hands.HandVisual.Create(avatar.LeftGrip, VRFPS.Core.HandSide.Left);
            VRFPS.Player.Hands.HandVisual.Create(avatar.RightGrip, VRFPS.Core.HandSide.Right);
            // Corps de soldat posé d'après la tête, les étuis et les gants (pièces créées à l'exécution).
            var body = root.AddComponent<PlayerBody>();
            root.AddComponent<VRFPS.Combat.PlayerHealth>();
#if UNITY_EDITOR
            body.LoadMeshesFromAssets();
#endif
        }

        static Transform GripFrame(Transform hand, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(hand, false);
            t.localRotation = Quaternion.Euler(PlayerAvatar.GripEuler);
            return t;
        }

        static Transform Tracked(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var nt = go.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.InLocalSpace = false;
            nt.Interpolate = true;
            return go.transform;
        }

        static GameObject Visual(Transform parent, string name, PrimitiveType type, Vector3 scale, Vector3 localPos)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            return go;
        }
    }
}
