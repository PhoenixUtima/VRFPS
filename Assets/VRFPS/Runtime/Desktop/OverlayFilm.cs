using UnityEngine;

namespace VRFPS.Desktop
{
    /// <summary>
    /// Les écritures de l'écran, filmées avec l'image : dessinées à part entre <see cref="Begin"/> et <see cref="End"/>, puis posées courbées, granuleuses
    /// et un peu baveuses. Seulement ce qui se lit : ce qui se clique reste net et droit, à sa place sous le doigt.
    /// </summary>
    public sealed class OverlayFilm
    {
        static readonly int WeightId = Shader.PropertyToID("_Weight"), TearId = Shader.PropertyToID("_Tear"), BeatId = Shader.PropertyToID("_Beat"), LensId = Shader.PropertyToID("_Lens");
        // LensDistortion d'URP, intensité négative : angle et pente tirés de l'intensité.
        const float Angle = 1.6f * 100f * FilmLook.LensBend * Mathf.Deg2Rad;
        static readonly float Slope = 2f * Mathf.Tan(Angle * 0.5f);

        /// <summary>Où écrire, en part de la hauteur, pour que l'objectif montre la ligne à <paramref name="shown"/>, au milieu de la largeur.</summary>
        public static float Before(float shown, float weight)
        {
            float r = shown - 0.5f;
            return 0.5f + Mathf.Lerp(r, Mathf.Atan(r / FilmLook.LensScale * Slope) / Angle, weight);
        }
        /// <summary>Ce que l'objectif montre à ce point de l'écran (0 à 1) : où viser quand l'image et ses menus sont courbés.</summary>
        public static Vector2 Behind(Vector2 at)
        {
            var from = at - new Vector2(0.5f, 0.5f);
            float r = from.magnitude;
            return r < 1e-4f ? at : new Vector2(0.5f, 0.5f) + from * (Mathf.Atan(r / FilmLook.LensScale * Slope) / (Angle * r));
        }

        RenderTexture _sheet, _was;
        Material _look;

        /// <summary>Vrai : ce qui suit se dessine sur la feuille à part. À appeler pendant l'affichage (Repaint).</summary>
        public bool Begin()
        {
            int w = Screen.width, h = Screen.height;
            if (!_look)
            {
                var shader = Resources.Load<Shader>("VRFPS/OverlayFilm");
                if (!shader || !shader.isSupported) return false;
                _look = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (!_sheet || _sheet.width != w || _sheet.height != h)
            {
                Drop();
                // Même écriture des couleurs que l'écran : sinon les teintes changeraient en passant par la feuille.
                _sheet = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, GL.sRGBWrite ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear)
                    { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            }
            _was = RenderTexture.active;
            RenderTexture.active = _sheet;
            GL.Clear(false, true, Color.clear);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, w, h, 0f);
            return true;
        }

        /// <summary>Pose la feuille sur l'écran, seulement là où il y a des écritures : le haut, le bas, et une bande au milieu si elle en a, qui peut grésiller plus fort.</summary>
        public void End(float weight, float top, float bottom, float from = 0f, float to = 0f, float tear = 0f)
        {
            GL.PopMatrix();
            RenderTexture.active = _was;
            _was = null;
            _look.SetFloat(WeightId, weight);
            _look.SetFloat(TearId, CameraGlitch.Now);
            _look.SetFloat(BeatId, CameraGlitch.Beat);
            _look.SetVector(LensId, new Vector4(Angle, Slope, FilmLook.LensScale, 0f));
            if (to > from) top = Mathf.Min(top, from); // la bande a sa propre courbure : jamais deux fois la même ligne
            Pose(0f, Mathf.Clamp01(top));
            Pose(1f - Mathf.Clamp01(bottom), 1f);
            if (to <= from) return;
            _look.SetVector(LensId, new Vector4(Angle, Slope, FilmLook.LensScale, 1f));
            _look.SetFloat(TearId, Mathf.Max(CameraGlitch.Now, tear));
            Pose(from, to);
        }

        void Pose(float from, float to)
        {
            float w = Screen.width, h = Screen.height;
            Graphics.DrawTexture(new Rect(0f, from * h, w, (to - from) * h), _sheet, new Rect(0f, 1f - to, 1f, to - from), 0, 0, 0, 0, _look);
        }

        void Drop()
        {
            if (!_sheet) return;
            _sheet.Release();
            Object.Destroy(_sheet);
        }

        public void Dispose()
        {
            Drop();
            if (_look) Object.Destroy(_look);
        }
    }
}
