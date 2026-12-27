using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using VRFPS.Core;
using VRFPS.Weapons;
using static VRFPS.EditorTools.Profile;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Les armes, en maillages générés (volumes biseautés, détails), sans marque ni logo.
    /// Repère : origine = paume sur la poignée, +Z = vers la bouche, +Y = dessus.
    /// Chaque arme a un maillage « Model » (un sous-maillage par matériau) et un maillage « IronSights »
    /// (mire, masquée quand un viseur est monté). Aucun collider solide : seules les zones de prise
    /// (déclencheurs) en ont, pour ne jamais bloquer les tirs.
    /// </summary>
    public static partial class WeaponPrefabBuilder
    {
        public const string MeshDir = "Assets/VRFPS/Meshes/Weapons";

        struct Shape
        {
            public float Rear, MuzzleZ, BodyH, BodyW;   // carcasse
            public float BarrelZ, BarrelLen, BarrelR;   // garde-main / zone canon
            public float RailStartZ;                    // RailEnd = RailStart + spec.RailMax
            public float Rake;                          // inclinaison de la poignée (degrés)
        }

        static Shape For(WeaponId id) => id switch
        {
            WeaponId.Pistol => new Shape { Rear = -0.04f, MuzzleZ = 0.16f, BodyH = 0.035f, BodyW = 0.028f, BarrelZ = 0.03f, BarrelLen = 0.09f, BarrelR = 0.035f, RailStartZ = 0.06f, Rake = 18f },
            WeaponId.Rifle => new Shape { Rear = -0.12f, MuzzleZ = 0.533f, BodyH = 0.06f, BodyW = 0.045f, BarrelZ = 0.27f, BarrelLen = 0.22f, BarrelR = 0.035f, RailStartZ = -0.06f, Rake = 18f },
            WeaponId.Dmr => new Shape { Rear = -0.12f, MuzzleZ = 0.690f, BodyH = 0.06f, BodyW = 0.045f, BarrelZ = 0.232f, BarrelLen = 0.15f, BarrelR = 0.035f, RailStartZ = -0.06f, Rake = 18f },
            WeaponId.Carbine => new Shape { Rear = -0.12f, MuzzleZ = 0.392f, BodyH = 0.06f, BodyW = 0.045f, BarrelZ = 0.205f, BarrelLen = 0.12f, BarrelR = 0.035f, RailStartZ = -0.06f, Rake = 18f },
            WeaponId.Smg => new Shape { Rear = -0.11f, MuzzleZ = 0.30f, BodyH = 0.06f, BodyW = 0.045f, BarrelZ = 0.197f, BarrelLen = 0.10f, BarrelR = 0.035f, RailStartZ = -0.05f, Rake = 18f },
            WeaponId.Shotgun => new Shape { Rear = -0.10f, MuzzleZ = 0.66f, BodyH = 0.055f, BodyW = 0.045f, BarrelZ = 0.33f, BarrelLen = 0.18f, BarrelR = 0.04f, RailStartZ = -0.04f, Rake = 18f },
            _ => new Shape { Rear = -0.12f, MuzzleZ = 0.80f, BodyH = 0.06f, BodyW = 0.045f, BarrelZ = 0.30f, BarrelLen = 0.24f, BarrelR = 0.035f, RailStartZ = -0.08f, Rake = 15f },
        };

        // Sous-maillages (dans l'ordre de la palette).
        const int Met = 0, Worn = 1, Poly = 2, Steel = 3, Rub = 4;

        /// <summary>Face d'appui d'une lampe ou d'un laser : flanc droit, au bout du garde-main ; sous le canon pour le pistolet (tourné : il pend).</summary>
        static (Vector3 at, float turn) SideMount(WeaponId id) => id switch
        {
            WeaponId.Pistol => (new Vector3(0f, 0.0283f, 0.112f), -90f),
            WeaponId.Rifle => (new Vector3(0.0208f, 0.0685f, 0.352f), 0f),
            WeaponId.Dmr => (new Vector3(0.0190f, 0.0660f, 0.292f), 0f),
            WeaponId.Carbine => (new Vector3(0.0208f, 0.0600f, 0.222f), 0f),
            WeaponId.Sniper => (new Vector3(0.0208f, 0.0685f, 0.452f), 0f),
            WeaponId.Smg => (new Vector3(0.0185f, 0.0680f, 0.205f), 0f),
            WeaponId.Shotgun => (new Vector3(0.0100f, 0.0590f, 0.590f), 0f),
            _ => throw new System.ArgumentOutOfRangeException(nameof(id), id, "arme sans place pour une lampe"),
        };

        static Material[] Palette(WeaponId id) => new[]
        {
            Materials.GunMetal, Materials.GunWorn,
            id == WeaponId.Sniper || id == WeaponId.Dmr ? Materials.GunPolymerTan : id == WeaponId.Carbine ? Materials.GunPolymerOd : Materials.GunPolymer,
            Materials.GunSteel, Materials.GunRubber,
        };

        /// <summary>Cotes utiles à la construction d'une arme.</summary>
        struct Dims
        {
            public float BoreY, RailY, RailZ0, RailZ1, MuzzleZ;
        }

        public static WeaponView[] BuildAll()
        {
            s_magazines.Clear();
            var views = new WeaponView[WeaponCatalog.All.Count];
            foreach (var spec in WeaponCatalog.All) views[(int)spec.Id] = Build(spec);
            return views;
        }

        /// <summary>Refait seulement le pistolet.</summary>
        public static void BuildPistol()
        {
            s_magazines.Clear();
            Build(WeaponCatalog.All.First(s => s.Id == WeaponId.Pistol));
            UnityEditor.AssetDatabase.SaveAssets();
            Debug.Log("PISTOLET OK");
        }

        /// <summary>Refait seulement la famille du fusil d'assaut.</summary>
        public static void BuildRifles()
        {
            s_magazines.Clear();
            foreach (var spec in WeaponCatalog.All) if (spec.Id.Family() == WeaponId.Rifle) Build(spec);
            UnityEditor.AssetDatabase.SaveAssets();
            Debug.Log("BANDES OK");
        }

        static WeaponView Build(WeaponSpec spec)
        {
            var s = For(spec.Id);
            var flashMat = Materials.Get("MuzzleFlash", new Color(1f, 0.75f, 0.3f), emissive: true);

            var root = new GameObject(spec.Id.ToString());
            var v = root.AddComponent<WeaponView>();
            v.Id = spec.Id;
            float bodyY = 0.035f + s.BodyH / 2f;
            float railY = bodyY + s.BodyH / 2f + 0.006f;
            float boreY = bodyY + s.BodyH * 0.15f;
            var d = new Dims { BoreY = boreY, RailY = railY, RailZ0 = s.RailStartZ, RailZ1 = s.RailStartZ + spec.RailMax, MuzzleZ = s.MuzzleZ };

            var model = new MeshKit();
            var irons = new MeshKit();
            var mag = new MeshKit();
            var slide = new MeshKit();   // pièce mobile : glissière du pistolet, pompe du fusil à pompe, manchon du verrou
            var lift = new MeshKit();    // verrou : levier et corps, tournent autour de l'axe du canon (origine sur l'axe)
            var barrel = new MeshKit();  // canon basculant du pistolet (origine au pivot, près de la bouche)
            switch (spec.Id)
            {
                case WeaponId.Pistol: Pistol(model, irons, mag, slide, barrel, d); break;
                case WeaponId.Rifle: Rifle(model, irons, slide, d); break;
                case WeaponId.Dmr: Rifle(model, irons, slide, d, 0.515f); break;
                case WeaponId.Carbine: Rifle(model, irons, slide, d, 0.268f); break;
                case WeaponId.Smg: Smg(model, irons, slide, d); break;
                case WeaponId.Shotgun: Shotgun(model, irons, slide, d); break;
                default: Sniper(model, irons, mag, slide, lift, d); break;
            }
            var mats = Palette(spec.Id);
            model.Build("Model", root.transform, $"{MeshDir}/{spec.Id}.asset", mats);
            var sightsParent = root.transform;
            if (spec.Id == WeaponId.Pistol)
            {
                // Glissière : pièce mobile au repos à l'origine ; la mire et la zone de prise reculent avec elle.
                v.ActionMoving = slide.Build("Slide", root.transform, $"{MeshDir}/{spec.Id}_Slide.asset", mats).transform;
                v.ActionAxis = Vector3.back;
                // Toute la glissière se prend pour la manœuvrer (pas seulement les stries arrière).
                v.ActionZone = BoxZone(v.ActionMoving.gameObject, "ActionZone", new Vector3(0f, 0.055f, 0.058f), new Vector3(0.032f, 0.036f, 0.212f));
                sightsParent = v.ActionMoving;
                // Canon entier (pièce à part, PAS sur la glissière) : origine au pivot près de la bouche ; ActionAnimator le
                // fait reculer de 3 mm avec la glissière puis basculer (arrière vers le bas).
                var pivot = PistolBarrelPivot(d);
                var b = barrel.Build("Barrel", root.transform, $"{MeshDir}/{spec.Id}_Barrel.asset", mats);
                b.transform.localPosition = pivot;
                v.TiltingBarrel = b.transform;
                v.BarrelRest = pivot;
                // Balle chambrée (E11 : vraie cartouche), dans la chambre du canon ; l'étui dépasse de 3 mm à l'arrière
                // (contre la face de culasse au repos). Elle suit le canon quand il bascule.
                v.ChamberRound = ChamberRoundAt(AmmoType.Pistol9, root.transform, new Vector3(0f, d.BoreY, -0.008f));
                v.ChamberRound.transform.SetParent(v.TiltingBarrel, true);
                v.ChamberPort = Point(root, "ChamberPort", new Vector3(0.012f, d.BoreY + 0.004f, 0.004f));
                // Main de soutien : poing sous le talon (le talon du chargeur descend à y = −0,0785).
                v.SupportHold = Point(root, "SupportHold", new Vector3(0f, -0.081f, -0.030f));
            }
            if (spec.Id == WeaponId.Shotgun)
            {
                // Pompe : pièce mobile au repos à l'origine ; la zone du canon et son repère reculent avec elle (E8).
                v.ActionMoving = slide.Build("Pump", root.transform, $"{MeshDir}/{spec.Id}_Pump.asset", mats).transform;
                v.ActionAxis = Vector3.back;
                // Fenêtre de chargement sous la boîte de culasse, devant le pontet : la cartouche y entre vers le haut.
                v.LoadingPort = Point(root, "LoadingPort", new Vector3(0f, 0.030f, 0.090f));
                v.LoadingPort.localRotation = Quaternion.identity;
                // Culasse dans la fenêtre d'éjection : repère à l'arrière de la fenêtre, la culasse le couvre vers l'avant ;
                // ActionAnimator la recule (translation) quand la pompe recule (la fenêtre s'ouvre par l'avant).
                var bolt = new MeshKit();
                ShotgunBolt(bolt, d);
                v.EjectionBolt = Point(root, "EjectionBolt", new Vector3(0.0156f, 0.071f, EjectPortZ0));
                v.EjectionBoltBody = bolt.Build("BoltBody", v.EjectionBolt, $"{MeshDir}/{spec.Id}_Bolt.asset", mats).transform;
                v.EjectionPortLength = EjectPortLength;
                // Cartouche de chambre vue dans la fenêtre (cartouche ou douille tirée, même aspect) : la vraie cartouche
                // (E11), réduite au diamètre de la chambre, dans l'axe du canon et dans la boîte de culasse creuse (étape
                // 15.5 : avant, elle passait devant la carcasse), raccourcie pour tenir dans la fenêtre.
                v.ChamberRound = ChamberRoundAt(AmmoType.Shell12, root.transform, new Vector3(0f, d.BoreY, EjectPortZ0 + EjectionPort.RoundSetback), 0.87f, 0.77f);
                v.ChamberRoundRest = v.ChamberRound.transform.localPosition;
            }
            if (spec.Id.Family() == WeaponId.Rifle || spec.Id == WeaponId.Smg) // même mécanisme ; à la mitraillette, le levier est un bouton à gauche
            {
                // Levier d'armement en T (E10) : il ne suit que la main ; la culasse vue dans la fenêtre suit la course, le
                // recul et le blocage. Zone (T des deux côtés) derrière le rail : pas sur un viseur monté en arrière.
                v.ActionMoving = slide.Build("ChargingHandle", root.transform, $"{MeshDir}/{spec.Id}_Handle.asset", mats).transform;
                v.ActionAxis = Vector3.back;
                v.HandleStaysForward = true;
                v.ActionZone = BoxZone(v.ActionMoving.gameObject, "ActionZone", spec.Id == WeaponId.Smg ? new Vector3(-0.026f, 0.084f, 0.105f) : new Vector3(0f, 0.0915f, -0.089f),
                    spec.Id == WeaponId.Smg ? new Vector3(0.036f, 0.030f, 0.040f) : new Vector3(0.045f, 0.025f, 0.030f));
                var carrier = new MeshKit();
                RifleCarrier(carrier, d);
                v.EjectionBolt = Point(root, "EjectionBolt", new Vector3(0.0140f, RiflePortY, RiflePortZ0));
                v.EjectionBoltBody = carrier.Build("BoltBody", v.EjectionBolt, $"{MeshDir}/{spec.Id}_Carrier.asset", mats).transform;
                v.EjectionPortLength = RiflePortLength;
                // Balle de 5,56 dans l'axe du canon, dans la carcasse creuse : vue par la fenêtre au contrôle de chambre
                // (étape 15.5 ; avant, plaquée devant un fond, elle passait devant la carcasse).
                v.ChamberRound = ChamberRoundAt(spec.Ammo, root.transform, new Vector3(0f, d.BoreY, RiflePortZ0 + EjectionPort.RoundSetback));
                v.ChamberRoundRest = v.ChamberRound.transform.localPosition;
                v.ChamberPort = Point(root, "ChamberPort", new Vector3(0.020f, RiflePortY, RiflePortZ0 + RiflePortLength / 2f));
            }
            if (spec.Id == WeaponId.Sniper)
            {
                // Verrou (E9) : le manchon recule (ActionMoving) ; levier et corps du verrou tournent en plus autour de
                // l'axe du canon (BoltLift, origine sur l'axe). Zone large (~4 cm) sur la boule et le levier.
                v.ActionMoving = slide.Build("Bolt", root.transform, $"{MeshDir}/{spec.Id}_Bolt.asset", mats).transform;
                v.ActionAxis = Vector3.back;
                v.BoltLift = lift.Build("BoltLift", v.ActionMoving, $"{MeshDir}/{spec.Id}_BoltLift.asset", mats).transform;
                v.BoltLift.localPosition = new Vector3(0f, d.BoreY, 0f);
                v.ActionZone = BoxZone(v.BoltLift.gameObject, "ActionZone", new Vector3(0.032f, -0.012f, -0.086f), new Vector3(0.045f, 0.040f, 0.040f));
                // Toute la pièce se prend (comme la glissière du pistolet) : manchon arrière aussi, sur l'axe. Pavé qui
                // contient tout le disque du manchon : il le couvre encore quand le levier est levé. Tenu là, le verrou
                // coulisse sans tourner (ActionGrip.BoltTurnRadius).
                var shroud = v.ActionZone.gameObject.AddComponent<BoxCollider>();
                shroud.isTrigger = true;
                shroud.center = new Vector3(0f, 0f, -0.129f) - v.ActionZone.transform.localPosition;
                shroud.size = new Vector3(0.030f, 0.030f, 0.046f);
                // Fenêtre d'éjection : corps du verrou poli vu par la fenêtre, qui recule avec le verrou et tourne avec le levier.
                var port = new MeshKit();
                SniperBoltBody(port, d);
                v.EjectionBolt = Point(root, "EjectionBolt", new Vector3(0.0186f, d.BoreY + 0.003f, SniperPortZ0));
                v.EjectionBoltBody = port.Build("BoltBody", v.EjectionBolt, $"{MeshDir}/{spec.Id}_PortBolt.asset", mats).transform;
                v.EjectionPortLength = SniperPortLength;
                // Balle de chambre (étui laiton, pointe cuivrée) dans l'axe du canon, dans la boîte de culasse creuse : vue
                // entière par la fenêtre verrou ouvert, pointe comprise (retour casque 2026-12-10) ; raccourcie pour tenir
                // dans la fenêtre (étape 15.5 : avant, plaquée devant un fond, elle passait devant la carcasse).
                v.ChamberRound = ChamberRoundAt(AmmoType.Sniper308, root.transform, new Vector3(0f, d.BoreY, SniperPortZ0 + EjectionPort.RoundSetback), 0.96f, 0.78f);
                v.ChamberRoundRest = v.ChamberRound.transform.localPosition;
                v.ChamberPort = Point(root, "ChamberPort", new Vector3(0.026f, d.BoreY + 0.003f, SniperPortZ0 + SniperPortLength / 2f));
            }
            // Sélecteur de tir (tools/blender/armes.py) : pièce à part, autour de son axe ; le pouce appuie à gauche, au bout du levier.
            var (axle, tip) = spec.Id switch
            {
                WeaponId.Pistol => (new Vector3(0f, 0.0355f, -0.0385f), new Vector3(-0.0168f, 0.0046f, 0.0125f)),
                WeaponId.Shotgun => (new Vector3(0f, 0.0445f, 0f), new Vector3(-0.0183f, 0f, 0f)),
                WeaponId.Sniper => (new Vector3(0f, 0.0450f, -0.0300f), new Vector3(-0.0226f, 0f, 0.0090f)),
                WeaponId.Smg => (new Vector3(0f, 0.0490f, -0.0300f), new Vector3(-0.0178f, 0f, 0.0112f)),
                _ => (new Vector3(0f, 0.0490f, -0.0300f), new Vector3(-0.0168f, 0f, 0.0112f)),
            };
            var turning = new MeshKit();
            turning.Cylinder(Steel, new Vector3(tip.x, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.005f, 0f, -2f * tip.x, 0.0005f, 14);
            v.Selector = root.AddComponent<FireSelector>();
            v.Selector.Id = spec.Id;
            v.Selector.Moving = turning.Build("Selector", root.transform, $"{MeshDir}/{spec.Id}_Selector.asset", mats).transform;
            v.Selector.Rest = axle;
            v.Selector.Tip = tip;
            v.Selector.Place(SelectorRules.IndexOf(spec.Id, FireMode.Semi));
            if (spec.Id.Family() == WeaponId.Rifle)
            {
                // Volet de la fenêtre d'éjection (tools/blender/armes.py, port_cover) : fermé sur le prefab, autour de son axe.
                var plate = new MeshKit();
                plate.Box(Met, new Vector3(-0.0003f, 0.009f, 0f), new Vector3(0.001f, 0.0168f, 0.0574f), 0.0002f);
                v.Cover = root.AddComponent<PortCover>();
                v.Cover.Moving = plate.Build("PortCover", root.transform, $"{MeshDir}/{spec.Id}_Cover.asset", mats).transform;
                v.Cover.Moving.localPosition = new Vector3(0.0126f, 0.0676f, 0.030f);
            }
            v.IronSights = irons.Build("IronSights", sightsParent, $"{MeshDir}/{spec.Id}_Irons.asset", mats);
            if (spec.Id != WeaponId.Shotgun)
            {
                if (spec.Id != WeaponId.Smg && spec.Id.Family() != WeaponId.Rifle) v.Magazine = mag.Build("Magazine", root.transform, $"{MeshDir}/{spec.Id}_Magazine.asset", mats);
                MagWellParts(root, v, spec.Id, s);
                if (spec.Id == WeaponId.Smg) v.Magazine = Seated(v, AmmoType.Smg9, 0.105f);
                if (spec.Id.Family() == WeaponId.Rifle) v.Magazine = Seated(v, AmmoType.Rifle556, RifleMagDepth);
            }

            // Repères (inchangés : les mains, le recul et les viseurs s'y fient).
            v.GripPoint = Point(root, "GripPoint", Vector3.zero);
            var barrelParent = spec.Id == WeaponId.Shotgun ? v.ActionMoving.gameObject : root;
            v.BarrelPoint = Point(barrelParent, "BarrelPoint", new Vector3(0f, spec.Id == WeaponId.Pistol ? -0.02f : bodyY - 0.01f, s.BarrelZ));
            v.Muzzle = Point(root, "Muzzle", new Vector3(0f, boreY, s.MuzzleZ));
            var (sideAt, sideTurn) = SideMount(spec.Id);
            v.SidePoint = Point(root, "SidePoint", sideAt);
            v.SidePoint.localRotation = Quaternion.Euler(0f, 0f, sideTurn);
            v.RailStart = Point(root, "RailStart", new Vector3(0f, railY, d.RailZ0));
            v.RailEnd = Point(root, "RailEnd", new Vector3(0f, railY, d.RailZ1));
            v.TriggerPoint = Point(root, "TriggerPoint", TriggerFace(spec.Id));

            // Zones de prise : déclencheurs épousant la poignée (inclinée comme elle) et le garde-main.
            v.GripZone = Zone(root, "GripZone", new Vector3(0f, -0.015f, -0.008f), 0.03f, 0.13f, 1);
            v.GripZone.transform.localRotation = Quaternion.Euler(s.Rake, 0f, 0f);
            v.BarrelZone = spec.Id == WeaponId.Pistol
                ? Zone(root, "BarrelZone", new Vector3(0f, -0.03f, 0.035f), 0.035f, 0.11f, 1) // main qui soutient sous la poignée
                : Zone(barrelParent, "BarrelZone", new Vector3(0f, bodyY - 0.01f, s.BarrelZ), s.BarrelR, s.BarrelLen + 0.04f, 2);

            // Flash de bouche (l'agent particules ajoute ses effets à part).
            var flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "MuzzleFlash";
            Object.DestroyImmediate(flash.GetComponent<Collider>());
            flash.transform.SetParent(v.Muzzle, false);
            flash.transform.localPosition = new Vector3(0f, 0f, 0.03f);
            flash.transform.localScale = new Vector3(0.05f, 0.05f, 0.09f);
            flash.GetComponent<Renderer>().sharedMaterial = flashMat;
            flash.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            flash.SetActive(false);
            v.MuzzleFlash = flash;

            // Pose crosse calée sur cette poignée : paume contre le flanc, doigts fermés jusqu'au contact, index sur la détente.
            v.BodyParts = HullOf(v);

            GripFit.SnapTriggerPoint(v);
            v.HandFit = GripFit.SolveOnce(v, out var fitLog);
            if (v.HandFit == null) Debug.LogWarning(fitLog + " | aucun calage trouvé : pose crosse par défaut");
            else { Debug.Log(fitLog); GripFit.FitThumbToSelector(v); }

            // Autres chargeurs du fusil d'assaut, éteints : hors de l'enveloppe et du calage de la main.
            var others = new List<WeaponView.MagazineVariant>();
            foreach (var type in WeaponCatalog.MagazinesFor(spec.Id))
            {
                if (type == spec.Ammo) continue;
                var model2 = Seated(v, type, RifleMagDepth);
                model2.SetActive(false);
                others.Add(new WeaponView.MagazineVariant { Type = type, Model = model2 });
            }
            v.OtherMagazines = others.ToArray();
            if (GripShapes.Fits(spec.Id)) GripFormsBuilder.Add(v, spec.Id);

            return PrefabBuilder.Save(root, $"{PrefabBuilder.PrefabDir}/Weapons/{spec.Id}.prefab").GetComponent<WeaponView>();
        }

        /// <summary>Le chargeur tel qu'on le tient en main, enfoncé de tant dans le puits de l'arme (m).</summary>
        static GameObject Seated(WeaponView v, AmmoType type, float depth)
        {
            var from = BuildMagazine(type).transform.Find("Model");
            var go = new GameObject("Magazine_" + type);
            go.transform.SetParent(v.transform, false);
            go.transform.SetPositionAndRotation(v.MagWell.position + v.MagWell.up * depth, v.MagWell.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = from.GetComponent<MeshFilter>().sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = from.GetComponent<MeshRenderer>().sharedMaterials;
            MagazineWindows.Fit(go.transform, type);
            return go;
        }

        static Vector3 P(float z, float y, float r = 0f) => new Vector3(z, y, r);

        // ---------- Étui de cuisse ----------

        /// <summary>
        /// Étui rigide (kydex) du pistolet, dans le repère du pistolet : il enveloppe la glissière et le pontet, laisse
        /// la poignée et l'arrière de la glissière dégagés. Plaque de cuisse côté jambe (−X), sangles, attache vers la
        /// ceinture. Aucun collider.
        /// </summary>
        public static GameObject BuildThighHolster()
        {
            var k = new MeshKit();
            const float t = 0.0035f, xi = 0.0145f, xs = xi + t / 2f, zEnd = 0.178f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                // Flancs : haut (glissière + carcasse), bas (pontet).
                k.Box(Poly, new Vector3(sx * xs, 0.0525f, (zEnd - 0.004f) / 2f), new Vector3(t, 0.051f, zEnd + 0.004f), 0.0012f);
                k.Box(Poly, new Vector3(sx * xs, 0.011f, 0.0505f), new Vector3(t, 0.032f, 0.057f), 0.0012f);
            }
            k.Box(Poly, new Vector3(0f, 0.0798f, (zEnd - 0.004f) / 2f), new Vector3(2f * xi + 2f * t, t, zEnd + 0.004f), 0.0015f); // dessus
            k.Box(Poly, new Vector3(0f, -0.0022f, 0.0505f), new Vector3(2f * xi + 2f * t, t, 0.057f), 0.0012f);                     // sous le pontet
            k.Box(Poly, new Vector3(0f, 0.0237f, 0.1265f), new Vector3(2f * xi + 2f * t, t, 0.103f), 0.0012f);                      // sous le canon
            k.Box(Poly, new Vector3(0f, 0.051f, zEnd + t / 2f), new Vector3(2f * xi + 2f * t, 0.0575f, t), 0.0015f);               // bout fermé
            // Bourrelet de rétention au-dessus du pontet, rivets.
            k.Box(Poly, new Vector3(xs + 0.001f, 0.030f, 0.045f), new Vector3(0.002f, 0.004f, 0.030f), 0.0008f);
            foreach (var z in new[] { 0.01f, 0.09f, 0.165f })
                k.Cylinder(Steel, new Vector3(xs + t / 2f, 0.071f, z), Quaternion.Euler(0f, 90f, 0f), 0.0028f, 0f, 0.0015f, 0.0004f, 12);
            // Plaque de cuisse, attache vers la ceinture, sangles autour de la jambe.
            k.Box(Rub, new Vector3(-0.0215f, 0.045f, 0.065f), new Vector3(0.004f, 0.075f, 0.23f), 0.002f);
            k.Box(Rub, new Vector3(-0.0225f, 0.045f, -0.13f), new Vector3(0.003f, 0.038f, 0.17f), 0.001f);
            k.Box(Steel, new Vector3(-0.0225f, 0.045f, -0.052f), new Vector3(0.006f, 0.044f, 0.010f), 0.0015f);
            foreach (var z in new[] { 0.015f, 0.135f })
                k.Box(Rub, new Vector3(-0.034f, 0.045f, z), new Vector3(0.022f, 0.092f, 0.024f), 0.002f);

            var root = new GameObject("ThighHolster");
            k.Build("Model", root.transform, $"{MeshDir}/ThighHolster.asset", Palette(WeaponId.Pistol));
            return PrefabBuilder.Save(root, $"{PrefabBuilder.PrefabDir}/ThighHolster.prefab");
        }

        // ---------- Plaque porte-chargeurs (E3) ----------

        public const string AmmoMeshDir = "Assets/VRFPS/Meshes/Ammo";
        public const string AmmoPrefabDir = PrefabBuilder.PrefabDir + "/Ammo";

        /// <summary>Hauteur de chargeur qui dépasse de la poche, pour la main (m) : l'ouverture est sous l'origine.</summary>
        public const float MagAbovePouch = 0.03f;

        /// <summary>Plaque 30 × 22 × 2 cm vert olive, origine au centre (mise à l'échelle en largeur par ChestRig).</summary>
        public static GameObject BuildChestPlate()
        {
            const int Canvas = 0, Webbing = 1, Stitch = 2, Hard = 3;
            const float w = ChestRig.PlateWidth, h = VRFPS.Core.ChestLayout.PlateHeight, d = VRFPS.Core.ChestLayout.PlateThickness;
            var k = new MeshKit();
            // Panneau de toile rembourré, ourlet cousu.
            k.Box(Canvas, Vector3.zero, new Vector3(w, h, d - 0.004f), 0.006f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(Webbing, new Vector3(0f, s * (h / 2f - 0.006f), 0.0005f), new Vector3(w - 0.004f, 0.012f, d - 0.002f), 0.003f);
                k.Box(Webbing, new Vector3(s * (w / 2f - 0.005f), 0f, 0.0005f), new Vector3(0.010f, h - 0.010f, d - 0.002f), 0.003f);
                k.Box(Stitch, new Vector3(0f, s * (h / 2f - 0.014f), d / 2f - 0.0018f), new Vector3(w - 0.030f, 0.0008f, 0.0004f), 0f);
            }
            // Sangles de fixation, cousues tous les 38 mm.
            for (int row = 0; row < 4; row++)
            {
                float y = 0.066f - row * 0.044f;
                k.Box(Webbing, new Vector3(0f, y, d / 2f - 0.0010f), new Vector3(w - 0.024f, 0.024f, 0.0030f), 0.0010f);
                for (int i = 0; i < 8; i++)
                    k.Box(Stitch, new Vector3(-0.133f + i * 0.038f, y, d / 2f + 0.0006f), new Vector3(0.0016f, 0.020f, 0.0004f), 0f);
            }
            // Sangles d'épaule qui montent derrière la plaque, et leurs boucles.
            foreach (var x in new[] { -0.10f, 0.10f })
            {
                k.Box(Webbing, new Vector3(x, 0.14f, -0.004f), new Vector3(0.035f, 0.07f, 0.006f), 0.002f);
                k.Box(Hard, new Vector3(x, 0.118f, 0.001f), new Vector3(0.044f, 0.022f, 0.010f), 0.003f);
                k.Box(Webbing, new Vector3(x, 0.118f, 0.0065f), new Vector3(0.030f, 0.007f, 0.003f), 0.001f);
            }
            var root = new GameObject("ChestPlate");
            k.Build("Model", root.transform, $"{AmmoMeshDir}/ChestPlate.asset", Webwork());
            // Radio dans son étui, au bord gauche : à part, le plastron s'élargit avec le nombre de poches et elle garde sa taille.
            var r = new MeshKit();
            r.Box(Canvas, new Vector3(0f, -0.030f, 0f), new Vector3(0.060f, 0.100f, 0.036f), 0.006f);
            r.Box(Webbing, new Vector3(0f, -0.010f, 0f), new Vector3(0.063f, 0.020f, 0.039f), 0.003f);
            r.Box(Hard, new Vector3(0f, 0.035f, 0f), new Vector3(0.052f, 0.050f, 0.030f), 0.004f);
            r.Cylinder(Hard, new Vector3(-0.014f, 0.058f, 0f), Quaternion.Euler(-90f, 0f, 0f), 0.0065f, 0f, 0.013f, 0.0015f, 14);
            r.Cylinder(Hard, new Vector3(0.003f, 0.058f, 0f), Quaternion.Euler(-90f, 0f, 0f), 0.0050f, 0f, 0.009f, 0.0012f, 14);
            r.Cylinder(Hard, new Vector3(0.018f, 0.058f, 0f), Quaternion.Euler(-90f, 0f, 0f), 0.0055f, 0f, 0.022f, 0.0012f, 12);
            r.Cylinder(Hard, new Vector3(0.018f, 0.078f, 0f), Quaternion.Euler(-90f, 0f, 0f), 0.0034f, 0f, 0.110f, 0.0010f, 10);
            for (int i = 0; i < 3; i++) r.Box(Stitch, new Vector3(-0.012f, 0.030f + i * 0.006f, 0.0151f), new Vector3(0.020f, 0.0016f, 0.0004f), 0f);
            var radio = r.Build(ChestRig.RadioName, root.transform, $"{AmmoMeshDir}/ChestRadio.asset", Webwork());
            radio.transform.localPosition = new Vector3(-w / 2f - 0.024f, 0.010f, -0.008f);
            return PrefabBuilder.Save(root, $"{AmmoPrefabDir}/ChestPlate.prefab");
        }

        /// <summary>Matières de l'équipement porté : toile, sangle, couture, plastique dur.</summary>
        static Material[] Webwork() => new[]
        {
            Materials.Textured("GearCanvas", "Burlap", 0.12f, new Color(0.46f, 0.53f, 0.56f)),
            Materials.Textured("GearWebbing", "Burlap", 0.05f, new Color(0.32f, 0.37f, 0.40f)),
            Materials.Get("GearStitch", new Color(0.36f, 0.37f, 0.30f)),
            Materials.GunPolymer,
        };

        /// <summary>
        /// Sac d'inventaire ouvert (R4), dans le repère de <see cref="VRFPS.Core.BagLayout.BagPose"/> : fond en toile vert
        /// olive (plan xz, normale +y vers le joueur), parois rembourrées, rabat replié derrière le bord du haut (+z),
        /// coutures du quadrillage 8 × 6 sur le fond, sangles à boucle sur la paroi du bas, poignée au-dessus du bord du
        /// haut (<see cref="VRFPS.Player.PlayerBag.HandleLocal"/>).
        /// </summary>
        public static GameObject BuildBag()
        {
            const int Canvas = 0, Stitch = 1, Webbing = 2, Metal = 3;
            var grid = VRFPS.Player.PlayerBag.GridSize;
            float w = grid.x + 0.05f, d = grid.y + 0.05f, wall = 0.075f, t = 0.016f;
            var k = new MeshKit();
            k.Box(Canvas, new Vector3(0f, -0.012f, 0f), new Vector3(w, 0.024f, d), 0.008f);                       // fond
            k.Box(Canvas, new Vector3(-w / 2f + t / 2f, wall / 2f, 0f), new Vector3(t, wall, d), 0.007f);          // parois
            k.Box(Canvas, new Vector3(w / 2f - t / 2f, wall / 2f, 0f), new Vector3(t, wall, d), 0.007f);
            k.Box(Canvas, new Vector3(0f, wall / 2f, -d / 2f + t / 2f), new Vector3(w, wall, t), 0.007f);
            k.Box(Canvas, new Vector3(0f, wall / 2f, d / 2f - t / 2f), new Vector3(w, wall, t), 0.007f);
            foreach (float sx in new[] { -1f, 1f })                                                                // passepoil des parois
            {
                k.Box(Webbing, new Vector3(sx * (w / 2f - t / 2f), wall + 0.003f, 0f), new Vector3(t + 0.004f, 0.006f, d + 0.004f), 0.002f);
                k.Box(Webbing, new Vector3(0f, wall + 0.003f, sx * (d / 2f - t / 2f)), new Vector3(w + 0.004f, 0.006f, t + 0.004f), 0.002f);
            }
            k.Box(Canvas, new Vector3(0f, wall + 0.04f, d / 2f + 0.07f), new Vector3(w - 0.01f, 0.014f, 0.17f), 0.006f,
                Quaternion.Euler(-35f, 0f, 0f));                                                                    // rabat replié
            k.Box(Webbing, new Vector3(0f, wall + 0.075f, d / 2f + 0.14f), new Vector3(0.06f, 0.016f, 0.05f), 0.003f,
                Quaternion.Euler(-35f, 0f, 0f));                                                                    // patte du rabat
            for (int c = 0; c <= VRFPS.Core.InventoryBag.Columns; c++)                                              // coutures
                k.Box(Stitch, new Vector3(-grid.x / 2f + c * VRFPS.Core.BagLayout.CellSize, 0.0012f, 0f), new Vector3(0.0018f, 0.0012f, grid.y), 0f);
            for (int r = 0; r <= VRFPS.Core.InventoryBag.Rows; r++)
                k.Box(Stitch, new Vector3(0f, 0.0012f, -grid.y / 2f + r * VRFPS.Core.BagLayout.CellSize), new Vector3(grid.x, 0.0012f, 0.0018f), 0f);
            foreach (float x in new[] { -0.13f, 0.13f })                                                           // sangles à boucle
            {
                k.Box(Webbing, new Vector3(x, wall / 2f, -d / 2f - 0.002f), new Vector3(0.028f, wall + 0.01f, 0.004f), 0.001f);
                k.Box(Metal, new Vector3(x, wall * 0.45f, -d / 2f - 0.006f), new Vector3(0.036f, 0.022f, 0.005f), 0.002f);
            }
            var handle = VRFPS.Player.PlayerBag.HandleLocal;                                                        // poignée
            k.Cylinder(Webbing, handle, Quaternion.Euler(0f, 90f, 0f), 0.011f, -0.065f, 0.065f, 0.003f, 14);
            foreach (float x in new[] { -0.07f, 0.07f })
                k.Box(Webbing, new Vector3(x, (wall + handle.y) / 2f, d / 2f - t / 2f), new Vector3(0.026f, handle.y - wall + 0.02f, 0.006f), 0.002f);
            var root = new GameObject("Bag");
            var mats = new[]
            {
                Materials.Textured("BagCanvas", "Burlap", 0.35f, new Color(0.42f, 0.46f, 0.30f)),
                Materials.Get("BagStitch", new Color(0.78f, 0.74f, 0.58f)),
                Materials.Get("BagWebbing", new Color(0.16f, 0.18f, 0.12f), smoothness: 0.2f),
                Materials.GunMetal,
            };
            k.Build("Model", root.transform, $"{AmmoMeshDir}/Bag.asset", mats);
            return PrefabBuilder.Save(root, $"{AmmoPrefabDir}/Bag.prefab");
        }

        /// <summary>
        /// Poche ouverte 7,2 × 12 × 4 cm. Origine : là où se pose le haut du chargeur, <see cref="MagAbovePouch"/> au-dessus
        /// de l'ouverture. Enfant « Glow » (Holo, inactif) allumé quand la main approche.
        /// </summary>
        public static GameObject BuildPouch()
        {
            const float w = 0.072f, h = 0.12f, d = 0.04f, t = 0.003f, top = -MagAbovePouch;
            const int Canvas = 0, Webbing = 1, Stitch = 2, Hard = 3;
            var k = new MeshKit();
            float cy = top - h / 2f, low = h * 0.62f, lowY = top - h + low / 2f;
            // Coque rigide ouverte ; toile épaisse sur les deux tiers du bas.
            k.Box(Hard, new Vector3(0f, cy - 0.004f, d / 2f - t / 2f), new Vector3(w - 0.004f, h - 0.008f, t), 0.001f);
            k.Box(Canvas, new Vector3(0f, cy, -d / 2f + t / 2f), new Vector3(w, h, t), 0.001f);
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(Hard, new Vector3(sx * (w / 2f - t / 2f), cy - 0.004f, 0f), new Vector3(t, h - 0.008f, d - 2f * t), 0.001f);
            k.Box(Hard, new Vector3(0f, top - h + t / 2f, 0f), new Vector3(w, t, d), 0.001f);
            k.Box(Canvas, new Vector3(0f, lowY, d / 2f + 0.0010f), new Vector3(w + 0.003f, low, 0.0040f), 0.0018f);
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(Canvas, new Vector3(sx * (w / 2f + 0.0005f), lowY, 0f), new Vector3(0.0035f, low, d), 0.0014f);
            // Bord de la toile, sangles cousues, élastique et sa languette.
            k.Box(Webbing, new Vector3(0f, top - h + low - 0.004f, d / 2f + 0.0018f), new Vector3(w + 0.005f, 0.009f, 0.0045f), 0.0015f);
            for (int row = 0; row < 2; row++)
            {
                float y = top - h + 0.017f + row * 0.027f;
                k.Box(Webbing, new Vector3(0f, y, d / 2f + 0.0036f), new Vector3(w - 0.002f, 0.017f, 0.0022f), 0.0008f);
                foreach (float x in new[] { -0.030f, 0f, 0.030f })
                    k.Box(Stitch, new Vector3(x, y, d / 2f + 0.0048f), new Vector3(0.0014f, 0.014f, 0.0004f), 0f);
            }
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(Hard, new Vector3(sx * 0.024f, top - 0.024f, d / 2f + 0.0010f), new Vector3(0.0040f, 0.042f, 0.0026f), 0.0010f);
            k.Box(Hard, new Vector3(0f, top - 0.0050f, d / 2f + 0.0010f), new Vector3(0.050f, 0.0040f, 0.0030f), 0.0012f);
            k.Box(Webbing, new Vector3(0f, top - 0.0130f, d / 2f + 0.0022f), new Vector3(0.014f, 0.022f, 0.0026f), 0.0010f);
            var root = new GameObject("Pouch");
            k.Build("Model", root.transform, $"{AmmoMeshDir}/Pouch.asset", Webwork());

            var glow = new MeshKit();
            glow.Box(0, new Vector3(0f, top, 0f), new Vector3(w + 0.012f, 0.006f, d + 0.012f), 0.002f);
            var g = glow.Build("Glow", root.transform, $"{AmmoMeshDir}/PouchGlow.asset",
                new[] { Materials.WithShader("Holo", "VRFPS/Holo") }, castShadows: false);
            g.SetActive(false);
            return PrefabBuilder.Save(root, $"{AmmoPrefabDir}/Pouch.prefab");
        }

        /// <summary>
        /// Cartouche de chambre (E11) : la vraie cartouche, culot à <paramref name="basePos"/> (repère de l'arme), pointe vers
        /// l'avant, éteinte. scale : diamètre ; lengthScale : longueur (fenêtre plus courte que la cartouche).
        /// </summary>
        static GameObject ChamberRoundAt(AmmoType t, Transform root, Vector3 basePos, float scale = 1f, float lengthScale = 1f)
        {
            float half = RoundMeshes.Size(t).length / 2f * scale * lengthScale;
            var go = RoundMeshes.Spawn(WeaponCatalog.RoundOf(t), "ChamberRound", root, basePos + new Vector3(0f, 0f, half), Quaternion.identity);
            go.transform.localScale = new Vector3(scale, scale, scale * lengthScale);
            go.SetActive(false);
            return go;
        }

        /// <summary>Cartouche tenue en main (E8) : la vraie cartouche de chasse (E11), axe sur z.</summary>
        public static GameObject BuildShell()
        {
            var root = new GameObject("Shell");
            RoundMeshes.Spawn(AmmoType.Shell12, "Model", root.transform, Vector3.zero, Quaternion.identity, shadows: true);
            return PrefabBuilder.Save(root, $"{AmmoPrefabDir}/Shell.prefab");
        }

        /// <summary>
        /// Cartouche tombée ou tenue à l'unité (E11) : vraie cartouche, corps physique (capsule sur z, masse de quelques
        /// grammes) ; origine au centre.
        /// </summary>
        public static GameObject BuildLooseRound(AmmoType t)
        {
            var root = new GameObject("Round_" + t);
            RoundMeshes.Spawn(t, "Model", root.transform, Vector3.zero, Quaternion.identity, shadows: true);
            var (len, r) = RoundMeshes.Size(t);
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2;
            col.radius = r;
            col.height = len;
            var body = root.AddComponent<Rigidbody>();
            body.mass = t == AmmoType.Shell12 ? 0.035f : t == AmmoType.Sniper308 ? 0.025f : 0.012f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            return PrefabBuilder.Save(root, $"{AmmoPrefabDir}/Round_{t}.prefab");
        }

        /// <summary>
        /// Cartouchière (E8) : bande de cuir 16 × 5 cm posée sur le flanc (longueur d'avant en arrière, sur z), huit
        /// passants ; enfants « Loop0..7 » : la cartouche debout de chaque passant, éteinte quand il est vide.
        /// </summary>
        public static GameObject BuildBandolier()
        {
            const float len = 0.16f, h = 0.05f, t = 0.008f, pitch = 0.019f;
            var leather = Materials.Get("BandolierLeather", new Color(0.32f, 0.2f, 0.11f), smoothness: 0.3f);
            var k = new MeshKit();
            k.Box(0, Vector3.zero, new Vector3(t, h, len), 0.002f);
            for (int i = 0; i < ShellBandolierLoops; i++)
                k.Box(0, new Vector3(t * 0.5f + 0.012f, 0f, (i - (ShellBandolierLoops - 1) / 2f) * pitch),
                    new Vector3(0.004f, h * 0.5f, 0.016f), 0.001f);
            var root = new GameObject("Bandolier");
            k.Build("Model", root.transform, $"{AmmoMeshDir}/Bandolier.asset", new[] { leather });
            var mesh = RoundMeshes.Live(AmmoType.Shell12);
            var mats = RoundMeshes.Mats(AmmoType.Shell12);
            for (int i = 0; i < ShellBandolierLoops; i++)
            {
                var loop = new GameObject("Loop" + i);
                loop.transform.SetParent(root.transform, false);
                loop.transform.localPosition = new Vector3(t * 0.5f + 0.010f, 0.006f, (i - (ShellBandolierLoops - 1) / 2f) * pitch);
                loop.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                loop.AddComponent<MeshFilter>().sharedMesh = mesh;
                loop.AddComponent<MeshRenderer>().sharedMaterials = mats;
            }
            return PrefabBuilder.Save(root, $"{AmmoPrefabDir}/Bandolier.prefab");
        }

        const int ShellBandolierLoops = VRFPS.Core.BandolierLayout.Capacity;

        /// <summary>
        /// Haut ouvert d'un chargeur (E11) : parois avant et arrière, flancs, lèvres repliées vers l'intérieur qui retiennent
        /// la cartouche du dessus ; de y = −open à 0. Le fond de l'ouverture (haut du corps) fait office d'élévateur.
        /// </summary>
        static void FeedLips(MeshKit k, int sub, float wide, float thick, float open)
        {
            const float t = 0.0012f;
            k.Box(sub, new Vector3(wide / 2f - t / 2f, -open / 2f, 0f), new Vector3(t, open, thick), 0.0004f);
            k.Box(sub, new Vector3(-wide / 2f + t / 2f, -open / 2f, 0f), new Vector3(t, open, thick), 0.0004f);
            foreach (float s in new[] { -1f, 1f })
            {
                k.Box(sub, new Vector3(0f, -open / 2f, s * (thick / 2f - t / 2f)), new Vector3(wide, open, t), 0.0004f);
                k.Box(sub, new Vector3(0f, -0.0006f, s * (thick / 2f - 0.0022f)), new Vector3(wide * 0.8f, 0.0012f, 0.0032f), 0.0004f);
            }
        }

        /// <summary>
        /// Chargeur, origine au centre du haut ; corps vers le bas, face avant (balles) vers +x, épaisseur sur z, comme
        /// rangé dans une poche. <c>GripPoint</c> : la main le tient comme une poignée, balles vers l'avant.
        /// </summary>
        public static MagazineView BuildMagazine(AmmoType type)
        {
            if (s_magazines.TryGetValue(type, out var made) && made) return made;
            return s_magazines[type] = MakeMagazine(type);
        }

        static readonly Dictionary<AmmoType, MagazineView> s_magazines = new Dictionary<AmmoType, MagazineView>();

        static MagazineView MakeMagazine(AmmoType type)
        {
            var k = new MeshKit();
            float height;
            // Haut ouvert (E11) : le corps s'arrête à « open » sous le haut ; parois avant, arrière et lèvres jusqu'au haut, les
            // cartouches sont dedans.
            var (rlen, rr) = RoundMeshes.Size(type);
            float open = rr * 2.6f;
            switch (type)
            {
                case AmmoType.Pistol9: // droit 2,4 × 12 × 3,2 cm
                    height = 0.12f;
                    k.Box(Met, new Vector3(0f, -0.06f - open / 2f, 0f), new Vector3(0.032f, 0.112f - open, 0.024f), 0.002f);
                    FeedLips(k, Met, 0.032f, 0.024f, open);
                    k.Box(Poly, new Vector3(0f, -0.116f, 0f), new Vector3(0.036f, 0.008f, 0.027f), 0.002f); // talon
                    break;
                case AmmoType.Rifle556: // 30 balles en polymère, 6,1 × 18 × 2,3 cm : droit en haut, courbé en bas
                    height = 0.18f;
                    FeedLips(k, Met, 0.06f, 0.023f, open);
                    k.At(Vector3.zero, AlongX, () =>
                    {
                        // Axe droit jusqu'à 6 cm, puis arc de 39 cm de rayon ; f : vers l'avant depuis l'axe.
                        const float R = 0.39f, flat = 0.060f, end = 0.115f;
                        Vector2 On(float s, float f) { float a = Mathf.Max(0f, s) / R; return V(R * (1f - Mathf.Cos(a)) + f * Mathf.Cos(a), -flat - R * Mathf.Sin(a) + f * Mathf.Sin(a) - Mathf.Min(0f, s)); }
                        var side = new List<Vector2> { V(-0.0305f, -open) };
                        for (int i = 0; i <= 8; i++) side.Add(On(end * i / 8f, -0.0305f));
                        for (int i = 8; i >= 0; i--) side.Add(On(end * i / 8f, 0.0305f));
                        side.Add(V(0.0305f, -open));
                        k.Extrude(Poly, side, -0.0112f, 0.0112f, 0.0020f, -1, 50f);
                        // Talon débordant, nervures des flancs, arête du dos.
                        k.Extrude(Poly, new[] { On(end - 0.003f, -0.0325f), On(end + 0.0065f, -0.0325f), On(end + 0.0065f, 0.0330f), On(end - 0.003f, 0.0330f) }, -0.0132f, 0.0132f, 0.0018f);
                        for (int i = 0; i < 7; i++)
                        {
                            var c = On(0.006f + i * 0.0150f, 0.001f);
                            k.Box(Poly, new Vector3(0f, c.y, c.x), new Vector3(0.0240f, 0.0055f, 0.045f), 0.0012f, Quaternion.Euler(-(0.006f + i * 0.0150f) / R * Mathf.Rad2Deg, 0f, 0f));
                        }
                        for (int sx = -1; sx <= 1; sx += 2) // repère du nombre de cartouches
                            for (int i = 0; i < 2; i++)
                                k.Box(Worn, new Vector3(sx * 0.01125f, -0.046f, -0.012f + i * 0.010f), new Vector3(0.0003f, 0.0040f, 0.0040f), 0f, Quaternion.Euler(45f, 0f, 0f));
                    });
                    break;
                case AmmoType.Smg9: // droit et long, 2,4 × 20 × 3,2 cm, trous de comptage
                    height = 0.20f;
                    k.Box(Met, new Vector3(0f, -0.098f - open / 2f, 0f), new Vector3(0.032f, 0.188f - open, 0.024f), 0.002f);
                    FeedLips(k, Met, 0.032f, 0.024f, open);
                    for (int i = 0; i < 6; i++)
                        for (int sz = -1; sz <= 1; sz += 2)
                            k.Box(Rub, new Vector3(-0.006f, -0.045f - i * 0.025f, sz * 0.0121f), new Vector3(0.004f, 0.004f, 0.0004f), 0f, Quaternion.Euler(0f, 0f, 45f));
                    k.Box(Poly, new Vector3(0f, -0.196f, 0f), new Vector3(0.037f, 0.009f, 0.028f), 0.002f);
                    break;
                case AmmoType.RifleShort: // 5,56 court : droit, 6 × 9 cm, comme celui du fusil de précision
                    height = 0.09f;
                    k.Box(Met, new Vector3(0f, -0.045f - open / 2f, 0f), new Vector3(0.06f, 0.084f - open, 0.024f), 0.002f);
                    FeedLips(k, Met, 0.06f, 0.024f, open);
                    k.Box(Poly, new Vector3(0f, -0.088f, 0f), new Vector3(0.064f, 0.007f, 0.027f), 0.002f);
                    break;
                case AmmoType.RifleDrum: // tambour : col de chargeur, puis boîtier rond, face vers l'avant : les cartouches y sont couchées dans le sens du canon
                {
                    height = 0.188f; // cotes d'un vrai tambour de 60 : 10,4 cm de large, 18,8 cm de haut
                    var hub = new Vector3(0.002f, -0.136f, 0f);
                    k.Box(Met, new Vector3(0f, -0.045f - open / 2f, 0f), new Vector3(0.06f, 0.090f - open, 0.024f), 0.002f);
                    FeedLips(k, Met, 0.06f, 0.024f, open);
                    // Épaule entre le col et le rond.
                    k.Box(Poly, new Vector3(0.002f, -0.088f, 0f), new Vector3(0.066f, 0.022f, 0.044f), 0.004f);
                    k.Lathe(Poly, hub, AlongX, new[] { V(-0.036f, 0f), V(-0.036f, 0.040f), V(-0.033f, 0.047f), V(-0.028f, 0.0505f), V(0.028f, 0.0505f),
                        V(0.033f, 0.047f), V(0.036f, 0.040f), V(0.036f, 0f) }, 32, 35f);
                    for (int i = 0; i < 16; i++) // nervures du pourtour
                    {
                        var turn = Quaternion.Euler(i * 22.5f, 0f, 0f);
                        k.Box(Poly, hub + turn * new Vector3(0f, 0.0500f, 0f), new Vector3(0.050f, 0.004f, 0.006f), 0f, turn);
                    }
                    k.Tube(Worn, hub, AlongX, 0.034f, 0.031f, -0.0368f, 0.0368f, 0.0005f, 28);
                    k.Cylinder(Steel, hub, AlongX, 0.008f, -0.0385f, 0.0385f, 0.001f, 14);
                    // Manivelle de remontage, à l'avant.
                    k.Box(Met, hub + new Vector3(0.0395f, 0.010f, 0f), new Vector3(0.004f, 0.034f, 0.009f), 0.001f, default, Worn);
                    break;
                }
                default: // 7,62 court 2,2 × 9 × 7 cm
                    height = 0.09f;
                    k.Box(Poly, new Vector3(0f, -0.045f - open / 2f, 0f), new Vector3(0.07f, 0.084f - open, 0.022f), 0.002f);
                    FeedLips(k, Poly, 0.07f, 0.022f, open);
                    k.Box(Poly, new Vector3(0f, -0.088f, 0f), new Vector3(0.074f, 0.006f, 0.025f), 0.002f);
                    break;
            }
            var root = new GameObject("Magazine_" + type);
            var v = root.AddComponent<MagazineView>();
            v.Type = type;
            k.Build("Model", root.transform, $"{AmmoMeshDir}/Magazine_{type}.asset",
                Palette(type == AmmoType.Pistol9 || type == AmmoType.Smg9 ? WeaponId.Pistol : type == AmmoType.Sniper308 ? WeaponId.Sniper : WeaponId.Rifle));
            MagazineWindows.Fit(root.transform.Find("Model"), type);
            v.GripPoint = Point(root, "GripPoint", new Vector3(0f, -Mathf.Min(0.045f, height * 0.4f), 0f));
            v.Height = height;
            v.GripPoint.localRotation = Quaternion.Euler(0f, 90f, 0f); // avant de la main (+z) = balles (+x)
            // Haut du chargeur (E11) : deux cartouches couchées, pointe vers l'avant (+x), sur deux rangs décalés (±z) ;
            // MagazineView place la plus haute selon le nombre de balles.
            float wide = WeaponCatalog.RoundOf(type) == AmmoType.Pistol9 ? 0.032f : WeaponCatalog.RoundOf(type) == AmmoType.Rifle556 ? 0.06f : 0.07f;
            // 7,62 : la cartouche (7,1 cm) était plus longue que le chargeur ; réduite de 10 % pour ne plus dépasser
            // des parois (retour casque 2026-12-10).
            float fit = type == AmmoType.Sniper308 ? 0.9f : 1f;
            float len = rlen * fit, rad = rr * fit;
            float cx = -wide / 2f + Mathf.Min(len, wide - 0.003f) / 2f + 0.0015f;
            v.RoundTopY = -rad * 0.75f;
            v.RoundSecondY = v.RoundTopY - rad * 1.5f;
            for (int i = 0; i < 2; i++)
            {
                float z = (i == 0 ? -1f : 1f) * rad * (fit < 1f ? 0.78f : 0.86f);
                v.TopRounds[i] = RoundMeshes.Spawn(WeaponCatalog.RoundOf(type), "TopRound" + i, root.transform, new Vector3(cx, v.RoundTopY, z),
                    Quaternion.Euler(0f, 90f, 0f));
                v.TopRounds[i].transform.localScale = Vector3.one * fit;
            }
            return PrefabBuilder.Save(root, $"{AmmoPrefabDir}/Magazine_{type}.prefab").GetComponent<MagazineView>();
        }

        // ---------- Pistolet ----------

        /// <summary>Pivot du canon basculant du pistolet (repère de l'arme), près de la bouche.</summary>
        static Vector3 PistolBarrelPivot(Dims d) => new Vector3(0f, d.BoreY, 0.150f);

        /// <summary>Section (x, y) extrudée le long de z entre z0 et z1 (parois de glissière, capot de canon).</summary>
        static void ExtrudeZ(MeshKit m, int sub, IList<Vector2> xy, float z0, float z1, float c = 0f, int edgeSub = -1)
        {
            // Repère tourné : x local → z de l'arme, z local → −x de l'arme ; le profil (z, y) d'Extrude reçoit donc (−x, y).
            var p = new List<Vector2>(xy.Count);
            foreach (var q in xy) p.Add(new Vector2(-q.x, q.y));
            m.At(Vector3.zero, Quaternion.Euler(0f, -90f, 0f), () => m.Extrude(sub, p, z0, z1, c, edgeSub));
        }

        static void Pistol(MeshKit k, MeshKit ir, MeshKit mag, MeshKit sl, MeshKit barrel, Dims d)
        {
            float by = d.BoreY;
            // Glissière (pièce mobile), creuse au milieu : arrière plein jusqu'à la face de culasse (z −0,008), avant plein
            // (z 0,052 → bouche), et entre les deux des parois (flanc gauche, dessus, flanc droit percé de la fenêtre
            // d'éjection z 0,008 → 0,042, y 0,049 → dessus, qui mord sur l'arête droite du dessus). Pas de fond : la carcasse
            // ferme dessous. Les parois s'enfoncent de 2,5 mm dans les parties pleines (comblent leurs chanfreins).
            sl.Extrude(Met, Fillet(3, P(-0.044f, 0.040f, 0.0015f), P(-0.008f, 0.040f), P(-0.008f, 0.070f), P(-0.040f, 0.070f, 0.003f),
                P(-0.046f, 0.064f, 0.002f)), -0.013f, 0.013f, 0.0025f, Worn);
            sl.Extrude(Met, Fillet(3, P(0.052f, 0.040f), P(0.160f, 0.040f, 0.0015f), P(0.160f, 0.064f, 0.003f), P(0.150f, 0.070f, 0.004f),
                P(0.052f, 0.070f)), -0.013f, 0.013f, 0.0025f, Worn);
            const float wz0 = -0.0105f, wz1 = 0.0545f, portZ0 = 0.008f, portZ1 = 0.042f, portY = 0.0495f;
            // Arêtes extérieures (chanfreins 2,5 mm, comme les parties pleines) et biseaux de la fenêtre : prismes à part en
            // métal usé, posés dans l'encoche laissée par la section principale.
            void Worn3(Vector2 a, Vector2 b, Vector2 c, float z0, float z1) => ExtrudeZ(sl, Worn, new[] { a, b, c }, z0, z1);
            // Flanc gauche + dessus (l'arête droite du dessus est taillée en biseau par la fenêtre).
            ExtrudeZ(sl, Met, new[] { V(-0.010f, 0.040f), V(-0.0105f, 0.040f), V(-0.0105f, 0.0425f), V(-0.013f, 0.0425f), V(-0.013f, 0.0675f),
                V(-0.0105f, 0.0675f), V(-0.0105f, 0.070f), V(0.0050f, 0.070f), V(0.0050f, 0.066f), V(-0.010f, 0.066f) }, wz0, wz1);
            Worn3(V(-0.0105f, 0.040f), V(-0.013f, 0.0425f), V(-0.0105f, 0.0425f), wz0, wz1);
            Worn3(V(-0.013f, 0.0675f), V(-0.0105f, 0.070f), V(-0.0105f, 0.0675f), wz0, wz1);
            Worn3(V(0.0050f, 0.070f), V(0.0065f, 0.070f), V(0.0050f, 0.066f), portZ0, portZ1);
            // Flanc droit sous la fenêtre (bord biseauté).
            ExtrudeZ(sl, Met, new[] { V(0.010f, 0.040f), V(0.0105f, 0.040f), V(0.0105f, 0.0425f), V(0.013f, 0.0425f), V(0.013f, portY - 0.0005f),
                V(0.0115f, portY - 0.0005f), V(0.0115f, portY + 0.001f), V(0.010f, portY + 0.001f) }, wz0, wz1);
            Worn3(V(0.0105f, 0.040f), V(0.013f, 0.0425f), V(0.0105f, 0.0425f), wz0, wz1);
            Worn3(V(0.013f, portY - 0.0005f), V(0.0115f, portY + 0.001f), V(0.0115f, portY - 0.0005f), portZ0, portZ1);
            // Flanc droit et coin du dessus, derrière et devant la fenêtre.
            var corner = new[] { V(0.010f, portY - 0.0005f), V(0.013f, portY - 0.0005f), V(0.013f, 0.0675f), V(0.0105f, 0.0675f), V(0.0105f, 0.070f), V(0.0050f, 0.070f),
                V(0.0050f, 0.066f), V(0.010f, 0.066f) };
            ExtrudeZ(sl, Met, corner, wz0, portZ0);
            ExtrudeZ(sl, Met, corner, portZ1, wz1);
            Worn3(V(0.013f, 0.0675f), V(0.0105f, 0.070f), V(0.0105f, 0.0675f), wz0, portZ0);
            Worn3(V(0.013f, 0.0675f), V(0.0105f, 0.070f), V(0.0105f, 0.0675f), portZ1, wz1);
            // Face de culasse : percuteur.
            sl.Cylinder(Rub, new Vector3(0f, by, 0f), default, 0.0011f, -0.0086f, -0.00795f, 0f, 12);
            // Bague de canon sur la face avant : le canon (pièce à part) sort au travers.
            sl.Tube(Steel, new Vector3(0f, by, 0f), default, 0.0076f, 0.0062f, 0.1575f, 0.1603f, 0.0005f, 32);
            PistolBarrel(barrel, d);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int i = 0; i < 7; i++)
                    sl.Box(Met, new Vector3(sx * 0.0132f, 0.055f, -0.036f + i * 0.0042f), new Vector3(0.0012f, 0.02f, 0.0018f), 0.0005f, default, Worn);
                for (int i = 0; i < 5; i++)
                    sl.Box(Met, new Vector3(sx * 0.0132f, 0.056f, 0.114f + i * 0.0042f), new Vector3(0.0012f, 0.016f, 0.0018f), 0.0005f, default, Worn);
            }
            // Bouchon de ressort sous la bague.
            sl.Cylinder(Steel, new Vector3(0f, 0.0455f, 0f), default, 0.0042f, 0.148f, 0.1585f, 0.0006f, 20);
            // Plaque d'optique et son rail.
            k.Box(Met, new Vector3(0f, 0.0715f, 0.070f), new Vector3(0.019f, 0.003f, 0.032f), 0.0008f, default, Worn);
            Rail(k, Met, Worn, d.RailY, d.RailZ0 - 0.004f, d.RailZ1 + 0.004f, 0.0725f, 0.019f);

            // Carcasse polymère, cache-poussière lisse jusqu'à la bouche (pas de rail : photo de référence 1911).
            k.Extrude(Poly, Fillet(3, P(-0.040f, 0.028f, 0.002f), P(0.157f, 0.028f, 0.004f), P(0.157f, 0.041f, 0.001f), P(-0.044f, 0.041f, 0.001f)),
                -0.0115f, 0.0115f, 0.0015f);

            // Poignée inclinée (≈ 18°) ; plaquettes, talon, pontet, détente, arrêtoir, chien, sûretés : PistolFrame1911.
            k.Extrude(Poly, Fillet(5, P(0.028f, 0.036f), P(0.027f, 0.030f, 0.004f), P(0.017f, 0.000f, 0.02f), P(-0.0064f, -0.070f, 0.006f),
                P(-0.0524f, -0.070f, 0.008f), P(-0.029f, 0.000f, 0.03f), P(-0.024f, 0.022f, 0.008f), P(-0.048f, 0.034f, 0.004f), P(-0.040f, 0.041f)),
                -0.015f, 0.015f, 0.005f, -1, 50f);
            PistolFrame1911(k, mag, d);

            // Mire : cran arrière en deux plots, guidon.
            ir.Box(Met, new Vector3(0f, 0.0715f, -0.036f), new Vector3(0.019f, 0.003f, 0.008f), 0.0008f, default, Worn);
            for (int sx = -1; sx <= 1; sx += 2)
                ir.Box(Met, new Vector3(sx * 0.0048f, 0.0735f, -0.036f), new Vector3(0.0055f, 0.007f, 0.007f), 0.0008f, default, Worn);
            ir.Box(Met, new Vector3(0f, 0.0732f, 0.150f), new Vector3(0.003f, 0.0065f, 0.004f), 0.0006f, default, Worn);
        }

        /// <summary>
        /// Canon entier du pistolet (pièce basculante), dessiné en coordonnées de l'arme puis ramené au pivot : chambre
        /// creuse ouverte à l'arrière (on y voit l'étui), capot qui remplit la fenêtre d'éjection au repos, tenon dessous,
        /// tube jusqu'à la bouche, âme sombre.
        /// </summary>
        static void PistolBarrel(MeshKit barrel, Dims d)
        {
            float by = d.BoreY;
            barrel.At(-PistolBarrelPivot(d), () =>
            {
                var axis = new Vector3(0f, by, 0f);
                // Chambre (Ø ext. 13,6 mm, int. 10,4 mm) puis cône vers le tube (Ø 11,6 / 9,2 mm) ; profil (z, rayon) fermé :
                // face arrière, extérieur vers l'avant, bouche, alésage vers l'arrière (raccord de chambre), chanfrein d'entrée.
                barrel.Lathe(Steel, axis, default, new[]
                {
                    V(-0.005f, 0.0056f), V(-0.005f, 0.0063f), V(-0.0045f, 0.0068f), V(0.028f, 0.0068f), V(0.032f, 0.0058f),
                    V(0.1601f, 0.0058f), V(0.1606f, 0.0053f), V(0.1606f, 0.0046f), V(0.0160f, 0.0046f), V(0.0125f, 0.0052f),
                    V(-0.0046f, 0.0052f), V(-0.005f, 0.0056f),
                }, 32, 30f);
                // Capot : bloc à dessus plat (juste sous le dessus intérieur de la glissière), qui chevauche la chambre.
                float yb = by - 0.003f, ra = 0.0066f, hw = 0.0085f, top = 0.0655f;
                float a0 = Mathf.Asin((yb - by) / ra) * Mathf.Rad2Deg;
                var hood = new List<Vector3> { P(-hw, yb), P(-hw, top, 0.0015f), P(hw, top, 0.0015f), P(hw, yb) };
                foreach (var q in Arc(new Vector2(0f, by), ra, a0, 180f - a0, 16)) hood.Add(P(q.x, q.y));
                ExtrudeZ(barrel, Steel, Fillet(3, hood.ToArray()), -0.005f, 0.030f, 0.0006f);
                // Tenon sous la chambre.
                barrel.Box(Steel, new Vector3(0f, 0.048f, 0.007f), new Vector3(0.0075f, 0.009f, 0.016f), 0.0008f);
                // Âme sombre à la bouche.
                barrel.Cylinder(Rub, axis, default, 0.00455f, 0.150f, 0.1575f, 0f, 20); // en retrait : on voit le bord de l'âme
            });
        }

        // ---------- Fusil d'assaut ----------

        // Fenêtre découpée dans le flanc droit de la carcasse supérieure (y), un peu plus haute que la culasse affichée :
        // la balle de chambre, dans l'axe du canon (y 0,074), s'y voit entière.
        const float RifleWinY0 = 0.0675f, RifleWinY1 = 0.0845f;

        /// <summary>
        /// Carcasse supérieure du fusil d'assaut : même tracé extérieur que l'ancien bloc plein (x ±0,0115, y 0,061 → 0,095,
        /// z −0,100 → 0,145, arêtes chanfreinées en métal usé), creusée autour de la fenêtre : parois de 2 mm, dessus de
        /// 4 mm (le rail s'y pose), pas de fond (la carcasse inférieure ferme dessous). Les parois s'enfoncent de 2,5 mm
        /// dans les parties pleines (comblent leurs chanfreins). Fond sombre contre la paroi gauche, cache de culasse ouvert
        /// sous la fenêtre.
        /// </summary>
        static void RifleUpper(MeshKit k, float zr = -0.100f, float zf = 0.145f)
        {
            const float W = 0.0115f, w = 0.0095f, yb = 0.061f, yt = 0.095f, yi = 0.091f, c = 0.0018f;
            const float pz0 = RiflePortZ0, pz1 = RiflePortZ0 + RiflePortLength;
            const float wz0 = pz0 - 0.010f, wz1 = pz1 + 0.010f;
            k.Extrude(Met, Fillet(3, P(zr, yb, 0.002f), P(wz0 + 0.0025f, yb), P(wz0 + 0.0025f, yt), P(zr, yt, 0.003f)), -W, W, c, Worn);
            k.Extrude(Met, Fillet(3, P(wz1 - 0.0025f, yb), P(zf, yb, 0.002f), P(zf, yt, 0.002f), P(wz1 - 0.0025f, yt)), -W, W, c, Worn);
            void Worn3(Vector2 a, Vector2 b, Vector2 e, float z0, float z1) => ExtrudeZ(k, Worn, new[] { a, b, e }, z0, z1);
            // Flanc gauche + dessus.
            ExtrudeZ(k, Met, new[] { V(-w, yb), V(-W + c, yb), V(-W + c, yb + c), V(-W, yb + c), V(-W, yt - c), V(-W + c, yt - c), V(-W + c, yt),
                V(w, yt), V(w, yi), V(-w, yi) }, wz0, wz1);
            Worn3(V(-W + c, yb), V(-W, yb + c), V(-W + c, yb + c), wz0, wz1);
            Worn3(V(-W, yt - c), V(-W + c, yt), V(-W + c, yt - c), wz0, wz1);
            // Flanc droit : sous la fenêtre, au-dessus (avec l'arête du dessus), puis derrière et devant la fenêtre.
            ExtrudeZ(k, Met, new[] { V(w, yb), V(W - c, yb), V(W - c, yb + c), V(W, yb + c), V(W, RifleWinY0), V(w, RifleWinY0) }, wz0, wz1);
            Worn3(V(W - c, yb), V(W, yb + c), V(W - c, yb + c), wz0, wz1);
            ExtrudeZ(k, Met, new[] { V(w, RifleWinY1), V(W, RifleWinY1), V(W, yt - c), V(W - c, yt - c), V(W - c, yt), V(w, yt) }, wz0, wz1);
            Worn3(V(W, yt - c), V(W - c, yt), V(W - c, yt - c), wz0, wz1);
            var mid = new[] { V(w, RifleWinY0 - 0.0005f), V(W, RifleWinY0 - 0.0005f), V(W, RifleWinY1 + 0.0005f), V(w, RifleWinY1 + 0.0005f) };
            ExtrudeZ(k, Met, mid, wz0, pz0);
            ExtrudeZ(k, Met, mid, pz1, wz1);
            // Bords de la fenêtre en métal usé (fines baguettes dans l'épaisseur de la paroi).
            ExtrudeZ(k, Worn, new[] { V(w, RifleWinY0 - 0.0004f), V(W + 0.0001f, RifleWinY0 - 0.0004f), V(W + 0.0001f, RifleWinY0 + 0.0001f), V(w, RifleWinY0 + 0.0001f) }, pz0, pz1);
            ExtrudeZ(k, Worn, new[] { V(w, RifleWinY1 - 0.0001f), V(W + 0.0001f, RifleWinY1 - 0.0001f), V(W + 0.0001f, RifleWinY1 + 0.0004f), V(w, RifleWinY1 + 0.0004f) }, pz0, pz1);
            // Fond sombre contre la paroi gauche (intérieur), en face de la fenêtre.
            k.Box(Rub, new Vector3(-w + 0.0002f, (RifleWinY0 + RifleWinY1) / 2f, (pz0 + pz1) / 2f), new Vector3(0.0004f, yi - yb - 0.002f, RiflePortLength + 0.012f), 0f);
            // Cache de culasse : volet ouvert, rabattu contre la carcasse sous la fenêtre (charnière en bas de la fenêtre).
            k.Box(Met, new Vector3(W + 0.0006f, RifleWinY0 - 0.0055f, (pz0 + pz1) / 2f), new Vector3(0.0009f, 0.010f, RiflePortLength - 0.002f), 0.0003f, default, Worn);
            k.Cylinder(Steel, new Vector3(W + 0.0008f, RifleWinY0 - 0.0005f, 0f), default, 0.0009f, pz0 - 0.002f, pz1 + 0.002f, 0.0002f, 10);
        }

        /// <summary>
        /// Culasse du fusil d'assaut vue par la fenêtre (EjectionBolt, origine à l'arrière de la fenêtre, à droite) :
        /// porte-culasse cylindrique dans l'axe du canon, tête de culasse plus fine devant, extracteur, rainures de
        /// l'assistance de fermeture. Recule de la course (translation) : sa face avant recule dans la carcasse.
        /// </summary>
        static void RifleCarrier(MeshKit m, Dims d)
        {
            const float L = RiflePortLength;
            var o = new Vector3(-0.0140f, d.BoreY - RiflePortY, 0f); // axe du canon, dans le repère de la pièce
            m.Cylinder(Steel, o, default, 0.0088f, 0f, L * 0.62f, 0.0007f, 28);
            m.Cylinder(Steel, o, default, 0.0062f, L * 0.62f - 0.001f, L, 0.0005f, 24);
            m.Box(Met, o + new Vector3(0.0059f, 0.0012f, L * 0.84f), new Vector3(0.0012f, 0.0028f, L * 0.26f), 0.0003f);  // extracteur
            for (int i = 0; i < 5; i++) // rainures de l'assistance de fermeture, flanc droit du porte-culasse
                m.Box(Met, o + new Vector3(0.0084f, 0.0018f, 0.006f + i * 0.0035f), new Vector3(0.0012f, 0.0042f, 0.0014f), 0.0003f);
            m.Cylinder(Met, o + new Vector3(0f, 0.0082f, L * 0.45f), Quaternion.Euler(-90f, 0f, 0f), 0.0018f, 0f, 0.0012f, 0.0003f, 12); // axe de came
        }

        // ---------- Fusil à pompe ----------

        /// <summary>Fenêtre d'éjection du fusil à pompe : arrière (z) et longueur (m).</summary>
        const float EjectPortZ0 = 0.015f, EjectPortLength = 0.050f;
        // Fenêtre d'éjection du fusil de précision (côté droit du boîtier).
        const float SniperPortZ0 = -0.004f, SniperPortLength = 0.058f;
        // Fenêtre d'éjection du fusil d'assaut (côté droit de la carcasse supérieure).
        const float RiflePortZ0 = 0.001f, RiflePortLength = 0.058f, RiflePortY = 0.0765f;

        static void Shotgun(MeshKit k, MeshKit ir, MeshKit pumpKit, Dims d)
        {
            float by = d.BoreY;
            // Boîte de culasse (étape 15.5) : même tracé extérieur, creusée en haut autour de la fenêtre d'éjection (côté
            // droit, vrai trou ; la culasse EjectionBolt et la cartouche de chambre, à part, s'y voient), rail.
            ShotgunReceiver(k);
            Rail(k, Met, Worn, d.RailY, d.RailZ0 - 0.006f, d.RailZ1 + 0.006f, 0.0895f);
            // Sécurité transversale, arrêtoir de pompe.
            k.Cylinder(Steel, new Vector3(-0.0150f, 0.030f, 0.052f), AlongX, 0.0032f, 0f, 0.030f, 0.0005f, 14);
            k.Box(Met, new Vector3(-0.0110f, 0.028f, 0.030f), new Vector3(0.002f, 0.004f, 0.012f), 0.0006f, default, Worn);

            // Plaque de détente, poignée, pontet, queue de détente.
            k.Extrude(Poly, Fillet(3, P(-0.050f, 0.036f, 0.002f), P(0.062f, 0.032f, 0.002f), P(0.062f, 0.022f, 0.004f), P(-0.040f, 0.026f, 0.004f)),
                -0.012f, 0.012f, 0.0015f);
            Grip(k, 0.015f);
            k.Extrude(Poly, Band(new[] { V(0.019f, 0.022f), V(0.023f, 0.003f), V(0.052f, 0.001f), V(0.060f, 0.008f), V(0.062f, 0.026f) }, 0.0055f),
                -0.006f, 0.006f, 0.0015f);
            Trigger(k, ShotgunTrigger);

            // Canon court sous un bouclier thermique ajouré, tube magasin, bouchon moleté, collier, pompe rainurée, barres d'action.
            float mz = d.MuzzleZ;
            k.Lathe(Steel, new Vector3(0f, by, 0f), default, new[] { V(0.140f, 0f), V(0.140f, 0.0125f), V(0.170f, 0.0125f), V(0.180f, 0.0115f),
                V(mz - 0.001f, 0.0115f), V(mz, 0.0105f), V(mz, 0.0093f), V(mz - 0.012f, 0.0093f), V(mz - 0.012f, 0f) }, 36);
            ExtrudeZ(k, Met, RingSector(by, 0.0152f, 0.0138f, -12f, 192f, 26), 0.428f, 0.596f);
            for (int i = 0; i < 6; i++)
                foreach (float a in new[] { 25f, 65f, 115f, 155f })
                {
                    var turn = Quaternion.Euler(0f, 0f, a - 90f);
                    k.Box(Rub, new Vector3(0f, by, 0.446f + i * 0.0265f) + turn * new Vector3(0f, 0.01515f, 0f), new Vector3(0.0050f, 0.0003f, 0.0170f), 0f, turn);
                }
            k.Cylinder(Steel, new Vector3(0f, 0.047f, 0f), default, 0.0105f, 0.140f, 0.606f, 0.001f, 24);
            k.Lathe(Met, new Vector3(0f, 0.047f, 0f), default, new[] { V(0.606f, 0f), V(0.606f, 0.0125f), V(0.630f, 0.0125f), V(0.634f, 0.010f), V(0.634f, 0f) }, 48, 30f, 12, 0.08f);
            k.Box(Met, new Vector3(0f, 0.059f, 0.604f), new Vector3(0.020f, 0.042f, 0.013f), 0.002f, default, Worn);
            k.Cylinder(Steel, new Vector3(-0.0115f, 0.0585f, 0.604f), AlongX, 0.0028f, 0f, 0.0230f, 0.0005f, 12);
            var pump = new List<Vector2> { V(0.240f, 0f), V(0.240f, 0.0190f), V(0.246f, 0.0225f) };
            for (int i = 0; i < 8; i++)
            {
                float z = 0.258f + i * 0.019f;
                pump.Add(V(z, 0.0225f)); pump.Add(V(z + 0.002f, 0.0205f)); pump.Add(V(z + 0.011f, 0.0205f)); pump.Add(V(z + 0.013f, 0.0225f));
            }
            pump.Add(V(0.414f, 0.0225f)); pump.Add(V(0.420f, 0.0195f)); pump.Add(V(0.420f, 0f));
            pumpKit.At(new Vector3(0f, 0.049f, 0f), Quaternion.identity, new Vector3(1f, 1.12f, 1f), () => pumpKit.Lathe(Poly, Vector3.zero, default, pump, 32, 30f));
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(Steel, new Vector3(sx * 0.0095f, 0.046f, 0.19f), new Vector3(0.0018f, 0.004f, 0.10f), 0.0005f);

            // Crosse réglable du fusil d'assaut.
            Stock(k, 0.0600f, -0.100f); // sous l'axe : elle ne bouche pas la vue en joue

            // Mire : œilleton sur le rail, guidon sur le canon.
            RearAperture(ir, d.RailZ0, d.RailY);
            FrontPost(ir, mz - 0.022f, by + 0.0095f, d.RailY + 0.010f);
        }

        // Fenêtre découpée dans la boîte de culasse du fusil à pompe (y) : la cartouche de chambre (axe y 0,0708) s'y voit entière.
        const float ShotgunWinY0 = 0.0605f, ShotgunWinY1 = 0.0815f;

        /// <summary>
        /// Boîte de culasse du fusil à pompe : même tracé extérieur que l'ancien bloc plein (x ±0,0145, arêtes chanfreinées),
        /// mais entaillée en haut autour de la fenêtre (fond plein à y 0,052) ; l'entaille est refermée par des parois de
        /// 2 mm (flanc gauche, dessus de 4 mm, flanc droit percé de la fenêtre) qui s'enfoncent de 2,5 mm dans la partie
        /// pleine. Fond sombre contre la paroi gauche.
        /// </summary>
        static void ShotgunReceiver(MeshKit k)
        {
            const float W = 0.0145f, w = 0.0125f, yb = 0.0495f, floorY = 0.052f, yt = 0.090f, yi = 0.086f, c = 0.002f;
            const float pz0 = EjectPortZ0, pz1 = EjectPortZ0 + EjectPortLength;
            const float wz0 = pz0 - 0.010f, wz1 = pz1 + 0.010f;
            k.Extrude(Met, Fillet(3, P(-0.100f, yt, 0.004f), P(wz0 + 0.0025f, yt), P(wz0 + 0.0025f, floorY), P(wz1 - 0.0025f, floorY), P(wz1 - 0.0025f, yt),
                P(0.140f, yt, 0.004f), P(0.140f, 0.032f, 0.004f), P(0.050f, 0.030f, 0.004f), P(-0.050f, 0.034f, 0.004f), P(-0.100f, 0.050f, 0.008f)),
                -W, W, c, Worn);
            // Flanc gauche + dessus (arête du dessus chanfreinée en métal usé).
            ExtrudeZ(k, Met, new[] { V(-w, yb), V(-W, yb), V(-W, yt - c), V(-W + c, yt - c), V(-W + c, yt), V(w, yt), V(w, yi), V(-w, yi) }, wz0, wz1);
            ExtrudeZ(k, Worn, new[] { V(-W, yt - c), V(-W + c, yt), V(-W + c, yt - c) }, wz0, wz1);
            // Flanc droit : sous la fenêtre, au-dessus (avec l'arête), derrière et devant.
            ExtrudeZ(k, Met, new[] { V(w, yb), V(W, yb), V(W, ShotgunWinY0), V(w, ShotgunWinY0) }, wz0, wz1);
            ExtrudeZ(k, Met, new[] { V(w, ShotgunWinY1), V(W, ShotgunWinY1), V(W, yt - c), V(W - c, yt - c), V(W - c, yt), V(w, yt) }, wz0, wz1);
            ExtrudeZ(k, Worn, new[] { V(W, yt - c), V(W - c, yt), V(W - c, yt - c) }, wz0, wz1);
            var mid = new[] { V(w, ShotgunWinY0 - 0.0005f), V(W, ShotgunWinY0 - 0.0005f), V(W, ShotgunWinY1 + 0.0005f), V(w, ShotgunWinY1 + 0.0005f) };
            ExtrudeZ(k, Met, mid, wz0, pz0);
            ExtrudeZ(k, Met, mid, pz1, wz1);
            // Bords de la fenêtre en métal usé.
            ExtrudeZ(k, Worn, new[] { V(w, ShotgunWinY0 - 0.0004f), V(W + 0.0001f, ShotgunWinY0 - 0.0004f), V(W + 0.0001f, ShotgunWinY0 + 0.0001f), V(w, ShotgunWinY0 + 0.0001f) }, pz0, pz1);
            ExtrudeZ(k, Worn, new[] { V(w, ShotgunWinY1 - 0.0001f), V(W + 0.0001f, ShotgunWinY1 - 0.0001f), V(W + 0.0001f, ShotgunWinY1 + 0.0004f), V(w, ShotgunWinY1 + 0.0004f) }, pz0, pz1);
            // Fond sombre contre la paroi gauche (intérieur), en face de la fenêtre.
            k.Box(Rub, new Vector3(-w + 0.0002f, (floorY + yi) / 2f, (pz0 + pz1) / 2f), new Vector3(0.0004f, yi - floorY - 0.001f, EjectPortLength + 0.012f), 0f);
        }

        /// <summary>
        /// Culasse du fusil à pompe vue par la fenêtre (EjectionBolt, origine à l'arrière de la fenêtre, à droite) : bloc
        /// cylindrique dans l'axe du canon, face avant un peu plus fine, extracteur. Recule de la course de la pompe
        /// (translation) : sa face avant recule dans la boîte de culasse.
        /// </summary>
        static void ShotgunBolt(MeshKit m, Dims d)
        {
            const float L = EjectPortLength;
            var o = new Vector3(-0.0156f, d.BoreY - 0.071f, 0f); // axe du canon, dans le repère de la pièce
            m.Cylinder(Steel, o, default, 0.0115f, 0f, L - 0.005f, 0.0006f, 28);
            m.Cylinder(Steel, o, default, 0.0108f, L - 0.0055f, L, 0.0007f, 28);
            m.Box(Met, o + new Vector3(0.0108f, 0.0020f, L - 0.006f), new Vector3(0.0014f, 0.0040f, 0.011f), 0.0003f); // extracteur
            m.Box(Met, o + new Vector3(0.0112f, -0.0030f, L * 0.4f), new Vector3(0.0008f, 0.0016f, L * 0.55f), 0.0003f); // rainure de barre d'action
        }

        // ---------- Fusil de précision à verrou ----------

        static void Sniper(MeshKit k, MeshKit ir, MeshKit mag, MeshKit bolt, MeshKit lift, Dims d)
        {
            float by = d.BoreY;
            // Boîte de culasse ronde (étape 15.5) : arrière plein, tube creux percé en haut à droite de la vraie fenêtre
            // d'éjection (le corps du verrou s'y voit, et la balle verrou ouvert), avant plein ; tenon, rail.
            SniperReceiver(k, by);
            k.Cylinder(Steel, new Vector3(0f, by, 0f), default, 0.0175f, 0.130f, 0.140f, 0.001f, 32);
            Rail(k, Met, Worn, d.RailY, d.RailZ0 - 0.012f, d.RailZ1 + 0.012f, 0.0885f);
            // Verrou (E9) : manchon arrière et chien (reculent), puis corps et levier à boule (tournent), repère du levier
            // (origine sur l'axe du canon).
            bolt.Lathe(Steel, new Vector3(0f, by, 0f), default, new[] { V(-0.142f, 0f), V(-0.142f, 0.009f), V(-0.134f, 0.0135f), V(-0.108f, 0.0135f), V(-0.108f, 0f) }, 28);
            bolt.Cylinder(Steel, new Vector3(0f, by, 0f), default, 0.0042f, -0.150f, -0.140f, 0.0006f, 14);
            lift.Cylinder(Steel, Vector3.zero, default, 0.0095f, -0.108f, 0.000f, 0.0008f, 24);
            var a = new Vector3(0.014f, 0.077f - by, -0.078f);
            var b = new Vector3(0.040f, 0.054f - by, -0.090f);
            var dir = b - a;
            var rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            lift.Cylinder(Steel, a, rot, 0.0032f, 0f, dir.magnitude, 0.0005f, 12);
            lift.Lathe(Steel, b, rot, new[] { V(-0.010f, 0f), V(-0.009f, 0.005f), V(-0.006f, 0.0085f), V(0f, 0.0095f), V(0.006f, 0.0085f), V(0.009f, 0.005f), V(0.010f, 0f) }, 20, 60f);

            // Canon lourd cannelé, frein de bouche à trois chambres.
            float mz = d.MuzzleZ;
            k.Lathe(Steel, new Vector3(0f, by, 0f), default, new[] { V(0.132f, 0f), V(0.132f, 0.0145f), V(0.180f, 0.0145f), V(0.240f, 0.0118f), V(0.245f, 0.0118f), V(0.245f, 0f) }, 32);
            k.Lathe(Steel, new Vector3(0f, by, 0f), default, new[] { V(0.244f, 0f), V(0.244f, 0.0118f), V(0.660f, 0.0104f), V(0.660f, 0f) }, 48, 40f, 6, 0.14f);
            k.Lathe(Steel, new Vector3(0f, by, 0f), default, new[] { V(0.659f, 0f), V(0.659f, 0.0104f), V(mz - 0.050f, 0.0098f), V(mz - 0.050f, 0f) }, 32);
            foreach (var (z0, z1) in new[] { (-0.056f, -0.038f), (-0.029f, -0.020f), (-0.009f, 0f) })
                k.Box(Met, new Vector3(0f, by, mz + (z0 + z1) / 2f), new Vector3(0.026f, 0.022f, z1 - z0), 0.002f, default, Worn);
            for (int sy = -1; sy <= 1; sy += 2)
                k.Box(Met, new Vector3(0f, by + sy * 0.009f, mz - 0.028f), new Vector3(0.016f, 0.004f, 0.054f), 0.0012f, default, Worn);
            k.Cylinder(Rub, new Vector3(0f, by, 0f), default, 0.0045f, mz - 0.0045f, mz + 0.0005f, 0f, 16);

            // Poignée inclinée affinée (une main en fait le tour), au dos creusé pour la base du pouce.
            k.Extrude(Poly, Fillet(5, P(0.026f, 0.036f), P(0.022f, 0.026f, 0.004f), P(0.012f, -0.010f, 0.015f), P(-0.006f, -0.072f, 0.006f),
                P(-0.048f, -0.072f, 0.008f), P(-0.033f, -0.004f, 0.03f), P(-0.030f, 0.016f, 0.006f), P(-0.036f, 0.034f)),
                -0.0155f, 0.0155f, 0.005f, -1, 50f);
            // Châssis : corps en aluminium teinté qui porte le boîtier, garde-main flottant à fentes.
            k.Extrude(Poly, Fillet(4, P(0.146f, 0.059f, 0.003f), P(0.146f, 0.030f, 0.008f), P(0.136f, 0.021f, 0.004f), P(0.070f, 0.021f, 0.004f), P(0.062f, 0.026f, 0.004f), P(0.022f, 0.026f, 0.004f),
                P(-0.050f, 0.020f, 0.020f), P(-0.124f, 0.034f, 0.006f), P(-0.124f, 0.058f, 0.003f)), -0.0178f, 0.0178f, 0.0060f, -1, 50f);
            SlottedGuard(k, 0.0685f, 0.142f, 0.505f, Poly, -1);
            Rail(k, Met, Worn, d.RailY, 0.440f, 0.503f, 0.0945f);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                k.Box(Rub, new Vector3(sx * 0.01782f, 0.0430f, -0.080f), new Vector3(0.0004f, 0.0100f, 0.046f), 0f); // allégements du corps
                k.Box(Rub, new Vector3(sx * 0.01782f, 0.0430f, 0.040f), new Vector3(0.0004f, 0.0080f, 0.040f), 0f);
                foreach (float z in new[] { 0.068f, 0.136f })
                    k.Cylinder(Steel, new Vector3(sx * 0.0179f - 0.0008f, 0.0480f, z), AlongX, 0.0030f, 0f, 0.0016f, 0.0004f, 14);
            }

            // Crosse squelette : charnière, poutre basse sous la course du verrou, montant, jambe oblique, appui-joue réglable, plaque de couche.
            k.Box(Met, new Vector3(0f, 0.0455f, -0.128f), new Vector3(0.0330f, 0.0230f, 0.0120f), 0.0020f, default, Worn);
            k.Cylinder(Steel, new Vector3(-0.0165f, 0.0455f, -0.1285f), Quaternion.Euler(-90f, 0f, 0f), 0.0050f, -0.0125f, 0.0125f, 0.0008f, 18);
            k.Extrude(Poly, Fillet(4, P(-0.132f, 0.0565f, 0.002f), P(-0.215f, 0.0565f, 0.010f), P(-0.240f, 0.0700f, 0.010f), P(-0.345f, 0.0700f, 0.003f), P(-0.345f, 0.0440f, 0.003f),
                P(-0.240f, 0.0400f, 0.020f), P(-0.132f, 0.0360f, 0.002f)), -0.0145f, 0.0145f, 0.0035f, -1, 45f);
            k.Extrude(Poly, Fillet(4, P(-0.312f, 0.0480f), P(-0.345f, 0.0480f), P(-0.345f, -0.0240f, 0.004f), P(-0.318f, -0.0240f, 0.006f), P(-0.310f, -0.0050f, 0.008f)), -0.0150f, 0.0150f, 0.0035f, -1, 45f);
            k.Extrude(Poly, Band(new[] { V(-0.196f, 0.0420f), V(-0.226f, 0.0300f), V(-0.318f, -0.0140f) }, 0.0110f), -0.0100f, 0.0100f, 0.0030f, -1, 45f);
            foreach (float z in new[] { -0.308f, -0.266f })
                k.Cylinder(Steel, new Vector3(0f, 0.066f, z), Quaternion.Euler(-90f, 0f, 0f), 0.0036f, 0f, 0.012f, 0.0005f, 14);
            k.Extrude(Rub, Fillet(4, P(-0.328f, 0.0745f, 0.003f), P(-0.248f, 0.0745f, 0.003f), P(-0.254f, 0.0860f, 0.006f), P(-0.324f, 0.0880f, 0.005f)), -0.0150f, 0.0150f, 0.0055f, -1, 50f);
            k.Lathe(Met, new Vector3(0.0140f, 0.0570f, -0.280f), AlongX, new[] { V(0f, 0f), V(0f, 0.0075f), V(0.0065f, 0.0075f), V(0.0075f, 0.0065f), V(0.0075f, 0f) }, 40, 30f, 10, 0.10f);
            for (int i = 0; i < 3; i++) // cales de longueur devant la plaque de couche
                k.Box(i % 2 == 0 ? Met : Rub, new Vector3(0f, 0.030f, -0.3465f - i * 0.0030f), new Vector3(0.0300f, 0.1040f, 0.0028f), 0.0008f);
            k.Extrude(Rub, Fillet(4, P(-0.354f, 0.0900f, 0.002f), P(-0.365f, 0.0890f, 0.006f), P(-0.369f, 0.0330f, 0.06f), P(-0.365f, -0.0270f, 0.006f), P(-0.354f, -0.0280f, 0.002f)),
                -0.0190f, 0.0190f, 0.0040f, -1, 50f);

            // Pontet, détente, chargeur amovible, vis d'action, grenadières.
            k.Extrude(Met, Band(new[] { V(0.018f, 0.022f), V(0.022f, 0.004f), V(0.060f, 0.003f), V(0.068f, 0.010f), V(0.070f, 0.026f) }, 0.0045f),
                -0.0055f, 0.0055f, 0.0012f, Worn);
            Trigger(k, SniperTrigger);
            mag.Box(Met, new Vector3(0f, 0.016f, 0.104f), new Vector3(0.020f, 0.030f, 0.060f), 0.002f, default, Worn);
            k.Box(Met, new Vector3(0f, 0.022f, 0.138f), new Vector3(0.008f, 0.006f, 0.006f), 0.001f, default, Worn);
            // Mire de secours : œilleton sur le rail, guidon au bout du garde-main.
            RearAperture(ir, d.RailZ0 - 0.004f, d.RailY);
            FrontPost(ir, 0.489f, d.RailY - 0.002f, d.RailY + 0.010f);
        }

        // Fenêtre du précision : secteur du tube (degrés, 0 = côté droit, 90 = dessus), sous le rail.
        const float SniperWinA0 = -22f, SniperWinA1 = 48f;

        /// <summary>Secteur d'anneau (x, y) autour de l'axe, de a0 à a1 (degrés), rayons r et rIn.</summary>
        static Vector2[] RingSector(float by, float r, float rIn, float a0, float a1, int seg)
        {
            var pts = Arc(new Vector2(0f, by), r, a0, a1, seg);
            var inner = Arc(new Vector2(0f, by), rIn, a0, a1, seg);
            inner.Reverse();
            pts.AddRange(inner);
            return pts.ToArray();
        }

        /// <summary>
        /// Boîte de culasse du précision : même tube extérieur que l'ancien cylindre plein (r 0,0165, z −0,110 → 0,132,
        /// bouts chanfreinés), creusée autour de la fenêtre : paroi de 2 mm, fenêtre découpée en haut à droite
        /// (<see cref="SniperWinA0"/> → <see cref="SniperWinA1"/>) sur toute la longueur de la fenêtre d'éjection. Les
        /// parois s'enfoncent de 2,5 mm dans les parties pleines. Fond sombre à l'intérieur, en face de la fenêtre.
        /// </summary>
        static void SniperReceiver(MeshKit k, float by)
        {
            const float R = 0.0165f, rIn = 0.0145f;
            const float pz0 = SniperPortZ0, pz1 = SniperPortZ0 + SniperPortLength;
            const float wz0 = pz0 - 0.008f, wz1 = pz1 + 0.008f;
            var axis = new Vector3(0f, by, 0f);
            // Parties pleines : bouts extérieurs chanfreinés, bouts intérieurs francs (cachés dans les parois).
            k.Lathe(Met, axis, default, new[] { V(-0.110f, 0f), V(-0.110f, R - 0.002f), V(-0.108f, R), V(wz0 + 0.0025f, R), V(wz0 + 0.0025f, 0f) }, 32, 30f);
            k.Lathe(Met, axis, default, new[] { V(wz1 - 0.0025f, 0f), V(wz1 - 0.0025f, R), V(0.130f, R), V(0.132f, R - 0.002f), V(0.132f, 0f) }, 32, 30f);
            // Tube creux : tout le tour sauf la fenêtre, puis la fenêtre comblée derrière et devant.
            ExtrudeZ(k, Met, RingSector(by, R, rIn, SniperWinA1, SniperWinA0 + 360f, 52), wz0, wz1);
            var win = RingSector(by, R, rIn, SniperWinA0 - 1f, SniperWinA1 + 1f, 14);
            ExtrudeZ(k, Met, win, wz0, pz0);
            ExtrudeZ(k, Met, win, pz1, wz1);
            // Bords de la fenêtre en métal usé.
            foreach (float a in new[] { SniperWinA0, SniperWinA1 })
            {
                float s = a == SniperWinA0 ? 1f : -1f;
                ExtrudeZ(k, Worn, RingSector(by, R + 0.0001f, rIn, a - s * 1.2f, a + s * 0.15f, 1), pz0, pz1);
            }
            // Fond sombre contre la paroi, en face de la fenêtre.
            ExtrudeZ(k, Rub, RingSector(by, rIn + 0.0001f, rIn - 0.0003f, 120f, 245f, 16), pz0 - 0.004f, pz1 + 0.004f);
        }

        /// <summary>
        /// Corps du verrou vu par la fenêtre (EjectionBolt, origine à l'arrière de la fenêtre, à droite) : cylindre poli
        /// dans l'axe, tête à tenons devant, extracteur, cannelures. Recule de la course (translation) et tourne avec le
        /// levier autour de l'axe du canon (le corps arrière, sur BoltLift, recule avec la pièce mobile).
        /// </summary>
        static void SniperBoltBody(MeshKit m, Dims d)
        {
            const float L = SniperPortLength;
            var o = new Vector3(-0.0186f, -0.003f, 0f); // axe du canon, dans le repère de la pièce
            m.Cylinder(Steel, o, default, 0.0095f, -0.001f, L - 0.007f, 0.0004f, 28);
            m.Cylinder(Steel, o, default, 0.0086f, L - 0.0075f, L, 0.0006f, 24);
            for (int sy = -1; sy <= 1; sy += 2) // tenons de verrouillage
                m.Box(Steel, o + new Vector3(0f, sy * 0.0092f, L - 0.0040f), new Vector3(0.0050f, 0.0024f, 0.0070f), 0.0005f);
            m.Box(Met, o + new Vector3(0.0083f, 0.0018f, L - 0.0050f), new Vector3(0.0014f, 0.0030f, 0.0095f), 0.0003f); // extracteur
            for (int i = 0; i < 2; i++) // cannelures (côté droit)
                m.Box(Met, o + new Vector3(0.0091f, 0.0010f + i * 0.0045f, (L - 0.007f) / 2f), new Vector3(0.0010f, 0.0014f, L * 0.65f), 0.0003f);
        }

        // ---------- Pièces communes ----------

        static readonly Quaternion AlongX = Quaternion.Euler(0f, 90f, 0f);

        static Vector2 V(float z, float y) => new Vector2(z, y);

        /// <summary>Poignée de fusil inclinée (≈ 18°) avec panneaux en caoutchouc ; centrée sur l'origine.</summary>
        static void Grip(MeshKit k, float halfWidth)
        {
            k.Extrude(Poly, Fillet(5, P(0.027f, 0.038f), P(0.026f, 0.033f, 0.003f), P(0.014f, 0.000f, 0.02f), P(-0.0075f, -0.064f, 0.004f),
                P(-0.012f, -0.070f, 0.004f), P(-0.050f, -0.070f, 0.004f), P(-0.0455f, -0.062f, 0.004f), P(-0.024f, 0.000f, 0.03f),
                P(-0.016f, 0.026f, 0.006f), P(-0.013f, 0.038f)), -halfWidth, halfWidth, 0.0045f, -1, 50f);
            var panel = Fillet(3, P(0.013f, 0.020f, 0.003f), P(-0.010f, -0.055f, 0.004f), P(-0.035f, -0.055f, 0.004f), P(-0.011f, 0.020f, 0.003f));
            k.Extrude(Rub, panel, halfWidth - 0.0002f, halfWidth + 0.0006f, 0.0003f);
            k.Extrude(Rub, panel, -halfWidth - 0.0006f, -halfWidth + 0.0002f, 0.0003f);
        }

        // Queues de détente : position (z) et longueur sous la carcasse ; pontets assez grands pour un index ganté.
        static readonly (float Z, float Drop) RifleTrigger = (0.028f, 0.004f), ShotgunTrigger = (0.034f, 0.008f), SniperTrigger = (0.032f, 0.007f);

        /// <summary>Face avant de la queue de détente, au creux de sa courbe (là où se pose la pulpe de l'index).</summary>
        static Vector3 TriggerFace(WeaponId id)
        {
            if (id == WeaponId.Pistol) return new Vector3(0f, 0.019f, 0.038f);
            var (z, drop) = id == WeaponId.Sniper ? SniperTrigger : id == WeaponId.Shotgun ? ShotgunTrigger : RifleTrigger;
            return new Vector3(0f, 0.024f - drop * 0.6f, z + 0.00175f);
        }

        static void Trigger(MeshKit k, (float Z, float Drop) t)
        {
            float z = t.Z, d = t.Drop;
            k.Extrude(Steel, Band(new[] { V(z, 0.036f), V(z + 0.001f, 0.027f - d * 0.4f), V(z - 0.001f, 0.021f - d * 0.8f), V(z - 0.004f, 0.017f - d) }, 0.0035f),
                -0.0028f, 0.0028f, 0.0008f);
        }

        /// <summary>
        /// Rail crénelé (pas de 10 mm, dents de 5 mm) : dessus des dents à yTop, de z0 à z1,
        /// socle depuis baseBottom.
        /// </summary>
        static void Rail(MeshKit k, int sub, int edge, float yTop, float z0, float z1, float baseBottom, float width = 0.0212f)
        {
            const float toothH = 0.0035f, pitch = 0.01f, tooth = 0.0052f;
            float midZ = (z0 + z1) / 2f, len = z1 - z0;
            float spineTop = yTop - toothH * 0.6f;
            if (spineTop - baseBottom > 0.0005f)
                k.Box(sub, new Vector3(0f, (spineTop + baseBottom) / 2f, midZ), new Vector3(0.0156f, spineTop - baseBottom, len), 0.0006f, default, edge);
            int count = Mathf.Max(1, Mathf.FloorToInt((len - tooth) / pitch) + 1);
            float start = midZ - (count - 1) * pitch / 2f;
            for (int i = 0; i < count; i++)
                RailTooth(k, sub, edge, new Vector3(0f, yTop, start + i * pitch), new Vector3(width, toothH, tooth), 0.0008f);
        }

        /// <summary>Dent de rail posée sur le socle, dessus centré en top : arêtes du dessus chanfreinées, pas de dessous (caché).</summary>
        static void RailTooth(MeshKit k, int sub, int edge, Vector3 top, Vector3 size, float c)
        {
            float x = size.x / 2f, z = size.z / 2f;
            Vector3 At(float px, float py, float pz) => top + new Vector3(px, py, pz);
            k.Face(sub, Vector3.up, At(-x + c, 0f, -z + c), At(x - c, 0f, -z + c), At(x - c, 0f, z - c), At(-x + c, 0f, z - c));
            for (int s = -1; s <= 1; s += 2)
            {
                k.Face(edge, new Vector3(s, 1f, 0f).normalized, At(s * x, -c, -z), At(s * x, -c, z), At(s * (x - c), 0f, z - c), At(s * (x - c), 0f, -z + c));
                k.Face(edge, new Vector3(0f, 1f, s).normalized, At(-x, -c, s * z), At(x, -c, s * z), At(x - c, 0f, s * (z - c)), At(-x + c, 0f, s * (z - c)));
                k.Face(sub, Vector3.right * s, At(s * x, -size.y, -z), At(s * x, -size.y, z), At(s * x, -c, z), At(s * x, -c, -z));
                k.Face(sub, Vector3.forward * s, At(-x, -size.y, s * z), At(x, -size.y, s * z), At(x, -c, s * z), At(-x, -c, s * z));
            }
        }

        /// <summary>Œilleton arrière posé sur le rail ; centre de l'œilleton à yRail + 10 mm.</summary>
        static void RearAperture(MeshKit ir, float z, float yRail)
        {
            ir.Box(Met, new Vector3(0f, yRail + 0.002f, z), new Vector3(0.020f, 0.004f, 0.016f), 0.0008f, default, Worn);
            ir.Box(Met, new Vector3(0f, yRail + 0.0055f, z), new Vector3(0.012f, 0.004f, 0.010f), 0.0008f, default, Worn);
            for (int sx = -1; sx <= 1; sx += 2)
                ir.Box(Met, new Vector3(sx * 0.0075f, yRail + 0.0095f, z), new Vector3(0.003f, 0.015f, 0.010f), 0.0008f, default, Worn);
            ir.Tube(Met, new Vector3(0f, yRail + 0.010f, z - 0.002f), default, 0.0042f, 0.0012f, 0f, 0.004f, 0.0004f, 20);
        }

        /// <summary>Guidon protégé : embase à yBase, pointe du guidon à ySight (même hauteur que l'œilleton).</summary>
        static void FrontPost(MeshKit ir, float z, float yBase, float ySight)
        {
            ir.Box(Met, new Vector3(0f, yBase + 0.003f, z), new Vector3(0.016f, 0.008f, 0.014f), 0.0015f, default, Worn);
            float bottom = yBase + 0.006f, top = ySight + 0.002f;
            for (int sx = -1; sx <= 1; sx += 2)
                ir.Box(Met, new Vector3(sx * 0.0068f, (bottom + top) / 2f, z), new Vector3(0.0028f, top - bottom, 0.010f), 0.0008f, default, Worn);
            ir.Box(Met, new Vector3(0f, (bottom + ySight) / 2f, z), new Vector3(0.0022f, ySight - bottom, 0.0028f), 0.0005f, default, Worn);
        }

        /// <summary>Garde-main octogonal ajouré autour de l'axe (0, cy), de z0 à z1.</summary>
        static void Handguard(MeshKit k, float cy, float z0, float z1)
        {
            float len = z1 - z0, mid = (z0 + z1) / 2f;
            const float hw = 0.0225f, hh = 0.029f, cut = 0.010f, t = 0.004f;
            // Dessus et dessous.
            for (int sy = -1; sy <= 1; sy += 2)
                k.Box(Met, new Vector3(0f, cy + sy * (hh - t / 2f), mid), new Vector3(2f * (hw - cut) + t, t, len), 0.001f, default, Worn);
            // Pans à 45°.
            float diag = Mathf.Sqrt(2f) * cut + t;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            {
                var c = new Vector2(sx * (hw - cut / 2f), sy * (hh - cut / 2f)) - new Vector2(sx, sy).normalized * (t / 2f);
                k.Box(Met, new Vector3(c.x, cy + c.y, mid), new Vector3(diag, t, len), 0.001f, Quaternion.Euler(0f, 0f, -45f * sx * sy), Worn);
            }
            // Flancs : barres haute et basse, blocs d'extrémité, nervures entre les fenêtres.
            float sideH = 2f * (hh - cut), bar = 0.0065f;
            const int windows = 5;
            const float endLen = 0.024f, win = 0.032f;
            float rib = (len - 2f * endLen - windows * win) / (windows - 1);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float x = sx * (hw - t / 2f);
                for (int sy = -1; sy <= 1; sy += 2)
                    k.Box(Met, new Vector3(x, cy + sy * (sideH / 2f - bar / 2f), mid), new Vector3(t, bar, len), 0.001f, default, Worn);
                k.Box(Met, new Vector3(x, cy, z0 + endLen / 2f), new Vector3(t, sideH, endLen), 0.001f, default, Worn);
                k.Box(Met, new Vector3(x, cy, z1 - endLen / 2f), new Vector3(t, sideH, endLen), 0.001f, default, Worn);
                for (int i = 1; i < windows; i++)
                {
                    float z = z0 + endLen + i * win + (i - 0.5f) * rib;
                    k.Box(Met, new Vector3(x, cy, z), new Vector3(t, sideH, rib), 0.0008f, default, Worn);
                }
            }
        }

        /// <summary>
        /// Puits de chargeur (E4) : entrée et sens d'insertion, zone où la main saisit le chargeur visible, anneau de
        /// surbrillance (Holo, inactif) à l'entrée.
        /// </summary>
        static void MagWellParts(GameObject root, WeaponView v, WeaponId id, Shape s)
        {
            Vector3 mouth, insert;
            Vector2 footprint; // largeur (x), profondeur (z du chargeur)
            switch (id.Family())
            {
                case WeaponId.Pistol:
                    mouth = new Vector3(0f, -0.070f, -0.029f);
                    insert = Quaternion.Euler(s.Rake, 0f, 0f) * Vector3.up; // le long de la poignée inclinée
                    footprint = new Vector2(0.026f, 0.034f);
                    var pz = BoxZone(root, "MagZone", new Vector3(0f, -0.0735f, -0.030f), new Vector3(0.034f, 0.014f, 0.056f));
                    v.MagZone = pz;
                    break;
                case WeaponId.Smg: // le chargeur traverse la poignée et dépasse de 9 cm dessous
                    mouth = new Vector3(0f, -0.076f, -0.0325f);
                    insert = Quaternion.Euler(s.Rake, 0f, 0f) * Vector3.up;
                    footprint = new Vector2(0.026f, 0.034f);
                    var sz = BoxZone(root, "MagZone", mouth - insert * 0.052f, new Vector3(0.034f, 0.092f, 0.042f));
                    sz.transform.localRotation = Quaternion.Euler(s.Rake, 0f, 0f);
                    v.MagZone = sz;
                    break;
                case WeaponId.Rifle:
                    mouth = new Vector3(0f, 0.030f, 0.084f);
                    insert = Vector3.up;
                    footprint = new Vector2(0.024f, 0.054f);
                    // Capsule le long du chargeur courbe visible, de (0, 0, 0.088) à (0, −0.095, 0.108).
                    var rz = Zone(root, "MagZone", new Vector3(0f, -0.0475f, 0.098f), 0.022f, 0.141f, 1);
                    rz.transform.localRotation = Quaternion.Euler(-Mathf.Atan2(0.020f, 0.095f) * Mathf.Rad2Deg, 0f, 0f);
                    v.MagZone = rz;
                    break;
                default:
                    mouth = new Vector3(0f, 0.026f, 0.104f); // dessous de la crosse
                    insert = Vector3.up;
                    footprint = new Vector2(0.022f, 0.062f);
                    v.MagZone = BoxZone(root, "MagZone", new Vector3(0f, 0.016f, 0.104f), new Vector3(0.026f, 0.036f, 0.066f));
                    break;
            }
            v.MagWell = Point(root, "MagWell", mouth);
            v.MagWell.localRotation = Quaternion.LookRotation(Vector3.left, insert); // right = avant de l'arme

            // Cadre à l'entrée, dans le repère du puits : avant du chargeur sur x, épaisseur sur z.
            var glow = new MeshKit();
            float w = footprint.x + 0.010f, l = footprint.y + 0.010f, t = 0.003f;
            glow.Box(0, new Vector3(0f, 0f, w / 2f), new Vector3(l, t, t), 0.0005f);
            glow.Box(0, new Vector3(0f, 0f, -w / 2f), new Vector3(l, t, t), 0.0005f);
            glow.Box(0, new Vector3(l / 2f, 0f, 0f), new Vector3(t, t, w), 0.0005f);
            glow.Box(0, new Vector3(-l / 2f, 0f, 0f), new Vector3(t, t, w), 0.0005f);
            v.MagWellGlow = glow.Build("MagWellGlow", v.MagWell, $"{MeshDir}/{id}_MagWellGlow.asset",
                new[] { Materials.WithShader("Holo", "VRFPS/Holo") }, castShadows: false);
            v.MagWellGlow.SetActive(false);
        }

        /// <summary>Enveloppe de l'arme (E12) : tous ses maillages sauf la flamme et la lueur du puits.</summary>
        static Bounds[] HullOf(WeaponView v)
        {
            var pts = new System.Collections.Generic.List<Vector3>();
            foreach (var mf in v.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh) continue;
                if (v.MuzzleFlash && mf.transform.IsChildOf(v.MuzzleFlash.transform)) continue;
                if (v.MagWellGlow && mf.transform.IsChildOf(v.MagWellGlow.transform)) continue;
                var m = mf.sharedMesh;
                WeaponHull.SampleTriangles(m.vertices, BlenderModels.Triangles(m), v.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix, pts);
            }
            return WeaponHull.Fit(pts).ToArray();
        }

        static BoxCollider BoxZone(GameObject parent, string name, Vector3 pos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            var c = go.AddComponent<BoxCollider>();
            c.isTrigger = true;
            c.size = size;
            return c;
        }

        static Transform Point(GameObject parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent.transform, false);
            t.localPosition = pos;
            return t;
        }

        /// <summary>direction : 0 = X, 1 = Y, 2 = Z (convention CapsuleCollider).</summary>
        static CapsuleCollider Zone(GameObject parent, string name, Vector3 pos, float radius, float height, int direction)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            var c = go.AddComponent<CapsuleCollider>();
            c.isTrigger = true;
            c.radius = radius;
            c.height = height;
            c.direction = direction;
            return c;
        }
    }
}
