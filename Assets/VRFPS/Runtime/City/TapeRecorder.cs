using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Net;

namespace VRFPS.Urban
{
    /// <summary>
    /// Filme quelques passages de la partie par les caméras de surveillance : petites images grises, quelques-unes par seconde, seulement quand il se passe
    /// quelque chose devant l'une d'elles, une caméra à la fois. Les meilleurs passages sont gardés sur cette machine pour la télévision de l'accueil.
    /// </summary>
    public sealed class TapeRecorder : MonoBehaviour
    {
        const int Wide = 320, High = 180;
        const float Longest = 14f, Shortest = 3f, Alone = 2.5f, Rest = 4f, Think = 0.5f, Idle = 0.15f;
        /// <summary>Le jeu rame : on ne filme pas (s par image).</summary>
        const float TooSlow = 1f / 38f;

        /// <summary>Dossier des cassettes ; dans l'éditeur, un autre : les essais n'effacent pas les vraies parties.</summary>
        public static string Folder { get => s_folder ??= Path.Combine(Application.isEditor ? Application.temporaryCachePath : Application.persistentDataPath, "Parties"); set => s_folder = value; }
        static string s_folder;
        /// <summary>Écritures en cours : la télévision les attend.</summary>
        public static Task Writing { get; private set; } = Task.CompletedTask;

        /// <summary>Écran de PC : assez de marge pour les ombres et six images par seconde ; casque et téléphone : deux, sans ombre.</summary>
        static bool Strong => !Application.isMobilePlatform && UI.HudEye.Centered;
        static float Rate => Strong ? 6f : 2f;

        /// <summary>Images du passage en cours encore à développer.</summary>
        readonly List<Task> _developing = new List<Task>();
        readonly VideoTape _tape = new VideoTape();
        /// <summary>Debout et où, à la pensée d'avant.</summary>
        readonly Dictionary<ICombatant, (bool alive, Vector3 at)> _before = new Dictionary<ICombatant, (bool, Vector3)>();
        Camera _camera;
        RenderTexture _image;
        PlayerBody _me;
        TapeShot _shot;
        int _on = -1, _waiting;
        float _nextFrame, _nextThought, _quietSince, _restUntil, _slow;
        bool _shooting;

        /// <summary>Caméra qui filme (−1 : aucune), images du passage (essais).</summary>
        public int Filming => _on;
        public int Taken => _shot?.Frames.Count ?? 0;

        void Awake()
        {
            enabled = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && SystemInfo.supportsAsyncGPUReadback;
            _tape.Played = DateTime.Now;
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
        }

        void OnApplicationQuit() { Close(false); Writing.Wait(1500); }

        void OnDestroy()
        {
            Close(false);
            if (_camera) { _camera.targetTexture = null; Destroy(_camera.gameObject); }
            if (_image) { _image.Release(); Destroy(_image); }
        }

        // Le joueur se voit entier, comme dans la glace du magasin.
        void Begin(ScriptableRenderContext context, Camera camera) { if (camera == _camera && _me) _me.InMirror(true); }
        void End(ScriptableRenderContext context, Camera camera) { if (camera == _camera && _me) _me.InMirror(false); }

        void Prepare()
        {
            _image = new RenderTexture(Wide, High, 24, RenderTextureFormat.ARGB32) { name = "Surveillance", antiAliasing = Strong ? 4 : 1 };
            _camera = new GameObject("Œil des caméras").AddComponent<Camera>();
            _camera.transform.SetParent(transform, false);
            _camera.enabled = false;
            _camera.stereoTargetEye = StereoTargetEyeMask.None;
            _camera.targetTexture = _image;
            _camera.fieldOfView = StreetCameras.Field;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 160f;
            _camera.depth = -20;
            _camera.cullingMask = ~(1 << 5);
            var data = _camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = data.requiresColorTexture = data.requiresDepthTexture = false;
            data.renderShadows = Strong;
        }

        void Update()
        {
            if (_shooting) { _shooting = false; _camera.enabled = false; Fetch(); }
            _slow = Mathf.Lerp(_slow, Time.unscaledDeltaTime, 0.05f);
            if (!City.Playing || City.InLobby || !StreetWatch.Current) return;
            if (Time.time >= _nextThought) { _nextThought = Time.time + Think; Choose(); }
            if (_on < 0 || Time.time < _nextFrame) return;
            _nextFrame = Mathf.Max(_nextFrame + 1f / Rate, Time.time - 0.5f / Rate);
            if (_slow > TooSlow || _waiting > 3) return;
            if (!_camera) Prepare();
            if (!_me && PlayerAvatar.Local) _me = PlayerAvatar.Local.GetComponent<PlayerBody>();
            var at = StreetWatch.Current.View(_on);
            _camera.transform.SetPositionAndRotation(at.position, at.rotation);
            _camera.enabled = _shooting = true;
        }

        // ---------- Que filmer ----------

        void Choose()
        {
            // Noté pendant la partie : quand le jeu se ferme, la ville et la manche sont parfois déjà parties.
            if (City.Current && City.Current.Plan != null) _tape.Map = (MatchMap)((int)MatchMap.Clearing + (int)City.Current.Plan.Style);
            if (MatchDirector.HasMode) _tape.Mode = MatchDirector.Current.State.Mode;
            var watch = StreetWatch.Current;
            if (_on >= 0 && !watch.Works(_on)) { _shot.Worth += 2f; Close(true); return; }
            int best = -1;
            float most = 0f, mine = 0f;
            for (int i = 0; i < watch.Count; i++)
            {
                if (!watch.Works(i)) continue;
                float w = Interest(watch.View(i));
                if (i == _on) mine = w;
                if (w > most) { most = w; best = i; }
            }
            foreach (var c in Ballistics.Combatants) _before[c] = (c.Alive, c.Eyes.position);
            if (_on >= 0)
            {
                _shot.Worth += mine;
                if (mine > 0f) _quietSince = Time.time;
                if (Time.time - _quietSince > Alone || _shot.Seconds >= Longest || _shot.Frames.Count >= VideoTape.MostFrames) Close(false);
            }
            else if (best >= 0 && most > Idle * 1.3f && Time.time >= _restUntil)
            {
                _on = best;
                _quietSince = _nextFrame = Time.time;
                _shot = new TapeShot { Camera = watch.Get(best).Number, At = DateTime.Now, Rate = Rate, Worth = most };
            }
        }

        /// <summary>Ce que cette caméra a devant elle : des combattants, et surtout quelqu'un qui tombe.</summary>
        float Interest(Pose view)
        {
            float sum = 0f;
            foreach (var c in Ballistics.Combatants)
            {
                bool known = _before.TryGetValue(c, out var was), fell = known && was.alive && !c.Alive;
                if (!c.Alive && !fell) continue;
                var to = c.Eyes.position + Vector3.down * 0.4f - view.position;
                float far = to.magnitude;
                if (far > StreetCameras.Sees || Vector3.Angle(view.forward, to) > StreetCameras.Field * 0.72f || !Ballistics.Clear(view.position, view.position + to)) continue;
                bool still = known && (c.Eyes.position - was.at).sqrMagnitude < 0.04f;
                sum += (fell ? 8f : still ? Idle : 1f) * (1.3f - far / StreetCameras.Sees);
            }
            return sum;
        }

        void Close(bool cut)
        {
            var shot = _shot;
            (_on, _shot) = (-1, null);
            var ready = Task.WhenAll(_developing);
            _developing.Clear();
            _restUntil = Time.time + Rest;
            if (shot == null || shot.Seconds < Shortest && !cut) return;
            shot.Cut = cut;
            if (!_tape.Keep(shot)) return;
            // Les passages gardés ne changent plus : l'écriture se fait à côté, l'une après l'autre.
            var copy = new VideoTape { Map = _tape.Map, Mode = _tape.Mode, Played = _tape.Played };
            copy.Shots.AddRange(_tape.Shots);
            string folder = Folder;
            Writing = Task.WhenAll(Writing, ready).ContinueWith(_ =>
            {
                shot.Frames.RemoveAll(f => f == null);
                copy.Shots.RemoveAll(s => s.Frames.Count == 0);
                if (copy.Shots.Count == 0) return;
                try { copy.Save(folder); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("[VRFPS] cassette non rangée : " + e.Message); }
            });
        }

        // ---------- Images ----------

        void Fetch()
        {
            var shot = _shot;
            if (shot == null) return;
            _waiting++;
            AsyncGPUReadback.Request(_image, 0, r =>
            {
                _waiting--;
                if (r.hasError || shot != _shot) return; // passage fini entre-temps : il ne change plus
                var raw = r.GetData<byte>().ToArray();
                int place = shot.Frames.Count;
                shot.Frames.Add(null);
                _developing.Add(Task.Run(() => shot.Frames[place] = Develop(raw)));
            });
        }

        /// <summary>En gris, avec le gain automatique d'une caméra de nuit, puis en JPEG.</summary>
        static byte[] Develop(byte[] raw)
        {
            var grey = new byte[Wide * High * 3];
            long sum = 0;
            for (int i = 0, o = 0; i + 3 < raw.Length; i += 4, o += 3)
            {
                byte v = (byte)((raw[i] * 77 + raw[i + 1] * 150 + raw[i + 2] * 29) >> 8);
                grey[o] = v;
                sum += v;
            }
            float mean = Mathf.Max(4f, sum / (float)(Wide * High)), gain = Mathf.Clamp(96f / mean, 0.8f, 5f);
            // Les clairs se tassent au lieu de brûler.
            var curve = new byte[256];
            for (int i = 0; i < 256; i++) curve[i] = (byte)(250f * (1f - Mathf.Exp(-i * gain / 150f)));
            for (int o = 0; o < grey.Length; o += 3) grey[o] = grey[o + 1] = grey[o + 2] = curve[grey[o]];
            return ImageConversion.EncodeArrayToJPG(grey, GraphicsFormat.R8G8B8_SRGB, Wide, High, 0, 60);
        }
    }
}
