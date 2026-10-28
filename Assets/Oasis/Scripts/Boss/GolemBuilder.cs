using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Oasis
{
    /// <summary>
    /// Construye el cuerpo del golem (unos 6 m de alto) con primitivas.
    /// Si luego consigues un modelo 3D, puedes sustituir el hijo "Cuerpo".
    /// </summary>
    public static class GolemBuilder
    {
        public static GolemRig Build(Transform root, Material stone, Material moss, Material glow, Mesh[] rocks = null)
        {
            if (rocks == null || rocks.Length == 0) rocks = DefaultRocks();
            int rockIndex = 0;
            var bodyRenderers = new List<Renderer>();
            var glowRenderers = new List<Renderer>();

            Transform Pivot(string name, Transform parent, Vector3 pos)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.localPosition = pos;
                return t;
            }

            Transform Part(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
            {
                var go = GameObject.CreatePrimitive(type);
                go.name = name;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                go.transform.localEulerAngles = euler;
                go.transform.localScale = scale;
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                // Piedra y musgo: roca tallada en vez de caja
                if (mat != glow && type == PrimitiveType.Cube)
                    go.GetComponent<MeshFilter>().sharedMesh = rocks[rockIndex++ % rocks.Length];
                if (mat == glow)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    glowRenderers.Add(r);
                }
                else bodyRenderers.Add(r);
                return go.transform;
            }

            var body = Pivot("Cuerpo", root, Vector3.zero);

            // --- Piernas ---
            var legL = Pivot("Pierna_I", body, new Vector3(-0.85f, 2.4f, 0f));
            var legR = Pivot("Pierna_D", body, new Vector3(0.85f, 2.4f, 0f));
            foreach (var leg in new[] { legL, legR })
            {
                Part("Muslo", PrimitiveType.Cube, leg, new Vector3(0f, -0.75f, 0f), new Vector3(1.0f, 1.5f, 1.0f), Vector3.zero, stone);
                Part("Pie", PrimitiveType.Cube, leg, new Vector3(0f, -1.85f, 0.1f), new Vector3(1.25f, 1.1f, 1.4f), Vector3.zero, stone);
            }

            // --- Cadera ---
            Part("Cadera", PrimitiveType.Cube, body, new Vector3(0f, 2.6f, 0f), new Vector3(2.4f, 0.9f, 1.5f), Vector3.zero, stone);

            // --- Torso ---
            var torso = Pivot("Torso", body, new Vector3(0f, 2.9f, 0f));
            Part("Pecho", PrimitiveType.Cube, torso, new Vector3(0f, 1.3f, 0f), new Vector3(3.4f, 2.4f, 2.1f), new Vector3(8f, 0f, 0f), stone);
            Part("Musgo_Espalda", PrimitiveType.Cube, torso, new Vector3(0f, 2.5f, -0.35f), new Vector3(2.7f, 0.5f, 1.6f), new Vector3(0f, 0f, 4f), moss);
            Part("Pincho_1", PrimitiveType.Cube, torso, new Vector3(-0.7f, 2.3f, -1.05f), new Vector3(0.7f, 0.9f, 0.7f), new Vector3(35f, 20f, 10f), stone);
            Part("Pincho_2", PrimitiveType.Cube, torso, new Vector3(0.6f, 1.6f, -1.15f), new Vector3(0.6f, 0.8f, 0.6f), new Vector3(30f, -25f, -15f), stone);
            Part("Nucleo", PrimitiveType.Sphere, torso, new Vector3(0f, 1.35f, 1.0f), Vector3.one * 0.8f, Vector3.zero, glow);

            // Cabeza
            Part("Cabeza", PrimitiveType.Cube, torso, new Vector3(0f, 2.85f, 0.55f), new Vector3(1.1f, 0.95f, 1.15f), Vector3.zero, stone);
            Part("Ceja", PrimitiveType.Cube, torso, new Vector3(0f, 3.15f, 1.02f), new Vector3(1.25f, 0.25f, 0.4f), new Vector3(-8f, 0f, 0f), stone);
            Part("Ojo_I", PrimitiveType.Cube, torso, new Vector3(-0.28f, 2.95f, 1.14f), new Vector3(0.24f, 0.1f, 0.06f), new Vector3(0f, 0f, -8f), glow);
            Part("Ojo_D", PrimitiveType.Cube, torso, new Vector3(0.28f, 2.95f, 1.14f), new Vector3(0.24f, 0.1f, 0.06f), new Vector3(0f, 0f, 8f), glow);

            // Hombros
            foreach (float side in new[] { -1f, 1f })
            {
                Part("Hombro", PrimitiveType.Cube, torso, new Vector3(2.05f * side, 2.1f, 0f), new Vector3(1.4f, 1.2f, 1.4f), new Vector3(10f, 45f, 10f * side), stone);
                Part("Musgo_Hombro", PrimitiveType.Cube, torso, new Vector3(2.1f * side, 2.75f, -0.1f), new Vector3(1.0f, 0.35f, 1.0f), new Vector3(0f, 20f * side, 0f), moss);
            }

            // --- Brazos ---
            var armL = Pivot("Brazo_I", torso, new Vector3(-2.1f, 1.9f, 0f));
            var armR = Pivot("Brazo_D", torso, new Vector3(2.1f, 1.9f, 0f));
            foreach (var arm in new[] { armL, armR })
            {
                Part("Brazo", PrimitiveType.Cube, arm, new Vector3(0f, -1.0f, 0f), new Vector3(0.95f, 2.0f, 0.95f), Vector3.zero, stone);
                Part("Antebrazo", PrimitiveType.Cube, arm, new Vector3(0f, -2.4f, 0.1f), new Vector3(1.1f, 1.3f, 1.1f), Vector3.zero, stone);
                Part("Puño", PrimitiveType.Cube, arm, new Vector3(0f, -3.4f, 0.15f), new Vector3(1.5f, 1.2f, 1.5f), new Vector3(0f, 15f, 0f), stone);
                Part("Runa", PrimitiveType.Cube, arm, new Vector3(0f, -2.4f, 0.67f), new Vector3(0.3f, 0.6f, 0.04f), Vector3.zero, glow);
            }
            var socket = Pivot("ManoRoca", armR, new Vector3(0f, -4.3f, 0.2f));

            // Rocas pequeñas incrustadas para romper la silueta
            Part("Roca_Pecho", PrimitiveType.Cube, torso, new Vector3(-1.1f, 1.9f, 0.9f), new Vector3(0.7f, 0.6f, 0.5f), new Vector3(15f, 30f, 10f), stone);
            Part("Roca_Pecho2", PrimitiveType.Cube, torso, new Vector3(1.2f, 0.7f, 0.95f), new Vector3(0.6f, 0.5f, 0.4f), new Vector3(-10f, -20f, 25f), stone);
            Part("Roca_Cadera", PrimitiveType.Cube, body, new Vector3(0.9f, 2.9f, 0.6f), new Vector3(0.6f, 0.5f, 0.5f), new Vector3(20f, 45f, 0f), moss);
            Part("Musgo_Cabeza", PrimitiveType.Cube, torso, new Vector3(0.1f, 3.4f, 0.4f), new Vector3(0.9f, 0.22f, 0.8f), new Vector3(0f, 10f, 5f), moss);
            foreach (var arm in new[] { armL, armR })
                Part("Nudillos", PrimitiveType.Cube, arm, new Vector3(0f, -3.95f, 0.45f), new Vector3(1.2f, 0.45f, 0.5f), new Vector3(0f, 0f, 0f), stone);

            var rig = body.gameObject.AddComponent<GolemRig>();
            rig.torsoPivot = torso;
            rig.armL = armL;
            rig.armR = armR;
            rig.legL = legL;
            rig.legR = legR;
            rig.rockSocket = socket;
            rig.bodyRenderers = bodyRenderers.ToArray();
            rig.glowRenderers = glowRenderers.ToArray();
            return rig;
        }

        /// <summary>Variantes de roca generadas en tiempo de ejecución (el editor guarda las suyas como assets).</summary>
        public static Mesh[] DefaultRocks()
        {
            var list = new Mesh[6];
            for (int i = 0; i < list.Length; i++) list[i] = RockMesh.Get(100 + i, 0.16f, 0.55f);
            return list;
        }
    }
}
