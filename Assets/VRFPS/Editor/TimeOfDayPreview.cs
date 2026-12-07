using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRFPS.Core;
using VRFPS.Range;

namespace VRFPS.EditorTools
{
    /// <summary>
    /// Captures du stand aux 6 heures (aube … nuit noire), écrites dans .superpowers/shots/heure_*.png.
    /// Batch, avec carte graphique (sans -nographics) :
    ///   -executeMethod VRFPS.EditorTools.TimeOfDayPreview.CaptureAll
    /// La scène est ouverte puis laissée sans être enregistrée.
    /// </summary>
    public static class TimeOfDayPreview
    {
        public static void CaptureAll()
        {
            EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
            var tod = Object.FindAnyObjectByType<TimeOfDay>();
            if (!tod)
            {
                Debug.LogError("[VRFPS] TimeOfDay introuvable dans la scène");
                return;
            }
            // Capture immédiate : la sonde doit être complète tout de suite (en jeu, ses faces sont étalées).
            if (tod.Probe) tod.Probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;

            var cam = VisualPreview.MakeCamera(Color.black);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 2000f;
            cam.GetComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;

            foreach (DayPreset p in System.Enum.GetValues(typeof(DayPreset)))
            {
                tod.Apply(p);
                DynamicGI.UpdateEnvironment();
                foreach (var d in Object.FindObjectsByType<NightDimmer>(FindObjectsSortMode.None)) d.Refresh(SunMath.Get(p).Darkness);
                string n = $"heure_{(int)p}_{p}";
                VisualPreview.Shoot(cam, new Vector3(0f, 1.6f, -0.8f), new Vector3(0f, 1.2f, 30f), "warmup", 90f, 64, 64);
                VisualPreview.Shoot(cam, new Vector3(0f, 1.6f, -0.8f), new Vector3(0f, 1.2f, 30f), n + "_pasdetir", 90f, 1400, 875);
                VisualPreview.Shoot(cam, new Vector3(0f, 1.6f, -0.8f), new Vector3(0f, 1.3f, 50f), n + "_cibles", 35f, 1400, 875);
                VisualPreview.Shoot(cam, new Vector3(8f, 3.5f, -9f), new Vector3(0f, 1f, 6f), n + "_auvent", 75f, 1400, 875);
            }
            File.Delete(".superpowers/shots/warmup.png");
            tod.Apply(SunMath.Default);
            foreach (var d in Object.FindObjectsByType<NightDimmer>(FindObjectsSortMode.None)) d.Refresh(SunMath.Get(SunMath.Default).Darkness);
            Debug.Log("[VRFPS] captures heure OK");
        }
    }
}
