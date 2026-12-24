using UnityEngine;

namespace VRFPS.UI
{
    /// <summary>Radio qui grésille tout bas : un souffle continu, et par moments un crachotement comme si quelqu'un parlait loin.</summary>
    [RequireComponent(typeof(AudioSource))]
    public class RadioStatic : MonoBehaviour
    {
        const int Rate = 22050, Seconds = 9;
        AudioClip _clip;

        void Start()
        {
            var random = new System.Random(3);
            var data = new float[Rate * Seconds];
            float low = 0f, band = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, noise = (float)random.NextDouble() * 2f - 1f;
                low += (noise - low) * 0.45f; // sans les aigus
                band += (low - band) * 0.09f; // ni les graves : voix de radio
                bool talk = t > 2.2f && t < 3.6f || t > 5.9f && t < 6.7f;
                float voice = talk ? Mathf.Max(0f, Mathf.Sin(t * 23f) * Mathf.Sin(t * 7.3f + 1f)) * Mathf.Sin(t * 2f * Mathf.PI * (210f + 40f * Mathf.Sin(t * 9f))) : 0f;
                float edge = Mathf.Clamp01(Mathf.Min(t, Seconds - t) * 4f); // boucle sans clic
                data[i] = edge * ((low - band) * (talk ? 0.5f : 0.22f) + voice * 0.16f);
            }
            _clip = AudioClip.Create("Radio", data.Length, 1, Rate, false);
            _clip.SetData(data, 0);
            var source = GetComponent<AudioSource>();
            source.clip = _clip;
            source.loop = true;
            source.spatialBlend = 1f;
            source.minDistance = 0.35f;
            source.maxDistance = 6f;
            source.volume = 0.35f * VRFPS.Audio.Sfx.MasterVolume;
            source.Play();
        }

        void OnDestroy() { if (_clip) Destroy(_clip); }
    }
}
