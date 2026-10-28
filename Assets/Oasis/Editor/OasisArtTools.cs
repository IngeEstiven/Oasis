using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Oasis.EditorTools
{
    /// <summary>
    /// Menús 7 y 8:
    ///  7. Texturas de piedra/musgo (guardadas como PNG), rocas talladas y reconstrucción del golem.
    ///  8. Biblioteca llena de libros, pociones y la "Biblioteca de assets" para enchufar modelos y efectos.
    /// </summary>
    public static class OasisArtTools
    {
        const string TexFolder = "Assets/Oasis/Textures";
        const string MeshFolder = "Assets/Oasis/Meshes";
        const string MatFolder = "Assets/Oasis/Materials";

        [MenuItem("Oasis/7. Texturas y rocas para el golem", priority = 43)]
        public static void TextureGolem()
        {
            EnsureFolder(TexFolder);
            EnsureFolder(MeshFolder);

            // 1) Texturas
            var stone = SaveTextures(ProceduralTextures.Kind.Stone, 512);
            var moss = SaveTextures(ProceduralTextures.Kind.Moss, 512);

            var stoneMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Golem_Piedra.mat");
            var mossMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Golem_Musgo.mat");
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Golem_Brillo.mat");
            if (stoneMat == null || mossMat == null || glowMat == null)
            {
                EditorUtility.DisplayDialog("Oasis", "No encontré los materiales del golem. Usa antes '4. Reparar materiales del golem'.", "Ok");
                return;
            }
            ProceduralTextures.ApplyTo(stoneMat, stone.albedo, stone.normal, 1f, 0f);
            ProceduralTextures.ApplyTo(mossMat, moss.albedo, moss.normal, 1f, 0f);
            stoneMat.SetColor("_Color", new Color(0.62f, 0.59f, 0.55f));
            stoneMat.SetColor("_BaseColor", new Color(0.62f, 0.59f, 0.55f));
            mossMat.SetColor("_Color", new Color(0.45f, 0.6f, 0.3f));
            mossMat.SetColor("_BaseColor", new Color(0.45f, 0.6f, 0.3f));
            EditorUtility.SetDirty(stoneMat);
            EditorUtility.SetDirty(mossMat);

            // 2) Rocas talladas guardadas como assets
            var rocks = new Mesh[6];
            for (int i = 0; i < rocks.Length; i++)
            {
                string path = $"{MeshFolder}/Roca_Golem_{i}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                var fresh = RockMesh.Create(100 + i, 0.16f, 0.55f);
                fresh.name = $"Roca_Golem_{i}";
                if (existing != null)
                {
                    existing.Clear();
                    EditorUtility.CopySerialized(fresh, existing);
                    Object.DestroyImmediate(fresh);
                    rocks[i] = existing;
                }
                else
                {
                    AssetDatabase.CreateAsset(fresh, path);
                    rocks[i] = fresh;
                }
            }
            AssetDatabase.SaveAssets();

            // 3) Reconstruir el cuerpo del golem
            var boss = Object.FindAnyObjectByType<GuardianBoss>();
            if (boss == null)
            {
                Debug.Log("<b>[Oasis]</b> Texturas guardadas. No hay golem en la escena para reconstruir.");
                return;
            }
            Undo.RegisterFullObjectHierarchyUndo(boss.gameObject, "Golem con texturas");
            var oldBody = boss.transform.Find("Cuerpo");
            if (oldBody != null) Undo.DestroyObjectImmediate(oldBody.gameObject);
            var rig = GolemBuilder.Build(boss.transform, stoneMat, mossMat, glowMat, rocks);
            Undo.RegisterCreatedObjectUndo(rig.gameObject, "Golem con texturas");
            EditorSceneManager.MarkSceneDirty(boss.gameObject.scene);
            Selection.activeGameObject = boss.gameObject;
            Debug.Log("<b>[Oasis]</b> Golem reconstruido con rocas talladas y texturas de piedra y musgo.", boss);
        }

        [MenuItem("Oasis/8. Biblioteca con muchos libros + pociones + assets", priority = 44)]
        public static void SetupExtras()
        {
            var lc = Object.FindAnyObjectByType<LibraryChallenge>();
            if (lc != null)
            {
                Undo.RecordObject(lc, "Biblioteca Oasis");
                lc.bookCount = Mathf.Max(lc.bookCount, 10);
                EditorUtility.SetDirty(lc);
                var decor = lc.GetComponent<LibraryDecor>();
                if (decor == null) decor = Undo.AddComponent<LibraryDecor>(lc.gameObject);
                decor.radius = Mathf.Max(decor.radius, lc.autoRadius * 0.95f);
            }

            var lib = Object.FindAnyObjectByType<OasisAssetLibrary>();
            if (lib == null)
            {
                var go = new GameObject("OasisAssetLibrary");
                lib = go.AddComponent<OasisAssetLibrary>();
                Undo.RegisterCreatedObjectUndo(go, "Biblioteca de assets Oasis");
            }

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null && player.GetComponent<PlayerBuffs>() == null) Undo.AddComponent<PlayerBuffs>(player);

            var scene = (lc != null ? lc.gameObject : lib.gameObject).scene;
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = lib.gameObject;
            Debug.Log("<b>[Oasis]</b> Biblioteca: " + (lc != null ? $"{lc.bookCount} libros del reto + decoración" : "no encontrada") +
                      ". Pociones activadas. Arrastra modelos y efectos a 'OasisAssetLibrary' para usarlos en el juego.", lib);
        }

        // ------------------------------------------------------------------

        static (Texture2D albedo, Texture2D normal) SaveTextures(ProceduralTextures.Kind kind, int size)
        {
            var (a, n) = ProceduralTextures.Generate(kind, size);
            string aPath = $"{TexFolder}/{kind}_Color.png";
            string nPath = $"{TexFolder}/{kind}_Normal.png";
            File.WriteAllBytes(aPath, a.EncodeToPNG());
            File.WriteAllBytes(nPath, n.EncodeToPNG());
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(n);
            AssetDatabase.ImportAsset(aPath);
            AssetDatabase.ImportAsset(nPath);

            if (AssetImporter.GetAtPath(aPath) is TextureImporter ai)
            {
                ai.sRGBTexture = true;
                ai.wrapMode = TextureWrapMode.Repeat;
                ai.mipmapEnabled = true;
                ai.anisoLevel = 4;
                ai.SaveAndReimport();
            }
            if (AssetImporter.GetAtPath(nPath) is TextureImporter ni)
            {
                ni.textureType = TextureImporterType.NormalMap;
                ni.wrapMode = TextureWrapMode.Repeat;
                ni.anisoLevel = 4;
                ni.SaveAndReimport();
            }
            return (AssetDatabase.LoadAssetAtPath<Texture2D>(aPath), AssetDatabase.LoadAssetAtPath<Texture2D>(nPath));
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
