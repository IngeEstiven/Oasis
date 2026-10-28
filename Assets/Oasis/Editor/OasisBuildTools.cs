using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis.EditorTools
{
    /// <summary>
    /// Menús para sacar el juego como ejecutable:
    ///  10. Preparar para build: shaders, nombre/versión, icono, escena en la lista y texturas a 2K.
    ///  11. Compilar para Windows: genera Builds/Oasis_vX/Oasis.exe con un LEEME de controles.
    /// </summary>
    public static class OasisBuildTools
    {
        static readonly string[] RequiredShaders =
        {
            "Standard",
            "Legacy Shaders/Particles/Additive",
            "Legacy Shaders/Particles/Alpha Blended",
            "Oasis/Text3D",
        };

        const int MaxTextureSize = 2048;
        const string IconPath = "Assets/Oasis/Textures/Icono_Oasis.png";

        // ------------------------------------------------------------------

        [MenuItem("Oasis/10. Preparar para build (shaders, icono, texturas)", priority = 80)]
        public static void PrepareBuild()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Oasis", "Sal del modo Play primero.", "Ok");
                return;
            }

            var log = new List<string>();
            try
            {
                EditorUtility.DisplayProgressBar("Oasis", "Shaders…", 0.05f);
                log.Add(EnsureShaders());

                EditorUtility.DisplayProgressBar("Oasis", "Datos del juego…", 0.15f);
                log.Add(SetPlayerSettings());

                EditorUtility.DisplayProgressBar("Oasis", "Escena en la lista de build…", 0.2f);
                log.Add(EnsureSceneInBuild());

                EditorUtility.DisplayProgressBar("Oasis", "Icono…", 0.25f);
                log.Add(MakeIcon());

                log.Add(LimitTextures());
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("<b>[Oasis]</b> Listo para compilar:\n  · " + string.Join("\n  · ", log));
        }

        [MenuItem("Oasis/11. Compilar para Windows (.exe)", priority = 81)]
        public static void BuildWindows() => Build(false);

        [MenuItem("Oasis/Debug: compilar versión de prueba con Profiler", priority = 82)]
        public static void BuildDevelopment() => Build(true);

        // ------------------------------------------------------------------

        static void Build(bool development)
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Oasis", "Sal del modo Play primero.", "Ok");
                return;
            }
            EditorSceneManager.SaveOpenScenes();
            EnsureSceneInBuild();

            string version = string.IsNullOrEmpty(PlayerSettings.bundleVersion) ? "1.0" : PlayerSettings.bundleVersion;
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string folder = Path.Combine(root, "Builds", development ? $"Oasis_v{version}_prueba" : $"Oasis_v{version}");
            Directory.CreateDirectory(folder);

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(folder, "Oasis.exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                // LZ4: los datos del juego ocupan bastante menos y cargan igual de rápido
                options = development ? (BuildOptions.Development | BuildOptions.ConnectWithProfiler) : BuildOptions.CompressWithLz4,
            };

            Debug.Log($"<b>[Oasis]</b> Compilando en {folder} … (la primera vez tarda por los shaders)");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var sum = report.summary;

            if (sum.result == BuildResult.Succeeded)
            {
                File.WriteAllText(Path.Combine(folder, "LEEME.txt"), Readme(version), System.Text.Encoding.UTF8);
                double mb = sum.totalSize / (1024.0 * 1024.0);
                Debug.Log($"<b>[Oasis]</b> ¡BUILD LISTO! {folder}\\Oasis.exe  ·  {mb:0} MB  ·  {sum.totalTime.TotalMinutes:0.0} min. " +
                          "Para compartirlo comprime TODA la carpeta (sin la carpeta *_DoNotShip).");
                EditorUtility.RevealInFinder(Path.Combine(folder, "Oasis.exe"));
            }
            else
            {
                Debug.LogError($"<b>[Oasis]</b> El build falló ({sum.result}) con {sum.totalErrors} errores. Mira los mensajes rojos de arriba.");
            }
        }

        // ------------------------------------------------------------------

        static string EnsureShaders()
        {
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
            if (gs == null) return "No pude abrir GraphicsSettings (añade los shaders a mano)";
            var so = new SerializedObject(gs);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            var present = new HashSet<Shader>();
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue is Shader s) present.Add(s);

            int added = 0;
            var missing = new List<string>();
            foreach (var name in RequiredShaders)
            {
                var sh = Shader.Find(name);
                if (sh == null) { missing.Add(name); continue; }
                if (present.Contains(sh)) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = sh;
                present.Add(sh);
                added++;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            string msg = added > 0 ? $"Shaders añadidos: {added}" : "Shaders: ya estaban todos";
            if (missing.Count > 0) msg += $" (no encontré: {string.Join(", ", missing)})";
            return msg;
        }

        static string SetPlayerSettings()
        {
            if (string.IsNullOrEmpty(PlayerSettings.companyName) || PlayerSettings.companyName == "DefaultCompany")
                PlayerSettings.companyName = "Jusohr";
            if (string.IsNullOrEmpty(PlayerSettings.productName) || PlayerSettings.productName == "New Unity Project")
                PlayerSettings.productName = "Oasis";
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion.StartsWith("0."))
                PlayerSettings.bundleVersion = "1.0";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.show = false;
            return $"Juego: {PlayerSettings.productName} v{PlayerSettings.bundleVersion} de {PlayerSettings.companyName}, pantalla completa, sin logo de Unity";
        }

        static string EnsureSceneInBuild()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path)) return "La escena no está guardada";
            var list = EditorBuildSettings.scenes.ToList();
            list.RemoveAll(s => s.path == scene.path);
            list.Insert(0, new EditorBuildSettingsScene(scene.path, true));
            EditorBuildSettings.scenes = list.ToArray();
            return $"Escena principal: {scene.name}";
        }

        /// <summary>Saca una "foto" del golem para usarla como icono del .exe.</summary>
        static string MakeIcon()
        {
            var boss = Object.FindAnyObjectByType<GuardianBoss>();
            var camGo = new GameObject("CamaraIcono");
            var rt = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32);
            try
            {
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 38f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 600f;
                cam.allowHDR = false;
                if (boss != null)
                {
                    Vector3 target = boss.transform.position + Vector3.up * 3.4f;
                    camGo.transform.position = boss.transform.position + boss.transform.forward * 9f + boss.transform.right * 2.5f + Vector3.up * 2.6f;
                    camGo.transform.LookAt(target);
                }
                else if (Camera.main != null)
                {
                    camGo.transform.SetPositionAndRotation(Camera.main.transform.position, Camera.main.transform.rotation);
                }
                cam.targetTexture = rt;
                cam.Render();

                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(512, 512, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;

                Directory.CreateDirectory(Path.GetDirectoryName(IconPath));
                File.WriteAllBytes(IconPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(IconPath);
                var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
                if (icon == null) return "No pude crear el icono";
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                return "Icono creado con una foto del golem (Assets/Oasis/Textures/Icono_Oasis.png, puedes cambiarlo)";
            }
            finally
            {
                Object.DestroyImmediate(camGo);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        /// <summary>Limita a 2048 las texturas que usa la escena (las de 4K pesan 4 veces más y casi no se nota).</summary>
        static string LimitTextures()
        {
            var scene = EditorSceneManager.GetActiveScene();
            var deps = AssetDatabase.GetDependencies(scene.path, true);
            var toFix = new List<TextureImporter>();
            foreach (var d in deps)
            {
                if (!(AssetImporter.GetAtPath(d) is TextureImporter ti)) continue;
                bool big = ti.maxTextureSize > MaxTextureSize;
                var pc = ti.GetPlatformTextureSettings("Standalone");
                if (pc.overridden && pc.maxTextureSize > MaxTextureSize) big = true;
                if (big) toFix.Add(ti);
            }
            if (toFix.Count == 0) return "Texturas: ninguna pasaba de 2048";

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < toFix.Count; i++)
                {
                    var ti = toFix[i];
                    if (EditorUtility.DisplayCancelableProgressBar("Oasis", $"Texturas a 2048 ({i + 1}/{toFix.Count})", 0.3f + 0.7f * i / toFix.Count))
                        break;
                    ti.maxTextureSize = MaxTextureSize;
                    var pc = ti.GetPlatformTextureSettings("Standalone");
                    if (pc.overridden && pc.maxTextureSize > MaxTextureSize)
                    {
                        pc.maxTextureSize = MaxTextureSize;
                        ti.SetPlatformTextureSettings(pc);
                    }
                    ti.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            return $"Texturas limitadas a 2048: {toFix.Count}";
        }

        static string Readme(string version) =>
$@"OASIS v{version}
================

Juego hecho en Unity para la clase. Abre Oasis.exe para jugar.
(Si Windows muestra ""Windows protegió su PC"", pulsa ""Más información"" y luego ""Ejecutar de todas formas"").

OBJETIVO  (Archivos Perdidos: una biblioteca-dimensión paralela del CRAI)
- Derrota al Golem Guardián que protege la puerta de la biblioteca y recoge su llave.
- Habla con el bibliotecario: te dice en qué SECCIÓN está cada fragmento de la idea perdida.
- Encuentra los fragmentos y resuelve sus retos. Cada uno da monedas y % de avance;
  al 100% la idea se publica en la vitrina del CRAI. Los libros equivocados pueden despertar monstruos.
- La Espada del Razonamiento (rayo dorado) dura 60 segundos y luego reaparece en otro lugar.
- Toma el Códice del Sol, vence al Archivista y gasta tus monedas en la Bóveda de cofres.

CONTROLES                 TECLADO / RATÓN          MANDO (DualSense / Xbox)
Moverse                   WASD                     Stick izquierdo
Cámara                    Ratón                    Stick derecho
Correr                    Shift                    L3
Saltar                    Espacio                  X / A
Esquivar                  Ctrl                     Círculo / B
Atacar                    Clic izquierdo           R2
Habilidad 1               Clic derecho             R1
Habilidad 2               F                        L2
Definitiva                R                        Cuadrado / X
Cambiar arma              1 2 3 / rueda            Cruceta arriba
Beber poción              Q (Tab: elegir)          L1 (cruceta izq/der: elegir)
Interactuar               E                        Triángulo / Y
Pausa                     Esc                      Options / Start
";
    }
}
