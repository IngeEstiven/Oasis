using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Oasis.EditorTools
{
    /// <summary>
    /// Menú "Oasis" en la barra de Unity:
    ///  1. Configurar jugador: cambia el FpsController de Sun Temple al nuevo Input System (mando PS5).
    ///  2. Crear jefe: coloca el golem frente a lo que estés mirando en la vista Scene (apunta a la puerta).
    /// </summary>
    public static class OasisSetupTool
    {
        const string MaterialsFolder = "Assets/Oasis/Materials";

        [MenuItem("Oasis/1. Configurar jugador (mando DualSense)", priority = 1)]
        public static void SetupPlayer()
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                EditorUtility.DisplayDialog("Oasis", "No encontré ningún objeto con la etiqueta 'Player' en la escena abierta.", "Ok");
                return;
            }

            Undo.RegisterFullObjectHierarchyUndo(player, "Configurar jugador Oasis");

            float speed = 7f;
            Transform cam = null;
            var motor = player.GetComponent<SunTemple.CharController_Motor>();
            if (motor != null)
            {
                speed = motor.speed;
                if (motor.cam != null) cam = motor.cam.transform;
                motor.enabled = false;
            }
            var cursorLock = player.GetComponent<Sun_Temple.CursorLock>();
            if (cursorLock != null) cursorLock.enabled = false;

            if (cam == null)
            {
                var c = player.GetComponentInChildren<Camera>(true);
                if (c != null) cam = c.transform;
            }

            GetOrAdd<OasisInput>(player);
            var ctrl = GetOrAdd<OasisPlayerController>(player);
            ctrl.moveSpeed = speed;
            ctrl.cameraPivot = cam;
            GetOrAdd<PlayerHealth>(player);
            GetOrAdd<PlayerCombat>(player);
            GetOrAdd<PlayerInteractor>(player);
            GetOrAdd<PlayerInventory>(player);
            if (cam != null) GetOrAdd<CameraShake>(cam.gameObject);

            EditorSceneManager.MarkSceneDirty(player.scene);
            Selection.activeGameObject = player;
            Debug.Log("<b>[Oasis]</b> Jugador configurado: mando DualSense + teclado/ratón, vida, ataque y puertas. " +
                      "El CharController_Motor viejo quedó desactivado (no borrado).", player);
        }

        [MenuItem("Oasis/2. Crear jefe frente a lo que miras en la vista Scene", priority = 2)]
        public static void CreateBoss()
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv == null || sv.camera == null)
            {
                EditorUtility.DisplayDialog("Oasis", "Abre la vista Scene y mira hacia la puerta que quieres proteger.", "Ok");
                return;
            }

            Physics.SyncTransforms();
            Camera svCam = sv.camera;
            Ray ray = svCam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 pos = sv.pivot;

            if (Physics.Raycast(ray, out var hit, 2000f, ~0, QueryTriggerInteraction.Ignore))
            {
                pos = hit.point;
                // Si le diste a una pared/puerta, retrocede hacia la cámara y busca el suelo.
                if (Vector3.Dot(hit.normal, Vector3.up) < 0.6f)
                {
                    Vector3 back = -new Vector3(ray.direction.x, 0f, ray.direction.z).normalized;
                    Vector3 probe = hit.point + back * 5f + Vector3.up * 10f;
                    if (Physics.Raycast(probe, Vector3.down, out var ground, 40f, ~0, QueryTriggerInteraction.Ignore))
                        pos = ground.point;
                    else
                        pos = hit.point + back * 5f;
                }
            }

            Vector3 toCam = svCam.transform.position - pos;
            toCam.y = 0f;
            Quaternion rot = toCam.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCam) : Quaternion.identity;

            var stone = GetOrCreateMaterial("Golem_Piedra", new Color(0.43f, 0.41f, 0.38f), false, 1f);
            var moss = GetOrCreateMaterial("Golem_Musgo", new Color(0.26f, 0.36f, 0.17f), false, 1f);
            var glow = GetOrCreateMaterial("Golem_Brillo", new Color(0.25f, 0.8f, 1f), true, 3f);
            var danger = GetOrCreateMaterial("FX_Peligro", new Color(1f, 0.12f, 0.05f), true, 1.5f);

            var root = new GameObject("GolemGuardian");
            root.transform.SetPositionAndRotation(pos + Vector3.up * 0.05f, rot);

            var cc = root.AddComponent<CharacterController>();
            cc.height = 6.2f;
            cc.radius = 1.6f;
            cc.center = new Vector3(0f, 3.1f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.9f;
            cc.skinWidth = 0.1f;

            GolemBuilder.Build(root.transform, stone, moss, glow);

            var boss = root.AddComponent<GuardianBoss>();
            boss.stoneMaterial = stone;
            boss.dangerMaterial = danger;

            // Puertas de Sun Temple cercanas: se bloquean hasta derrotar al jefe.
            var doors = Resources.FindObjectsOfTypeAll<SunTemple.Door>()
                .Where(d => d.gameObject.scene.IsValid() && d.gameObject.scene == root.scene)
                .Where(d => Vector3.Distance(d.transform.position, pos) < 25f)
                .ToArray();
            boss.doorsToUnlock = doors;

            Undo.RegisterCreatedObjectUndo(root, "Crear jefe Oasis");
            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            sv.Frame(new Bounds(pos + Vector3.up * 3f, Vector3.one * 14f), false);

            Debug.Log($"<b>[Oasis]</b> Golem creado en {pos}. Puertas bloqueadas hasta vencerlo: {doors.Length}. " +
                      "Puedes moverlo/rotarlo: su sitio de guardia es donde lo dejes.", root);
        }

        [MenuItem("Oasis/3. Hacer las dos cosas", priority = 20)]
        public static void SetupAll()
        {
            SetupPlayer();
            CreateBoss();
        }

        [MenuItem("Oasis/4. Reparar materiales del golem", priority = 40)]
        public static void RepairMaterials()
        {
            GetOrCreateMaterial("Golem_Piedra", new Color(0.43f, 0.41f, 0.38f), false, 1f);
            GetOrCreateMaterial("Golem_Musgo", new Color(0.26f, 0.36f, 0.17f), false, 1f);
            GetOrCreateMaterial("Golem_Brillo", new Color(0.25f, 0.8f, 1f), true, 3f);
            GetOrCreateMaterial("FX_Peligro", new Color(1f, 0.12f, 0.05f), true, 1.5f);
            AssetDatabase.SaveAssets();
            Debug.Log($"<b>[Oasis]</b> Materiales actualizados para el pipeline {(OasisMaterials.UsingURP ? "URP" : "Built-in")}.");
        }

        [MenuItem("Oasis/5. Actualizar jefe a la versión difícil", priority = 41)]
        public static void UpgradeBoss()
        {
            var boss = Object.FindAnyObjectByType<GuardianBoss>();
            if (boss == null)
            {
                EditorUtility.DisplayDialog("Oasis", "No hay ningún GuardianBoss en la escena. Usa primero 'Crear jefe'.", "Ok");
                return;
            }
            Undo.RecordObject(boss, "Actualizar jefe Oasis");
            boss.maxHealth = 1000f;
            boss.leashRadius = 45f;
            boss.walkSpeed = 3.4f;
            boss.slamWindup = 1.0f;
            boss.slamRecovery = 1.1f;
            boss.throwMaxRange = 34f;
            boss.throwWindup = 0.85f;
            boss.throwCooldown = 4.5f;
            boss.rockFlightTime = 1.1f;
            if (boss.dangerMaterial == null)
                boss.dangerMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/FX_Peligro.mat");
            EditorUtility.SetDirty(boss);
            EditorSceneManager.MarkSceneDirty(boss.gameObject.scene);
            Selection.activeGameObject = boss.gameObject;
            Debug.Log("<b>[Oasis]</b> Jefe actualizado: 1000 de vida, 3 fases, esbirros y habilidades nuevas.", boss);
        }

        [MenuItem("Oasis/Debug: quitar 35% de vida al jefe (en Play)", priority = 61)]
        public static void DebugDamageBoss()
        {
            if (!Application.isPlaying) { EditorUtility.DisplayDialog("Oasis", "Esto solo funciona con el juego en Play.", "Ok"); return; }
            var boss = Object.FindAnyObjectByType<GuardianBoss>();
            if (boss != null) boss.DebugDamagePercent(0.35f);
        }

        [MenuItem("Oasis/Debug: llevar al jugador frente al jefe (en Play)", priority = 60)]
        public static void DebugTeleport()
        {
            if (!Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Oasis", "Esto solo funciona con el juego en Play.", "Ok");
                return;
            }
            var boss = Object.FindAnyObjectByType<GuardianBoss>();
            if (boss != null) boss.DebugTeleportPlayer();
        }

        // ------------------------------------------------------------------
        // Biblioteca

        [MenuItem("Oasis/6. Montar reto de la biblioteca (detrás de la puerta del jefe)", priority = 42)]
        public static void SetupLibrary()
        {
            Physics.SyncTransforms();
            var boss = Object.FindAnyObjectByType<GuardianBoss>();
            SunTemple.Door door = null;
            if (boss != null && boss.doorsToUnlock != null && boss.doorsToUnlock.Length > 0) door = boss.doorsToUnlock[0];

            Vector3 center;
            float radius = 10f;
            if (door != null && boss != null)
            {
                // Centro de la sala: entramos por la puerta y medimos hasta la pared del fondo
                Vector3 doorCenter = BoundsOf(door.gameObject).center;
                Vector3 inward = doorCenter - boss.transform.position;
                inward.y = 0f;
                inward.Normalize();
                Vector3 start = new Vector3(doorCenter.x, door.transform.position.y + 1.3f, doorCenter.z) + inward * 1.2f;
                float depth = 20f;
                if (Physics.Raycast(start, inward, out var wall, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    depth = wall.distance;
                float into = Mathf.Clamp(depth * 0.5f, 3f, 14f);
                center = start + inward * into;
                if (Physics.Raycast(center + Vector3.up, Vector3.down, out var floor, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    center = floor.point;
                radius = Mathf.Clamp(depth * 0.55f, 6f, 15f);
            }
            else
            {
                var sv = SceneView.lastActiveSceneView;
                if (sv == null || sv.camera == null ||
                    !Physics.Raycast(sv.camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)), out var hit, 500f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                {
                    EditorUtility.DisplayDialog("Oasis", "No encontré la puerta del jefe. Mira el interior de la biblioteca en la vista Scene y vuelve a intentarlo.", "Ok");
                    return;
                }
                center = hit.point;
            }

            var existing = Object.FindAnyObjectByType<LibraryChallenge>();
            if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

            var go = new GameObject("RetoBiblioteca");
            go.transform.position = center;
            var challenge = go.AddComponent<LibraryChallenge>();
            challenge.autoRadius = radius;

            var spots = LibraryChallenge.FindSpots(center, radius, 8);
            var points = new List<Transform>();
            for (int i = 0; i < spots.Count; i++)
            {
                var p = new GameObject($"PuntoLibro_{i + 1}").transform;
                p.SetParent(go.transform, true);
                p.position = spots[i];
                points.Add(p);
            }
            challenge.spawnPoints = points.ToArray();

            if (door == null)
            {
                float best = float.MaxValue;
                foreach (var d in Resources.FindObjectsOfTypeAll<SunTemple.Door>())
                {
                    if (!d.gameObject.scene.IsValid()) continue;
                    float dist = Vector3.Distance(d.transform.position, center);
                    if (dist < best) { best = dist; door = d; }
                }
            }
            if (door != null)
            {
                var locked = door.GetComponent<KeyLockedDoor>();
                if (locked == null) locked = Undo.AddComponent<KeyLockedDoor>(door.gameObject);
                locked.challenge = challenge;
                challenge.entrance = door.transform;
                EditorUtility.SetDirty(locked);
            }

            Undo.RegisterCreatedObjectUndo(go, "Montar reto biblioteca");
            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
            var view = SceneView.lastActiveSceneView;
            if (view != null) view.Frame(new Bounds(center + Vector3.up * 2f, Vector3.one * radius * 1.6f), false);
            Debug.Log($"<b>[Oasis]</b> Reto de la biblioteca creado en {center} (radio {radius:0.0}) con {points.Count} sitios para libros. " +
                      $"Puerta con llave: {(door != null ? door.name : "NINGUNA")}. Puedes mover los PuntoLibro a tu gusto.", go);
        }

        static Bounds BoundsOf(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.one);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        [MenuItem("Oasis/Debug: darme la llave (en Play)", priority = 62)]
        public static void DebugGiveKey()
        {
            if (!PlayModeCheck()) return;
            var inv = Object.FindAnyObjectByType<PlayerInventory>();
            if (inv != null) inv.AddKey(PlayerInventory.LibraryKey);
            OasisHUD.Notify("Llave del Archivo", "(debug)", NotifyKind.Item);
        }

        [MenuItem("Oasis/Debug: matar al jefe (en Play)", priority = 63)]
        public static void DebugKillBoss()
        {
            if (!PlayModeCheck()) return;
            var boss = Object.FindAnyObjectByType<GuardianBoss>();
            if (boss != null) for (int i = 0; i < 5 && !boss.IsDead; i++) boss.DebugDamagePercent(0.34f);
        }

        [MenuItem("Oasis/Debug: llevarme a la biblioteca (en Play)", priority = 64)]
        public static void DebugGoToLibrary()
        {
            if (!PlayModeCheck()) return;
            var lockedDoor = Object.FindAnyObjectByType<KeyLockedDoor>();
            var challenge = Object.FindAnyObjectByType<LibraryChallenge>();
            var player = Object.FindAnyObjectByType<OasisPlayerController>();
            if (player == null || challenge == null) return;
            if (lockedDoor != null && !lockedDoor.Unlocked) lockedDoor.Unlock();
            Vector3 target = challenge.transform.position + Vector3.up * 0.3f;
            Vector3 look = challenge.transform.position - (lockedDoor != null ? lockedDoor.transform.position : target - Vector3.forward);
            look.y = 0f;
            player.Teleport(target - look.normalized * 3f, Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward));
        }

        [MenuItem("Oasis/Debug: borrar monedas y libros guardados", priority = 65)]
        public static void DebugResetSave()
        {
            PlayerPrefs.DeleteKey("oasis_monedas");
            PlayerPrefs.DeleteKey("oasis_libros");
            PlayerPrefs.Save();
            Debug.Log("<b>[Oasis]</b> Monedas y libros publicados reiniciados.");
        }

        [MenuItem("Oasis/Debug: ponerme frente al libro correcto (en Play)", priority = 66)]
        public static void DebugFaceCorrectBook() => FaceBook(true);

        [MenuItem("Oasis/Debug: ponerme frente a un libro equivocado (en Play)", priority = 67)]
        public static void DebugFaceWrongBook() => FaceBook(false);

        static void FaceBook(bool correct)
        {
            if (!PlayModeCheck()) return;
            var challenge = Object.FindAnyObjectByType<LibraryChallenge>();
            var player = Object.FindAnyObjectByType<OasisPlayerController>();
            if (challenge == null || player == null) return;
            var book = correct ? challenge.DebugCorrectBook : challenge.DebugWrongBook;
            if (book == null) { Debug.Log("[Oasis] No hay libro (¿empezaste el reto?)"); return; }
            Vector3 front = book.transform.forward;
            front.y = 0f;
            Vector3 pos = book.transform.position + front.normalized * 2.4f;
            if (Physics.Raycast(pos + Vector3.up, Vector3.down, out var g, 5f, ~(1 << 2), QueryTriggerInteraction.Ignore)) pos = g.point + Vector3.up * 0.1f;
            player.Teleport(pos, Quaternion.LookRotation(-front));
        }

        static bool PlayModeCheck()
        {
            if (Application.isPlaying) return true;
            EditorUtility.DisplayDialog("Oasis", "Esto solo funciona con el juego en Play.", "Ok");
            return false;
        }

        static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            if (c == null) c = Undo.AddComponent<T>(go);
            return c;
        }

        static Material GetOrCreateMaterial(string name, Color color, bool glow, float intensity)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var fresh = glow ? OasisMaterials.CreateGlow(color, intensity) : OasisMaterials.CreateLit(color);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null)
            {
                // Ya existe: lo actualizamos al shader del pipeline activo (Built-in o URP).
                mat.shader = fresh.shader;
                mat.CopyPropertiesFromMaterial(fresh);
                mat.shaderKeywords = fresh.shaderKeywords;
                mat.globalIlluminationFlags = fresh.globalIlluminationFlags;
                Object.DestroyImmediate(fresh);
                EditorUtility.SetDirty(mat);
                return mat;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Oasis")) AssetDatabase.CreateFolder("Assets", "Oasis");
            if (!AssetDatabase.IsValidFolder(MaterialsFolder)) AssetDatabase.CreateFolder("Assets/Oasis", "Materials");

            AssetDatabase.CreateAsset(fresh, path);
            AssetDatabase.SaveAssets();
            return fresh;
        }
    }
}
