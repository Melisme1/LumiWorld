using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumiWorld.Acs
{
    /// <summary>
    /// Synchronizes child visual flock companions (e.g., Florawisp 3-butterfly swarm,
    /// Koipetal 3-koi school) with the root leader's active Legacy Animation clip at evenly
    /// distributed phase offsets and subtle organic hover/swim drift.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FlockCompanionAnimator : MonoBehaviour
    {
        [Header("Phase & Organic Drift")]
        [SerializeField, Min(0f)] private float crossFadeDuration = 0.27f;
        [SerializeField, Min(0f)] private float verticalBobAmplitude = 0.022f;
        [SerializeField, Min(0f)] private float lateralSwayAmplitude = 0.018f;
        [SerializeField, Min(0f)] private float organicMotionFrequency = 1.65f;

        private sealed class CompanionEntry
        {
            public Animation anim;
            public Transform root;
            public Vector3 baseLocalPos;
            public Quaternion baseLocalRot;
            public float phaseOffset;
            public string lastClip;
        }

        private Animation leaderAnim;
        private readonly List<CompanionEntry> companions = new List<CompanionEntry>();
        private bool initialized;

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void OnEnable()
        {
            InitializeIfNeeded();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            InitializeIfNeeded();
            if (leaderAnim == null || companions.Count == 0) return;

            AnimationState activeLeaderState = FindBestPlayingState(leaderAnim);
            if (activeLeaderState == null || activeLeaderState.clip == null) return;

            string clipName = activeLeaderState.name;
            float leaderNorm = activeLeaderState.normalizedTime;
            float t = Time.time;

            for (int i = 0; i < companions.Count; i++)
            {
                CompanionEntry entry = companions[i];
                if (entry.anim == null) continue;

                AnimationState compState = entry.anim[clipName];
                if (compState != null)
                {
                    compState.wrapMode = activeLeaderState.wrapMode;
                    compState.speed = activeLeaderState.speed;

                    if (entry.lastClip != clipName)
                    {
                        entry.lastClip = clipName;
                        entry.anim.CrossFade(clipName, crossFadeDuration, PlayMode.StopSameLayer);
                    }
                    else if (!entry.anim.IsPlaying(clipName))
                    {
                        entry.anim.Play(clipName);
                    }

                    float shifted = leaderNorm + entry.phaseOffset;
                    compState.normalizedTime = activeLeaderState.wrapMode == WrapMode.Loop
                        ? Mathf.Repeat(shifted, 1f)
                        : Mathf.Clamp01(shifted);
                }

                if (entry.root != null && (verticalBobAmplitude > 0f || lateralSwayAmplitude > 0f))
                {
                    bool isSleeping = clipName.IndexOf("Sleep", StringComparison.OrdinalIgnoreCase) >= 0;
                    float ampScale = isSleeping ? 0.28f : 1f;
                    float freqScale = isSleeping ? 0.60f : 1f;
                    float phaseRad = (t * organicMotionFrequency * freqScale + entry.phaseOffset) * Mathf.PI * 2f;
                    Vector3 offset = new Vector3(
                        Mathf.Sin(phaseRad * 0.75f) * lateralSwayAmplitude * ampScale,
                        Mathf.Sin(phaseRad) * verticalBobAmplitude * ampScale,
                        Mathf.Cos(phaseRad * 0.65f) * lateralSwayAmplitude * 0.5f * ampScale);
                    entry.root.localPosition = entry.baseLocalPos + offset;
                }
            }
        }

        private void InitializeIfNeeded()
        {
            if (initialized) return;
            initialized = true;

            leaderAnim = GetComponent<Animation>();
            if (leaderAnim == null)
            {
                Animation[] all = GetComponentsInChildren<Animation>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].gameObject != gameObject && !IsCompanionChild(all[i].transform))
                    {
                        leaderAnim = all[i];
                        break;
                    }
                }
            }

            companions.Clear();
            Animation[] childAnims = GetComponentsInChildren<Animation>(true);
            var rawList = new List<Animation>();
            for (int i = 0; i < childAnims.Length; i++)
            {
                Animation candidate = childAnims[i];
                if (candidate == null || candidate == leaderAnim) continue;
                if (candidate.gameObject == gameObject) continue;
                rawList.Add(candidate);
            }

            int total = rawList.Count;
            for (int i = 0; i < total; i++)
            {
                Animation ca = rawList[i];
                ca.cullingType = AnimationCullingType.AlwaysAnimate;
                companions.Add(new CompanionEntry
                {
                    anim = ca,
                    root = ca.transform,
                    baseLocalPos = ca.transform.localPosition,
                    baseLocalRot = ca.transform.localRotation,
                    phaseOffset = (i + 1f) / (total + 1f),
                    lastClip = string.Empty
                });
            }
        }

        private bool IsCompanionChild(Transform t)
        {
            while (t != null && t != transform)
            {
                if (t.name.IndexOf("Companion", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                t = t.parent;
            }
            return false;
        }

        private static AnimationState FindBestPlayingState(Animation anim)
        {
            AnimationState best = null;
            float bestScore = -1f;
            foreach (AnimationState state in anim)
            {
                if (state == null || !state.enabled || state.clip == null) continue;
                float score = state.weight > 0f ? state.weight : 0.001f;
                if (anim.IsPlaying(state.name) && score > bestScore)
                {
                    bestScore = score;
                    best = state;
                }
            }

            if (best == null && anim.clip != null)
            {
                best = anim[anim.clip.name];
            }

            return best;
        }
    }
}
