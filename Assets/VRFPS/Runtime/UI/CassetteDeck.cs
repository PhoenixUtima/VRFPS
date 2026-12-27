using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;
using VRFPS.Audio;
using VRFPS.Core;
using VRFPS.Session;
using VRFPS.Shop;
using VRFPS.Urban;

namespace VRFPS.UI
{
    /// <summary>
    /// Lecteur de cassettes de la télévision : après l'accord du joueur, télécharge l'enregistrement, le fait écouter, et ne garde rien. Seule une
    /// écoute jusqu'au bout compte ; les suivantes prennent l'autre enregistrement, plus usé (la bande souffre à chaque lecture).
    /// </summary>
    public sealed class CassetteDeck : MonoBehaviour
    {
        StartMenuModel _model;
        AudioSource _out;
        CancellationTokenSource _stop;
        Coroutine _turning;
        AudioClip _clip;
        readonly float[] _wave = new float[512];

        static string Temporary => Path.Combine(Application.temporaryCachePath, "cassette.ogg");

        public static CassetteDeck On(Transform television, StartMenuModel model)
        {
            var go = new GameObject("Lecteur de cassettes");
            go.transform.SetParent(television, false);
            var d = go.AddComponent<CassetteDeck>();
            d._model = model;
            d._out = go.AddComponent<AudioSource>();
            (d._out.playOnAwake, d._out.spatialBlend, d._out.minDistance, d._out.dopplerLevel) = (false, 0.6f, 2.5f, 0f);
            Erase(); // le jeu s'est arrêté en pleine lecture
            d.Refresh();
            return d;
        }

        static void Erase() { try { if (File.Exists(Temporary)) File.Delete(Temporary); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("[VRFPS] " + e.Message); } }

        static Cassette Of(int number) { foreach (var c in CassetteHunt.All) if (c.Number == number) return c; return null; }

        /// <summary>Relit la progression du joueur.</summary>
        public void Refresh()
        {
            var rows = new List<StartMenuModel.ReelRow>();
            foreach (int n in ProgressFile.Now.CassettesFound)
                if (Of(n) is Cassette c) rows.Add(new StartMenuModel.ReelRow(n, c.Title, ProgressFile.Now.Heard(n), c.Size[ProgressFile.Now.Heard(n) ? 1 : 0]));
            _model.SetReels(rows);
        }

        public void Analyse()
        {
            Halt();
            if (_model.Reel is StartMenuModel.ReelRow r && Of(r.Number) is Cassette c) _turning = StartCoroutine(Turn(c, r.Heard));
        }

        public void Halt()
        {
            if (_turning != null) StopCoroutine(_turning);
            _turning = null;
            _stop?.Cancel();
            _stop = null;
            _out.Stop();
            _out.clip = null;
            if (_clip) Destroy(_clip);
            _clip = null;
            Erase();
        }

        void OnDestroy() { if (_out) Halt(); }

        IEnumerator Turn(Cassette c, bool again)
        {
            _stop = new CancellationTokenSource();
            float part = 0f;
            var fetch = Updater.Small(Cassettes.Shelf, c.File(again), c.Size[again ? 1 : 0], c.Print[again ? 1 : 0], p => part = p, _stop.Token);
            float least = Time.unscaledTime + 1.6f; // le temps de lire ce qui se passe
            while (!fetch.IsCompleted || Time.unscaledTime < least) { _model.ReelPart = Mathf.Min(part, 1f - (least - Time.unscaledTime) / 1.6f); yield return null; }
            var (data, error) = fetch.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? fetch.Result : (null, "PAS DE LIAISON");
            if (data == null) { _turning = null; _model.ReelEnds(error); yield break; }
            data = TapeCode.Open(data, CassetteHunt.CodeOf(c.Number), c.Number, again);
            if (data == null) { _turning = null; _model.ReelEnds("CODE REFUSÉ"); yield break; }
            // Unity ne lit le son que d'un fichier : écrit, lu, effacé aussitôt.
            bool written = true;
            try { File.WriteAllBytes(Temporary, data); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { written = false; }
            if (written)
                using (var read = UnityWebRequestMultimedia.GetAudioClip(new Uri(Temporary).AbsoluteUri, AudioType.OGGVORBIS))
                {
                    ((DownloadHandlerAudioClip)read.downloadHandler).streamAudio = false;
                    yield return read.SendWebRequest();
                    if (read.result == UnityWebRequest.Result.Success) _clip = DownloadHandlerAudioClip.GetContent(read);
                }
            Erase();
            if (!_clip || _clip.length < 1f) { _turning = null; _model.ReelEnds("BANDE ILLISIBLE"); yield break; }
            _out.clip = _clip;
            _model.ReelStarts(_clip.length);
            _out.Play();
            float at = 0f;
            while (_out.isPlaying || !Application.isFocused && at < _clip.length - 0.2f) // fenêtre quittée : Unity met en pause
            {
                at = Mathf.Max(at, _out.time);
                _out.volume = 0.9f * Sfx.MasterVolume;
                _out.GetOutputData(_wave, 0);
                float sum = 0f;
                foreach (float w in _wave) sum += w * w;
                (_model.ReelClock, _model.ReelLevel) = (at, Mathf.Clamp01(Mathf.Sqrt(sum / _wave.Length) * 5f));
                yield return null;
            }
            bool whole = at > _clip.length - 1f;
            _turning = null;
            Halt();
            if (whole && ProgressFile.Do(p => p.Hear(c.Number))) Refresh();
            _model.ReelEnds();
        }
    }
}
