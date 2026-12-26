using UnityEngine;
using VRFPS.Core;
using VRFPS.Sights;
using VRFPS.Weapons;

namespace VRFPS.Tests
{
    /// <summary>Armes et viseurs minimaux (sans prefabs générés) branchés sur un prefab joueur de test.</summary>
    public static class TestTemplates
    {
        static Material _reflex;
        /// <summary>Matériau partagé des vitres de test (point rouge / holo).</summary>
        public static Material ReflexMaterial =>
            _reflex ? _reflex : (_reflex = new Material(Shader.Find("VRFPS/ReflexSight")) { name = "TestReflex" });

        static Transform Child(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        /// <summary>Crée les modèles (à détruire en fin de test) et les assigne au prefab joueur.</summary>
        public static GameObject Create(GameObject playerPrefab)
        {
            var templates = new GameObject("Templates");
            templates.transform.position = new Vector3(0f, -100f, 0f);
            Object.DontDestroyOnLoad(templates);
            var rig = playerPrefab.GetComponent<WeaponRig>();
            for (int i = 0; i < WeaponCatalog.All.Count; i++)
            {
                var go = new GameObject(((WeaponId)i).ToString());
                go.transform.SetParent(templates.transform, false);
                var v = go.AddComponent<WeaponView>();
                v.Id = (WeaponId)i;
                v.GripPoint = Child(go.transform, "Grip", Vector3.zero);
                v.BarrelPoint = Child(go.transform, "Barrel", new Vector3(0f, 0.05f, 0.3f));
                v.Muzzle = Child(go.transform, "Muzzle", new Vector3(0f, 0.06f, 0.8f));
                v.RailStart = Child(go.transform, "RailStart", new Vector3(0f, 0.08f, -0.06f));
                v.RailEnd = Child(go.transform, "RailEnd", new Vector3(0f, 0.08f, 0.14f));
                v.IronSights = Child(go.transform, "Irons", Vector3.zero).gameObject;
                var gz = Child(go.transform, "GripZone", Vector3.zero).gameObject.AddComponent<CapsuleCollider>();
                gz.isTrigger = true; gz.radius = 0.03f; gz.height = 0.12f;
                var bz = Child(go.transform, "BarrelZone", new Vector3(0f, 0.05f, 0.3f)).gameObject.AddComponent<CapsuleCollider>();
                bz.isTrigger = true; bz.radius = 0.035f; bz.height = 0.2f; bz.direction = 2;
                v.GripZone = gz; v.BarrelZone = bz;
                if ((WeaponId)i != WeaponId.Shotgun)
                {
                    v.MagWell = Child(go.transform, "MagWell", new Vector3(0f, -0.05f, 0.05f));
                    v.MagWell.localRotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
                    v.Magazine = Child(go.transform, "Magazine", Vector3.zero).gameObject;
                    v.MagWellGlow = Child(v.MagWell, "MagWellGlow", Vector3.zero).gameObject;
                    v.MagWellGlow.SetActive(false);
                    var mz = Child(go.transform, "MagZone", new Vector3(0f, -0.09f, 0.05f)).gameObject.AddComponent<BoxCollider>();
                    mz.isTrigger = true; mz.size = new Vector3(0.04f, 0.08f, 0.06f);
                    v.MagZone = mz;
                }
                if ((WeaponId)i == WeaponId.Pistol)
                {
                    v.ActionMoving = Child(go.transform, "Slide", Vector3.zero);
                    var az = Child(v.ActionMoving, "ActionZone", new Vector3(0f, 0.07f, -0.04f)).gameObject.AddComponent<BoxCollider>();
                    az.isTrigger = true; az.size = new Vector3(0.03f, 0.03f, 0.05f);
                    v.ActionZone = az;
                    v.ChamberRound = Child(go.transform, "ChamberRound", new Vector3(0f, 0.06f, 0.02f)).gameObject;
                    v.ChamberRound.SetActive(false);
                    v.ChamberPort = Child(go.transform, "ChamberPort", new Vector3(0.03f, 0.06f, 0.02f));
                    v.SupportHold = Child(go.transform, "SupportHold", new Vector3(0f, -0.09f, -0.03f));
                }
                if ((WeaponId)i == WeaponId.Shotgun)
                {
                    // Pompe (E8) : la zone et le repère du canon la suivent ; fenêtre de chargement sous la culasse.
                    v.ActionMoving = Child(go.transform, "Pump", Vector3.zero);
                    v.ActionAxis = Vector3.back;
                    v.BarrelPoint.SetParent(v.ActionMoving, false);
                    bz.transform.SetParent(v.ActionMoving, false);
                    v.LoadingPort = Child(go.transform, "LoadingPort", new Vector3(0f, 0.03f, 0.09f));
                    v.EjectionBolt = Child(go.transform, "EjectionBolt", new Vector3(0.016f, 0.07f, 0.015f));
                    v.EjectionBoltBody = Child(v.EjectionBolt, "BoltBody", Vector3.zero);
                    v.EjectionPortLength = 0.05f;
                    v.ChamberRound = Child(go.transform, "ChamberRound", new Vector3(0.007f, 0.07f, 0.04f)).gameObject;
                    v.ChamberRound.SetActive(false);
                    v.ChamberRoundRest = v.ChamberRound.transform.localPosition;
                }
                if (((WeaponId)i).Family() == WeaponId.Rifle || (WeaponId)i == WeaponId.Smg)
                {
                    // Levier d'armement en T (E10) : il ne suit que la main ; la culasse vue dans la fenêtre suit tout.
                    v.ActionMoving = Child(go.transform, "ChargingHandle", Vector3.zero);
                    v.ActionAxis = Vector3.back;
                    v.HandleStaysForward = true;
                    var az = Child(v.ActionMoving, "ActionZone", new Vector3(0f, 0.09f, -0.105f)).gameObject.AddComponent<BoxCollider>();
                    az.isTrigger = true; az.size = new Vector3(0.045f, 0.025f, 0.03f);
                    v.ActionZone = az;
                    v.EjectionBolt = Child(go.transform, "EjectionBolt", new Vector3(0.0125f, 0.075f, 0.001f));
                    v.EjectionBoltBody = Child(v.EjectionBolt, "BoltBody", Vector3.zero);
                    v.EjectionPortLength = 0.058f;
                    v.ChamberRound = Child(go.transform, "ChamberRound", new Vector3(0.007f, 0.075f, 0.03f)).gameObject;
                    v.ChamberRound.SetActive(false);
                    v.ChamberRoundRest = v.ChamberRound.transform.localPosition;
                    v.ChamberPort = Child(go.transform, "ChamberPort", new Vector3(0.03f, 0.075f, 0.03f));
                }
                if ((WeaponId)i == WeaponId.Sniper)
                {
                    // Verrou (E9) : le verrou recule, le levier (BoltLift, pivot sur l'axe du canon) tourne ; zone sur la boule.
                    v.ActionMoving = Child(go.transform, "Bolt", Vector3.zero);
                    v.ActionAxis = Vector3.back;
                    v.BoltLift = Child(v.ActionMoving, "BoltLift", new Vector3(0f, 0.06f, -0.08f));
                    var az = Child(v.BoltLift, "ActionZone", new Vector3(0.04f, -0.02f, -0.01f)).gameObject.AddComponent<BoxCollider>();
                    az.isTrigger = true; az.size = new Vector3(0.04f, 0.04f, 0.04f);
                    v.ActionZone = az;
                    // Manchon arrière (sur l'axe, 5 cm derrière le pivot) : prenable aussi.
                    var shroud = az.gameObject.AddComponent<BoxCollider>();
                    shroud.isTrigger = true; shroud.center = new Vector3(-0.04f, 0.02f, -0.04f); shroud.size = new Vector3(0.03f, 0.03f, 0.04f);
                    v.EjectionBolt = Child(go.transform, "EjectionBolt", new Vector3(0.016f, 0.07f, -0.03f));
                    v.EjectionBoltBody = Child(v.EjectionBolt, "BoltBody", Vector3.zero);
                    v.EjectionPortLength = 0.07f;
                    v.ChamberRound = Child(go.transform, "ChamberRound", new Vector3(0.007f, 0.06f, 0f)).gameObject;
                    v.ChamberRound.SetActive(false);
                    v.ChamberRoundRest = v.ChamberRound.transform.localPosition;
                }
                rig.Prefabs[i] = v;
            }
            var belt = playerPrefab.GetComponent<ShellBandolier>();
            if (belt)
            {
                belt.Belt = Child(templates.transform, "Bandolier", Vector3.zero).gameObject;
                for (int i = 0; i < BandolierLayout.Capacity; i++) Child(belt.Belt.transform, "Loop" + i, new Vector3(-0.07f + i * 0.02f, 0f, 0.01f));
                belt.Shell = Child(templates.transform, "Shell", Vector3.zero).gameObject;
            }
            var loose = playerPrefab.GetComponent<LooseRounds>();
            if (loose)
            {
                // Cartouches à l'unité (E11) : corps physique simple par munition.
                loose.Rounds = new GameObject[4];
                foreach (var t in new[] { AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.Sniper308, AmmoType.Shell12 })
                {
                    var r = Child(templates.transform, "Round " + t, Vector3.zero).gameObject;
                    var cc = r.AddComponent<CapsuleCollider>();
                    cc.direction = 2; cc.radius = 0.005f; cc.height = 0.05f;
                    var rb = r.AddComponent<Rigidbody>(); rb.mass = 0.012f; rb.isKinematic = true;
                    loose.Rounds[(int)t] = r;
                }
            }
            var chest = playerPrefab.GetComponent<ChestRig>();
            if (chest)
            {
                chest.Plate = Child(templates.transform, "ChestPlate", Vector3.zero).gameObject;
                chest.Pouch = Child(templates.transform, "Pouch", Vector3.zero).gameObject;
                Child(chest.Pouch.transform, "Glow", Vector3.zero).gameObject.SetActive(false);
                chest.MagazinePrefabs = new MagazineView[System.Enum.GetValues(typeof(AmmoType)).Length];
                foreach (var t in new[] { AmmoType.Pistol9, AmmoType.Rifle556, AmmoType.Sniper308, AmmoType.Smg9, AmmoType.RifleShort, AmmoType.RifleDrum })
                {
                    var mv = Child(templates.transform, "Magazine " + t, Vector3.zero).gameObject.AddComponent<MagazineView>();
                    mv.Type = t;
                    mv.GripPoint = Child(mv.transform, "GripPoint", new Vector3(0f, -0.04f, 0f));
                    mv.TopRounds = new[] { Child(mv.transform, "TopRound0", new Vector3(0f, -0.003f, -0.004f)).gameObject,
                        Child(mv.transform, "TopRound1", new Vector3(0f, -0.003f, 0.004f)).gameObject };
                    mv.RoundTopY = -0.003f; mv.RoundSecondY = -0.01f;
                    chest.MagazinePrefabs[(int)t] = mv;
                }
            }
            var mount = playerPrefab.GetComponent<OpticMount>();
            mount.Prefabs = new OpticView[System.Enum.GetValues(typeof(Optic)).Length];
            foreach (Optic o in System.Enum.GetValues(typeof(Optic)))
            {
                if (o == Optic.None) continue;
                var go = new GameObject(o.ToString());
                go.transform.SetParent(templates.transform, false);
                var ov = go.AddComponent<OpticView>();
                ov.Type = o;
                ov.LensCenter = Child(go.transform, "Lens", new Vector3(0f, 0.03f, 0f));
                if (OpticRules.PlaceOf(o) == MountPlace.Side)
                {
                    var beam = go.AddComponent<SideBeam>();
                    if (o == Optic.Flashlight) (beam.Lamp = Child(go.transform, "Lamp", Vector3.zero).gameObject.AddComponent<Light>()).enabled = false;
                    beam.enabled = false;
                }
                mount.Prefabs[(int)o] = ov;
            }
            return templates;
        }

        static Material _scopeLens;
        /// <summary>Matériau partagé des lentilles de test (vision nocturne / thermique).</summary>
        public static Material ScopeLensMaterial =>
            _scopeLens ? _scopeLens : (_scopeLens = new Material(Shader.Find("VRFPS/ScopeLens")) { name = "TestScopeLens" });

        /// <summary>
        /// Ajoute aux viseurs réglables (point rouge / holo, vision nocturne / thermique) une vitre ou une lentille et un
        /// bouton de réglage. À part : la vitre est un maillage, elle changerait la boîte Body des armes de test (calculée
        /// sur les maillages) au sol.
        /// </summary>
        public static void AddReflexGlass(GameObject playerPrefab)
        {
            foreach (var ov in playerPrefab.GetComponent<OpticMount>().Prefabs)
            {
                if (!ov || !SightReticles.IsTunable(ov.Type)) continue;
                var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(glass.GetComponent<Collider>());
                glass.name = "Glass";
                glass.transform.SetParent(ov.LensCenter, false);
                glass.transform.localScale = new Vector3(0.03f, 0.03f, 1f);
                var r = glass.GetComponent<Renderer>();
                r.sharedMaterial = SightReticles.HasPalette(ov.Type) ? ScopeLensMaterial : ReflexMaterial;
                ov.Lens = r;
                ov.Button = Child(ov.transform, "Button", new Vector3(0f, 0.02f, -0.04f));
            }
        }
    }
}
