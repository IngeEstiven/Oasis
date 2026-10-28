using System.Collections;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Al cargar la escena prepara poco a poco (un trozo por frame) las texturas procedurales,
    /// los materiales de partículas y los sonidos. Así no hay tirones la primera vez que aparece
    /// un cofre, el Archivista o se usa una habilidad.
    /// </summary>
    public class OasisPrewarm : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            var go = new GameObject("[OasisPrewarm]") { hideFlags = HideFlags.HideInHierarchy };
            go.AddComponent<OasisPrewarm>();
        }

        IEnumerator Start()
        {
            yield return null; // deja que la escena termine de arrancar
            foreach (ProceduralTextures.Kind k in System.Enum.GetValues(typeof(ProceduralTextures.Kind)))
            {
                ProceduralTextures.Albedo(k);
                yield return null;
            }
            var a = ParticleFx.Additive;
            var b = ParticleFx.AlphaBlended;
            yield return null;
            yield return SynthAudio.PrewarmRoutine();
            Destroy(gameObject);
        }
    }
}
