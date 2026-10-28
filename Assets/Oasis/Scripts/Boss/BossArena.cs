using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Oasis
{
    /// <summary>
    /// Prepara la zona del combate al empezar la partida:
    ///  1. Marca como destructibles los props cercanos (vallas, bancos, cajas, arbustos, piedras...).
    ///  2. Genera dos NavMesh (mapas de caminos) en tiempo de ejecución:
    ///     - uno ancho para el jefe, que IGNORA los destructibles (los atraviesa rompiéndolos),
    ///     - uno estrecho para los esbirros, que sí los esquiva.
    /// No hace falta instalar paquetes ni hornear nada a mano.
    /// </summary>
    public class BossArena : MonoBehaviour
    {
        public static BossArena Instance { get; private set; }

        [Header("Zona")]
        public float radius = 75f;
        public float height = 80f;

        [Header("Destrucción")]
        [Tooltip("Objetos cuyo nombre empiece así se vuelven destructibles.")]
        public string[] destructiblePrefixes = { "Prop_", "Struct_Rail", "Fol_Bush", "Rock_Boulder" };
        [Tooltip("Excepciones (interiores, alfombras, etc.).")]
        public string[] ignorePrefixes = { "Prop_Rug", "Prop_Chandelier", "Prop_Candles", "Prop_KitchenHanger", "Prop_Bed", "Prop_BookCase", "Prop_Cupboard", "Prop_Cabinet" };
        [Tooltip("Tamaño máximo (metros) para que algo sea destructible. Las casas no entran.")]
        public float maxDestructibleSize = 6f;

        public int BossAgentId { get; private set; } = -1;
        public int SmallAgentId { get; private set; } = -1;
        public int DestructibleCount => destructibles.Count;

        NavMeshBuildSettings bossSettings, smallSettings;
        NavMeshData bossData, smallData;
        NavMeshDataInstance bossInstance, smallInstance;
        bool bossReady, smallReady, rebuilding;
        float rebuildAt = -1f;
        Bounds bounds;
        readonly List<Destructible> destructibles = new List<Destructible>();
        readonly HashSet<Component> destructibleColliders = new HashSet<Component>();

        public static bool IsReady(int agentId)
        {
            var a = Instance;
            if (a == null || agentId < 0) return false;
            return (agentId == a.BossAgentId && a.bossReady) || (agentId == a.SmallAgentId && a.smallReady);
        }

        public static void NotifyBroken()
        {
            if (Instance != null) Instance.rebuildAt = Time.time + 1.5f;
        }

        void Awake()
        {
            Instance = this;
        }

        IEnumerator Start()
        {
            bounds = new Bounds(transform.position, new Vector3(radius * 2f, height, radius * 2f));
            ScanDestructibles();
            yield return null;

            bossSettings = NavMesh.CreateSettings();
            bossSettings.agentRadius = 1.4f;
            bossSettings.agentHeight = 6f;
            bossSettings.agentClimb = 0.9f;
            bossSettings.agentSlope = 45f;
            bossSettings.overrideVoxelSize = true;
            bossSettings.voxelSize = 0.4f;
            BossAgentId = bossSettings.agentTypeID;

            smallSettings = NavMesh.CreateSettings();
            smallSettings.agentRadius = 0.45f;
            smallSettings.agentHeight = 1.8f;
            smallSettings.agentClimb = 0.6f;
            smallSettings.agentSlope = 45f;
            smallSettings.overrideVoxelSize = true;
            smallSettings.voxelSize = 0.2f;
            SmallAgentId = smallSettings.agentTypeID;

            var all = CollectSources();
            var bossSources = all.FindAll(s => s.component == null || !destructibleColliders.Contains(s.component));

            bossData = new NavMeshData(BossAgentId);
            bossInstance = NavMesh.AddNavMeshData(bossData);
            smallData = new NavMeshData(SmallAgentId);
            smallInstance = NavMesh.AddNavMeshData(smallData);

            var opBoss = NavMeshBuilder.UpdateNavMeshDataAsync(bossData, bossSettings, bossSources, bounds);
            var opSmall = NavMeshBuilder.UpdateNavMeshDataAsync(smallData, smallSettings, all, bounds);
            while (!opBoss.isDone || !opSmall.isDone)
            {
                bossReady = opBoss.isDone;
                smallReady = opSmall.isDone;
                yield return null;
            }
            bossReady = smallReady = true;
            Debug.Log($"<b>[Oasis]</b> Arena lista: {destructibles.Count} objetos destructibles y NavMesh generado.", this);
            SpawnPotions();
        }

        [Header("Pociones repartidas por la arena")]
        public int arenaPotions = 6;
        public float potionMinRadius = 10f, potionMaxRadius = 28f;

        /// <summary>Reparte pociones por el camino hacia el jefe (2 de vida y 1 de cada potenciador).</summary>
        void SpawnPotions()
        {
            var boss = FindAnyObjectByType<GuardianBoss>();
            Vector3 c = boss != null ? boss.transform.position : transform.position;
            var nav = new NavSteer(false);
            var types = new List<PotionType> { PotionType.Vida, PotionType.Vida };
            for (int i = 1; i < PotionInfo.All.Length; i++) types.Add(PotionInfo.All[i]);
            while (types.Count < arenaPotions) types.Add(PotionInfo.Random());
            float start = Random.Range(0f, 360f);
            for (int i = 0; i < Mathf.Min(arenaPotions, types.Count); i++)
            {
                for (int tries = 0; tries < 8; tries++)
                {
                    float a = start + i * (360f / arenaPotions) + Random.Range(-20f, 20f);
                    Vector3 p = c + Quaternion.Euler(0f, a, 0f) * Vector3.forward * Random.Range(potionMinRadius, potionMaxRadius);
                    if (!nav.NearestPoint(p, 3f, out var g)) continue;
                    PotionPickup.Spawn(types[i], g, false);
                    break;
                }
            }
        }

        void Update()
        {
            // Cuando algo se rompe, rehacemos el mapa de los esbirros para que pasen por el hueco.
            if (rebuildAt > 0f && Time.time >= rebuildAt && smallReady && !rebuilding)
            {
                rebuildAt = -1f;
                StartCoroutine(RebuildSmall());
            }
        }

        IEnumerator RebuildSmall()
        {
            rebuilding = true;
            var op = NavMeshBuilder.UpdateNavMeshDataAsync(smallData, smallSettings, CollectSources(), bounds);
            while (!op.isDone) yield return null;
            rebuilding = false;
        }

        List<NavMeshBuildSource> CollectSources()
        {
            var list = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(bounds, ~(1 << 2), NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), list);
            list.RemoveAll(s =>
            {
                if (s.component == null) return false;
                if (s.component is CharacterController) return true;
                if (s.component is Collider c && c.isTrigger) return true;
                return IsActor(s.component.transform);
            });
            return list;
        }

        // ---------------- Destructibles ----------------

        void ScanDestructibles()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
                Walk(root.transform);
        }

        void Walk(Transform t)
        {
            if (t == transform || IsActor(t)) return;

            if (StartsWithAny(t.name, destructiblePrefixes))
            {
                if (!StartsWithAny(t.name, ignorePrefixes) && InRange(t.position) && SizeOk(t)
                    && t.GetComponentInChildren<Collider>() != null)
                {
                    var d = t.GetComponent<Destructible>();
                    if (d == null) d = t.gameObject.AddComponent<Destructible>();
                    destructibles.Add(d);
                    foreach (var c in d.Colliders) destructibleColliders.Add(c);
                }
                return;
            }

            for (int i = 0; i < t.childCount; i++)
                Walk(t.GetChild(i));
        }

        bool InRange(Vector3 p)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            return d.magnitude <= radius;
        }

        bool SizeOk(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return false;
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return Mathf.Max(b.size.x, b.size.y, b.size.z) <= maxDestructibleSize;
        }

        static bool StartsWithAny(string s, string[] prefixes)
        {
            foreach (var p in prefixes)
                if (!string.IsNullOrEmpty(p) && s.StartsWith(p)) return true;
            return false;
        }

        static bool IsActor(Transform t)
        {
            return t.GetComponentInParent<CharacterController>() != null;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (bossInstance.valid) NavMesh.RemoveNavMeshData(bossInstance);
            if (smallInstance.valid) NavMesh.RemoveNavMeshData(smallInstance);
            if (BossAgentId >= 0) NavMesh.RemoveSettings(BossAgentId);
            if (SmallAgentId >= 0) NavMesh.RemoveSettings(SmallAgentId);
        }
    }

    /// <summary>
    /// Sigue una ruta del NavMesh moviendo un CharacterController.
    /// Si el NavMesh aún no está listo, va en línea recta.
    /// </summary>
    public class NavSteer
    {
        readonly bool forBoss;
        readonly NavMeshPath path = new NavMeshPath();
        float nextRepath;
        int corner;

        public NavMeshPathStatus Status { get; private set; } = NavMeshPathStatus.PathComplete;

        public NavSteer(bool forBoss) { this.forBoss = forBoss; }

        int AgentId
        {
            get
            {
                var a = BossArena.Instance;
                if (a == null) return -1;
                return forBoss ? a.BossAgentId : a.SmallAgentId;
            }
        }

        public NavMeshQueryFilter Filter => new NavMeshQueryFilter { agentTypeID = AgentId, areaMask = NavMesh.AllAreas };

        public bool Ready => BossArena.IsReady(AgentId);

        public Vector3 Steer(Vector3 pos, Vector3 target, float repathInterval = 0.25f)
        {
            Vector3 direct = Flat(target - pos).normalized;
            if (!Ready)
            {
                Status = NavMeshPathStatus.PathComplete;
                return direct;
            }

            if (Time.time >= nextRepath)
            {
                nextRepath = Time.time + repathInterval;
                Recalculate(pos, target);
            }

            var corners = path.corners;
            if (Status == NavMeshPathStatus.PathInvalid || corners.Length < 2) return direct;

            while (corner < corners.Length - 1 && Flat(corners[corner] - pos).magnitude < 0.9f) corner++;
            Vector3 dir = Flat(corners[corner] - pos);
            return dir.sqrMagnitude > 0.01f ? dir.normalized : direct;
        }

        void Recalculate(Vector3 pos, Vector3 target)
        {
            var f = Filter;
            if (!NavMesh.SamplePosition(pos, out var a, 4f, f))
            {
                Status = NavMeshPathStatus.PathInvalid;
                return;
            }
            bool targetOnMesh = NavMesh.SamplePosition(target, out var b, 2.5f, f);
            if (!targetOnMesh && !NavMesh.SamplePosition(target, out b, 12f, f))
            {
                Status = NavMeshPathStatus.PathInvalid;
                return;
            }
            NavMesh.CalculatePath(a.position, b.position, f, path);
            Status = targetOnMesh ? path.status : NavMeshPathStatus.PathPartial;
            corner = 1;
        }

        /// <summary>Punto del NavMesh más cercano (para aterrizar el salto o aparecer esbirros).</summary>
        public bool NearestPoint(Vector3 p, float maxDist, out Vector3 result)
        {
            result = p;
            if (!Ready) return false;
            if (NavMesh.SamplePosition(p, out var hit, maxDist, Filter))
            {
                result = hit.position;
                return true;
            }
            return false;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
