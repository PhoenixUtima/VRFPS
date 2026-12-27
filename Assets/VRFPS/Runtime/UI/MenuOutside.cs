using System;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Core;

namespace VRFPS.UI
{
    /// <summary>Une heure et un temps derrière la brèche : la photo, son ciel, sa lumière dans la pièce.</summary>
    [Serializable]
    public struct OutsideView
    {
        public string Name;
        public Texture2D Photo, Sky;
        [Tooltip("Exposition, rotation, plafond, couleur (0 : gris).")]
        public Vector4 SkySet;
        public Color Sun, AmbientSky, AmbientEquator, AmbientGround;
        public float SunPower;
        public Quaternion SunTurn;
        [Range(0f, 1f)] public float Rain;
        [Tooltip("Lueurs de combat au loin.")]
        public bool Fights;
    }

    /// <summary>Le dehors de l'accueil : le paysage, l'heure et la météo changent de temps en temps, en un long fondu ; oiseaux, pluie, combats au loin.</summary>
    public class MenuOutside : MonoBehaviour
    {
        const string LastKey = "vrfps.accueil.vue";
        static readonly int FromId = Shader.PropertyToID("_From"), ToId = Shader.PropertyToID("_To"), MixId = Shader.PropertyToID("_Mix"),
            FromSetId = Shader.PropertyToID("_FromSet"), ToSetId = Shader.PropertyToID("_ToSet"), FlashId = Shader.PropertyToID("_Flash");

        public OutsideView[] Views = new OutsideView[0];
        public Renderer Photo;
        public Material SkyMaterial;
        public Light Sun;
        public ParticleSystem Rain;
        public Transform[] Birds = new Transform[0];

        OutsideClock _clock;
        float _room = 1f, _in;

        /// <summary>0 : dans la planque, la lumière du dehors entre ; 1 : dans la pièce du magasin, sans fenêtre, la même à toute heure.</summary>
        public static float Indoors;
        static readonly Color InsideSky = new Color(0.40f, 0.41f, 0.42f), InsideWalls = new Color(0.34f, 0.345f, 0.35f), InsideGround = new Color(0.20f, 0.20f, 0.205f);
        Material _photo, _sky;
        System.Random _dice;
        float _nextFlash = 6f, _flash, _nextBirds = 5f, _flight = -1f, _rumble = -1f;
        Vector2 _flashAt;

        public float RainNow { get; private set; }

        void Wake()
        {
            _dice = new System.Random(Environment.TickCount);
            _photo = new Material(Photo.sharedMaterial);
            Photo.sharedMaterial = _photo;
            _sky = new Material(SkyMaterial);
            RenderSettings.skybox = _sky;
        }

        void Start()
        {
            _clock = new OutsideClock(Views.Length, PlayerPrefs.GetInt(LastKey, -1), Environment.TickCount);
            PlayerPrefs.SetInt(LastKey, _clock.From);
            foreach (var b in Birds) b.gameObject.SetActive(false);
            Show(_clock.From, _clock.To, 0f);
        }

        /// <summary>Public pour les captures de l'éditeur.</summary>
        public void Show(int from, int to, float mix)
        {
            if (Views.Length == 0) return;
            if (!_photo) Wake();
            OutsideView a = Views[from], b = Views[to];
            _photo.SetTexture(FromId, a.Photo);
            _photo.SetTexture(ToId, b.Photo);
            _photo.SetFloat(MixId, mix);
            _sky.SetTexture(FromId, a.Sky);
            _sky.SetTexture(ToId, b.Sky);
            _sky.SetVector(FromSetId, a.SkySet);
            _sky.SetVector(ToSetId, b.SkySet);
            _sky.SetFloat(MixId, mix);
            RenderSettings.ambientSkyColor = Color.Lerp(a.AmbientSky, b.AmbientSky, mix) * LampFlicker.Room;
            RenderSettings.ambientEquatorColor = Color.Lerp(a.AmbientEquator, b.AmbientEquator, mix) * LampFlicker.Room;
            RenderSettings.ambientGroundColor = Color.Lerp(a.AmbientGround, b.AmbientGround, mix) * LampFlicker.Room;
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, InsideSky, Indoors);
            RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, InsideWalls, Indoors);
            RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, InsideGround, Indoors);
            (_room, _in) = (LampFlicker.Room, Indoors);
            Sun.color = Color.Lerp(a.Sun, b.Sun, mix);
            Sun.intensity = Mathf.Lerp(a.SunPower, b.SunPower, mix) * LampFlicker.Room;
            Sun.transform.rotation = Quaternion.Slerp(a.SunTurn, b.SunTurn, mix);
            RainNow = Mathf.Lerp(a.Rain, b.Rain, mix);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float before = _clock.Mix;
            _clock.Step(Mathf.Min(dt, 0.1f));
            if (_clock.Mix != before || _room != LampFlicker.Room || _in != Indoors) Show(_clock.From, _clock.To, _clock.Mix);
            var view = Views[_clock.Mix < 0.5f ? _clock.From : _clock.To];
            Pour();
            Fight(view, dt);
            Fly(view, dt);
        }

        void Pour()
        {
            if (!Rain) return;
            var e = Rain.emission;
            e.rateOverTimeMultiplier = 900f * RainNow;
            if (RainNow > 0f && !Rain.isPlaying) Rain.Play();
            if (RainNow <= 0f && Rain.isPlaying) Rain.Stop();
            Sfx.HideoutRain = RainNow;
        }

        /// <summary>Un tir d'artillerie très loin : la lueur monte d'un coup et retombe doucement, le bruit arrive après.</summary>
        void Fight(OutsideView view, float dt)
        {
            if (view.Fights && (_nextFlash -= dt) <= 0f)
            {
                _nextFlash = 7f + 16f * (float)_dice.NextDouble();
                _flash = 1f;
                _flashAt = new Vector2(0.30f + 0.4f * (float)_dice.NextDouble(), 0.52f);
                _rumble = 2.4f;
            }
            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - dt / 0.9f);
                _photo.SetVector(FlashId, new Vector4(_flashAt.x, _flashAt.y, 0.55f * _flash * _flash, 0f));
            }
            if (_rumble > 0f && (_rumble -= dt) <= 0f) Sfx.Play2D(SoundId.DistantBattle, 0.16f);
        }

        /// <summary>De jour, quelques oiseaux passent derrière la brèche.</summary>
        void Fly(OutsideView view, float dt)
        {
            if (Birds.Length == 0) return;
            if (_flight < 0f)
            {
                if (view.Fights || view.Rain > 0f || (_nextBirds -= dt) > 0f) return;
                _nextBirds = 14f + 20f * (float)_dice.NextDouble();
                _flight = 0f;
                foreach (var b in Birds) b.gameObject.SetActive(true);
            }
            _flight += dt;
            bool there = _flight < 13f;
            for (int i = 0; i < Birds.Length; i++)
            {
                if (!there) { Birds[i].gameObject.SetActive(false); continue; }
                float t = _flight + i * 0.37f;
                Birds[i].position = new Vector3(-13f + _flight * 2.1f - i % 3 * 0.8f - i * 0.25f, 5.2f + 0.5f * Mathf.Sin(t * 0.7f) + 0.35f * (i % 4), 19f + i % 2 * 1.3f);
                float flap = Mathf.Sin(t * 13f) * Mathf.Clamp01(Mathf.Sin(t * 1.9f + i) * 2f + 0.6f); // bat des ailes, puis plane
                for (int w = 0; w < 2; w++) Birds[i].GetChild(w).localRotation = Quaternion.Euler(0f, 0f, (w == 0 ? 1f : -1f) * (12f + 34f * flap));
            }
            if (!there) _flight = -1f;
        }

        void OnDestroy()
        {
            Sfx.HideoutRain = 0f;
            if (_photo) Destroy(_photo);
            if (_sky) Destroy(_sky);
        }
    }
}
