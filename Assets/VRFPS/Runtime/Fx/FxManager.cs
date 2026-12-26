using System.Collections.Generic;
using UnityEngine;
using VRFPS.Core;
using VRFPS.Player;
using VRFPS.Range;
using VRFPS.Weapons;

namespace VRFPS.Fx
{
    /// <summary>
    /// Effets visuels locaux (sur chaque machine) : éclair, lumière et fumée de bouche, douilles, impacts, poussière
    /// des cibles. Se crée seul au lancement et s'abonne aux événements de tir, d'impact et de cible.
    /// Particules émises par code dans quelques systèmes partagés (un appel de rendu par type), objets en pools
    /// plafonnés : aucune allocation par tir une fois les pools remplis.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class FxManager : MonoBehaviour
    {
        public static FxManager Instance { get; private set; }

        FxLibrary _lib;
        Transform _root;
        ParticleSystem _smoke, _sparks, _glow, _chips, _dust, _clods;
        readonly FxPool<MuzzleFlashFx>[] _flashes = new FxPool<MuzzleFlashFx>[WeaponCatalog.All.Count];
        FxPool<Casing> _casings;
        FxPool<ImpactMark> _marks;
        readonly Material[][] _casingMats = new Material[4][];
        Color _steelTint = Color.white, _groundTint = Color.white;
        readonly List<Collider> _colliders = new List<Collider>(32);
        Transform _localRig;
        float _nextRigSearch;

        // Couleurs (Color32 : pas de conversion par particule).
        static readonly Color32 SmokeColor = new Color32(214, 212, 206, 255);
        static readonly Color32 SparkColor = new Color32(255, 214, 150, 255);
        static readonly Color32 GlowColor = new Color32(255, 200, 130, 255);
        static readonly Color32 PaintColor = new Color32(232, 230, 222, 255);
        static readonly Color32 SteelFlakeColor = new Color32(120, 122, 126, 255);
        static readonly Color32 DustColor = new Color32(156, 140, 116, 255);
        static readonly Color32 ClodColor = new Color32(74, 60, 46, 255);
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // ---------- Accès pour les tests ----------
        public FxLibrary Library => _lib;
        public int ActiveCasings => _casings?.ActiveCount ?? 0;
        public int ActiveMarks => _marks?.ActiveCount ?? 0;
        public int ActiveFlashes(WeaponId id) => _flashes[(int)id]?.ActiveCount ?? 0;
        public Casing LastCasing { get; private set; }
        public ImpactMark LastMark { get; private set; }
        public MuzzleFlashFx LastFlash { get; private set; }
        public ParticleSystem SmokeSystem => _smoke;
        public ParticleSystem SparksSystem => _sparks;
        public ParticleSystem GlowSystem => _glow;
        public ParticleSystem ChipsSystem => _chips;
        public ParticleSystem DustSystem => _dust;
        public ParticleSystem ClodsSystem => _clods;

        // ---------- Création ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => Ensure();

        /// <summary>Le gestionnaire (créé au besoin, en jeu seulement).</summary>
        public static FxManager Ensure()
        {
            if (Instance) return Instance;
            if (!Application.isPlaying) return null;
            var go = new GameObject("FxManager");
            DontDestroyOnLoad(go);
            return go.AddComponent<FxManager>();
        }

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _root = transform;
            _lib = FxLibrary.Load();
            if (!_lib) Debug.LogWarning("[VRFPS] FxLibrary introuvable (Resources/" + FxLibrary.ResourcePath + ") : lancer SceneBuilder.BuildAll. Effets réduits.");

            _smoke = SpawnSystem(_lib ? _lib.Smoke : null);
            _sparks = SpawnSystem(_lib ? _lib.Sparks : null);
            _glow = SpawnSystem(_lib ? _lib.Glow : null);
            _chips = SpawnSystem(_lib ? _lib.Chips : null);
            _dust = SpawnSystem(_lib ? _lib.Dust : null);
            _clods = SpawnSystem(_lib ? _lib.Clods : null);

            for (int w = 0; w < _flashes.Length; w++)
            {
                int weapon = w;
                _flashes[w] = new FxPool<MuzzleFlashFx>(FxRules.FlashesPerWeapon, () => CreateFlash(weapon), f => f != null);
            }
            _casings = new FxPool<Casing>(FxRules.MaxCasings, CreateCasing, c => c != null, c => c.Held);
            _marks = new FxPool<ImpactMark>(FxRules.MaxMarks, CreateMark, m => m != null);

            if (_lib)
            {
                for (int k = 0; k < 4; k++)
                    _casingMats[k] = (CasingKind)k == CasingKind.Shell
                        ? new[] { _lib.ShellPlastic, _lib.Brass }
                        : new[] { _lib.Brass };
                if (_lib.SteelMark) _steelTint = _lib.SteelMark.GetColor(BaseColorId);
                if (_lib.GroundMark) _groundTint = _lib.GroundMark.GetColor(BaseColorId);
            }
        }

        void OnEnable()
        {
            if (Instance != this) return;
            WeaponFiring.AnyShot += OnAnyShot;
            WeaponFiring.AnyImpact += OnAnyImpact;
            Target.AnyDownChanged += OnTargetDownChanged;
        }

        void OnDisable()
        {
            WeaponFiring.AnyShot -= OnAnyShot;
            WeaponFiring.AnyImpact -= OnAnyImpact;
            Target.AnyDownChanged -= OnTargetDownChanged;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        ParticleSystem SpawnSystem(ParticleSystem prefab)
        {
            if (!prefab) return null;
            var ps = Instantiate(prefab, _root);
            ps.name = prefab.name;
            ps.Play(true);
            return ps;
        }

        MuzzleFlashFx CreateFlash(int weapon)
        {
            var prefab = _lib ? _lib.Flashes[weapon] : null;
            if (!prefab) return null;
            var f = Instantiate(prefab, _root);
            f.name = prefab.name;
            f.gameObject.SetActive(false);
            return f;
        }

        Casing CreateCasing()
        {
            Casing c;
            if (_lib && _lib.CasingPrefab) c = Instantiate(_lib.CasingPrefab, _root);
            else
            {
                // Repli sans bibliothèque : douille invisible mais physique (les événements restent valables).
                var go = new GameObject();
                go.transform.SetParent(_root, false);
                c = go.AddComponent<Casing>();
                c.Body = go.GetComponent<Rigidbody>();
                c.Collider = go.AddComponent<CapsuleCollider>();
            }
            c.name = "Casing";
            c.gameObject.SetActive(false);
            return c;
        }

        ImpactMark CreateMark()
        {
            ImpactMark m;
            if (_lib && _lib.MarkPrefab) m = Instantiate(_lib.MarkPrefab, _root);
            else
            {
                var go = new GameObject();
                go.transform.SetParent(_root, false);
                m = go.AddComponent<ImpactMark>();
            }
            m.name = ImpactMark.ObjectName;
            m.gameObject.SetActive(false);
            return m;
        }

        // ---------- Événements ----------

        void OnAnyShot(WeaponFiring shooter, WeaponId id, Vector3 muzzlePos, Vector3 muzzleDir) =>
            Shot(shooter ? shooter.ViewFor(id, muzzlePos) : null, id, muzzlePos, muzzleDir, shooter ? shooter.transform : null);

        void OnAnyImpact(WeaponFiring shooter, ImpactInfo info) => Impact(info);

        void OnTargetDownChanged(Target target, bool down)
        {
            if (target) TargetDust(target.transform.position, down);
        }

        // ---------- Tir ----------

        /// <summary>Éclair, lumière, fumée et douille pour un tir. view peut être null (arme non affichée).</summary>
        public void Shot(WeaponView view, WeaponId id, Vector3 muzzlePos, Vector3 muzzleDir, Transform shooterRoot = null)
        {
            float now = Time.time;
            var muzzle = view ? view.Muzzle : null;
            if (muzzle)
            {
                muzzlePos = muzzle.position;
                muzzleDir = muzzle.forward;
            }
            if (muzzleDir.sqrMagnitude < 1e-8f) muzzleDir = Vector3.forward;
            muzzleDir.Normalize();
            var right = muzzle ? muzzle.right : Vector3.Cross(Vector3.up, muzzleDir).normalized;

            var profile = FxRules.Muzzle(id);
            bool quiet = view && view.Suppressor; // silencieux : pas d'éclair, un peu de fumée
            if (!quiet) PlayFlash(id, muzzle, muzzlePos, muzzleDir, now);
            // Une volute part plus tard, au moment où l'éclair cesse de suivre l'arme (voir LateUpdate).
            EmitSmoke(profile, muzzlePos, muzzleDir, right, quiet ? 1 : Mathf.Max(1, profile.SmokePuffs - 1), !quiet && profile.SideJets);
            if (view && FxRules.EjectsOnShot(id)) EjectCasing(view, id, shooterRoot ? shooterRoot : view.transform.root, now);
        }

        void PlayFlash(WeaponId id, Transform muzzle, Vector3 pos, Vector3 dir, float now)
        {
            var pool = _flashes[(int)id];
            var f = pool.Get();
            if (!f) return;
            if (pool.LastWasRecycled) f.StopNow();
            var t = f.transform;
            if (muzzle)
            {
                t.SetParent(muzzle, false);
                t.localPosition = Vector3.zero;
                t.localRotation = Quaternion.identity;
                f.Follow = muzzle;
                f.Following = true;
            }
            else
            {
                t.SetParent(_root, false);
                t.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
                f.Follow = null;
                f.Following = false;
            }
            t.localScale = Vector3.one;
            f.gameObject.SetActive(true);
            f.Play(now);
            LastFlash = f;
        }

        void EmitSmoke(in MuzzleProfile p, Vector3 pos, Vector3 dir, Vector3 right, int count, bool sideJets)
        {
            if (!_smoke) return;
            for (int i = 0; i < count; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos + dir * Random.Range(0.01f, 0.08f) + Random.insideUnitSphere * (p.SmokeSize * 0.2f),
                    velocity = dir * Random.Range(0.25f, 0.7f) + Vector3.up * Random.Range(0.04f, 0.12f) + Random.insideUnitSphere * 0.06f,
                    startSize = p.SmokeSize * Random.Range(0.7f, 1.25f),
                    startLifetime = Random.Range(1.1f, 1.9f),
                    rotation = Random.Range(0f, 360f),
                    startColor = SmokeColor,
                };
                _smoke.Emit(ep, 1);
            }
            if (!sideJets) return;
            // Frein de bouche : deux bouffées latérales.
            for (int s = -1; s <= 1; s += 2)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = pos - dir * 0.02f + right * (0.03f * s),
                    velocity = right * (s * Random.Range(0.5f, 0.9f)) + Vector3.up * Random.Range(0.05f, 0.1f),
                    startSize = p.SmokeSize * Random.Range(0.8f, 1.1f),
                    startLifetime = Random.Range(0.9f, 1.4f),
                    rotation = Random.Range(0f, 360f),
                    startColor = SmokeColor,
                };
                _smoke.Emit(ep, 1);
            }
        }

        void EjectCasing(WeaponView view, WeaponId id, Transform shooterRoot, float now, bool live = false)
        {
            var e = FxRules.Ejection(id);
            var c = _casings.Get();
            if (!c) return;
            ConfigureCasing(c, e.Kind, live);
            var wt = view.transform;
            var pos = wt.TransformPoint(e.Port);
            var vel = wt.TransformDirection(FxRules.EjectVelocity(e, Random.value, Random.value, Random.value));
            var rot = wt.rotation * Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(-8f, 8f), Random.Range(0f, 360f));
            // Culbute : surtout autour de l'axe vertical de l'arme (la douille tourne bout pour bout).
            var axis = -wt.up * Random.Range(0.75f, 1.25f) + wt.right * Random.Range(-0.25f, 0.25f) + wt.forward * Random.Range(-0.2f, 0.2f);
            c.gameObject.SetActive(true);
            IgnoreShooter(c.Collider, shooterRoot, now);
            c.Launch(id, pos, rot, vel, axis * e.Spin, now);
            LastCasing = c;
        }

        /// <summary>Balle chambrée éjectée par une manœuvre de culasse : cartouche entière (attrapable comme une douille).</summary>
        public void EjectRound(WeaponView view, WeaponId id)
        {
            if (view) EjectCasing(view, id, view.transform.root, Time.time, live: true);
        }

        /// <summary>Douille tirée éjectée par le pompage (fusil à pompe, E8).</summary>
        public void EjectSpent(WeaponView view, WeaponId id)
        {
            if (view) EjectCasing(view, id, view.transform.root, Time.time);
        }

        // ---------- Douilles attrapées ----------

        /// <summary>Attrape la douille active, non tenue, la plus proche de la paume dans la portée ; sinon null.</summary>
        public Casing GrabCasing(Vector3 palm, float reach)
        {
            if (_casings == null) return null;
            Casing best = null;
            float bestD = reach;
            for (int i = 0; i < _casings.Count; i++)
            {
                if (!_casings.IsActive(i)) continue;
                var c = _casings.ItemAt(i);
                if (!c || c.Held || !c.gameObject.activeSelf) continue;
                float d = Vector3.Distance(c.transform.position, palm);
                if (d <= bestD) { best = c; bestD = d; }
            }
            if (best) best.Hold();
            return best;
        }

        /// <summary>Douille tenue par un autre joueur (affichage dans sa main) ; null si le pool est tout occupé.</summary>
        public Casing ShowHeldCasing(WeaponId weapon)
        {
            var c = _casings?.Get();
            if (!c) return null;
            ConfigureCasing(c, FxRules.Ejection(weapon).Kind);
            c.Weapon = weapon;
            c.Born = Time.time;
            c.gameObject.SetActive(true);
            c.Hold();
            return c;
        }

        /// <summary>Lâcher : la douille repart de cette pose avec cette vitesse, puis vit 45 s comme les autres.</summary>
        public void ThrowCasing(Casing c, Pose pose, Vector3 velocity, Vector3 angular, Transform throwerRoot)
        {
            if (!c) return;
            float now = Time.time;
            if (throwerRoot) IgnoreShooter(c.Collider, throwerRoot, now);
            c.Launch(c.Weapon, pose.position, pose.rotation, velocity, angular, now);
        }

        /// <summary>Lâcher sans élan, là où elle est.</summary>
        public void DropCasing(Casing c)
        {
            if (!c) return;
            ThrowCasing(c, new Pose(c.transform.position, c.transform.rotation), Vector3.zero, Vector3.zero, null);
        }

        void ConfigureCasing(Casing c, CasingKind kind, bool live = false)
        {
            int k = (int)kind;
            var liveMesh = live && _lib && _lib.RoundMeshes != null && k < _lib.RoundMeshes.Length ? _lib.RoundMeshes[k] : null;
            live = liveMesh;
            if (c.Filter && _lib) c.Filter.sharedMesh = live ? liveMesh : _lib.CasingMeshes[k];
            if (c.Renderer)
            {
                if (live) c.Renderer.sharedMaterials = kind == CasingKind.Shell ? _lib.ShellRoundMats : _lib.RoundMats;
                else if (_casingMats[k] != null) c.Renderer.sharedMaterials = _casingMats[k];
            }
            if (c.Collider)
            {
                var (length, radius) = live ? FxRules.RoundSize(kind) : FxRules.CasingSize(kind);
                c.Collider.direction = 2;
                c.Collider.center = Vector3.zero;
                c.Collider.radius = radius;
                c.Collider.height = length;
            }
        }

        /// <summary>
        /// Pas de collision entre une douille et le tireur : joueur en réseau (mains, arme) et rig XR local
        /// (corps CharacterController, mains éventuelles).
        /// </summary>
        void IgnoreShooter(Collider casing, Transform shooterRoot, float now)
        {
            if (!casing) return;
            IgnoreAll(casing, shooterRoot);
            if (!_localRig && now >= _nextRigSearch)
            {
                var inputs = FindAnyObjectByType<PlayerInputs>();
                var body = inputs ? null : FindAnyObjectByType<CharacterController>();
                _localRig = inputs ? inputs.transform : body ? body.transform : null;
                _nextRigSearch = now + 5f;
            }
            IgnoreAll(casing, _localRig);
        }

        void IgnoreAll(Collider casing, Transform root)
        {
            if (!root) return;
            root.GetComponentsInChildren(false, _colliders);
            foreach (var col in _colliders)
                if (col && !col.isTrigger && col != casing) Physics.IgnoreCollision(casing, col, true);
            _colliders.Clear();
        }

        // ---------- Impacts ----------

        /// <summary>Effets d'un impact (une balle ou un plomb) et marque sur la surface touchée.</summary>
        public void Impact(in ImpactInfo info)
        {
            float now = Time.time;
            var r = FxRules.Impact(info.Weapon, info.Surface);
            var toOrigin = info.Origin - info.Point;
            var n = info.Normal.sqrMagnitude > 1e-6f ? info.Normal.normalized
                : toOrigin.sqrMagnitude > 1e-6f ? toOrigin.normalized : Vector3.up;
            var inDir = toOrigin.sqrMagnitude > 1e-6f ? -toOrigin.normalized : -n;
            var cam = Camera.main;
            float scale = FxRules.DistanceScale(Vector3.Distance(cam ? cam.transform.position : info.Origin, info.Point));

            if (r.Kind == ImpactKind.Sparks) EmitSparks(info.Point, n, inDir, r, scale);
            else EmitDirt(info.Point, n, inDir, r, scale);
            if (info.Surface != ImpactSurface.Body && info.Surface != ImpactSurface.Wood) PlaceMark(info, n, r, now);
        }

        static Vector3 Outward(Vector3 d, Vector3 n)
        {
            if (Vector3.Dot(d, n) < 0.05f) d = Vector3.Reflect(d, n) + n * 0.1f;
            return d.normalized;
        }

        void EmitSparks(Vector3 point, Vector3 n, Vector3 inDir, in ImpactRecipe r, float scale)
        {
            var refl = Vector3.Reflect(inDir, n);
            float sq = Mathf.Sqrt(scale);
            if (_sparks)
                for (int i = 0; i < r.Sparks; i++)
                {
                    var d = Outward(refl * 0.45f + n * 0.55f + Random.insideUnitSphere * 0.75f, n);
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = point + n * 0.01f,
                        velocity = d * (Random.Range(2.5f, 7.5f) * sq),
                        startSize = Random.Range(0.006f, 0.012f) * scale,
                        startLifetime = Random.Range(0.15f, 0.45f),
                        startColor = SparkColor,
                    };
                    _sparks.Emit(ep, 1);
                }
            if (_glow)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = point + n * 0.02f,
                    velocity = Vector3.zero,
                    startSize = r.GlowSize * scale,
                    startLifetime = 0.06f,
                    rotation = Random.Range(0f, 360f),
                    startColor = GlowColor,
                };
                _glow.Emit(ep, 1);
            }
            if (_chips)
                for (int i = 0; i < r.Chips; i++)
                {
                    var d = Outward(n * 0.8f + Random.insideUnitSphere * 0.7f, n);
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = point + n * 0.01f,
                        velocity = d * (Random.Range(0.8f, 2.5f) * sq),
                        startSize = Random.Range(0.004f, 0.009f) * scale,
                        startLifetime = Random.Range(0.7f, 1.3f),
                        rotation = Random.Range(0f, 360f),
                        startColor = Random.value < 0.75f ? PaintColor : SteelFlakeColor,
                    };
                    _chips.Emit(ep, 1);
                }
        }

        void EmitDirt(Vector3 point, Vector3 n, Vector3 inDir, in ImpactRecipe r, float scale)
        {
            var refl = Vector3.Reflect(inDir, n);
            float sq = Mathf.Sqrt(scale);
            if (_dust)
            {
                for (int i = 0; i < r.Dust; i++)
                {
                    var d = (n * Random.Range(0.6f, 1f) + Random.insideUnitSphere * 0.55f + refl * 0.25f).normalized;
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = point + n * 0.03f,
                        velocity = d * (Random.Range(0.4f, 1.6f) * sq),
                        startSize = Random.Range(0.10f, 0.22f) * sq,
                        startLifetime = Random.Range(1.0f, 1.8f),
                        rotation = Random.Range(0f, 360f),
                        startColor = DustColor,
                    };
                    _dust.Emit(ep, 1);
                }
                // Jet de terre : une particule rapide, freinée par la traînée, qui dessine une petite colonne.
                var spurt = new ParticleSystem.EmitParams
                {
                    position = point + n * 0.03f,
                    velocity = (n + refl * 0.3f).normalized * (Random.Range(2.5f, 4f) * sq),
                    startSize = Random.Range(0.06f, 0.1f) * sq,
                    startLifetime = Random.Range(0.8f, 1.2f),
                    rotation = Random.Range(0f, 360f),
                    startColor = DustColor,
                };
                _dust.Emit(spurt, 1);
            }
            if (_clods)
                for (int i = 0; i < r.Clods; i++)
                {
                    var d = (n + Random.insideUnitSphere * 0.6f + refl * 0.3f).normalized;
                    var ep = new ParticleSystem.EmitParams
                    {
                        position = point + n * 0.02f,
                        velocity = d * (Random.Range(1.5f, 3.5f) * sq),
                        startSize = Random.Range(0.008f, 0.02f) * sq,
                        startLifetime = Random.Range(0.8f, 1.4f),
                        rotation = Random.Range(0f, 360f),
                        startColor = ClodColor,
                    };
                    _clods.Emit(ep, 1);
                }
        }

        /// <summary>Explosion : terre, éclats et étincelles projetés tout autour.</summary>
        public void Debris(Vector3 at, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var way = Random.insideUnitSphere;
                way.y = Mathf.Abs(way.y) + 0.15f;
                var ep = new ParticleSystem.EmitParams
                {
                    position = at + way * 0.2f,
                    velocity = way * Random.Range(4f, 13f),
                    startSize = Random.Range(0.02f, 0.07f),
                    startLifetime = Random.Range(0.9f, 1.8f),
                    rotation = Random.Range(0f, 360f),
                    startColor = ClodColor,
                };
                if (_clods) _clods.Emit(ep, 1);
                ep.startSize = Random.Range(0.012f, 0.03f);
                ep.velocity = way * Random.Range(9f, 24f);
                ep.startLifetime = Random.Range(0.2f, 0.6f);
                ep.startColor = SparkColor;
                if (_sparks) _sparks.Emit(ep, 1);
            }
        }

        void PlaceMark(in ImpactInfo info, Vector3 n, in ImpactRecipe r, float now)
        {
            var p = info.Point;
            var nrm = n;
            Transform anchor = null;
            // Retrouve la surface sur cette machine (l'impact ne transporte pas l'objet touché).
            if (Physics.Raycast(info.Point + n * 0.05f, -n, out var hit, 0.15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !IsCasing(hit.collider))
            {
                p = hit.point;
                nrm = hit.normal;
                anchor = FxRules.MarkAnchor(hit.collider.transform);
            }

            var m = _marks.Get();
            if (!m) return;
            bool steel = info.Surface == ImpactSurface.Steel;
            var t = m.transform;
            t.SetParent(anchor ? anchor : _root, false);
            var up = Mathf.Abs(nrm.y) > 0.9f ? Vector3.forward : Vector3.up;
            // Le quad regarde vers -Z : son avant (+Z) entre dans la surface, sa face visible regarde dehors.
            var rot = Quaternion.AngleAxis(Random.Range(0f, 360f), nrm) * Quaternion.LookRotation(-nrm, up);
            // Acier : 6 mm devant la plaque (le disque rouge dépasse de 4 mm). Sol : 12 mm (surface irrégulière).
            t.SetPositionAndRotation(p + nrm * (steel ? 0.006f : 0.012f), rot);
            float size = r.MarkSize * Random.Range(0.85f, 1.15f);
            float parentScale = anchor ? Mathf.Abs(anchor.lossyScale.x) : 1f;
            t.localScale = Vector3.one * (size / Mathf.Max(1e-4f, parentScale));

            if (m.Renderer && _lib) m.Renderer.sharedMaterial = steel ? _lib.SteelMark : _lib.GroundMark;
            m.Tint = steel ? _steelTint : _groundTint;
            m.Born = now;
            m.Life = r.MarkLife;
            m.gameObject.SetActive(true);
            m.Apply(1f);
            LastMark = m;
        }

        static bool IsCasing(Collider c)
        {
            var rb = c.attachedRigidbody;
            return rb && rb.GetComponent<Casing>();
        }

        // ---------- Vitres et portes ----------

        static readonly Color32 PaneColor = new Color32(196, 214, 216, 255), PaneEdgeColor = new Color32(120, 150, 150, 255), PlankColor = new Color32(150, 112, 74, 255);

        /// <summary>Une vitre ou une porte qui vole en éclats, sur toute sa surface.</summary>
        public void Shatter(Vector3 center, Quaternion turn, Vector2 size, bool glass, float share = 1f)
        {
            var cam = Camera.main;
            float far = cam ? Vector3.Distance(cam.transform.position, center) : 0f;
            if (far > 80f) return;
            int bits = Mathf.RoundToInt((glass ? 90 : 45) * share * Mathf.Lerp(1f, 0.3f, far / 60f) * (Application.isMobilePlatform ? 0.6f : 1f));
            for (int i = 0; _chips && i < bits; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = center + turn * new Vector3(Random.Range(-0.5f, 0.5f) * size.x, Random.Range(-0.5f, 0.5f) * size.y, 0f),
                    velocity = turn * new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-0.4f, 0.9f), Random.Range(-1.6f, 1.6f)),
                    startSize = glass ? Random.Range(0.012f, 0.05f) : Random.Range(0.02f, 0.09f),
                    startLifetime = Random.Range(1f, 1.9f),
                    rotation = Random.Range(0f, 360f),
                    startColor = glass ? Random.value < 0.7f ? PaneColor : PaneEdgeColor : PlankColor,
                };
                _chips.Emit(ep, 1);
            }
            for (int i = 0; _dust && !glass && i < 8 * share; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = center + turn * new Vector3(Random.Range(-0.4f, 0.4f) * size.x, Random.Range(-0.4f, 0.4f) * size.y, 0f), velocity = Random.insideUnitSphere * 0.7f,
                    startSize = Random.Range(0.25f, 0.5f), startLifetime = Random.Range(0.8f, 1.5f), rotation = Random.Range(0f, 360f), startColor = DustColor,
                };
                _dust.Emit(ep, 1);
            }
        }

        // ---------- Cibles ----------

        /// <summary>Bouffée de poussière au pied d'une cible qui tombe, petit nuage quand elle se relève.</summary>
        /// <summary>Balle dans un combattant qui tombe : brume rouge et gouttes, dans le sens du tir.</summary>
        public void BodyHit(Vector3 point, Vector3 way)
        {
            void Puff(ParticleSystem system, int count, float speed, float size, float life, Color color)
            {
                if (!system) return;
                for (int i = 0; i < count; i++)
                    system.Emit(new ParticleSystem.EmitParams
                    {
                        position = point + Random.insideUnitSphere * 0.05f,
                        velocity = (way + Random.insideUnitSphere * 0.55f + Vector3.up * 0.25f) * (speed * Random.Range(0.4f, 1.2f)),
                        startSize = size * Random.Range(0.6f, 1.3f),
                        startLifetime = life * Random.Range(0.6f, 1.2f),
                        rotation = Random.Range(0f, 360f),
                        startColor = color,
                    }, 1);
            }
            Puff(_dust, 9, 1.3f, 0.22f, 0.7f, new Color(0.3f, 0.02f, 0.02f, 0.55f));
            Puff(_chips, 22, 3.2f, 0.014f, 0.8f, new Color(0.28f, 0.01f, 0.01f, 1f));
        }

        public void TargetDust(Vector3 foot, bool down)
        {
            if (!_dust) return;
            int count = down ? 10 : 5;
            float spread = down ? 1f : 0.6f;
            for (int i = 0; i < count; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                var flat = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var ep = new ParticleSystem.EmitParams
                {
                    position = foot + flat * Random.Range(0.05f, 0.3f) + Vector3.up * 0.05f,
                    velocity = flat * (Random.Range(0.2f, 0.7f) * spread) + Vector3.up * Random.Range(0.15f, 0.45f),
                    startSize = down ? Random.Range(0.25f, 0.5f) : Random.Range(0.15f, 0.3f),
                    startLifetime = Random.Range(1.4f, 2.2f),
                    rotation = Random.Range(0f, 360f),
                    startColor = DustColor,
                };
                _dust.Emit(ep, 1);
            }
        }

        // ---------- Mise à jour ----------

        void LateUpdate()
        {
            float now = Time.time;
            for (int w = 0; w < _flashes.Length; w++) TickFlashes(_flashes[w], now);
            TickCasings(now);
            TickMarks(now);
        }

        void TickFlashes(FxPool<MuzzleFlashFx> pool, float now)
        {
            if (pool == null) return;
            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool.IsActive(i)) continue;
                var f = pool.ItemAt(i);
                if (!f) continue;
                if (f.Following && (!f.Follow || f.Age(now) >= FxRules.FlashFollowSeconds))
                {
                    // Fin du suivi : l'éclair reste où il est, et la dernière volute part de la bouche actuelle.
                    f.Following = false;
                    if (f.Follow)
                        EmitSmoke(FxRules.Muzzle(f.Weapon), f.Follow.position, f.Follow.forward, f.Follow.right, 1, false);
                    f.transform.SetParent(_root, true);
                }
                if (!f.Tick(now))
                {
                    f.StopNow();
                    f.gameObject.SetActive(false);
                    pool.Release(f);
                }
            }
        }

        void TickCasings(float now)
        {
            if (_casings == null) return;
            for (int i = 0; i < _casings.Count; i++)
            {
                if (!_casings.IsActive(i)) continue;
                var c = _casings.ItemAt(i);
                if (!c || c.Held || now - c.Born < VRFPS.Session.SessionSettings.CasingLife) continue;
                c.gameObject.SetActive(false);
                _casings.Release(c);
            }
        }

        void TickMarks(float now)
        {
            if (_marks == null) return;
            for (int i = 0; i < _marks.Count; i++)
            {
                if (!_marks.IsActive(i)) continue;
                var m = _marks.ItemAt(i);
                if (!m) continue;
                float age = now - m.Born;
                if (FxRules.MarkExpired(age, m.Life)) { ReleaseMark(m); continue; }
                float a = FxRules.MarkAlpha(age, m.Life);
                if (a < 1f) m.Apply(a);
            }
        }

        void ReleaseMark(ImpactMark m)
        {
            m.gameObject.SetActive(false);
            m.transform.SetParent(_root, false);
            _marks.Release(m);
        }

        /// <summary>Tests : rend tout aux pools et efface les particules.</summary>
        public void ClearAll()
        {
            foreach (var pool in _flashes)
            {
                if (pool == null) continue;
                for (int i = 0; i < pool.Count; i++)
                {
                    var f = pool.ItemAt(i);
                    if (!f) continue;
                    f.StopNow();
                    f.transform.SetParent(_root, false);
                    f.gameObject.SetActive(false);
                }
                pool.ReleaseAll();
            }
            for (int i = 0; i < _casings.Count; i++)
            {
                var c = _casings.ItemAt(i);
                if (c) c.gameObject.SetActive(false);
            }
            _casings.ReleaseAll();
            for (int i = 0; i < _marks.Count; i++)
            {
                var m = _marks.ItemAt(i);
                if (!m) continue;
                m.gameObject.SetActive(false);
                m.transform.SetParent(_root, false);
            }
            _marks.ReleaseAll();
            foreach (var ps in new[] { _smoke, _sparks, _glow, _chips, _dust, _clods })
                if (ps) ps.Clear(true);
        }
    }
}
