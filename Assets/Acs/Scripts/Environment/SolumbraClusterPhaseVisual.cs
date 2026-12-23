using System;
using System.Collections.Generic;
using LumiWorld.Acs.TimeSystem;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Runtime Active / Dormant phase visual controller for placed Island 5 (Solumbra) biomes.
    /// Each placed biome owns a fixed visual affinity (Day or Night) locked via _NightBlend (0 or 1),
    /// and smoothly transitions _DormantBlend (0 = Active radiant, 1 = Dormant slumber) following
    /// GlobalDayNightRuntime.NightBlend without swapping meshes or mutating shared materials.
    /// </summary>
    [ExecuteAlways]
    public sealed class SolumbraClusterPhaseVisual : MonoBehaviour
    {
        private static readonly int NightBlendId = Shader.PropertyToID("_NightBlend");
        private static readonly int DormantBlendId = Shader.PropertyToID("_DormantBlend");

        [SerializeField] private DayNightPhase activePhase = DayNightPhase.Day;
        [SerializeField] private Renderer[] phaseBoundRenderers;
        [SerializeField] private Light[] phaseAccentLights;
        [SerializeField] private float[] accentLightPeakIntensities;

        private MaterialPropertyBlock mpb;
        private GlobalDayNightRuntime dayNight;
        private float currentDormantBlend = -1f;

        public DayNightPhase ActivePhase => activePhase;
        public float DormantBlend => currentDormantBlend < 0f ? 0f : currentDormantBlend;
        public bool IsCurrentlyActive => DormantBlend < 0.5f;

        public event Action<bool> ActiveStateChanged;
        private bool lastReportedActive = true;

        public void Configure(
            DayNightPhase targetPhase,
            Renderer[] renderers,
            Light[] accentLights,
            float[] peakIntensities)
        {
            activePhase = targetPhase;
            phaseBoundRenderers = renderers;
            phaseAccentLights = accentLights;
            accentLightPeakIntensities = peakIntensities;
            currentDormantBlend = -1f;
            bool rebuild = ambient != null;
            ambient?.Dispose();
            ApplyVisualState(ComputeDormantBlend(), force: true);
            if (rebuild) ambient = new SolumbraBiomeAmbientVfx(this);
        }

        private void OnEnable()
        {
            if (phaseBoundRenderers == null || phaseBoundRenderers.Length == 0)
            {
                phaseBoundRenderers = SolumbraPhasePreviewController.CollectSolumbraRenderers(transform);
            }

            if (Application.isPlaying)
            {
                dayNight = GlobalDayNightRuntime.Instance;
                if (dayNight != null)
                {
                    dayNight.NightBlendChanged -= OnNightBlendChanged;
                    dayNight.NightBlendChanged += OnNightBlendChanged;
                    dayNight.PhaseChanged -= OnPhaseChanged;
                    dayNight.PhaseChanged += OnPhaseChanged;
                }
            }

            ApplyVisualState(ComputeDormantBlend(), force: true);
            if (Application.isPlaying && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                ambient = new SolumbraBiomeAmbientVfx(this);
        }

        private SolumbraBiomeAmbientVfx ambient;

        private void OnDisable()
        {
            ambient?.Dispose();
            ambient = null;
            if (dayNight != null)
            {
                dayNight.NightBlendChanged -= OnNightBlendChanged;
                dayNight.PhaseChanged -= OnPhaseChanged;
                dayNight = null;
            }
        }

        private void OnPhaseChanged(DayNightPhase previous, DayNightPhase current, bool manual)
        {
            ApplyVisualState(ComputeDormantBlend(), force: false);
        }

        private void OnNightBlendChanged(float nightBlend)
        {
            ApplyVisualState(ComputeDormantBlend(nightBlend), force: false);
        }

        private float ComputeDormantBlend()
        {
            if (!Application.isPlaying) return 0f;
            if (dayNight == null) dayNight = GlobalDayNightRuntime.Instance;
            if (dayNight == null) return 0f;
            return ComputeDormantBlend(dayNight.NightBlend);
        }

        private float ComputeDormantBlend(float globalNightBlend)
        {
            float clamped = Mathf.Clamp01(globalNightBlend);
            return activePhase == DayNightPhase.Night ? (1f - clamped) : clamped;
        }

        public void ApplyVisualState(float dormantBlend, bool force = false)
        {
            float clampedDormant = Mathf.Clamp01(dormantBlend);
            if (!force && currentDormantBlend >= 0f && Mathf.Abs(currentDormantBlend - clampedDormant) < 0.0005f)
                return;

            currentDormantBlend = clampedDormant;
            float fixedNightBlend = activePhase == DayNightPhase.Night ? 1f : 0f;
            mpb ??= new MaterialPropertyBlock();

            if (phaseBoundRenderers != null)
            {
                for (int i = 0; i < phaseBoundRenderers.Length; i++)
                {
                    Renderer r = phaseBoundRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(mpb);
                    mpb.SetFloat(NightBlendId, fixedNightBlend);
                    mpb.SetFloat(DormantBlendId, clampedDormant);
                    r.SetPropertyBlock(mpb);
                }
            }

            if (phaseAccentLights != null)
            {
                float activeFactor = 1f - clampedDormant;
                for (int i = 0; i < phaseAccentLights.Length; i++)
                {
                    Light l = phaseAccentLights[i];
                    if (l == null) continue;
                    float peak = (accentLightPeakIntensities != null && i < accentLightPeakIntensities.Length)
                        ? accentLightPeakIntensities[i]
                        : 2.2f;
                    float intensity = peak * activeFactor;
                    l.intensity = intensity;
                    l.enabled = intensity > 0.01f;
                }
            }

            bool nowActive = clampedDormant < 0.5f;
            if (force || nowActive != lastReportedActive)
            {
                lastReportedActive = nowActive;
                ActiveStateChanged?.Invoke(nowActive);
            }
        }
    }
}
