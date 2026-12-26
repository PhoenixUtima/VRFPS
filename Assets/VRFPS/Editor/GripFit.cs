using System;
using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Player.Hands;
using VRFPS.Weapons;
using Object = UnityEngine.Object;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// L'arme vue par la main : copie posée loin de tout, avec des colliders de maillage, interrogée par la physique
    /// (capsules des phalanges, sommets de la paume). Toutes les coordonnées sont dans le repère de l'arme.
    /// Les pièces du modèle se chevauchent : « dedans » = la première face vue depuis le point, dans une des six
    /// directions, est une face arrière (pas de comptage de parité).
    /// </summary>
    public sealed class GripProbe : IDisposable
    {
        static readonly Vector3 Far = new Vector3(0f, -3000f, 9000f);
        static readonly Vector3[] Dirs =
        {
            new Vector3(1f, 0.013f, 0.007f).normalized, new Vector3(-1f, -0.011f, 0.017f).normalized,
            new Vector3(0.009f, 1f, -0.015f).normalized, new Vector3(-0.012f, -1f, 0.006f).normalized,
            new Vector3(0.014f, 0.008f, 1f).normalized, new Vector3(-0.006f, 0.016f, -1f).normalized,
        };

        readonly GameObject _copy;
        readonly Transform _t;
        readonly Dictionary<Collider, (Vector3[] v, int[] tri)> _mesh = new Dictionary<Collider, (Vector3[], int[])>();

        public GripProbe(GameObject weapon)
        {
            _copy = Object.Instantiate(weapon);
            _copy.name = "GripProbe";
            _copy.hideFlags = HideFlags.DontSave;
            _t = _copy.transform;
            _t.SetPositionAndRotation(Far, Quaternion.identity);
            _t.localScale = Vector3.one;
            foreach (var c in _copy.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var mf in _copy.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<Renderer>();
                if (!mf.sharedMesh || !r || !r.enabled || !mf.gameObject.activeInHierarchy) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                _mesh[mc] = (mf.sharedMesh.vertices, BlenderModels.Triangles(mf.sharedMesh));
            }
            Physics.SyncTransforms();
        }

        public void Dispose()
        {
            if (_copy) Object.DestroyImmediate(_copy);
        }

        Vector3 W(Vector3 p) => _t.TransformPoint(p);

        /// <summary>Une capsule (repère de l'arme) touche-t-elle une surface du modèle ?</summary>
        public bool Capsule(Vector3 a, Vector3 b, float r) =>
            Physics.CheckCapsule(W(a), W(b), Mathf.Max(1e-4f, r), ~0, QueryTriggerInteraction.Ignore);

        public bool Sphere(Vector3 p, float r) =>
            Physics.CheckSphere(W(p), Mathf.Max(1e-4f, r), ~0, QueryTriggerInteraction.Ignore);

        /// <summary>
        /// Point à l'intérieur du modèle : au moins 4 des 6 rayons voient d'abord une face arrière (pièces ouvertes ou
        /// superposées : un seul rayon ne suffit pas).
        /// </summary>
        public bool Inside(Vector3 p)
        {
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            try
            {
                var w = W(p);
                int back = 0;
                foreach (var d in Dirs)
                {
                    if (!Physics.Raycast(w, d, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.triangleIndex < 0 || !_mesh.TryGetValue(hit.collider, out var m)) continue;
                    int i = hit.triangleIndex * 3;
                    var tr = hit.collider.transform;
                    var v0 = tr.TransformPoint(m.v[m.tri[i]]);
                    var n = Vector3.Cross(tr.TransformPoint(m.v[m.tri[i + 1]]) - v0, tr.TransformPoint(m.v[m.tri[i + 2]]) - v0);
                    if (Vector3.Dot(n, d) > 0f) back++;
                }
                return back >= 4;
            }
            finally { Physics.queriesHitBackfaces = backfaces; }
        }

        /// <summary>
        /// Écart entre la surface de la capsule et le modèle (m), plafonné à <paramref name="max"/> ; négatif = enfoncée
        /// (profondeur, jusqu'à 90 % du rayon). Une capsule entièrement noyée sans toucher de face rend +max : voir Inside.
        /// </summary>
        public float Clearance(Vector3 a, Vector3 b, float r, float max = 0.01f)
        {
            if (!Capsule(a, b, r))
            {
                if (!Capsule(a, b, r + max)) return max;
                float lo = 0f, hi = max;
                for (int i = 0; i < 8; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (Capsule(a, b, r + mid)) hi = mid; else lo = mid;
                }
                return (lo + hi) * 0.5f;
            }
            float deep = r * 0.9f;
            if (Capsule(a, b, r - deep)) return -deep;
            float l2 = 0f, h2 = deep;
            for (int i = 0; i < 8; i++)
            {
                float mid = (l2 + h2) * 0.5f;
                if (Capsule(a, b, r - mid)) l2 = mid; else h2 = mid;
            }
            return -(l2 + h2) * 0.5f;
        }
    }

    /// <summary>
    /// Main gantée dans le repère de l'arme (pose crosse) : os, capsules des phalanges (les rayons du gant), sommets de
    /// la paume. Et le calage automatique de <see cref="CrosseFit"/> : main posée paume contre la poignée, doigts fermés
    /// jusqu'au contact, pouce sur le flanc gauche, index à plat sur le flanc droit (sécurité) ou sur la détente.
    /// </summary>
    public static class GripFit
    {
        /// <summary>Contact : surface à moins de 0,8 mm.</summary>
        public const float Margin = 0.0008f;
        /// <summary>Plan du pontet : l'index en sécurité reste entièrement au-delà (x).</summary>
        public const float GuardClearX = 0.0065f;
        /// <summary>La base charnue du pouce (éminence thénar) s'écrase un peu contre la poignée (m).</summary>
        public const float ThumbBaseSquash = 0.003f;
        /// <summary>Repli quand aucune prise ne laisse la place au pouce (crosse large du fusil de précision).</summary>
        public const float ThumbBaseSquashMax = 0.009f;
        /// <summary>Total sous lequel le calage est jugé mauvais (on tente le repli suivant), coût d'un niveau de repli.</summary>
        const float PoorTotal = -120f, LevelCost = 40f;

        public struct Link
        {
            public Vector3 A, B;
            public float R;
        }

        static readonly Dictionary<HandSide, Vector3[]> s_palm = new Dictionary<HandSide, Vector3[]>();

        /// <summary>
        /// Arrière de la paume (m, repère de la main) : la manchette au-delà suit le poignet, qui se plie dans la réalité ;
        /// elle peut frôler une crosse large (fusil de précision) sans écarter la main de la poignée.
        /// </summary>
        public const float CuffZ = -0.05f;

        /// <summary>Sommets du gant portés par la paume (paume et renforts, sans la manchette), dans le repère de la main.</summary>
        public static Vector3[] PalmVertices(HandSide side)
        {
            if (s_palm.TryGetValue(side, out var v)) return v;
            var mesh = GloveMeshBuilder.Get(side);
            var verts = mesh.vertices;
            var w = mesh.boneWeights;
            var list = new List<Vector3>();
            var seen = new HashSet<Vector3Int>();
            for (int i = 0; i < verts.Length; i++)
            {
                if (w[i].boneIndex0 != HandSkeleton.Palm || verts[i].z < CuffZ) continue;
                var key = Vector3Int.RoundToInt(verts[i] * 2000f); // soudure des coutures (0,5 mm)
                if (seen.Add(key)) list.Add(verts[i]);
            }
            return s_palm[side] = list.ToArray();
        }

        /// <summary>Repère de la main en pose crosse, dans le repère de l'arme.</summary>
        public static Pose Root(WeaponView view, CrosseFit fit, HandSide side)
        {
            var g = view.GripPoint;
            var gPos = view.transform.InverseTransformPoint(g.position);
            var gRot = Quaternion.Inverse(view.transform.rotation) * g.rotation;
            var rot = gRot * Quaternion.Euler(HandPoses.CrosseTiltDeg, 0f, 0f);
            return new Pose(gPos + rot * CrosseFit.OffsetFor(fit, side), rot);
        }

        /// <summary>Matrices os → arme pour des angles de pose.</summary>
        public static void Bones(HandSide side, Pose root, float[] angles, Matrix4x4[] m)
        {
            var defs = HandSkeleton.Get(side);
            var rootM = Matrix4x4.TRS(root.position, root.rotation, Vector3.one);
            for (int i = 0; i < HandSkeleton.BoneCount; i++)
            {
                var local = Matrix4x4.TRS(defs[i].LocalPos, HandSkeleton.LocalRotation(defs, i, angles, side), Vector3.one);
                m[i] = defs[i].Parent < 0 ? rootM * local : m[defs[i].Parent] * local;
            }
        }

        /// <summary>Capsule d'une phalange (os 1..15) : rayon moyen du gant, réduit aux faces du maillage (10 côtés).</summary>
        public static Link LinkOf(HandSide side, Matrix4x4[] m, int bone)
        {
            var d = HandSkeleton.Get(side)[bone];
            return new Link
            {
                A = m[bone].MultiplyPoint3x4(Vector3.zero),
                B = m[bone].MultiplyPoint3x4(new Vector3(0f, 0f, d.Length)),
                R = 0.95f * 0.5f * (d.R0 + d.R1),
            };
        }

        /// <summary>Le bout de l'index ne ressort pas de plus de ceci à gauche de l'arme (m) : doigt ganté de 15 mm.</summary>
        public const float TipLeftLimit = -0.012f;

        /// <summary>Pulpe du bout de l'index (côté paume, aux trois quarts de la dernière phalange).</summary>
        public static Vector3 IndexPad(HandSide side, Matrix4x4[] m)
        {
            int b = HandSkeleton.FingerBone(0, 2);
            var d = HandSkeleton.Get(side)[b];
            return m[b].MultiplyPoint3x4(new Vector3(0f, -d.R1, d.Length * 0.75f));
        }

        /// <summary>Écart entre la surface du bout de l'index (dernière phalange) et un point (m).</summary>
        public static float IndexTipSurfaceDistance(HandSide side, Matrix4x4[] m, Vector3 p)
        {
            var l = LinkOf(side, m, HandSkeleton.FingerBone(0, 2));
            return SegmentDistance(p, p, l.A, l.B) - l.R;
        }

        public static Vector3 IndexTip(HandSide side, Matrix4x4[] m)
        {
            int b = HandSkeleton.FingerBone(0, 2);
            var d = HandSkeleton.Get(side)[b];
            return m[b].MultiplyPoint3x4(new Vector3(0f, 0f, d.Length + d.R1));
        }

        /// <summary>Distance entre deux segments.</summary>
        public static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            var d1 = q1 - p1; var d2 = q2 - p2; var r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= 1e-12f && e <= 1e-12f) return r.magnitude;
            if (a <= 1e-12f) { s = 0f; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-12f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), den = a * e - b * b;
                    s = den > 1e-12f ? Mathf.Clamp01((b * f - c * e) / den) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return ((p1 + d1 * s) - (p2 + d2 * t)).magnitude;
        }

        public static Vector3 WeaponLocal(WeaponView view, Transform t) => view.transform.InverseTransformPoint(t.position);

        /// <summary>
        /// Pose le repère de la détente sur sa vraie face avant : on part de l'estimation, 12 mm devant, et on recule
        /// jusqu'au contact (pas de 0,1 mm), dans le plan de l'arme.
        /// </summary>
        public static void SnapTriggerPoint(WeaponView view)
        {
            if (!view.TriggerPoint) return;
            var p0 = view.TriggerPoint.localPosition;
            using (var probe = new GripProbe(view.gameObject))
                for (float dz = 0.012f; dz > -0.006f; dz -= 0.0001f)
                {
                    var p = new Vector3(0f, p0.y, p0.z + dz);
                    if (!probe.Sphere(p, 0.0002f)) continue;
                    view.TriggerPoint.localPosition = new Vector3(0f, p0.y, p0.z + dz + 0.0001f);
                    return;
                }
        }

        /// <summary>
        /// Pouce sur le sélecteur de tir, cran par cran : les quatre angles qui amènent sa pulpe sur le bout du levier, en bougeant le moins
        /// possible depuis sa place de repos. Rend le plus grand écart restant (m).
        /// </summary>
        public static float FitThumbToSelector(WeaponView view)
        {
            var s = view.Selector;
            int n = WeaponCatalog.Get(view.Id).FireModes.Count;
            var angles = new float[HandJoint.Count];
            HandPoses.Solve(HandPoseMode.Crosse, HandFlex.Open, angles, view.HandFit);
            var rest = new[] { angles[0], angles[1], angles[2], angles[3] };
            var m = new Matrix4x4[HandSkeleton.BoneCount];
            var root = Root(view, view.HandFit, HandSide.Right);
            float[] least = { -10f, -25f, -25f, -15f }, most = { 65f, 50f, 60f, 70f };
            var all = new List<float>();
            var slides = new List<Vector3>();
            float worst = 0f, slid = 0f;
            for (int i = 0; i < n; i++)
            {
                s.Place(i);
                var goal = WeaponLocal(view, s.Moving) + s.Moving.localRotation * s.Tip;
                Vector3 Gap()
                {
                    Bones(HandSide.Right, root, angles, m);
                    var l = LinkOf(HandSide.Right, m, HandSkeleton.ThumbIp);
                    return goal + Vector3.left * (l.R * 0.85f) - Vector3.Lerp(l.A, l.B, 0.85f);
                }
                float Far() => Gap().magnitude;
                float Cost()
                {
                    float c = Far();
                    for (int j = 0; j < 4; j++) c += 0.00002f * Mathf.Abs(angles[j] - rest[j]);
                    return c;
                }
                for (int j = 0; j < 4 && i == 0; j++) angles[j] = rest[j];
                float best = Cost();
                for (float step = 12f; step > 0.4f; step *= 0.6f)
                    for (bool better = true; better;)
                    {
                        better = false;
                        for (int j = 0; j < 4; j++)
                            foreach (float d in new[] { step, -step })
                            {
                                float was = angles[j];
                                angles[j] = Mathf.Clamp(was + d, least[j], most[j]);
                                float c = Cost();
                                if (c < best - 1e-7f) { best = c; better = true; } else angles[j] = was;
                            }
                    }
                var slide = Vector3.ClampMagnitude(Gap(), CrosseFit.MostSlide);
                slides.Add(slide);
                slid = Mathf.Max(slid, slide.magnitude);
                worst = Mathf.Max(worst, (Gap() - slide).magnitude);
                for (int j = 0; j < 4; j++) all.Add(angles[j]);
            }
            s.Place(SelectorRules.IndexOf(view.Id, FireMode.Semi));
            view.HandFit.ThumbModes = all.ToArray();
            view.HandFit.ThumbSlide = slides.ToArray();
            Debug.Log($"[VRFPS] pouce sur le sélecteur, {view.Id} : la main glisse de {slid * 1000f:0.0} mm, écart {worst * 1000f:0.0} mm");
            return worst;
        }

        // ------------------------------------------------------------------ calage

        /// <summary>Cale la pose crosse sur la poignée de l'arme (main droite ; la gauche en est le miroir).</summary>
        public static CrosseFit Solve(WeaponView view, out string log)
        {
            using (var probe = new GripProbe(view.gameObject))
                return new Solver(probe, view).Run(out log);
        }

        /// <summary>
        /// Comme <see cref="Solve"/>, mais reprend le résultat gardé dans Library quand rien n'a changé : ni la forme de l'arme, ni la main,
        /// ni le calcul (environ une minute par arme).
        /// </summary>
        public static CrosseFit SolveOnce(WeaponView view, out string log)
        {
            string file = $"Library/VRFPS/calage-{Print(view)}.json";
            if (System.IO.File.Exists(file))
            {
                log = $"[VRFPS] calage {view.name} : inchangé, repris de {file}";
                return JsonUtility.FromJson<CrosseFit>(System.IO.File.ReadAllText(file));
            }
            var fit = Solve(view, out log);
            if (fit == null) return null;
            System.IO.Directory.CreateDirectory("Library/VRFPS");
            System.IO.File.WriteAllText(file, JsonUtility.ToJson(fit));
            return fit;
        }

        /// <summary>Empreinte de tout ce dont dépend le calage.</summary>
        static string Print(WeaponView view)
        {
            using (var all = new System.IO.MemoryStream())
            using (var w = new System.IO.BinaryWriter(all))
            {
                void Vec(Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
                void At(Transform t)
                {
                    if (!t) return;
                    var m = view.transform.worldToLocalMatrix * t.localToWorldMatrix;
                    for (int i = 0; i < 16; i++) w.Write(m[i]);
                }
                foreach (var code in new[] { "Editor/GripFit.cs", "Core/HandPose.cs", "Runtime/Player/Hands/HandSkeleton.cs", "Runtime/Player/Hands/GloveMeshBuilder.cs" })
                    w.Write(System.IO.File.ReadAllBytes("Assets/VRFPS/" + code));
                At(view.GripPoint);
                At(view.TriggerPoint);
                foreach (var mf in view.GetComponentsInChildren<MeshFilter>())
                {
                    var r = mf.GetComponent<Renderer>();
                    if (!mf.sharedMesh || !r || !r.enabled || !mf.gameObject.activeInHierarchy) continue; // comme GripProbe
                    At(mf.transform);
                    foreach (var v in mf.sharedMesh.vertices) Vec(v);
                    foreach (int i in BlenderModels.Triangles(mf.sharedMesh)) w.Write(i);
                }
                w.Flush();
                using (var md5 = System.Security.Cryptography.MD5.Create())
                    return BitConverter.ToString(md5.ComputeHash(all.ToArray())).Replace("-", "").ToLowerInvariant();
            }
        }

        sealed class Solver
        {
            const HandSide Side = HandSide.Right;
            readonly GripProbe _p;
            readonly WeaponView _view;
            readonly Vector3 _trigger;
            readonly Vector3[] _palm = PalmVertices(Side);
            readonly Matrix4x4[] _m = new Matrix4x4[HandSkeleton.BoneCount];
            readonly CrosseFit _fit = new CrosseFit();
            readonly float[] _a = new float[HandJoint.Count];

            public Solver(GripProbe probe, WeaponView view)
            {
                _p = probe;
                _view = view;
                _trigger = view.TriggerPoint ? WeaponLocal(view, view.TriggerPoint) : Vector3.zero;
            }

            Pose RootAt(Vector3 offset)
            {
                _fit.Offset = offset;
                return Root(_view, _fit, Side);
            }

            void Fk(Vector3 offset, float[] a) => Bones(Side, RootAt(offset), a, _m);

            Link L(int bone) => LinkOf(Side, _m, bone);

            /// <summary>La phalange touche l'arme ou y est noyée (une capsule entièrement dedans ne coupe aucune face).</summary>
            bool Hits(int bone, float extra)
            {
                var l = L(bone);
                return _p.Capsule(l.A, l.B, l.R + extra) || _p.Inside((l.A + l.B) * 0.5f);
            }

            bool PalmTouches(Vector3 offset)
            {
                var root = RootAt(offset);
                foreach (var v in _palm)
                    if (_p.Sphere(root.position + root.rotation * v, Margin)) return true;
                // Racine du pouce : fixe dans la paume (seul le reste du pouce tourne), elle s'écrase un peu.
                var thumb = HandSkeleton.Get(Side)[HandSkeleton.ThumbCmc];
                return _p.Sphere(root.position + root.rotation * (HandSkeleton.PalmOffset + thumb.LocalPos), 0.95f * thumb.R0 - ThumbBaseSquash);
            }

            /// <summary>Le plus petit x (paume vers la gauche) où la paume ne touche rien : paume contre le flanc droit.</summary>
            bool SolveX(float y, float z, out float x)
            {
                float lo = -0.012f, hi = 0.06f;
                x = hi;
                if (PalmTouches(new Vector3(hi, y, z))) return false;
                if (!PalmTouches(new Vector3(lo, y, z))) return false; // la paume ne rencontre pas la poignée à cette hauteur
                for (int i = 0; i < 13; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (PalmTouches(new Vector3(mid, y, z))) lo = mid; else hi = mid;
                }
                x = hi;
                // Sommets noyés sans toucher de face (paume passée de l'autre côté d'une partie fine) : on recule.
                for (int i = 0; i < 40 && PalmInside(new Vector3(x, y, z)); i++) x += 0.0005f;
                return true;
            }

            bool PalmInside(Vector3 offset)
            {
                var root = RootAt(offset);
                foreach (var v in _palm)
                    if (_p.Inside(root.position + root.rotation * v)) return true;
                return false;
            }

            static readonly float[] MaxFlex = { 100f, 110f, 80f };

            /// <summary>Une phalange du doigt, de <paramref name="joint"/> au bout, touche l'arme.</summary>
            bool Blocked(int finger, int joint)
            {
                for (int j = joint; j < 3; j++) if (Hits(HandSkeleton.FingerBone(finger, j), Margin)) return true;
                return false;
            }

            /// <summary>
            /// Enroule un doigt (majeur 1 … auriculaire 3) sur la poignée, de la base au bout : chaque jointure prend le
            /// plus grand angle où sa phalange ne touche pas (on part du poing fermé et on ouvre jusqu'au contact).
            /// Rend le nombre de phalanges arrêtées par un contact (les autres sont fléchies au maximum, dans le vide).
            /// </summary>
            int Close(Vector3 offset, int finger, float[] a)
            {
                int j0 = HandJoint.Finger(finger, 0);
                a[j0] = 0f; a[j0 + 1] = 0f; a[j0 + 2] = 0f;
                int contacts = 0;
                for (int j = 0; j < 3; j++)
                {
                    float v = MaxFlex[j];
                    a[j0 + j] = v;
                    Fk(offset, a);
                    // Les phalanges suivantes (encore tendues) comptent : le doigt doit pouvoir finir sans traverser.
                    if (!Blocked(finger, j)) continue;
                    contacts++;
                    // Ouvre par pas de 2°, puis affine (0,25°) : la phalange juste au contact.
                    while (v > 0f)
                    {
                        v -= 2f; a[j0 + j] = Mathf.Max(0f, v); Fk(offset, a);
                        if (!Blocked(finger, j)) break;
                    }
                    float lo = Mathf.Max(0f, v), hi = Mathf.Min(MaxFlex[j], v + 2f);
                    for (int i = 0; i < 3; i++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        a[j0 + j] = mid; Fk(offset, a);
                        if (Blocked(finger, j)) hi = mid; else lo = mid;
                    }
                    a[j0 + j] = lo;
                }
                Fk(offset, a);
                return contacts;
            }

            float Gap(int bone, float max = 0.01f)
            {
                var l = L(bone);
                return Mathf.Max(0f, _p.Clearance(l.A, l.B, l.R, max));
            }

            struct Grip
            {
                public Vector3 Offset;
                public float[] A;
                public int Contacts;
                public float Gaps, Trigger, Score;
            }

            Grip WrapAt(float y, float z)
            {
                var g = new Grip { Score = float.NegativeInfinity };
                if (!SolveX(y, z, out float x)) return g;
                g.Offset = new Vector3(x, y, z);
                g.A = new float[HandJoint.Count];
                HandPoses.Crosse(0f, 0f, g.A); // pouce et index provisoires (non testés ici)
                float flex = 0f, missing = 0f;
                for (int f = 1; f < 4; f++)
                {
                    int c = Close(g.Offset, f, g.A);
                    g.Contacts += c;
                    missing += Mathf.Max(0, 2 - c);
                    for (int j = 0; j < 3; j++) flex += g.A[HandJoint.Finger(f, j)];
                }
                Fk(g.Offset, g.A);
                int open = 0;
                for (int f = 1; f < 4; f++)
                {
                    for (int l = 0; l < 3; l++) g.Gaps += Gap(HandSkeleton.FingerBone(f, l));
                    // Doigt enroulé : son bout revient sur le flanc gauche de la poignée.
                    if (L(HandSkeleton.FingerBone(f, 2)).B.x > -0.003f) open++;
                }
                // L'index doit atteindre la détente depuis cette prise (recherche grossière) : c'est elle qui fixe la
                // hauteur et l'avancée de la main.
                g.Trigger = SolveIndexTrigger(g, (float[])g.A.Clone(), true);
                float trig = float.IsInfinity(g.Trigger) ? 0.1f : g.Trigger;
                // Doigts enroulés autour de la poignée, au contact, sans jour ; index sur la détente ; main plutôt haute.
                g.Score = flex * 0.1f - missing * 30f - open * 40f - g.Gaps * 1000f - trig * 5000f + y * 100f;
                return g;
            }

            bool ThumbClearOfFingers(float tolerance)
            {
                for (int t = 1; t <= 3; t++)
                {
                    var lt = L(t);
                    for (int f = 1; f < 4; f++)
                        for (int l = 0; l < 3; l++)
                        {
                            var lf = L(HandSkeleton.FingerBone(f, l));
                            if (SegmentDistance(lt.A, lt.B, lf.A, lf.B) < lt.R + lf.R - tolerance) return false;
                        }
                }
                return true;
            }

            bool IndexClearOfMiddle(float tolerance)
            {
                for (int l = 1; l < 3; l++)
                {
                    var li = L(HandSkeleton.FingerBone(0, l));
                    for (int k = 0; k < 3; k++)
                    {
                        var lm = L(HandSkeleton.FingerBone(1, k));
                        if (SegmentDistance(li.A, li.B, lm.A, lm.B) < li.R + lm.R - tolerance) return false;
                    }
                }
                return true;
            }

            bool AnyHit(int b0, int b1)
            {
                for (int b = b0; b <= b1; b++) if (Hits(b, 0f)) return true;
                return false;
            }

            int[] ThumbRejects = new int[5];
            float _squash = ThumbBaseSquash;
            float ThumbPen;

            /// <summary>Pouce sur le flanc gauche : au contact, sans traverser l'arme ni les doigts. Rend l'écart (m) ou +∞.</summary>
            float SolveThumb(Grip g, float[] a)
            {
                float best = float.PositiveInfinity;
                var bestT = new float[4];
                var t = new float[4];
                ThumbRejects = new int[5];
                void Try()
                {
                    for (int j = 0; j < 4; j++) a[j] = t[j];
                    Fk(g.Offset, a);
                    bool soft = float.IsPositiveInfinity(_squash);
                    for (int b = soft ? HandSkeleton.ThumbMcp : HandSkeleton.ThumbCmc; b <= HandSkeleton.ThumbIp; b++)
                        if (Hits(b, b == HandSkeleton.ThumbCmc ? -_squash : 0f)) { ThumbRejects[b - 1]++; return; }
                    float pen = 0f;
                    if (soft)
                    {
                        var lc = L(HandSkeleton.ThumbCmc);
                        if (_p.Capsule(lc.A, lc.B, lc.R - ThumbBaseSquash)) pen = Mathf.Max(0f, -_p.Clearance(lc.A, lc.B, lc.R, 0.002f));
                    }
                    var tip = L(HandSkeleton.ThumbIp).B;
                    if (tip.x > -0.004f) { ThumbRejects[3]++; return; } // côté gauche de l'arme
                    if (!ThumbClearOfFingers(0.001f)) { ThumbRejects[4]++; return; }
                    float s = Gap(HandSkeleton.ThumbIp) + Gap(HandSkeleton.ThumbMcp) + 0.3f * Gap(HandSkeleton.ThumbCmc) + 5f * pen;
                    if (s < best) { best = s; ThumbPen = pen; Array.Copy(t, bestT, 4); }
                }
                for (t[0] = 0f; t[0] <= 90f; t[0] += 6f)
                    for (t[1] = -30f; t[1] <= 60f; t[1] += 6f)
                        for (t[2] = -20f; t[2] <= 50f; t[2] += 10f)
                            for (t[3] = 0f; t[3] <= 50f; t[3] += 10f)
                                Try();
                if (float.IsInfinity(best)) return best;
                var c = (float[])bestT.Clone();
                for (float d0 = -3f; d0 <= 3f; d0 += 1.5f)
                    for (float d1 = -3f; d1 <= 3f; d1 += 1.5f)
                        for (float d2 = -5f; d2 <= 5f; d2 += 2.5f)
                            for (float d3 = -5f; d3 <= 5f; d3 += 2.5f)
                            {
                                t[0] = c[0] + d0; t[1] = c[1] + d1; t[2] = c[2] + d2; t[3] = c[3] + d3;
                                Try();
                            }
                for (int j = 0; j < 4; j++) a[j] = bestT[j];
                return best;
            }

            /// <summary>Index tendu à plat sur le flanc droit, entièrement hors du pontet. Rend l'écart (m) ou +∞.</summary>
            float SolveIndexSafe(Grip g, float[] a, out float spreadOut)
            {
                float best = float.PositiveInfinity;
                var bestA = new float[4];
                var t = new float[4]; // écart, MCP, PIP, DIP
                int i0 = HandJoint.Finger(0, 0);
                void Try()
                {
                    a[HandJoint.IndexSpread] = t[0]; a[i0] = t[1]; a[i0 + 1] = t[2]; a[i0 + 2] = t[3];
                    Fk(g.Offset, a);
                    if (AnyHit(HandSkeleton.FingerBone(0, 0), HandSkeleton.FingerBone(0, 2))) return;
                    for (int l = 0; l < 3; l++)
                    {
                        var li = L(HandSkeleton.FingerBone(0, l));
                        if (Mathf.Min(li.A.x, li.B.x) - li.R < GuardClearX) return;
                    }
                    if (!IndexClearOfMiddle(0.004f)) return;
                    // À plat le long de la carcasse : phalanges parallèles au canon (ni levées ni baissées).
                    var p1 = L(HandSkeleton.FingerBone(0, 0)); var p3 = L(HandSkeleton.FingerBone(0, 2));
                    float tilt = Mathf.Abs((p1.B - p1.A).normalized.y) + Mathf.Abs((p3.B - p3.A).normalized.y);
                    float s = Gap(HandSkeleton.FingerBone(0, 1)) + Gap(HandSkeleton.FingerBone(0, 2)) + 0.5f * Gap(HandSkeleton.FingerBone(0, 0))
                        + 0.01f * tilt
                        + 0.00004f * (t[2] + t[3]);
                    if (s < best) { best = s; Array.Copy(t, bestA, 4); }
                }
                for (t[0] = 0f; t[0] <= 40f; t[0] += 2.5f)
                    for (t[1] = -15f; t[1] <= 35f; t[1] += 2.5f)
                        for (t[2] = 0f; t[2] <= 25f; t[2] += 5f)
                            for (t[3] = 0f; t[3] <= 15f; t[3] += 5f)
                                Try();
                if (!float.IsInfinity(best))
                {
                    var c = (float[])bestA.Clone();
                    for (float d0 = -1.25f; d0 <= 1.25f; d0 += 1.25f)
                        for (float d1 = -1.25f; d1 <= 1.25f; d1 += 0.625f)
                            for (float d2 = -2.5f; d2 <= 2.5f; d2 += 2.5f)
                            {
                                t[0] = c[0] + d0; t[1] = c[1] + d1; t[2] = Mathf.Max(0f, c[2] + d2); t[3] = c[3];
                                Try();
                            }
                }
                spreadOut = bestA[0];
                a[HandJoint.IndexSpread] = bestA[0]; a[i0] = bestA[1]; a[i0 + 1] = bestA[2]; a[i0 + 2] = bestA[3];
                return best;
            }

            /// <summary>Pulpe de l'index sur la face avant de la détente, bout dans le plan de l'arme. Rend la distance (m) ou +∞.</summary>
            float SolveIndexTrigger(Grip g, float[] a, bool coarse = false)
            {
                float best = float.PositiveInfinity;
                var bestA = new float[4];
                var t = new float[4]; // écart, MCP, PIP, DIP
                int i0 = HandJoint.Finger(0, 0);
                float Cost()
                {
                    var pad = IndexPad(Side, _m);
                    var tip = IndexTip(Side, _m);
                    // Le bout du doigt touche la face de la détente, plutôt avec la pulpe.
                    return Mathf.Abs(IndexTipSurfaceDistance(Side, _m, _trigger)) + 0.3f * Vector3.Distance(pad, _trigger)
                        + 2f * Mathf.Max(0f, TipLeftLimit + 0.001f - tip.x);
                }
                void Try()
                {
                    a[HandJoint.IndexSpread] = t[0]; a[i0] = t[1]; a[i0 + 1] = t[2]; a[i0 + 2] = t[3];
                    Fk(g.Offset, a);
                    float c = Cost();
                    if (c >= best) return;
                    if (AnyHit(HandSkeleton.FingerBone(0, 0), HandSkeleton.FingerBone(0, 2))) return;
                    if (!IndexClearOfMiddle(0.004f)) return;
                    best = c; Array.Copy(t, bestA, 4);
                }
                float s0 = coarse ? 5f : 2.5f, s1 = coarse ? 5f : 2.5f, s2 = coarse ? 10f : 5f;
                for (t[0] = -10f; t[0] <= 25f; t[0] += s0)
                    for (t[1] = 0f; t[1] <= 80f; t[1] += s1)
                        for (t[2] = 0f; t[2] <= 100f; t[2] += s2)
                            foreach (float k in new[] { 0.4f, 0.7f, 1f })
                            {
                                t[3] = Mathf.Min(80f, t[2] * k);
                                Try();
                            }
                if (!coarse && !float.IsInfinity(best))
                {
                    var c = (float[])bestA.Clone();
                    for (float d0 = -1.25f; d0 <= 1.25f; d0 += 1.25f)
                        for (float d1 = -1.25f; d1 <= 1.25f; d1 += 0.625f)
                            for (float d2 = -2.5f; d2 <= 2.5f; d2 += 1.25f)
                                for (float d3 = -5f; d3 <= 5f; d3 += 2.5f)
                                {
                                    t[0] = c[0] + d0; t[1] = c[1] + d1; t[2] = c[2] + d2; t[3] = Mathf.Clamp(c[3] + d3, 0f, 80f);
                                    Try();
                                }
                }
                a[HandJoint.IndexSpread] = bestA[0]; a[i0] = bestA[1]; a[i0 + 1] = bestA[2]; a[i0 + 2] = bestA[3];
                return best;
            }

            public CrosseFit Run(out string log)
            {
                var sb = new System.Text.StringBuilder($"[VRFPS] calage {_view.name}");
                // 1. Main : grossièrement (pas 5 mm), puis finement autour des meilleures.
                var cands = new List<Grip>();
                for (float y = -0.03f; y <= 0.0251f; y += 0.005f)
                    for (float z = -0.05f; z <= 0.0201f; z += 0.005f)
                    {
                        var g = WrapAt(y, z);
                        if (!float.IsNegativeInfinity(g.Score)) cands.Add(g);
                    }
                cands.Sort((p, q) => q.Score.CompareTo(p.Score));
                var fine = new List<Grip>();
                for (int i = 0; i < Mathf.Min(5, cands.Count); i++)
                    for (float dy = -0.0025f; dy <= 0.0026f; dy += 0.0025f)
                        for (float dz = -0.0025f; dz <= 0.0026f; dz += 0.0025f)
                        {
                            var g = WrapAt(cands[i].Offset.y + dy, cands[i].Offset.z + dz);
                            if (!float.IsNegativeInfinity(g.Score)) fine.Add(g);
                        }
                // Les prises grossières suivent : si le pouce ne trouve pas sa place en haut, on descend la main.
                fine.AddRange(cands);
                fine.Sort((p, q) => q.Score.CompareTo(p.Score));

                float bestTotal = float.NegativeInfinity;
                CrosseFit best = null;
                // Repli (base du pouce plus écrasée) si rien ne va, ou si le meilleur ensemble reste mauvais ; chaque
                // niveau de repli coûte, on garde le meilleur total.
                var levels = new[] { ThumbBaseSquash, ThumbBaseSquashMax, float.PositiveInfinity };
                for (int level = 0; level < levels.Length; level++)
                {
                    if (best != null && bestTotal >= PoorTotal) break;
                    float squash = levels[level];
                    _squash = squash;
                    if (squash > ThumbBaseSquash) sb.AppendLine().Append(float.IsInfinity(squash) ? "  repli : base du pouce enfoncée au minimum" : $"  repli : base du pouce écrasée de {squash * 1000f:0} mm");
                    // 2. Pouce, index (sécurité, détente) pour les meilleures prises ; on garde le meilleur ensemble.
                    var tried = new HashSet<Vector3>();
                    for (int i = 0, accepted = 0; i < fine.Count && accepted < 16 && tried.Count < 80; i++)
                    {
                        var g = fine[i];
                        if (!tried.Add(g.Offset)) continue;
                        var a = (float[])g.A.Clone();
                        float thumb = SolveThumb(g, a);
                        var safeA = (float[])a.Clone();
                        float safe = SolveIndexSafe(g, safeA, out float spread);
                        var trigA = (float[])a.Clone();
                        float trig = SolveIndexTrigger(g, trigA);
                        if (float.IsInfinity(thumb) || float.IsInfinity(safe) || float.IsInfinity(trig))
                        {
                            sb.Append($" | prise {g.Offset.x * 1000f:0.0} {g.Offset.y * 1000f:0.0} {g.Offset.z * 1000f:0.0} mm rejetée : pouce {thumb * 1000f:0.0} (base/MCP/IP/côté/doigts {string.Join("/", ThumbRejects)}), sécurité {safe * 1000f:0.0}, détente {trig * 1000f:0.0}");
                            continue;
                        }
                        accepted++;
                        float total = g.Score - 1000f * (0.5f * thumb + 0.5f * safe + 5f * trig) - LevelCost * level;
                        sb.Append($" | prise {g.Offset.x * 1000f:0.0} {g.Offset.y * 1000f:0.0} {g.Offset.z * 1000f:0.0} mm : score {g.Score:0.0}, base du pouce {ThumbPen * 1000f:0.0}, contacts {g.Contacts}, jour {g.Gaps * 1000f:0.0} mm, pouce {thumb * 1000f:0.0}, sécurité {safe * 1000f:0.0}, détente {trig * 1000f:0.0} → {total:0.0}");
                        if (total <= bestTotal) continue;
                        bestTotal = total;
                        int i0 = HandJoint.Finger(0, 0);
                        best = new CrosseFit
                        {
                            Offset = g.Offset,
                            Wrap = new float[9],
                            Thumb = new[] { a[0], a[1], a[2], a[3] },
                            IndexSafe = new[] { safeA[i0], safeA[i0 + 1], safeA[i0 + 2] },
                            IndexSafeSpread = spread,
                            IndexRest = new[] { trigA[i0], trigA[i0 + 1], trigA[i0 + 2] },
                            IndexRestSpread = trigA[HandJoint.IndexSpread],
                            IndexPulled = new[] { trigA[i0] + 2f, trigA[i0 + 1] + 6f, trigA[i0 + 2] + 4f },
                        };
                        for (int f = 1; f < 4; f++)
                            for (int j = 0; j < 3; j++) best.Wrap[(f - 1) * 3 + j] = g.A[HandJoint.Finger(f, j)];
                    }
                }
                log = sb.ToString();
                return best;
            }
        }
    }
}
