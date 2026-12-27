#if UNITY_ANDROID
using System.IO;
using System.Linq;
using System.Xml;
using UnityEditor.Android;

namespace VRFPS.EditorTools
{
    /// <summary>Projet Android, juste avant l'assemblage de l'appli : le droit de se mettre à jour elle-même, et des données recoupées pour que la mise à jour soit légère.</summary>
    sealed class PhoneProject : IPostGenerateGradleAndroidProject
    {
        const string Android = "http://schemas.android.com/apk/res/android";
        public int callbackOrder => 1000;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            Allow(Path.Combine(path, "src/main/AndroidManifest.xml"));
            string data = Path.Combine(path, "src/main/assets/bin/Data/data.unity3d");
            if (File.Exists(data)) DataRecut.Recut(data);
            else throw new FileNotFoundException("données de l'appli introuvables", data);
        }

        static void Allow(string file)
        {
            var x = new XmlDocument();
            x.Load(file);
            foreach (string name in new[] { "android.permission.REQUEST_INSTALL_PACKAGES", "android.permission.UPDATE_PACKAGES_WITHOUT_USER_ACTION" })
                if (!x.DocumentElement.ChildNodes.OfType<XmlElement>().Any(e => e.Name == "uses-permission" && e.GetAttribute("name", Android) == name)) Add(x.DocumentElement, "uses-permission", name);
            var app = (XmlElement)x.SelectSingleNode("/manifest/application") ?? Add(x.DocumentElement, "application", null);
            const string receiver = "com.phoenixutima.vrfps.install.Installer";
            if (!app.ChildNodes.OfType<XmlElement>().Any(e => e.GetAttribute("name", Android) == receiver))
                Add(app, "receiver", receiver).SetAttribute("exported", Android, "false");
            const string provider = "com.phoenixutima.vrfps.install.AppFile";
            if (!app.ChildNodes.OfType<XmlElement>().Any(e => e.GetAttribute("name", Android) == provider))
            {
                // Rien n'y entre sans une permission donnée au coup par coup, à l'installateur du téléphone.
                var e = Add(app, "provider", provider);
                e.SetAttribute("authorities", Android, UnityEditor.PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android) + ".maj");
                e.SetAttribute("exported", Android, "false");
                e.SetAttribute("grantUriPermissions", Android, "true");
            }
            x.Save(file);
        }

        static XmlElement Add(XmlElement to, string kind, string name)
        {
            var e = to.OwnerDocument.CreateElement(kind);
            if (name != null) e.SetAttribute("name", Android, name);
            to.AppendChild(e);
            return e;
        }
    }
}
#endif
