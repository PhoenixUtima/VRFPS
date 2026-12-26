using System.IO;
using System.Reflection;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using VRFPS.Net;
using VRFPS.Weapons;

namespace VRFPS.EditorTools
{
    /// <summary>Génère les prefabs du projet. Batch : -executeMethod VRFPS.EditorTools.PrefabBuilder.BuildAll</summary>
    public static class PrefabBuilder
    {
        public const string PrefabDir = "Assets/VRFPS/Prefabs";
        public const string PlayerPath = PrefabDir + "/Player.prefab";
        public const string BotPath = PrefabDir + "/Bot.prefab";
        public const string DroppedPath = PrefabDir + "/DroppedWeapon.prefab";
        public const string DroppedOpticPath = PrefabDir + "/DroppedOptic.prefab";
        public const string DroppedMagPath = PrefabDir + "/Ammo/DroppedMagazine.prefab";

        public static void BuildAll()
        {
            RoundMeshes.Reset();
            HeldModelsBuilder.Build(); // grenades, soins, marteau, planche
            CityKitBuilder.Build(); // fenêtres, volets, balcons… de la ville
            FxBuilder.BuildAll(); // effets (particules, douilles, marques) : Prefabs/Fx, Resources/VRFPS/FxLibrary
            var weapons = WeaponPrefabBuilder.BuildAll();
            var optics = OpticPrefabBuilder.BuildAll();
            FighterMeshes.Build(); // combattants articulés, avant les prefabs qui les portent
            BodyMeshBuilder.BuildMeshes(); // maillages du corps (Meshes/Body), chargés par PlayerBody dans BuildPlayer
            BuildPlayer(weapons, optics);
            BuildBot(weapons);
            AssetDatabase.SaveAssets();
            Debug.Log("[VRFPS] prefabs OK");
        }

        public static GameObject BuildPlayer(WeaponView[] weapons, VRFPS.Sights.OpticView[] optics)
        {
            var root = new GameObject("Player");
            root.AddComponent<NetworkObject>();
            PlayerPrefabFactory.Populate(root);
            root.GetComponent<WeaponRig>().Prefabs = weapons;
            root.GetComponent<VRFPS.Sights.OpticMount>().Prefabs = optics;
            var holo = Materials.WithShader("Holo", "VRFPS/Holo");
            root.GetComponent<VRFPS.Player.MenuHands>().PanelMaterial = Materials.WithShader("MenuPanel", "VRFPS/Panel");
            root.GetComponent<VRFPS.Sights.RailMount>().GhostMaterial = holo;
            root.GetComponent<VRFPS.UI.AimHud>().OverlayMaterial = AimHudOverlay();
            root.GetComponent<HolsterRig>().ThighHolster = WeaponPrefabBuilder.BuildThighHolster();
            var chest = root.GetComponent<ChestRig>();
            chest.Plate = WeaponPrefabBuilder.BuildChestPlate();
            chest.Pouch = WeaponPrefabBuilder.BuildPouch();
            root.GetComponent<VRFPS.Player.PlayerBag>().BagPrefab = WeaponPrefabBuilder.BuildBag();
            var belt = root.GetComponent<ShellBandolier>();
            belt.Belt = WeaponPrefabBuilder.BuildBandolier();
            belt.Shell = WeaponPrefabBuilder.BuildShell();
            var loose = root.GetComponent<LooseRounds>();
            loose.Rounds = new GameObject[4];
            foreach (var t in new[] { VRFPS.Core.AmmoType.Pistol9, VRFPS.Core.AmmoType.Rifle556, VRFPS.Core.AmmoType.Sniper308, VRFPS.Core.AmmoType.Shell12 })
                loose.Rounds[(int)t] = WeaponPrefabBuilder.BuildLooseRound(t);
            chest.MagazinePrefabs = new MagazineView[System.Enum.GetValues(typeof(VRFPS.Core.AmmoType)).Length];
            foreach (VRFPS.Core.AmmoType t in System.Enum.GetValues(typeof(VRFPS.Core.AmmoType)))
                if (t != VRFPS.Core.AmmoType.Shell12)
                chest.MagazinePrefabs[(int)t] = WeaponPrefabBuilder.BuildMagazine(t);
            root.GetComponent<PlayerLoadout>().DroppedPrefab = BuildDropped();
            root.GetComponent<VRFPS.Sights.OpticDrops>().DroppedPrefab = BuildDroppedOptic();
            root.GetComponent<PlayerMagazines>().DroppedPrefab = BuildDroppedMagazine();
            VRFPS.Player.Hands.GloveAssets.SaveAndAssign(root); // matériau, texture et maillages des gants
            HandSkins.Assign(root); // gant fait dans Blender
            var body = root.GetComponent<PlayerBody>(); // maillages déjà chargés par la fabrique (Meshes/Body)
            body.Outfit = BodyOutfit;
            body.Gear = BodyGear;
            return Save(root, PlayerPath);
        }

        /// <summary>Tenue du corps : toile tramée blanche, teintée par <see cref="PlayerBody.OutfitColor"/> (kaki par défaut).</summary>
        public static Material BodyOutfit => Materials.Textured("BodyOutfit", "Camo", 0.8f, Color.white, normalScale: 0.6f);
        /// <summary>Équipement du corps (casque, gilet, coudières, bottes) : polymère sombre.</summary>
        public static Material BodyGear => Materials.Textured("BodyGear", "Cordura", 0.16f, new Color(0.30f, 0.29f, 0.25f), normalScale: 0.7f);

        /// <summary>
        /// Police du HUD de visée dessinée par-dessus tout : matériau de la police par défaut avec le shader Overlay,
        /// enregistré pour être inclus dans la build (même GUID d'une génération à l'autre).
        /// </summary>
        static Material AimHudOverlay()
        {
            const string path = "Assets/VRFPS/Materials/AimHudOverlay.mat";
            var font = TMPro.TMP_Settings.defaultFontAsset;
            var fresh = new Material(font.material) { shader = Shader.Find("TextMeshPro/Mobile/Distance Field Overlay"), name = "AimHudOverlay" };
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!existing) { AssetDatabase.CreateAsset(fresh, path); return fresh; }
            EditorUtility.CopySerialized(fresh, existing);
            Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        /// <summary>Arme lâchée au sol : objet réseau physique (simulé par l'hôte).</summary>
        static VRFPS.Sights.DroppedOptic BuildDroppedOptic()
        {
            var go = new GameObject("DroppedOptic");
            go.AddComponent<NetworkObject>();
            VRFPS.Sights.DroppedOptic.Configure(go);
            return Save(go, DroppedOpticPath).GetComponent<VRFPS.Sights.DroppedOptic>();
        }

        /// <summary>Bot : place au sol suivie par le réseau, corps et gants des joueurs sous « Visual » (posés par <see cref="VRFPS.Combat.Bot"/>).</summary>
        static void BuildBot(WeaponView[] weapons)
        {
            var root = new GameObject("Bot");
            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<Unity.Netcode.Components.NetworkTransform>();
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.SyncRotAngleX = nt.SyncRotAngleY = nt.SyncRotAngleZ = false;
            nt.Interpolate = true;
            var bot = root.AddComponent<VRFPS.Combat.Bot>();
            bot.WeaponPrefabs = weapons;
            bot.Visual = new GameObject("Visual").transform;
            bot.Visual.SetParent(root.transform, false);
            VRFPS.Player.Hands.HandVisual.Create(bot.Visual, VRFPS.Core.HandSide.Left);
            VRFPS.Player.Hands.HandVisual.Create(bot.Visual, VRFPS.Core.HandSide.Right);
            VRFPS.Player.Hands.GloveAssets.SaveAndAssign(root);
            HandSkins.Assign(root); // gant fait dans Blender
            var body = bot.Visual.gameObject.AddComponent<PlayerBody>();
            body.LoadMeshesFromAssets();
            body.Outfit = BodyOutfit;
            body.Gear = BodyGear;
            Save(root, BotPath);
        }

        static DroppedWeapon BuildDropped()
        {
            var go = new GameObject("DroppedWeapon");
            go.AddComponent<NetworkObject>();
            DroppedWeapon.Configure(go);
            return Save(go, DroppedPath).GetComponent<DroppedWeapon>();
        }

        /// <summary>Chargeur lâché au sol : objet réseau physique (simulé par l'hôte).</summary>
        static DroppedMagazine BuildDroppedMagazine()
        {
            var go = new GameObject("DroppedMagazine");
            go.AddComponent<NetworkObject>();
            DroppedMagazine.Configure(go);
            return Save(go, DroppedMagPath).GetComponent<DroppedMagazine>();
        }

        internal static GameObject Save(GameObject root, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            StampNetworkHash(prefab);
            return prefab;
        }
    
        /// <summary>
        /// En batch, NGO ne calcule pas l'identifiant réseau du prefab avant la sauvegarde :
        /// on appelle son OnValidate puis on réenregistre, pour que la valeur sur disque soit correcte.
        /// </summary>
        static void StampNetworkHash(GameObject prefab)
        {
            var no = prefab.GetComponent<NetworkObject>();
            if (!no) return;
            StampHash(no);
            AssetDatabase.SaveAssetIfDirty(prefab);
        }

        /// <summary>Calcule l'identifiant réseau (prefab, ou objet d'une scène déjà enregistrée).</summary>
        internal static void StampHash(NetworkObject no)
        {
            typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(no, null);
            EditorUtility.SetDirty(no);
        }
    }
}
