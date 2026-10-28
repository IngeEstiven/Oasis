using System.Collections.Generic;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Divide TODA la sala de la biblioteca en 4 secciones (cuadrantes alrededor del centro real de la sala,
    /// tomando la entrada como referencia). Mide las paredes para saber lo grande que es cada sección y la marca con:
    ///  · carteles flotantes repartidos por la sección (nombre + riesgo),
    ///  · una luz de color propia,
    ///  · líneas de baldosas brillantes en el suelo que separan una sección de otra.
    /// Cada sección tiene un nivel de riesgo = probabilidad de que un libro malo invoque un monstruo.
    /// </summary>
    public class LibrarySections
    {
        public class Section
        {
            public string name, where;
            public float risk, reach;
            public Color color;
            public int index;
            public string RiskLabel => risk >= 0.85f ? "Muy alto" : risk >= 0.65f ? "Alto" : risk >= 0.45f ? "Medio" : "Bajo";
            public Color RiskColor => risk >= 0.85f ? new Color(1f, 0.25f, 0.25f) : risk >= 0.65f ? new Color(1f, 0.55f, 0.2f)
                                    : risk >= 0.45f ? new Color(1f, 0.85f, 0.3f) : new Color(0.45f, 1f, 0.5f);
        }

        public readonly Section[] all = new Section[4];
        public Vector3 Center => center;
        /// <summary>Distancia del centro a la pared más lejana (para buscar sitios en toda la sala).</summary>
        public float MaxReach { get; private set; }

        readonly Vector3 center, fwd;
        readonly float floorY;
        const int Rays = 72;
        readonly float[] wall = new float[Rays];

        static readonly string[] Names = { "Sección de Inteligencia Artificial", "Sección de Redes", "Sección de Algoritmos", "Sección de Bases de Datos" };
        static readonly string[] Wheres = { "al fondo de la sala", "a la derecha al entrar", "en la zona de la entrada", "a la izquierda al entrar" };
        static readonly Color[] Colors =
        {
            new Color(0.3f, 0.85f, 1f),   // IA: cian
            new Color(0.35f, 1f, 0.45f),  // Redes: verde
            new Color(1f, 0.6f, 0.2f),    // Algoritmos: naranja
            new Color(0.75f, 0.45f, 1f),  // Bases de datos: violeta
        };

        const int Mask = ~(1 << 2);

        public LibrarySections(Vector3 roughCenter, Vector3 entrancePos, float minRadius)
        {
            floorY = roughCenter.y;
            if (Physics.Raycast(roughCenter + Vector3.up * 1.5f, Vector3.down, out var hit, 6f, Mask, QueryTriggerInteraction.Ignore))
                floorY = hit.point.y;

            // Centro REAL de la sala: promedio de los puntos de pared (dos pasadas)
            Vector3 c = new Vector3(roughCenter.x, floorY, roughCenter.z);
            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 sum = Vector3.zero;
                int n = 0;
                Vector3 eye = c + Vector3.up * 1.6f;
                for (int i = 0; i < 36; i++)
                {
                    Vector3 d = Quaternion.Euler(0f, i * 10f, 0f) * Vector3.forward;
                    float dist = Physics.Raycast(eye, d, out var w, 45f, Mask, QueryTriggerInteraction.Ignore) ? w.distance : 45f;
                    sum += c + d * dist;
                    n++;
                }
                Vector3 nc = sum / n;
                nc.y = floorY;
                // Solo movemos el centro si sigue habiendo suelo y no nos salimos de la sala
                if (!Physics.Linecast(c + Vector3.up * 1.6f, nc + Vector3.up * 1.6f, Mask, QueryTriggerInteraction.Ignore) &&
                    Physics.Raycast(nc + Vector3.up * 2f, Vector3.down, out var g, 4f, Mask, QueryTriggerInteraction.Ignore))
                {
                    c = new Vector3(nc.x, g.point.y, nc.z);
                    floorY = g.point.y;
                }
            }
            center = c;

            var f = center - entrancePos;
            f.y = 0f;
            fwd = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;

            // Distancia a la pared en cada dirección (a la altura de los ojos, por encima de mesas)
            Vector3 e2 = center + Vector3.up * 2.2f;
            for (int i = 0; i < Rays; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 360f / Rays, 0f) * fwd;
                wall[i] = Physics.Raycast(e2, d, out var w, 45f, Mask, QueryTriggerInteraction.Ignore) ? w.distance : 45f;
            }

            var risks = new List<float> { 0.3f, 0.5f, 0.7f, 0.9f };
            for (int i = risks.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (risks[i], risks[j]) = (risks[j], risks[i]); }

            MaxReach = minRadius;
            for (int s = 0; s < 4; s++)
            {
                // Promedio de las paredes de este cuadrante (de -45° a +45° alrededor de su dirección)
                float sum = 0f;
                int n = 0;
                for (int k = -Rays / 8; k <= Rays / 8; k++)
                {
                    sum += wall[Wrap(s * Rays / 4 + k)];
                    n++;
                }
                float reach = Mathf.Clamp(sum / n, 4f, 40f);
                MaxReach = Mathf.Max(MaxReach, reach);
                all[s] = new Section { index = s, name = Names[s], where = Wheres[s], risk = risks[s], reach = reach, color = Colors[s] };
            }
        }

        /// <summary>Centro real de la sala y distancia media a las paredes (para repartir cosas por toda la sala).</summary>
        public static void MeasureRoom(Vector3 rough, out Vector3 center, out float reach, out float floorY)
        {
            floorY = rough.y;
            if (Physics.Raycast(rough + Vector3.up * 1.5f, Vector3.down, out var hit, 6f, Mask, QueryTriggerInteraction.Ignore))
                floorY = hit.point.y;
            Vector3 c = new Vector3(rough.x, floorY, rough.z);
            float avg = 10f;
            for (int pass = 0; pass < 3; pass++)
            {
                Vector3 sum = Vector3.zero;
                float dsum = 0f;
                Vector3 eye = c + Vector3.up * 1.6f;
                for (int i = 0; i < 36; i++)
                {
                    Vector3 d = Quaternion.Euler(0f, i * 10f, 0f) * Vector3.forward;
                    float dist = Physics.Raycast(eye, d, out var w, 45f, Mask, QueryTriggerInteraction.Ignore) ? w.distance : 45f;
                    sum += c + d * dist;
                    dsum += dist;
                }
                avg = dsum / 36f;
                if (pass == 2) break;
                Vector3 nc = sum / 36f;
                if (!Physics.Linecast(eye, new Vector3(nc.x, eye.y, nc.z), Mask, QueryTriggerInteraction.Ignore) &&
                    Physics.Raycast(new Vector3(nc.x, floorY + 2f, nc.z), Vector3.down, out var g, 4f, Mask, QueryTriggerInteraction.Ignore))
                {
                    c = new Vector3(nc.x, g.point.y, nc.z);
                    floorY = g.point.y;
                }
            }
            center = c;
            reach = Mathf.Clamp(avg, 6f, 35f);
        }

        static int Wrap(int i) => ((i % Rays) + Rays) % Rays;

        float WallAt(float angleDeg)
        {
            int i = Mathf.RoundToInt(Mathf.Repeat(angleDeg, 360f) / (360f / Rays));
            return wall[Wrap(i)];
        }

        public Section Of(Vector3 p)
        {
            Vector3 d = p - center;
            d.y = 0f;
            float a = Vector3.SignedAngle(fwd, d, Vector3.up);
            int idx = Mathf.FloorToInt(Mathf.Repeat(a + 45f, 360f) / 90f) % 4;
            return all[idx];
        }

        Vector3 Dir(float angleDeg) => Quaternion.Euler(0f, angleDeg, 0f) * fwd;

        /// <summary>Carteles, luces y líneas en el suelo para que cada sección se note en toda la sala.</summary>
        public void Build(Transform parent)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Vector3 eye = center + Vector3.up * 2.2f;

            foreach (var s in all)
            {
                float baseAngle = s.index * 90f;

                // 3 carteles por sección: en el centro de la sección y hacia sus dos lados, cerca de las paredes
                float[] offsets = { 0f, -28f, 28f };
                for (int k = 0; k < offsets.Length; k++)
                {
                    float a = baseAngle + offsets[k];
                    float d = Mathf.Clamp(WallAt(a) * (k == 0 ? 0.62f : 0.72f), 2.5f, 36f);
                    Vector3 pos = eye + Dir(a) * d + Vector3.up * (k == 0 ? 1.0f : 0.5f);
                    Sign(parent, font, s, pos, k == 0);
                }

                // Luz de color de la sección (a media distancia)
                var lg = new GameObject("Luz_" + s.name);
                lg.transform.SetParent(parent, true);
                lg.transform.position = center + Dir(baseAngle) * (s.reach * 0.5f) + Vector3.up * 4f;
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = s.color;
                l.range = Mathf.Clamp(s.reach * 0.9f, 6f, 22f);
                l.intensity = 1.3f;
                l.shadows = LightShadows.None;

                // Línea de baldosas en el borde entre esta sección y la siguiente
                Divider(parent, baseAngle + 45f);
            }
        }

        void Sign(Transform parent, Font font, Section s, Vector3 pos, bool main)
        {
            var go = new GameObject("Cartel_" + s.name);
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 60;
            tm.characterSize = main ? 0.034f : 0.024f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.richText = true;
            string hexS = ColorUtility.ToHtmlStringRGB(s.color);
            string hexR = ColorUtility.ToHtmlStringRGB(s.RiskColor);
            tm.text = $"<color=#{hexS}>{s.name.ToUpperInvariant()}</color>\n<color=#{hexR}>Riesgo: {s.RiskLabel} ({s.risk * 100f:0}%)</color>";
            tm.color = Color.white;
            go.GetComponent<MeshRenderer>().sharedMaterial = OasisMaterials.Text3D(font);
            go.AddComponent<FaceCamera>();

            var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(line.GetComponent<Collider>());
            line.transform.SetParent(go.transform, false);
            line.transform.localPosition = new Vector3(0f, main ? -0.48f : -0.34f, 0f);
            line.transform.localScale = new Vector3(main ? 3.2f : 2.2f, 0.04f, 0.04f);
            var r = line.GetComponent<Renderer>();
            r.sharedMaterial = OasisMaterials.Glow(s.color, 2.2f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Fila de baldosas brillantes en el suelo, desde cerca del centro hasta la pared.</summary>
        void Divider(Transform parent, float angle)
        {
            var mat = OasisMaterials.Glow(new Color(1f, 0.82f, 0.4f), 1.4f);
            float max = WallAt(angle) - 0.8f;
            Vector3 dir = Dir(angle);
            var root = new GameObject("Linea_Seccion").transform;
            root.SetParent(parent, true);
            for (float d = 2.5f; d < max; d += 1.3f)
            {
                Vector3 p = center + dir * d + Vector3.up * 2f;
                if (!Physics.Raycast(p, Vector3.down, out var h, 4f, Mask, QueryTriggerInteraction.Ignore)) continue;
                if (h.point.y > floorY + 0.25f) continue; // encima de un mueble: saltar
                var t = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(t.GetComponent<Collider>());
                t.name = "Baldosa";
                t.transform.SetParent(root, true);
                t.transform.position = h.point + Vector3.up * 0.015f;
                t.transform.localScale = new Vector3(0.28f, 0.012f, 0.28f);
                var r = t.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>
        /// Reparte sitios para libros por TODA la sala: los primeros 'distinctFirst' quedan en secciones distintas
        /// (para los fragmentos buenos) y el resto se reparte por turnos entre las 4 secciones.
        /// </summary>
        public List<Vector3> Spread(List<Vector3> candidates, int distinctFirst, int total)
        {
            var bySection = new List<Vector3>[4];
            for (int i = 0; i < 4; i++) bySection[i] = new List<Vector3>();
            foreach (var p in candidates) bySection[Of(p).index].Add(p);
            foreach (var l in bySection)
                for (int i = l.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (l[i], l[j]) = (l[j], l[i]); }

            var result = new List<Vector3>();
            var order = new List<int> { 0, 1, 2, 3 };
            for (int i = order.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (order[i], order[j]) = (order[j], order[i]); }

            // Fragmentos buenos: uno por sección distinta (mientras haya sitio)
            foreach (int s in order)
            {
                if (result.Count >= distinctFirst) break;
                if (bySection[s].Count == 0) continue;
                result.Add(bySection[s][0]);
                bySection[s].RemoveAt(0);
            }
            // El resto, por turnos entre secciones
            int guard = 0;
            while (result.Count < total && guard++ < 200)
            {
                bool any = false;
                foreach (int s in order)
                {
                    if (result.Count >= total) break;
                    if (bySection[s].Count == 0) continue;
                    result.Add(bySection[s][0]);
                    bySection[s].RemoveAt(0);
                    any = true;
                }
                if (!any) break;
            }
            return result;
        }
    }

    /// <summary>Hace que un texto 3D mire siempre a la cámara.</summary>
    public class FaceCamera : MonoBehaviour
    {
        Camera cam;
        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
        }
    }
}
