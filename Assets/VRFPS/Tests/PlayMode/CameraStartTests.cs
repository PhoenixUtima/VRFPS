using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRFPS.Core;
using VRFPS.Desktop;
using VRFPS.UI;

namespace VRFPS.Tests
{
    public class CameraStartTests
    {
        /// <summary>Le chargement laisse la place dès que tout est noir ; l'incrustation revient, et rien ne reste.</summary>
        [UnityTest]
        public IEnumerator LoadingEnds_CameraSwitchesOn_InAboutASecond()
        {
            if (!Preferences.Film) Assert.Ignore("rendu net choisi sur ce PC : simple fondu");
            var eye = new GameObject("Œil") { tag = "MainCamera" }.AddComponent<Camera>();
            float least = LoadingScreen.MinSeconds;
            LoadingScreen.MinSeconds = 0.5f;
            try
            {
                LoadingScreen.Pass(null, MatchMode.Free, () => true);
                float end = Time.realtimeSinceStartup + 6f;
                while (!CameraStart.Blank && Time.realtimeSinceStartup < end) yield return null;
                Assert.IsTrue(CameraStart.Blank, "la caméra s'allume");
                float from = Time.realtimeSinceStartup;
                while (LoadingScreen.Covering && Time.realtimeSinceStartup < end) yield return null;
                Assert.IsFalse(LoadingScreen.Covering);
                Assert.IsTrue(CameraStart.Blank, "noir d'abord, l'incrustation ensuite");
                while (GameObject.Find("Allumage de la caméra") && Time.realtimeSinceStartup < end) yield return null;
                Assert.IsFalse(CameraStart.Blank);
                Assert.Less(Time.realtimeSinceStartup - from, 2f);
            }
            finally
            {
                LoadingScreen.MinSeconds = least;
                Object.Destroy(eye.gameObject);
            }
        }
    }
}
