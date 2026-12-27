using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Défauts de la caméra portée quand on est touché, quand une explosion passe tout près, ou quand on tombe (<see cref="GlitchRules"/>). Au clavier et au
    /// téléphone seulement, avec le rendu caméra ; jamais au casque : une image qui saute y donne la nausée. Sans défaut, rien n'est ajouté au rendu.
    /// </summary>
    public sealed class CameraGlitch : MonoBehaviour
    {
        static readonly int TearId = Shader.PropertyToID("_Tear"), BeatId = Shader.PropertyToID("_Beat"), LostId = Shader.PropertyToID("_Lost"), HitId = Shader.PropertyToID("_Hit"), FrontId = Shader.PropertyToID("_Front"), Glass1Id = Shader.PropertyToID("_Glass1"), Glass2Id = Shader.PropertyToID("_Glass2");
        string _broken;
        static CameraGlitch s_one;
        readonly GlitchRules _rules = new GlitchRules();
        Material _look;
        Pass _pass;
        float _lostUntil;
        DesktopPlayer _player;

        /// <summary>Force du défaut en ce moment, 0 à 1.</summary>
        public static float Now => s_one ? Mathf.Max(s_one._rules.At(Time.time), s_one.Crackle) : 0f;
        /// <summary>« Ennemi abattu » : le même défaut, à peine, à l'arrivée et au départ du message.</summary>
        float Crackle => Preferences.Film && (_player || TryGetComponent(out _player)) ? _player.DownedCrackle * GlitchRules.CrackleImage : 0f;
        /// <summary>Change une vingtaine de fois par seconde : l'image saute, elle ne glisse pas.</summary>
        public static float Beat => Mathf.Floor(Time.time * 18f) % 97f;

        public static void Kick(float strong, bool death = false)
        {
            if (!s_one || !Preferences.Film) return;
            s_one._rules.Kick(Time.time, strong, death);
            if (death) s_one._lostUntil = Time.time + GlitchRules.Death;
        }

        /// <summary>Cassette ramassée : un seul défaut, même si un autre vient de passer.</summary>
        public static void Extract() { if (s_one && Preferences.Film) s_one._rules.Kick(Time.time, 0.85f, true); }

        /// <summary>Une balle vient d'enlever cette part de la santé.</summary>
        public static void Hit(float share) { if (s_one && Preferences.Film) s_one._rules.Hit(Time.time, share); }

        public static void Blast(Vector3 at)
        {
            var eye = s_one ? Camera.main : null;
            if (eye) Kick(GlitchRules.Blast(Vector3.Distance(eye.transform.position, at)));
        }

        void OnEnable()
        {
            s_one = this;
            RenderPipelineManager.beginCameraRendering += Render;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Render;
            if (s_one == this) s_one = null;
        }

        void OnDestroy() { if (_look) Destroy(_look); }

        void Render(ScriptableRenderContext context, Camera camera)
        {
            float tear = Now;
            // Au casque, l'image ne se déchire jamais ; seule la vitre de la caméra se casse, à la mort.
            bool glass = Combat.CameraBreak.Active && Combat.CameraBreak.Now >= BreakRules.FirstHit, headset = camera.stereoEnabled;
            if ((tear <= 0f || headset) && !glass || !camera.CompareTag("MainCamera")) return;
            if (!_look)
            {
                var shader = Resources.Load<Shader>("VRFPS/Glitch");
                if (!shader) return;
                _look = new Material(shader);
            }
            if (glass) Crack(Combat.CameraBreak.Shown, Combat.CameraBreak.Now);
            else _look.SetVector(FrontId, Vector4.zero);
            _look.SetFloat(TearId, headset ? 0f : tear);
            _look.SetFloat(BeatId, Beat);
            _look.SetFloat(LostId, Time.time < _lostUntil && !headset ? tear : 0f);
            (_pass ??= new Pass()).Look = _look;
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
        }

        void Crack(GlassBreak kind, float t)
        {
            if (_broken != kind.Name)
            {
                _broken = kind.Name;
                _look.SetTexture(Glass1Id, Resources.Load<Texture2D>("VRFPS/Casses/Casse-" + kind.Name + "-1"));
                _look.SetTexture(Glass2Id, Resources.Load<Texture2D>("VRFPS/Casses/Casse-" + kind.Name + "-2"));
            }
            _look.SetVector(HitId, new Vector4(kind.First.x, kind.First.y, kind.Second.x, kind.Second.y));
            _look.SetVector(FrontId, new Vector4(BreakRules.FirstFront(kind, t), BreakRules.SecondFront(t), kind.Loose ? 1f : 0f, 1f));
        }

        sealed class Pass : ScriptableRenderPass
        {
            public Material Look;

            public Pass()
            {
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>();
                if (res.isActiveTargetBackBuffer) return;
                var desc = graph.GetTextureDesc(res.activeColorTexture);
                desc.name = "Image abîmée";
                desc.msaaSamples = MSAASamples.None;
                desc.bindTextureMS = false;
                desc.clearBuffer = false;
                var torn = graph.CreateTexture(desc);
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(res.activeColorTexture, torn, Look, 0), passName: "Défaut de caméra", file: "CameraGlitch");
                res.cameraColor = torn;
            }
        }
    }
}
