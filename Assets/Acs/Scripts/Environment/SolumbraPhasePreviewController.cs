using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Isolated per-cluster Day/Night phase controller for Island 5 (Solumbra).
    /// Drives _NightBlend on Solumbra ground, water, and prop renderers via MaterialPropertyBlock
    /// (zero global DefaultVolumeProfile mutation, 0% impact on Islands 1-4), toggles phase-specific
    /// Day/Night prop groups, and scales isolated local night lights (e.g. ED-01B Moon Orb).
    /// </summary>
    [ExecuteAlways]
    public sealed class SolumbraPhasePreviewController : MonoBehaviour
    {
        private static readonly int NightBlendId = Shader.PropertyToID("_NightBlend");

        [Range(0f, 1f)]
        [SerializeField] private float nightBlend = 0f;

        [SerializeField] private GameObject dayPropsRoot;
        [SerializeField] private GameObject nightPropsRoot;
        [SerializeField] private Light[] nightOnlyLights;
        [SerializeField] private float[] nightLightPeakIntensities;
        [SerializeField] private Renderer[] phaseBoundRenderers;

        private MaterialPropertyBlock _mpb;

        public float NightBlend
        {
            get => nightBlend;
            set
            {
                float clamped = Mathf.Clamp01(value);
                if (!Mathf.Approximately(nightBlend, clamped))
                {
                    nightBlend = clamped;
                    ApplyPhase();
                }
            }
        }

        public void Configure(
            GameObject dayRoot,
            GameObject nightRoot,
            Light[] localNightLights,
            float[] peakIntensities,
            Renderer[] renderers)
        {
            dayPropsRoot = dayRoot;
            nightPropsRoot = nightRoot;
            nightOnlyLights = localNightLights;
            nightLightPeakIntensities = peakIntensities;
            phaseBoundRenderers = renderers;
            ApplyPhase();
        }

        public void ApplyPhase()
        {
            float t = Mathf.Clamp01(nightBlend);

            if (dayPropsRoot != null)
            {
                bool showDay = t < 0.5f;
                if (dayPropsRoot.activeSelf != showDay) dayPropsRoot.SetActive(showDay);
            }

            if (nightPropsRoot != null)
            {
                bool showNight = t >= 0.5f;
                if (nightPropsRoot.activeSelf != showNight) nightPropsRoot.SetActive(showNight);
            }

            if (nightOnlyLights != null)
            {
                for (int i = 0; i < nightOnlyLights.Length; i++)
                {
                    Light l = nightOnlyLights[i];
                    if (l == null) continue;
                    float peak = (nightLightPeakIntensities != null && i < nightLightPeakIntensities.Length)
                        ? nightLightPeakIntensities[i]
                        : 2.2f;
                    float intensity = peak * Mathf.SmoothStep(0.25f, 0.92f, t);
                    l.intensity = intensity;
                    l.enabled = intensity > 0.01f;
                }
            }

            if (phaseBoundRenderers != null && phaseBoundRenderers.Length > 0)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                for (int i = 0; i < phaseBoundRenderers.Length; i++)
                {
                    Renderer r = phaseBoundRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(NightBlendId, t);
                    r.SetPropertyBlock(_mpb);
                }
            }
        }

        private void OnEnable()
        {
            ApplyPhase();
        }

        private void OnValidate()
        {
            ApplyPhase();
        }

        /// <summary>
        /// Helper to collect all renderers beneath this cluster using Solumbra shaders.
        /// </summary>
        public static Renderer[] CollectSolumbraRenderers(Transform root)
        {
            var list = new List<Renderer>();
            if (root == null) return list.ToArray();
            Renderer[] all = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                bool hasSolumbra = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] != null && mats[m].shader != null &&
                        mats[m].shader.name.StartsWith("LumiWorld/Solumbra/"))
                    {
                        hasSolumbra = true;
                        break;
                    }
                }
                if (hasSolumbra) list.Add(r);
            }
            return list.ToArray();
        }
    }
}
