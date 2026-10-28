using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Oasis.EditorTools
{
    /// <summary>Herramienta interna: escribe en la consola qué hay alrededor de la puerta del jefe.</summary>
    public static class OasisDiagnostics
    {
        [MenuItem("Oasis/Debug: info de la biblioteca", priority = 80)]
        public static void LibraryInfo()
        {
            var boss = Object.FindAnyObjectByType<GuardianBoss>();
            var sb = new StringBuilder("[OasisDiag]\n");
            if (boss == null) { Debug.Log(sb.Append("sin jefe").ToString()); return; }

            Vector3 bp = boss.transform.position;
            Vector3 back = -boss.transform.forward;
            sb.AppendLine($"boss pos={bp} fwd={boss.transform.forward}");
            if (boss.doorsToUnlock != null)
                foreach (var d in boss.doorsToUnlock)
                    if (d != null) sb.AppendLine($"doorToUnlock '{Path(d.transform)}' pos={d.transform.position} rot={d.transform.eulerAngles} bounds={Bounds(d.gameObject)}");

            foreach (var d in Resources.FindObjectsOfTypeAll<SunTemple.Door>().Where(x => x.gameObject.scene.IsValid()))
            {
                float dist = Vector3.Distance(d.transform.position, bp);
                if (dist < 60f) sb.AppendLine($"door '{Path(d.transform)}' dist={dist:0.0} pos={d.transform.position} locked={d.IsLocked}");
            }

            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>().Where(x => x.gameObject.scene.IsValid()))
            {
                string n = t.name;
                if (!(n.StartsWith("Prop_Book") || n.Contains("Interior") || n.StartsWith("Bld_Temple_Door") || n.Contains("Library") || n.Contains("Biblioteca"))) continue;
                Vector3 to = t.position - bp;
                float dist = to.magnitude;
                if (dist > 70f) continue;
                float behind = Vector3.Dot(new Vector3(to.x, 0, to.z), new Vector3(back.x, 0, back.z));
                sb.AppendLine($"obj '{Path(t)}' dist={dist:0.0} behind={behind:0.0} pos={t.position} active={t.gameObject.activeInHierarchy} bounds={Bounds(t.gameObject)}");
            }
            Debug.Log(sb.ToString());
        }

        static string Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return "-";
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return $"c={b.center} s={b.size}";
        }

        static string Path(Transform t)
        {
            string p = t.name;
            int i = 0;
            while (t.parent != null && i++ < 4) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }
    }
}
