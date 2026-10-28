using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Oasis.EditorTools
{
    /// <summary>
    /// Conecta los paquetes del Asset Store que importaste con el juego:
    ///  1) Pasa los materiales URP (salen rosas) a Standard.
    ///  2) Crea los Animator de los esbirros y de tu personaje con las animaciones de los paquetes.
    ///  3) Rellena OasisAssetLibrary (armas, esbirros, personaje, efectos, música, dados).
    /// Se puede ejecutar varias veces sin problema.
    /// </summary>
    public static class OasisAssetTools
    {
        const string GenFolder = "Assets/Oasis/Generated/Animators";

        static readonly string[] PackageRoots =
        {
            "Assets/Toon_RTS", "Assets/FreeTestCharacterAsuna", "Assets/Mini Legion Lich PBR HP Polyart",
            "Assets/Blink", "Assets/Spells_VFX", "Assets/Collection Dice set for role-playing games",
            "Assets/Hovl Studio",
        };

        [MenuItem("Oasis/12. Conectar assets importados (esbirros, VFX, música, dados)", priority = 46)]
        public static void ConnectImported()
        {
            var log = new List<string>();
            int converted = ConvertUrpMaterials(log);
            log.Insert(0, $"Materiales URP convertidos a Standard: {converted}");

            var lib = Object.FindAnyObjectByType<OasisAssetLibrary>();
            if (lib == null)
            {
                lib = new GameObject("OasisAssetLibrary").AddComponent<OasisAssetLibrary>();
                Undo.RegisterCreatedObjectUndo(lib.gameObject, "Biblioteca de assets");
                log.Add("Creada la biblioteca de assets en la escena.");
            }
            Undo.RecordObject(lib, "Conectar assets");

            // ---------- Armas ----------
            // Las armas se quedan con los modelos hechos por código (los del pack no encajaban con el estilo)
            lib.staffModel = null;
            lib.bowModel = null;
            lib.swordModel = null;
            lib.weaponModelOffset = Vector3.zero;
            lib.weaponModelEuler = Vector3.zero;
            lib.weaponModelScale = 1f;

            // ---------- Animaciones ----------
            string toon = "Assets/Toon_RTS", lich = "Assets/Mini Legion Lich PBR HP Polyart", asuna = "Assets/FreeTestCharacterAsuna";
            var lichIdle = Clip(lich, "Idle"); var lichWalk = Clip(lich, "Walk"); var lichRun = Clip(lich, "Run");
            var lichAtk = Clip(lich, "Attack01"); var lichAtk2 = Clip(lich, "Attack02");
            var lichHit = Clip(lich, "GetHit"); var lichDie = Clip(lich, "Die");
            var udIdle = Clip(toon, "combat_idle") ?? Clip(toon, "idle");
            var udWalk = Clip(toon, "combat_walk") ?? Clip(toon, "walk");
            var udAtk = Clip(toon, "attack");
            var aIdle = Clip(asuna, "001Idle"); var aWalk = Clip(asuna, "002Walk");
            var aRun = Clip(asuna, "003Run"); var aJump = Clip(asuna, "004Jump");
            var aHit = Clip(asuna, "008Damage"); var aDie = Clip(asuna, "006Death");

            // Todos son Humanoid, así que las animaciones se pueden compartir entre personajes
            SetLoop(true, lichIdle, lichWalk, lichRun, udIdle, udWalk, aIdle, aWalk, aRun);
            SetLoop(false, lichAtk, lichAtk2, lichHit, lichDie, udAtk, aJump, aHit, aDie);
            // Volvemos a cargarlos (al reimportar cambian las referencias)
            lichIdle = Clip(lich, "Idle"); lichWalk = Clip(lich, "Walk"); lichRun = Clip(lich, "Run");
            lichAtk = Clip(lich, "Attack01"); lichHit = Clip(lich, "GetHit"); lichDie = Clip(lich, "Die");
            udIdle = Clip(toon, "combat_idle") ?? Clip(toon, "idle"); udWalk = Clip(toon, "combat_walk") ?? Clip(toon, "walk");
            udAtk = Clip(toon, "attack");
            aIdle = Clip(asuna, "001Idle"); aWalk = Clip(asuna, "002Walk"); aRun = Clip(asuna, "003Run");
            aJump = Clip(asuna, "004Jump"); aHit = Clip(asuna, "008Damage"); aDie = Clip(asuna, "006Death");

            // ---------- Esbirros ----------
            lib.brutoModel = Prefab("UD_demo_character", "Toon_RTS");
            lib.brutoAnimator = BuildController("Oasis_Bruto", udIdle, udWalk, null, udAtk, lichHit ?? aHit, lichDie ?? aDie, null, 1.3f);
            lib.honderoModel = Prefab("FreeLichPBR", "Mini Legion Lich") ?? Prefab("FreeLichPolyart", "Mini Legion Lich");
            lib.honderoAnimator = BuildController("Oasis_Hondero", lichIdle, lichWalk, lichRun, lichAtk, lichHit, lichDie, null, 1.4f);
            lib.minionModelScale = 1f;
            Report(log, "Esbirro Bruto (esqueleto)", lib.brutoModel);
            Report(log, "Esbirro Hondero (Lich)", lib.honderoModel);

            // ---------- Tu personaje ----------
            // Sin personaje visible: el juego sigue en primera persona como antes
            lib.playerModel = null;
            lib.playerAnimator = null;

            // ---------- Pociones ----------
            // El paquete Spells_VFX trae efectos de pociones (no botellas): se usan al beber
            lib.potionVfx = new[]
            {
                Prefab("Spell_Red_VFX", "Spells_VFX"),       // Vida
                Prefab("Spell_Orange_VFX", "Spells_VFX"),    // Fuerza
                Prefab("Spell_Green_VFX", "Spells_VFX"),     // Velocidad
                Prefab("Spell_lightBlue_VFX", "Spells_VFX"), // Escudo
                Prefab("Spell_DarkPink_VFX", "Spells_VFX"),  // Enfoque
            };
            log.Add($"Efectos de pociones: {lib.potionVfx.Count(p => p != null)}/5");

            // ---------- Efectos (Hovl Studio) ----------
            const string H = "Hovl Studio";
            lib.hitVfx = Prefab("Star hit", H);
            lib.explosionVfx = Prefab("Explosion", H);
            lib.slashVfx = Prefab("Charge slash red", H);
            lib.lightningVfx = Prefab("Electro hit", H);
            lib.frostVfx = Prefab("Snow AOE", H);
            lib.healVfx = Prefab("Healing", H);
            lib.buffVfx = Prefab("Buff", H);
            lib.meteorVfx = Prefab("Ground AOE explosion", H);
            lib.bossSlamVfx = Prefab("Smoke AOE explosion", H);
            lib.summonVfx = Prefab("Portal red", H);
            lib.muzzleVfx = null; // el destello del bastón queda mejor con el de código (no tapa la vista)
            lib.teleportVfx = Prefab("Teleport", H);
            var vfx = new[] { lib.hitVfx, lib.explosionVfx, lib.slashVfx, lib.lightningVfx, lib.frostVfx, lib.healVfx, lib.buffVfx, lib.meteorVfx, lib.bossSlamVfx, lib.summonVfx, lib.muzzleVfx, lib.teleportVfx };
            log.Add($"Efectos visuales: {vfx.Count(v => v != null)}/{vfx.Length}");

            // ---------- Música ----------
            lib.bossMusic = Music("Battle Theme 1_demo");
            lib.archivistMusic = Music("Battle Theme 3_demo");
            lib.musicVolume = 0.4f;
            log.Add($"Música: golem = {(lib.bossMusic ? lib.bossMusic.name : "—")}, Archivista = {(lib.archivistMusic ? lib.archivistMusic.name : "—")}");

            // ---------- Dados para la biblioteca ----------
            var dice = new List<GameObject>();
            foreach (var d in new[] { "Dice_d4", "Dice_d6", "Dice_d8", "Dice_d10", "Dice_d12", "Dice_d20" })
            {
                var p = Prefab(d, "Collection Dice");
                if (p != null) dice.Add(p);
            }
            lib.decorProps = dice.ToArray();
            log.Add($"Dados de decoración: {dice.Count}");

            EditorUtility.SetDirty(lib);
            EditorSceneManager.MarkSceneDirty(lib.gameObject.scene);
            AssetDatabase.SaveAssets();
            Selection.activeObject = lib;
            Debug.Log("[Oasis] Assets conectados:\n - " + string.Join("\n - ", log), lib);
            EditorUtility.DisplayDialog("Oasis", "Assets conectados:\n\n• " + string.Join("\n• ", log) +
                "\n\nGuarda la escena (Ctrl+S) y dale a Play.", "OK");
        }

        // ------------------------------------------------------------------
        // Búsqueda

        static void Report(List<string> log, string what, Object o) => log.Add($"{what}: {(o != null ? o.name : "NO ENCONTRADO")}");

        static GameObject Prefab(string exactName, string pathHint)
        {
            foreach (var guid in AssetDatabase.FindAssets($"\"{exactName}\" t:Prefab"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.Contains(pathHint)) continue;
                if (Path.GetFileNameWithoutExtension(path) != exactName) continue;
                return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            return null;
        }

        static AudioClip Music(string exactName)
        {
            foreach (var guid in AssetDatabase.FindAssets($"\"{exactName}\" t:AudioClip"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) != exactName) continue;
                // Música larga: en streaming y comprimida (ocupa mucho menos en el .exe)
                var imp = AssetImporter.GetAtPath(path) as AudioImporter;
                if (imp != null)
                {
                    var s = imp.defaultSampleSettings;
                    if (s.loadType != AudioClipLoadType.Streaming || s.compressionFormat != AudioCompressionFormat.Vorbis)
                    {
                        s.loadType = AudioClipLoadType.Streaming;
                        s.compressionFormat = AudioCompressionFormat.Vorbis;
                        s.quality = 0.6f;
                        imp.defaultSampleSettings = s;
                        imp.forceToMono = false;
                        imp.SaveAndReimport();
                    }
                }
                return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            return null;
        }

        /// <summary>Primera animación de un FBX del paquete cuyo nombre de archivo (o de clip) contiene la palabra.</summary>
        static AnimationClip Clip(string root, string keyword)
        {
            if (!AssetDatabase.IsValidFolder(root)) return null;
            string kw = keyword.ToLowerInvariant();
            AnimationClip byClipName = null;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                bool fileMatch = Path.GetFileNameWithoutExtension(path).ToLowerInvariant().Contains(kw);
                foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (!(a is AnimationClip c) || c.name.StartsWith("__preview__")) continue;
                    if (fileMatch) return c;
                    if (byClipName == null && c.name.ToLowerInvariant().Contains(kw)) byClipName = c;
                }
            }
            return byClipName;
        }

        static void SetLoop(bool loop, params AnimationClip[] clips)
        {
            var done = new HashSet<string>();
            foreach (var c in clips)
            {
                if (c == null) continue;
                var path = AssetDatabase.GetAssetPath(c);
                if (!done.Add(path)) continue;
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;
                var anims = imp.clipAnimations;
                if (anims == null || anims.Length == 0) anims = imp.defaultClipAnimations;
                bool changed = false;
                foreach (var a in anims)
                {
                    if (a.loopTime == loop) continue;
                    a.loopTime = loop;
                    if (loop) { a.loopPose = true; a.lockRootPositionXZ = true; a.keepOriginalPositionY = true; a.lockRootRotation = true; a.keepOriginalOrientation = true; }
                    changed = true;
                }
                if (!changed) continue;
                imp.clipAnimations = anims;
                imp.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------------
        // Animator: Idle / Walk / Run por "Speed" (0..1), y disparadores Attack, Hit, Die; Jump con "Grounded"

        static AnimatorController BuildController(string name, AnimationClip idle, AnimationClip walk, AnimationClip run,
            AnimationClip attack, AnimationClip hit, AnimationClip die, AnimationClip jump, float attackSpeed)
        {
            if (idle == null && walk == null) return null;
            if (!AssetDatabase.IsValidFolder("Assets/Oasis/Generated")) AssetDatabase.CreateFolder("Assets/Oasis", "Generated");
            if (!AssetDatabase.IsValidFolder(GenFolder)) AssetDatabase.CreateFolder("Assets/Oasis/Generated", "Animators");
            string path = $"{GenFolder}/{name}.controller";
            AssetDatabase.DeleteAsset(path);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            var gp = new AnimatorControllerParameter { name = "Grounded", type = AnimatorControllerParameterType.Bool, defaultBool = true };
            ac.AddParameter(gp);

            var sm = ac.layers[0].stateMachine;
            AnimatorState S(string n, AnimationClip c, Vector3 pos)
            {
                if (c == null) return null;
                var s = sm.AddState(n, pos);
                s.motion = c;
                return s;
            }
            var sIdle = S("Idle", idle ?? walk, new Vector3(300, 0));
            var sWalk = S("Walk", walk, new Vector3(300, 100));
            var sRun = S("Run", run, new Vector3(300, 200));
            var sAtk = S("Attack", attack, new Vector3(600, 0));
            var sHit = S("Hit", hit, new Vector3(600, 100));
            var sDie = S("Die", die, new Vector3(600, 200));
            var sJump = S("Jump", jump, new Vector3(0, 200));
            sm.defaultState = sIdle;
            if (sAtk != null) sAtk.speed = attackSpeed;

            AnimatorStateTransition T(AnimatorState from, AnimatorState to, float dur = 0.15f)
            {
                var t = from.AddTransition(to);
                t.hasExitTime = false;
                t.duration = dur;
                return t;
            }
            if (sWalk != null)
            {
                T(sIdle, sWalk).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
                T(sWalk, sIdle).AddCondition(AnimatorConditionMode.Less, 0.07f, "Speed");
                if (sRun != null)
                {
                    T(sWalk, sRun).AddCondition(AnimatorConditionMode.Greater, 0.72f, "Speed");
                    T(sRun, sWalk).AddCondition(AnimatorConditionMode.Less, 0.66f, "Speed");
                    T(sRun, sIdle).AddCondition(AnimatorConditionMode.Less, 0.07f, "Speed");
                }
            }

            void OneShot(AnimatorState s, string trigger)
            {
                if (s == null) return;
                var a = sm.AddAnyStateTransition(s);
                a.hasExitTime = false;
                a.duration = 0.1f;
                a.canTransitionToSelf = false;
                a.AddCondition(AnimatorConditionMode.If, 0f, trigger);
                if (s == sDie) return; // muerto se queda
                var back = s.AddTransition(sIdle);
                back.hasExitTime = true;
                back.exitTime = 0.85f;
                back.duration = 0.15f;
            }
            OneShot(sAtk, "Attack");
            OneShot(sHit, "Hit");
            OneShot(sDie, "Die");

            if (sJump != null)
            {
                var j = sm.AddAnyStateTransition(sJump);
                j.hasExitTime = false;
                j.duration = 0.1f;
                j.canTransitionToSelf = false;
                j.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
                T(sJump, sIdle, 0.12f).AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
            }
            EditorUtility.SetDirty(ac);
            return ac;
        }

        // ------------------------------------------------------------------
        // Materiales URP → Standard (el proyecto usa el pipeline integrado)

        static int ConvertUrpMaterials(List<string> log)
        {
            var standard = Shader.Find("Standard");
            int n = 0;
            var roots = PackageRoots.Where(AssetDatabase.IsValidFolder).ToArray();
            if (roots.Length == 0) return 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", roots))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == null) continue;
                string sh = m.shader.name;
                bool urp = sh.StartsWith("Universal Render Pipeline") || sh.StartsWith("Shader Graphs") || sh.Contains("URP") ||
                           sh == "Hidden/InternalErrorShader" || !m.shader.isSupported;
                if (!urp) continue;

                var so = new SerializedObject(m);
                var tex = ReadTex(so); var col = ReadColors(so); var fl = ReadFloats(so);
                Texture T(params string[] keys) { foreach (var k in keys) if (tex.TryGetValue(k, out var t) && t.tex != null) return t.tex; return null; }
                Vector2 TS(params string[] keys) { foreach (var k in keys) if (tex.TryGetValue(k, out var t) && t.tex != null) return t.scale; return Vector2.one; }
                Color C(Color def, params string[] keys) { foreach (var k in keys) if (col.TryGetValue(k, out var c)) return c; return def; }
                float F(float def, params string[] keys) { foreach (var k in keys) if (fl.TryGetValue(k, out var f)) return f; return def; }

                bool particle = sh.Contains("Particle");
                var mainTex = T("_BaseMap", "_MainTex", "_BaseColorMap", "_Albedo", "_MainTexture", "_Texture") ?? FirstTex(tex);
                var mainScale = TS("_BaseMap", "_MainTex", "_BaseColorMap");
                var color = C(Color.white, "_BaseColor", "_Color", "_TintColor");

                if (particle)
                {
                    bool additive = F(0f, "_Blend") >= 1.5f;
                    var ps = Shader.Find(additive ? "Legacy Shaders/Particles/Additive" : "Legacy Shaders/Particles/Alpha Blended");
                    if (ps == null) continue;
                    m.shader = ps;
                    if (mainTex != null) m.SetTexture("_MainTex", mainTex);
                    m.SetColor("_TintColor", color * 0.5f);
                }
                else
                {
                    var normal = T("_BumpMap", "_NormalMap");
                    var metalMap = T("_MetallicGlossMap", "_MetallicMap");
                    var occl = T("_OcclusionMap");
                    var emisMap = T("_EmissionMap");
                    var emis = C(Color.black, "_EmissionColor");
                    float smooth = F(0.3f, "_Smoothness", "_Glossiness");
                    float metal = F(0f, "_Metallic");
                    bool cutout = F(0f, "_AlphaClip") > 0.5f;
                    bool transparent = F(0f, "_Surface") > 0.5f;
                    float cutoff = F(0.5f, "_Cutoff");

                    m.shader = standard;
                    if (mainTex != null) { m.SetTexture("_MainTex", mainTex); m.SetTextureScale("_MainTex", mainScale); }
                    m.SetColor("_Color", color);
                    m.SetFloat("_Glossiness", Mathf.Clamp01(smooth) * 0.8f);
                    m.SetFloat("_Metallic", metal);
                    if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
                    if (metalMap != null) { m.SetTexture("_MetallicGlossMap", metalMap); m.EnableKeyword("_METALLICGLOSSMAP"); }
                    if (occl != null) m.SetTexture("_OcclusionMap", occl);
                    if (emisMap != null || emis.maxColorComponent > 0.01f)
                    {
                        if (emisMap != null) m.SetTexture("_EmissionMap", emisMap);
                        m.SetColor("_EmissionColor", emis);
                        m.EnableKeyword("_EMISSION");
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    }
                    if (transparent) SetMode(m, 3);
                    else if (cutout) { SetMode(m, 1); m.SetFloat("_Cutoff", cutoff); }
                    else SetMode(m, 0);
                }
                EditorUtility.SetDirty(m);
                n++;
            }
            if (n > 0) AssetDatabase.SaveAssets();
            return n;
        }

        struct TexEntry { public Texture tex; public Vector2 scale; }

        static Dictionary<string, TexEntry> ReadTex(SerializedObject so)
        {
            var d = new Dictionary<string, TexEntry>();
            var arr = so.FindProperty("m_SavedProperties.m_TexEnvs");
            if (arr == null) return d;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                var key = e.FindPropertyRelative("first").stringValue;
                var t = e.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;
                var sc = e.FindPropertyRelative("second.m_Scale").vector2Value;
                d[key] = new TexEntry { tex = t, scale = sc };
            }
            return d;
        }

        static Dictionary<string, Color> ReadColors(SerializedObject so)
        {
            var d = new Dictionary<string, Color>();
            var arr = so.FindProperty("m_SavedProperties.m_Colors");
            if (arr == null) return d;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                d[e.FindPropertyRelative("first").stringValue] = e.FindPropertyRelative("second").colorValue;
            }
            return d;
        }

        static Dictionary<string, float> ReadFloats(SerializedObject so)
        {
            var d = new Dictionary<string, float>();
            var arr = so.FindProperty("m_SavedProperties.m_Floats");
            if (arr == null) return d;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                d[e.FindPropertyRelative("first").stringValue] = e.FindPropertyRelative("second").floatValue;
            }
            return d;
        }

        static Texture FirstTex(Dictionary<string, TexEntry> tex)
        {
            foreach (var kv in tex)
            {
                var k = kv.Key.ToLowerInvariant();
                if (kv.Value.tex == null || k.Contains("normal") || k.Contains("bump") || k.Contains("mask") || k.Contains("emiss")) continue;
                return kv.Value.tex;
            }
            return null;
        }

        /// <summary>Modo de renderizado del shader Standard: 0 opaco, 1 recorte, 3 transparente.</summary>
        static void SetMode(Material m, int mode)
        {
            m.SetFloat("_Mode", mode);
            m.DisableKeyword("_ALPHATEST_ON"); m.DisableKeyword("_ALPHABLEND_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            switch (mode)
            {
                case 0:
                    m.SetOverrideTag("RenderType", "");
                    m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                    m.SetInt("_ZWrite", 1);
                    m.renderQueue = -1;
                    break;
                case 1:
                    m.SetOverrideTag("RenderType", "TransparentCutout");
                    m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                    m.SetInt("_ZWrite", 1);
                    m.EnableKeyword("_ALPHATEST_ON");
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                    break;
                default:
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetInt("_ZWrite", 0);
                    m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    break;
            }
        }
    }
}
