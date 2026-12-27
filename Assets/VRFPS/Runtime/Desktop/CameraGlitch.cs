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
        static readonly int TearId = Shader.PropertyToID("_Tear"), BeatId = Shader.PropertyToID("_Beat"), LostId = Shader.PropertyToID("_Lost");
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
            if (tear <= 0f || camera.stereoEnabled || !camera.CompareTag("MainCamera")) return;
            if (!_look)
            {
                var shader = Resources.Load<Shader>("VRFPS/Glitch");
                if (!shader) return;
                _look = new Material(shader);
            }
            _look.SetFloat(TearId, tear);
            _look.SetFloat(BeatId, Beat);
            _look.SetFloat(LostId, Time.time < _lostUntil ? tear : 0f);
            (_pass ??= new Pass()).Look = _look;
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(_pass);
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
