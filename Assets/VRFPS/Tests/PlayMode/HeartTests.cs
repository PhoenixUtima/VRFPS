using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Combat;
using VRFPS.Core;

namespace VRFPS.Tests
{
    /// <summary>Le tracé du cœur dessiné : visible dans chaque état, plat une fois mort.</summary>
    public class HeartTests
    {
        const int Wide = 450, Tall = 105;

        [UnityTest]
        public IEnumerator Trace_IsDrawn_ForEveryState()
        {
            yield return null;
            var states = new[] { (1f, HeartState.Beats), (0.6f, HeartState.Beats), (0.35f, HeartState.Beats), (0.1f, HeartState.Beats), (0f, HeartState.Down), (0f, HeartState.Dead) };
            var rt = new RenderTexture(Wide, Tall * states.Length, 0);
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, new Color(0.25f, 0.27f, 0.28f));
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, rt.width, rt.height, 0);
            var look = HeartBeat.Look(Wide / (float)Tall, 0.035f, 0.42f);
            for (int i = 0; i < states.Length; i++)
            {
                var t = new HeartTrace();
                for (int f = 0; f < 400; f++) t.Tick(1f / 60f, states[i].Item1, 0f, states[i].Item2);
                HeartBeat.Paint(look, t, states[i].Item1, states[i].Item2, 1f);
                Graphics.DrawTexture(new Rect(0, i * Tall, Wide, Tall), Texture2D.whiteTexture, look);
            }
            GL.PopMatrix();
            var shot = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = was;
            System.IO.Directory.CreateDirectory(".superpowers/photos");
            System.IO.File.WriteAllBytes(".superpowers/photos/coeurs.png", shot.EncodeToPNG());
            for (int i = 0; i < states.Length; i++)
            {
                // Lignes de l'image comptées depuis le bas.
                int bottom = (states.Length - 1 - i) * Tall, high = 0, low = Tall;
                for (int y = 4; y < Tall - 4; y++)
                    for (int x = 20; x < Wide - 20; x++)
                        if (shot.GetPixel(x, bottom + y).maxColorComponent > 0.5f) { high = Mathf.Max(high, y); low = Mathf.Min(low, y); }
                Assert.Greater(high, 0, "tracé visible : " + i);
                if (i == 0) Assert.Greater(high - low, Tall * 0.45f, "pleine santé : grand pic");
                if (i == states.Length - 1) Assert.Less(high - low, Tall * 0.15f, "mort : ligne plate");
            }
            Object.Destroy(shot);
            Object.Destroy(rt);
            Object.Destroy(look);
        }
    }
}
