using System.Collections.Generic;
using UnityEngine;
using VRFPS.Audio;
using VRFPS.Combat;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.Net;
using VRFPS.Shop;
using VRFPS.Weapons;

namespace VRFPS.Urban
{
    /// <summary>
    /// Cassettes à trouver, posées sur les meubles : les mêmes places pour tous, mais chacun ramasse les siennes, sans les prendre aux autres. Rien ne
    /// passe par le réseau. Sur l'écran : la caméra portée saute un instant et l'identifiant s'affiche ; au casque, un mot et une vibration.
    /// </summary>
    public sealed class CassetteHunt : MonoBehaviour
    {
        public const string Model = "VRFPS/Cassette", ListPath = "VRFPS/Cassettes", CodesPath = "VRFPS/CassetteCodes", Name = "Cassette";
        const float Near = 0.09f, ShowWithin = 30f, FlashSeconds = 0.95f;

        public static CassetteHunt Current { get; private set; }
        static List<Cassette> s_all;
        /// <summary>Toutes celles du jeu.</summary>
        public static IReadOnlyList<Cassette> All => s_all ??= Cassettes.Read(Resources.Load<TextAsset>(ListPath)?.text);

        /// <summary>
        /// Code de cette cassette, seulement si le joueur l'a trouvée ; null : pas trouvée, ou jeu construit sans les codes. Leur fichier ne va jamais dans
        /// git (il est public) : voir CassetteBuilder.Seal.
        /// </summary>
        public static byte[] CodeOf(int number) => ProgressFile.Now.Found(number) ? TapeCode.Of(Resources.Load<TextAsset>(CodesPath)?.bytes, number) : null;

        /// <summary>Identifiant à montrer en ce moment ; null : rien.</summary>
        public static string Flash => Time.time < s_until ? s_flash : null;
        static string s_flash;
        static float s_until;

        sealed class Spot { public int Number; public Transform Look; public Vector3 At; }
        readonly List<Spot> _spots = new List<Spot>();
        float _next;

        public int Count => _spots.Count;
        public Vector3 At(int i) => _spots[i].Look.position;
        public int NumberOf(int i) => _spots[i].Number;

        public static CassetteHunt Raise(CityPlan plan, CityFurniture rooms, Transform city)
        {
            var h = new GameObject("Cassettes").AddComponent<CassetteHunt>();
            h.transform.SetParent(city, false);
            Current = h;
            var model = Resources.Load<GameObject>(Model);
            if (!Application.isPlaying || !model || rooms == null) return h;
            var tops = new List<(Vector3 at, float yaw)>();
            foreach (var building in rooms.Indoors)
                foreach (var f in building)
                    if (Furniture.Top(f.Kind) is Vector3 top) tops.Add((f.At + Quaternion.Euler(0f, f.Yaw, 0f) * (top + new Vector3(0.24f, 0f, 0.02f)), f.Yaw));
            var rng = new CityRandom(plan.Seed ^ 0x4b52);
            rng.Shuffle(tops);
            var taken = new List<int>();
            foreach (var (at, yaw) in tops)
            {
                if (taken.Count >= Cassettes.PerCity) break;
                if (h._spots.Exists(s => (s.At - at).sqrMagnitude < 40f * 40f)) continue; // chacune dans son quartier
                int n = Cassettes.Next(All, ProgressFile.Now, taken, rng);
                if (n == 0) break;
                taken.Add(n);
                var go = Instantiate(model, h.transform);
                go.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw + rng.Range(-40f, 40f), 0f));
                h._spots.Add(new Spot { Number = n, Look = go.transform, At = at });
            }
            return h;
        }

        void OnDestroy() { if (Current == this) Current = null; }

        void Update()
        {
            if (Time.time < _next) return;
            _next = Time.time + 0.4f;
            var eye = Camera.main;
            if (!eye) return;
            foreach (var s in _spots)
            {
                bool near = (s.Look.position - eye.transform.position).sqrMagnitude < ShowWithin * ShowWithin;
                if (s.Look.gameObject.activeSelf != near) s.Look.gameObject.SetActive(near);
                if (!near) continue;
                // Son meuble a été poussé ou renversé : elle est par terre.
                if (Physics.Raycast(s.Look.position + Vector3.up * 0.06f, Vector3.down, out var under, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && under.distance > 0.16f)
                    s.Look.position = under.point;
            }
        }

        /// <summary>Celles à portée de regard, pour la main du joueur à l'écran.</summary>
        public static IEnumerable<Vector3> Seen(Vector3 eye)
        {
            if (!Current) yield break;
            foreach (var s in Current._spots) if (s.Look.gameObject.activeSelf && (s.Look.position - eye).sqrMagnitude < 9f) yield return s.Look.position + Vector3.up * 0.006f;
        }

        /// <summary>La main se ferme : prend la cassette qu'elle touche. Rien ne reste dans la main.</summary>
        public static bool TryTake(HandSide hand, Vector3 palm)
        {
            var h = Current;
            if (!h) return false;
            for (int i = 0; i < h._spots.Count; i++)
            {
                var s = h._spots[i];
                if (!s.Look.gameObject.activeSelf || (s.Look.position - palm).sqrMagnitude > Near * Near) continue;
                h._spots.RemoveAt(i);
                Destroy(s.Look.gameObject);
                ProgressFile.Do(p => p.Find(s.Number));
                Haptics.Pulse(hand, 0.6f, 0.12f);
                Extract(Cassettes.IdOf(s.Number));
                return true;
            }
            return false;
        }

        static void Extract(string id)
        {
            Sfx.Play2D(SoundId.TapeBurst);
            var eye = Camera.main;
            if (eye && !eye.stereoEnabled)
            {
                (s_flash, s_until) = (id, Time.time + FlashSeconds);
                CameraGlitch.Extract();
            }
            else if (MatchDirector.Current) MatchDirector.Current.Tell("DONNÉES EXTRAITES   " + id);
        }
    }
}
