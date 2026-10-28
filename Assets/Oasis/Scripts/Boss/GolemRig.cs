using System;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// Animación procedural del golem (sin Animator): caminar, levantar brazos, inclinarse,
    /// color de ojos/núcleo y destello al recibir daño.
    /// </summary>
    public class GolemRig : MonoBehaviour
    {
        [Header("Huesos (los rellena GolemBuilder)")]
        public Transform torsoPivot;
        public Transform armL, armR, legL, legR;
        public Transform rockSocket;   // donde aparece la roca al lanzar
        public Renderer[] glowRenderers;
        public Renderer[] bodyRenderers;

        [Header("Animación")]
        [Tooltip("Pasos por segundo cuando camina a velocidad normal.")]
        public float stepsPerSecond = 1.5f;
        public float legSwing = 28f;
        public float armSwing = 16f;

        /// <summary>0 = quieto, 1 = caminando, más de 1 = más rápido.</summary>
        [NonSerialized] public float walk;

        public event Action Footstep;

        float targetArmL, targetArmR, targetLean, sharpness = 8f;
        float curArmL, curArmR, curLean, curWalk, phase, flash;
        Quaternion baseTorso, baseArmL, baseArmR, baseLegL, baseLegR;
        Vector3 basePos;
        MaterialPropertyBlock mpb;
        Material[] glowInstances;
        int lastStepSign = 1;
        bool wasFlashing;

        void Awake()
        {
            basePos = transform.localPosition;
            baseTorso = torsoPivot.localRotation;
            baseArmL = armL.localRotation;
            baseArmR = armR.localRotation;
            baseLegL = legL.localRotation;
            baseLegR = legR.localRotation;
            mpb = new MaterialPropertyBlock();

            // Instancias propias para poder cambiar el color del brillo sin tocar el material original.
            glowInstances = new Material[glowRenderers.Length];
            for (int i = 0; i < glowRenderers.Length; i++)
                glowInstances[i] = glowRenderers[i].material;
        }

        /// <summary>Pose objetivo. Brazos: 0 = colgando, -90 = hacia delante, -170 = sobre la cabeza.</summary>
        public void SetPose(float armLeft, float armRight, float lean, float poseSharpness = 8f)
        {
            targetArmL = armLeft;
            targetArmR = armRight;
            targetLean = lean;
            sharpness = poseSharpness;
        }

        public void SetGlow(Color color, float intensity)
        {
            if (glowInstances == null) return;
            foreach (var m in glowInstances) OasisMaterials.SetGlow(m, color, intensity);
        }

        public void Flash() => flash = 1f;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            float k = 1f - Mathf.Exp(-sharpness * dt);
            curArmL = Mathf.Lerp(curArmL, targetArmL, k);
            curArmR = Mathf.Lerp(curArmR, targetArmR, k);
            curLean = Mathf.Lerp(curLean, targetLean, k);
            curWalk = Mathf.Lerp(curWalk, walk, 1f - Mathf.Exp(-6f * dt));

            float walkAmt = Mathf.Clamp01(curWalk);
            phase += dt * stepsPerSecond * Mathf.Max(curWalk, 0f) * Mathf.PI;
            float s = Mathf.Sin(phase);

            // Pasos (cuando el seno cambia de signo, un pie toca el suelo)
            int sign = s >= 0f ? 1 : -1;
            if (sign != lastStepSign && walkAmt > 0.3f) Footstep?.Invoke();
            lastStepSign = sign;

            legL.localRotation = baseLegL * Quaternion.Euler(s * legSwing * walkAmt, 0f, 0f);
            legR.localRotation = baseLegR * Quaternion.Euler(-s * legSwing * walkAmt, 0f, 0f);
            armL.localRotation = baseArmL * Quaternion.Euler(curArmL - s * armSwing * walkAmt, 0f, -4f);
            armR.localRotation = baseArmR * Quaternion.Euler(curArmR + s * armSwing * walkAmt, 0f, 4f);

            float breathe = Mathf.Sin(Time.time * 1.3f);
            torsoPivot.localRotation = baseTorso * Quaternion.Euler(curLean + breathe * 1.2f, s * 5f * walkAmt, 0f);
            transform.localPosition = basePos + Vector3.up * (-Mathf.Abs(s) * 0.22f * walkAmt + breathe * 0.04f);

            // Destello blanco al recibir daño
            if (flash > 0f || wasFlashing)
            {
                flash = Mathf.MoveTowards(flash, 0f, dt * 6f);
                wasFlashing = flash > 0f;
                Color e = Color.white * (flash * 0.8f);
                foreach (var r in bodyRenderers)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_EmissionColor", e);
                    r.SetPropertyBlock(mpb);
                }
            }
        }
    }
}
