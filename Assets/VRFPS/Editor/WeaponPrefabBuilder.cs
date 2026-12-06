using UnityEngine;
using VRFPS.Core;
using VRFPS.Weapons;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Les 4 armes en formes simples. Repère : origine = paume sur la poignée, +Z = vers la bouche,
    /// +Y = dessus. Toutes les formes visibles sont sans collider ; seules les zones de prise
    /// (déclencheurs) en ont, pour ne jamais bloquer les tirs.
    /// </summary>
    public static class WeaponPrefabBuilder
    {
        struct Shape
        {
            public float Rear, MuzzleZ, BodyH, BodyW;   // carcasse
            public float BarrelZ, BarrelLen, BarrelR;   // garde-main / zone canon
            public float RailStartZ;                    // RailEnd = RailStart + spec.RailMax
            public bool Stock;
        }

        static Shape For(WeaponId id) => id switch
        {
            WeaponId.Pistol => new Shape { Rear = -0.04f, MuzzleZ = 0.16f, BodyH = 0.035f, BodyW = 0.028f, BarrelZ = 0.03f, BarrelLen = 0.09f, BarrelR = 0.035f, RailStartZ = 0.06f },
            WeaponId.Rifle => new Shape { Rear = -0.12f, MuzzleZ = 0.62f, BodyH = 0.06f, BodyW = 0.045f, BarrelZ = 0.27f, BarrelLen = 0.22f, BarrelR = 0.035f, RailStartZ = -0.06f, Stock = true },
            WeaponId.Shotgun => new Shape { Rear = -0.10f, MuzzleZ = 0.70f, BodyH = 0.055f, BodyW = 0.045f, BarrelZ = 0.33f, BarrelLen = 0.18f, BarrelR = 0.04f, RailStartZ = -0.04f, Stock = true },
            _ => new Shape { Rear = -0.12f, MuzzleZ = 0.85f, BodyH = 0.06f, BodyW = 0.045f, BarrelZ = 0.30f, BarrelLen = 0.24f, BarrelR = 0.035f, RailStartZ = -0.08f, Stock = true },
        };

        public static WeaponView[] BuildAll()
        {
            var views = new WeaponView[4];
            foreach (var spec in WeaponCatalog.All) views[(int)spec.Id] = Build(spec);
            return views;
        }

        static WeaponView Build(WeaponSpec spec)
        {
            var s = For(spec.Id);
            var metal = Materials.Get("GunMetal", new Color(0.16f, 0.17f, 0.19f), smoothness: 0.6f);
            var polymer = Materials.Get("GunPolymer", new Color(0.09f, 0.09f, 0.08f), smoothness: 0.2f);
            var accent = Materials.Get("GunAccent_" + spec.Id, Accent(spec.Id), smoothness: 0.3f);
            var flashMat = Materials.Get("MuzzleFlash", new Color(1f, 0.75f, 0.3f), emissive: true);

            var root = new GameObject(spec.DisplayName.Replace(' ', '_'));
            var v = root.AddComponent<WeaponView>();
            v.Id = spec.Id;
            float bodyY = 0.035f + s.BodyH / 2f;
            float bodyLen = s.MuzzleZ - s.Rear;

            // Poignée (inclinée vers l'arrière), carcasse, canon, garde-main.
            Box(root, "Grip", new Vector3(0f, -0.015f, -0.005f), new Vector3(0.028f, 0.11f, 0.038f), polymer, -15f);
            Box(root, "Body", new Vector3(0f, bodyY, s.Rear + bodyLen * 0.35f), new Vector3(s.BodyW, s.BodyH, bodyLen * 0.7f), metal);
            Cyl(root, "Barrel", new Vector3(0f, bodyY + s.BodyH * 0.15f, s.Rear + bodyLen * 0.85f), 0.016f, bodyLen * 0.3f, metal);
            if (spec.Id != WeaponId.Pistol)
                Box(root, "Handguard", new Vector3(0f, bodyY - 0.01f, s.BarrelZ), new Vector3(s.BodyW * 1.15f, s.BodyH * 1.1f, s.BarrelLen), accent);
            else
                Box(root, "Slide", new Vector3(0f, bodyY + s.BodyH * 0.3f, 0.06f), new Vector3(0.03f, 0.02f, 0.2f), accent);
            Box(root, "TriggerGuard", new Vector3(0f, 0.02f, 0.035f), new Vector3(0.008f, 0.02f, 0.05f), polymer);
            if (s.Stock)
                Box(root, "Stock", new Vector3(0f, bodyY - 0.01f, s.Rear - 0.13f), new Vector3(0.04f, 0.09f, 0.26f), polymer);
            if (spec.Id == WeaponId.Rifle)
                Box(root, "Magazine", new Vector3(0f, -0.02f, 0.09f), new Vector3(0.024f, 0.12f, 0.05f), polymer, 10f);

            // Repères.
            v.GripPoint = Point(root, "GripPoint", Vector3.zero);
            v.BarrelPoint = Point(root, "BarrelPoint", new Vector3(0f, spec.Id == WeaponId.Pistol ? -0.02f : bodyY - 0.01f, s.BarrelZ));
            v.Muzzle = Point(root, "Muzzle", new Vector3(0f, bodyY + s.BodyH * 0.15f, s.MuzzleZ));
            float railY = bodyY + s.BodyH / 2f + 0.006f;
            v.RailStart = Point(root, "RailStart", new Vector3(0f, railY, s.RailStartZ));
            v.RailEnd = Point(root, "RailEnd", new Vector3(0f, railY, s.RailStartZ + spec.RailMax));
            Box(root, "Rail", new Vector3(0f, railY - 0.003f, s.RailStartZ + spec.RailMax / 2f), new Vector3(0.022f, 0.006f, Mathf.Max(0.03f, spec.RailMax + 0.02f)), metal);

            // Mire métallique (masquée quand un viseur est monté, Task 10).
            var irons = new GameObject("IronSights");
            irons.transform.SetParent(root.transform, false);
            Box(irons, "Rear", new Vector3(0f, railY + 0.008f, s.RailStartZ - 0.005f), new Vector3(0.02f, 0.012f, 0.006f), metal);
            Box(irons, "Front", new Vector3(0f, railY + 0.008f, s.MuzzleZ - 0.02f), new Vector3(0.004f, 0.014f, 0.004f), metal);
            v.IronSights = irons;

            // Zones de prise : déclencheurs épousant la poignée et le garde-main.
            v.GripZone = Zone(root, "GripZone", new Vector3(0f, -0.015f, -0.005f), 0.03f, 0.13f, 1);
            v.BarrelZone = spec.Id == WeaponId.Pistol
                ? Zone(root, "BarrelZone", new Vector3(0f, -0.03f, 0.035f), 0.035f, 0.11f, 1) // main qui soutient sous la poignée
                : Zone(root, "BarrelZone", new Vector3(0f, bodyY - 0.01f, s.BarrelZ), s.BarrelR, s.BarrelLen + 0.04f, 2);

            // Flash de bouche.
            var flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "MuzzleFlash";
            Object.DestroyImmediate(flash.GetComponent<Collider>());
            flash.transform.SetParent(v.Muzzle, false);
            flash.transform.localPosition = new Vector3(0f, 0f, 0.03f);
            flash.transform.localScale = new Vector3(0.05f, 0.05f, 0.09f);
            flash.GetComponent<Renderer>().sharedMaterial = flashMat;
            flash.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flash.SetActive(false);
            v.MuzzleFlash = flash;

            return PrefabBuilder.Save(root, $"{PrefabBuilder.PrefabDir}/Weapons/{spec.Id}.prefab").GetComponent<WeaponView>();
        }

        static Color Accent(WeaponId id) => id switch
        {
            WeaponId.Pistol => new Color(0.35f, 0.3f, 0.22f),
            WeaponId.Rifle => new Color(0.25f, 0.3f, 0.2f),
            WeaponId.Shotgun => new Color(0.36f, 0.22f, 0.12f),
            _ => new Color(0.22f, 0.24f, 0.28f),
        };

        static Transform Point(GameObject parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent.transform, false);
            t.localPosition = pos;
            return t;
        }

        static void Box(GameObject parent, string name, Vector3 pos, Vector3 size, Material mat, float tiltX = 0f) =>
            Prim(PrimitiveType.Cube, parent, name, pos, size, mat, Quaternion.Euler(tiltX, 0f, 0f));

        static void Cyl(GameObject parent, string name, Vector3 pos, float radius, float length, Material mat) =>
            Prim(PrimitiveType.Cylinder, parent, name, pos, new Vector3(radius * 2f, length / 2f, radius * 2f), mat, Quaternion.Euler(90f, 0f, 0f));

        static void Prim(PrimitiveType type, GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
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
