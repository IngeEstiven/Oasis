using System.Collections.Generic;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Llena la biblioteca de libros: montones por el suelo y sobre los muebles, y libros mágicos
    /// que flotan en círculo por la sala. Son solo decoración (sin colisión, no se pueden recoger).
    /// </summary>
    public class LibraryDecor : MonoBehaviour
    {
        public float radius = 14f;
        public int piles = 34;
        public int floatingBooks = 16;
        public float floatHeight = 3.2f;

        static readonly Color[] Palette =
        {
            new Color(0.55f, 0.1f, 0.1f), new Color(0.1f, 0.35f, 0.2f), new Color(0.12f, 0.2f, 0.5f),
            new Color(0.6f, 0.38f, 0.1f), new Color(0.35f, 0.15f, 0.45f), new Color(0.3f, 0.2f, 0.12f),
            new Color(0.15f, 0.15f, 0.15f), new Color(0.5f, 0.45f, 0.35f),
        };

        class Floater
        {
            public Transform t;
            public float angle, speed, height, bob, orbit, spin;
        }

        readonly List<Floater> floaters = new List<Floater>();
        Material paper;
        Material[] covers;
        Vector3 center;
        float floorY;

        void Start()
        {
            var lc = GetComponent<LibraryChallenge>();
            if (lc != null) radius = Mathf.Max(radius, lc.autoRadius * 0.95f);
            paper = ProceduralTextures.Cached(ProceduralTextures.Kind.Pages, new Color(0.95f, 0.9f, 0.78f));
            covers = new Material[Palette.Length];
            for (int i = 0; i < Palette.Length; i++) covers[i] = ProceduralTextures.Cached(ProceduralTextures.Kind.Leather, Palette[i], 0.3f);

            // Toda la sala: centro real y tamaño medido con las paredes
            LibrarySections.MeasureRoom(transform.position, out center, out float reach, out floorY);
            radius = Mathf.Max(radius, reach * 0.95f);
            piles = Mathf.Clamp(Mathf.RoundToInt(radius * radius * 0.15f), piles, 90);
            floatingBooks = Mathf.Max(floatingBooks, 22);
            // Que no atraviesen el techo
            if (Physics.Raycast(new Vector3(center.x, floorY + 1f, center.z), Vector3.up, out var ch, 30f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                floatHeight = Mathf.Min(floatHeight, Mathf.Max(2.2f, (ch.point.y - floorY) * 0.55f));

            var root = new GameObject("Libros_Decoracion").transform;
            root.SetParent(transform, true);
            PlacePiles(root);
            PlaceLoose(root, Mathf.RoundToInt(piles * 0.5f));
            PlaceProps(root);
            PlaceFloaters(root);
        }

        void PlacePiles(Transform root)
        {
            int mask = ~(1 << 2);
            Vector3 eye = new Vector3(center.x, floorY + 1.4f, center.z);
            int placed = 0, tries = 0;
            var used = new List<Vector3>();
            while (placed < piles && tries++ < piles * 25)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                Vector3 top = new Vector3(center.x + r.x, floorY + 2.6f, center.z + r.y);
                // Que esté dentro de la sala (sin pared entre el centro y el punto)
                if (Physics.Linecast(eye, new Vector3(top.x, eye.y, top.z), mask, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(top, Vector3.down, out var hit, 4f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.9f) continue;
                if (hit.collider.GetComponentInParent<Interactable>() != null) continue;
                bool onFurniture = hit.point.y > floorY + 0.4f;
                // No en medio del paso: en el suelo, solo cerca de paredes/muebles
                if (!onFurniture && !NearSomething(hit.point + Vector3.up * 0.5f, 1.6f, mask)) continue;
                bool tooClose = false;
                foreach (var u in used) if ((u - hit.point).sqrMagnitude < 1.4f) { tooClose = true; break; }
                if (tooClose) continue;
                used.Add(hit.point);
                Pile(root, hit.point, onFurniture ? Random.Range(1, 4) : Random.Range(2, 7));
                placed++;
            }
        }

        /// <summary>Libros sueltos tirados por el suelo (abiertos o cerrados), también en los pasillos.</summary>
        void PlaceLoose(Transform root, int count)
        {
            int mask = ~(1 << 2);
            Vector3 eye = new Vector3(center.x, floorY + 1.4f, center.z);
            int placed = 0, tries = 0;
            while (placed < count && tries++ < count * 20)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                Vector3 top = new Vector3(center.x + r.x, floorY + 2.6f, center.z + r.y);
                if (Physics.Linecast(eye, new Vector3(top.x, eye.y, top.z), mask, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(top, Vector3.down, out var hit, 4f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.9f || hit.point.y > floorY + 0.3f) continue;
                var b = new GameObject("LibroSuelto").transform;
                b.SetParent(root, false);
                b.position = hit.point;
                b.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                var cover = covers[Random.Range(0, covers.Length)];
                if (Random.value < 0.45f)
                {
                    // Abierto boca arriba
                    var l = Book(b, new Vector3(0.28f, 0.03f, 0.36f), cover);
                    l.localPosition = new Vector3(-0.14f, 0.02f, 0f);
                    l.localRotation = Quaternion.Euler(0f, 0f, 6f);
                    var rr = Book(b, new Vector3(0.28f, 0.03f, 0.36f), cover);
                    rr.localPosition = new Vector3(0.14f, 0.02f, 0f);
                    rr.localRotation = Quaternion.Euler(0f, 0f, -6f);
                }
                else
                {
                    var c = Book(b, new Vector3(Random.Range(0.26f, 0.38f), Random.Range(0.05f, 0.09f), Random.Range(0.2f, 0.28f)), cover);
                    c.localPosition = Vector3.up * 0.04f;
                    c.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-4f, 4f));
                }
                placed++;
            }
        }

        /// <summary>Objetos importados (dados de rol, etc.) repartidos por mesas y estanterías.</summary>
        void PlaceProps(Transform root)
        {
            var lib = OasisAssetLibrary.Instance;
            if (lib == null || lib.decorProps == null || lib.decorProps.Length == 0) return;
            var props = new List<GameObject>();
            foreach (var p in lib.decorProps) if (p != null) props.Add(p);
            if (props.Count == 0) return;

            int mask = ~(1 << 2);
            Vector3 eye = new Vector3(center.x, floorY + 1.4f, center.z);
            int want = Mathf.Clamp(Mathf.RoundToInt(radius * 1.2f), 10, 28), placed = 0, tries = 0;
            while (placed < want && tries++ < want * 40)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                Vector3 top = new Vector3(center.x + r.x, floorY + 2.6f, center.z + r.y);
                if (Physics.Linecast(eye, new Vector3(top.x, eye.y, top.z), mask, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(top, Vector3.down, out var hit, 4f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.9f || hit.collider.GetComponentInParent<Interactable>() != null) continue;
                bool onFurniture = hit.point.y > floorY + 0.4f;
                // La mayoría encima de mesas; algunos (más grandes) por el suelo junto a los montones
                if (!onFurniture && Random.value < 0.7f) continue;
                int group = onFurniture ? Random.Range(1, 4) : 1;
                for (int i = 0; i < group; i++)
                {
                    float size = onFurniture ? Random.Range(0.07f, 0.11f) : Random.Range(0.22f, 0.32f);
                    var go = OasisAssetLibrary.Fit(props[Random.Range(0, props.Count)], root, size, OasisAssetLibrary.FitMode.Height);
                    if (go == null) continue;
                    Vector2 jitter = Random.insideUnitCircle * (group > 1 ? 0.14f : 0f);
                    go.transform.position = hit.point + new Vector3(jitter.x, 0.002f, jitter.y);
                    go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                }
                placed++;
            }
        }

        static bool NearSomething(Vector3 p, float dist, int mask)
        {
            for (int a = 0; a < 360; a += 45)
            {
                Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                if (Physics.Raycast(p, d, dist, mask, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }

        void Pile(Transform root, Vector3 ground, int count)
        {
            var pile = new GameObject("Monton").transform;
            pile.SetParent(root, false);
            pile.position = ground;
            pile.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            float y = 0f;
            for (int i = 0; i < count; i++)
            {
                float w = Random.Range(0.28f, 0.42f), d = Random.Range(0.2f, 0.3f), h = Random.Range(0.05f, 0.11f);
                var b = Book(pile, new Vector3(w, h, d), covers[Random.Range(0, covers.Length)]);
                b.localPosition = new Vector3(Random.Range(-0.04f, 0.04f), y + h * 0.5f, Random.Range(-0.04f, 0.04f));
                b.localRotation = Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f);
                y += h;
            }
            // A veces uno apoyado de pie al lado
            if (Random.value < 0.35f)
            {
                var b = Book(pile, new Vector3(0.07f, 0.34f, 0.25f), covers[Random.Range(0, covers.Length)]);
                b.localPosition = new Vector3(0.32f, 0.16f, 0f);
                b.localRotation = Quaternion.Euler(0f, 0f, -12f);
            }
        }

        Transform Book(Transform parent, Vector3 size, Material cover)
        {
            var root = new GameObject("Libro").transform;
            root.SetParent(parent, false);
            Part(root, Vector3.zero, size, cover);
            // Hojas (un poco más pequeñas, asoman por tres lados)
            Part(root, new Vector3(0.012f, 0f, 0f), new Vector3(size.x * 0.94f, size.y * 0.8f, size.z * 1.02f), paper);
            return root;
        }

        static void Part(Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        void PlaceFloaters(Transform root)
        {
            for (int i = 0; i < floatingBooks; i++)
            {
                var t = new GameObject("LibroFlotante").transform;
                t.SetParent(root, false);
                var cover = covers[i % covers.Length];
                // Libro abierto: dos tapas en V y hojas
                var left = new GameObject("Izq").transform; left.SetParent(t, false);
                left.localRotation = Quaternion.Euler(0f, 0f, 18f);
                Part(left, new Vector3(-0.16f, 0f, 0f), new Vector3(0.32f, 0.03f, 0.42f), cover);
                Part(left, new Vector3(-0.15f, 0.03f, 0f), new Vector3(0.29f, 0.04f, 0.39f), paper);
                var right = new GameObject("Der").transform; right.SetParent(t, false);
                right.localRotation = Quaternion.Euler(0f, 0f, -18f);
                Part(right, new Vector3(0.16f, 0f, 0f), new Vector3(0.32f, 0.03f, 0.42f), cover);
                Part(right, new Vector3(0.15f, 0.03f, 0f), new Vector3(0.29f, 0.04f, 0.39f), paper);

                var glowCol = Color.Lerp(Palette[i % Palette.Length], new Color(1f, 0.85f, 0.5f), 0.6f);
                var trail = ParticleFx.Trail(t, glowCol, 0.12f, 6f);
                trail.transform.localPosition = Vector3.zero;

                floaters.Add(new Floater
                {
                    t = t,
                    angle = i * Mathf.PI * 2f / floatingBooks + Random.Range(-0.2f, 0.2f),
                    speed = Random.Range(0.08f, 0.16f) * (i % 2 == 0 ? 1f : -1f),
                    height = floatHeight + Random.Range(-0.8f, 1.4f),
                    bob = Random.Range(0f, 10f),
                    orbit = Random.Range(radius * 0.25f, radius * 0.6f),
                    spin = Random.Range(-30f, 30f),
                });
            }
        }

        void Update()
        {
            float time = Time.time;
            foreach (var f in floaters)
            {
                if (f.t == null) continue;
                f.angle += f.speed * Time.deltaTime;
                Vector3 p = new Vector3(Mathf.Cos(f.angle) * f.orbit, f.height + Mathf.Sin(time * 1.3f + f.bob) * 0.25f, Mathf.Sin(f.angle) * f.orbit);
                f.t.position = new Vector3(center.x, floorY, center.z) + p;
                Vector3 tangent = new Vector3(-Mathf.Sin(f.angle), 0f, Mathf.Cos(f.angle)) * Mathf.Sign(f.speed);
                f.t.rotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(Mathf.Sin(time + f.bob) * 10f, 90f, Mathf.Sin(time * 0.7f + f.bob) * 8f);
                // Las tapas "aletean" un poco
                float flap = 14f + Mathf.Sin(time * 3f + f.bob) * 8f;
                f.t.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, flap);
                f.t.GetChild(1).localRotation = Quaternion.Euler(0f, 0f, -flap);
            }
        }
    }
}
