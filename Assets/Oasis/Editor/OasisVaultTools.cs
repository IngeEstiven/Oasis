using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Oasis.EditorTools
{
    /// <summary>Menú 9 (bóveda de cofres) y atajos de prueba de las categorías.</summary>
    public static class OasisVaultTools
    {
        [MenuItem("Oasis/9. Crear bóveda de cofres donde miras en la vista Scene", priority = 45)]
        public static void CreateVault()
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv == null || sv.camera == null)
            {
                EditorUtility.DisplayDialog("Oasis", "Abre la vista Scene y mira al suelo donde quieres la bóveda.", "Ok");
                return;
            }
            Physics.SyncTransforms();
            var cam = sv.camera;
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 pos = sv.pivot;
            if (Physics.Raycast(ray, out var hit, 2000f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
            Vector3 toCam = cam.transform.position - pos;
            toCam.y = 0f;
            var rot = toCam.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCam) : Quaternion.identity;

            var existing = Object.FindAnyObjectByType<ChestVault>();
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
                Undo.RecordObject(go.transform, "Mover bóveda");
            }
            else
            {
                go = new GameObject("BovedaDeCofres");
                go.AddComponent<ChestVault>();
                Undo.RegisterCreatedObjectUndo(go, "Crear bóveda de cofres");
            }
            go.transform.SetPositionAndRotation(pos, rot);
            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
            Debug.Log($"<b>[Oasis]</b> Bóveda de cofres en {pos}. Los 4 cofres se colocan en fila (mira los recuadros de colores). " +
                      "Gírala con la herramienta de rotación si hace falta: los cofres miran hacia la flecha azul (Z).", go);
        }

        [MenuItem("Oasis/5b. Golem un poco más fácil (dificultad normal)", priority = 41)]
        public static void EasierBoss()
        {
            var boss = Object.FindAnyObjectByType<GuardianBoss>();
            if (boss == null) { EditorUtility.DisplayDialog("Oasis", "No hay golem en la escena.", "Ok"); return; }
            Undo.RecordObject(boss, "Golem más fácil");
            boss.maxHealth = 800f;            // antes 1000
            boss.shieldDamageMultiplier = 0.5f; // con escudo recibe la mitad (antes 30%)
            boss.walkSpeed = 3.1f;
            boss.phase3SpeedMultiplier = 1.35f;
            boss.slamDamage = 24f; boss.slamWindup = 1.2f; boss.slamCooldown = 3.2f;
            boss.ringSpeed = 10f; boss.ringDamage = 14f;
            boss.throwDamage = 17f; boss.throwWindup = 1.0f; boss.throwCooldown = 5.5f;
            boss.leapDamage = 28f; boss.leapCooldown = 11f;
            boss.spikeDamage = 17f; boss.spikeCooldown = 10f;
            boss.rainCount = 12; boss.rainDamage = 14f; boss.rainCooldown = 20f;
            boss.phase2Brutos = 2; boss.phase3Brutos = 2; boss.phase3Honderos = 1; boss.summonCooldown = 28f;
            EditorUtility.SetDirty(boss);
            EditorSceneManager.MarkSceneDirty(boss.gameObject.scene);
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("<b>[Oasis]</b> Golem ajustado: 800 de vida, golpes ~20% más suaves, avisos más largos y menos esbirros.", boss);
        }

        [MenuItem("Oasis/Debug: +200 monedas (en Play)", priority = 70)]
        public static void DebugCoins()
        {
            if (!Check()) return;
            var inv = Object.FindAnyObjectByType<PlayerInventory>();
            if (inv != null) inv.AddCoins(200);
        }

        [MenuItem("Oasis/Debug: completar la categoría actual (en Play)", priority = 71)]
        public static void DebugCompleteTier()
        {
            if (!Check()) return;
            var lc = Object.FindAnyObjectByType<LibraryChallenge>();
            if (lc != null) lc.DebugCompleteTier();
        }

        [MenuItem("Oasis/Debug: llevarme a la bóveda (en Play)", priority = 72)]
        public static void DebugGoToVault()
        {
            if (!Check()) return;
            var vault = Object.FindAnyObjectByType<ChestVault>();
            var player = Object.FindAnyObjectByType<OasisPlayerController>();
            if (vault == null || player == null) { Debug.Log("[Oasis] No hay bóveda en la escena (menú 9)."); return; }
            Vector3 pos = vault.transform.position + vault.transform.forward * 7f;
            if (Physics.Raycast(pos + Vector3.up * 2f, Vector3.down, out var g, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) pos = g.point + Vector3.up * 0.1f;
            player.Teleport(pos, Quaternion.LookRotation(-vault.transform.forward));
        }

        [MenuItem("Oasis/Debug: darme la Espada del Razonamiento (en Play)", priority = 73)]
        public static void DebugGiveSword()
        {
            if (!Check()) return;
            var pc = Object.FindAnyObjectByType<PlayerCombat>();
            if (pc != null) pc.GrantSword();
        }

        [MenuItem("Oasis/Debug: ponerme frente al bibliotecario (en Play)", priority = 74)]
        public static void DebugGoToLibrarian()
        {
            if (!Check()) return;
            var lib = Object.FindAnyObjectByType<Librarian>();
            var player = Object.FindAnyObjectByType<OasisPlayerController>();
            if (lib == null || player == null) { Debug.Log("[Oasis] No hay bibliotecario (¿abriste la biblioteca?)"); return; }
            Vector3 dir = lib.transform.forward;
            dir.y = 0f;
            Vector3 pos = lib.transform.position + dir.normalized * 3f + Vector3.up * 0.1f;
            player.Teleport(pos, Quaternion.LookRotation(-dir));
        }

        static bool Check()
        {
            if (Application.isPlaying) return true;
            EditorUtility.DisplayDialog("Oasis", "Esto solo funciona con el juego en Play.", "Ok");
            return false;
        }
    }
}
