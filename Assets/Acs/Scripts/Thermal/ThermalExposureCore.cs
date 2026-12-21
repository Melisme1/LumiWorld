using System;
using System.Collections.Generic;

namespace LumiWorld.Acs.Thermal
{
    /// <summary>
    /// Configuration for tile/zone thermal exposure, chill aura accumulation, and warmth shielding.
    /// Pure C# value container (zero UnityEngine / island / UI dependencies) so it can be reused
    /// across Frostveil chill aura, future cold/heat disasters, and the 4-island Illness Core.
    /// </summary>
    public readonly struct ThermalExposureSettings
    {
        public float ChillExposureRatePerSource { get; }
        public float ChillMaxExposureRate { get; }
        public float ChillDecayRatePerSecond { get; }
        public float ChillThresholdSeconds { get; }
        public float ChilledHarvestSpeedMultiplier { get; }
        public float DefaultWarmthShieldSeconds { get; }

        public ThermalExposureSettings(
            float chillExposureRatePerSource = 1f,
            float chillMaxExposureRate = 2f,
            float chillDecayRatePerSecond = 1.5f,
            float chillThresholdSeconds = 90f,
            float chilledHarvestSpeedMultiplier = 0.75f,
            float defaultWarmthShieldSeconds = 90f)
        {
            ChillExposureRatePerSource = Math.Max(0f, chillExposureRatePerSource);
            ChillMaxExposureRate = Math.Max(ChillExposureRatePerSource, chillMaxExposureRate);
            ChillDecayRatePerSecond = Math.Max(0f, chillDecayRatePerSecond);
            ChillThresholdSeconds = Math.Max(1f, chillThresholdSeconds);
            ChilledHarvestSpeedMultiplier = Clamp01(chilledHarvestSpeedMultiplier);
            DefaultWarmthShieldSeconds = Math.Max(0f, defaultWarmthShieldSeconds);
        }

        public static ThermalExposureSettings Default => new ThermalExposureSettings(1f, 2f, 1.5f, 90f, 0.75f, 90f);

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }

    /// <summary>
    /// Immutable thermal state snapshot for a single tile/zone key.
    /// Read by TileDisasterState, VFX listeners, Biome HUD, and Phase 5C Illness services.
    /// </summary>
    public readonly struct TileThermalSnapshot
    {
        public int ColdSourceCount { get; }
        public float ChillIntensity { get; }
        public float ExposureSeconds { get; }
        public float ExposureRatio { get; }
        public float WarmthShieldRemainingSeconds { get; }

        public bool IsColdExposed => ColdSourceCount > 0;
        public bool IsWarmthShielded => WarmthShieldRemainingSeconds > 0f;
        public bool IsChilled => ColdSourceCount > 0 && !IsWarmthShielded;
        public bool IsOverExposureThreshold => ExposureRatio >= 1f && !IsWarmthShielded;

        public TileThermalSnapshot(
            int coldSourceCount,
            float chillIntensity,
            float exposureSeconds,
            float exposureRatio,
            float warmthShieldRemainingSeconds)
        {
            ColdSourceCount = Math.Max(0, coldSourceCount);
            ChillIntensity = Clamp01(chillIntensity);
            ExposureSeconds = Math.Max(0f, exposureSeconds);
            ExposureRatio = Clamp01(exposureRatio);
            WarmthShieldRemainingSeconds = Math.Max(0f, warmthShieldRemainingSeconds);
        }

        public static TileThermalSnapshot Neutral => new TileThermalSnapshot(0, 0f, 0f, 0f, 0f);

        private static float Clamp01(float value)
        {
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }

    /// <summary>
    /// Serializable flat record for persisting non-neutral thermal timers without coupling to Unity types.
    /// </summary>
    public readonly struct ThermalEntryRecord<TKey>
    {
        public TKey Key { get; }
        public float ExposureSeconds { get; }
        public float WarmthShieldRemainingSeconds { get; }

        public ThermalEntryRecord(TKey key, float exposureSeconds, float warmthShieldRemainingSeconds)
        {
            Key = key;
            ExposureSeconds = Math.Max(0f, exposureSeconds);
            WarmthShieldRemainingSeconds = Math.Max(0f, warmthShieldRemainingSeconds);
        }
    }

    /// <summary>
    /// Reusable pure-C# simulation engine for localized cold sources (e.g., Growing Ice Blocks),
    /// radiating chill aura coverage, exposure accumulation/decay, and temporary warmth shields.
    /// Only advances when Tick(playDeltaSeconds) is explicitly called with positive active play time.
    /// </summary>
    public sealed class ThermalExposureCore<TKey>
    {
        private sealed class Entry
        {
            public int ColdSourceCount;
            public float ExposureSeconds;
            public float WarmthShieldRemainingSeconds;

            public bool IsInert =>
                ColdSourceCount <= 0 &&
                ExposureSeconds <= 0.0001f &&
                WarmthShieldRemainingSeconds <= 0.0001f;
        }

        private readonly Dictionary<TKey, Entry> entries;
        private readonly Dictionary<TKey, int> scratchSourceCounts;
        private readonly List<TKey> scratchKeys;
        private readonly HashSet<TKey> scratchSeenPerSource;
        private ThermalExposureSettings settings;

        public ThermalExposureCore(ThermalExposureSettings? initialSettings = null, IEqualityComparer<TKey> comparer = null)
        {
            settings = initialSettings ?? ThermalExposureSettings.Default;
            entries = new Dictionary<TKey, Entry>(comparer);
            scratchSourceCounts = new Dictionary<TKey, int>(comparer);
            scratchKeys = new List<TKey>(32);
            scratchSeenPerSource = new HashSet<TKey>(comparer);
        }

        public ThermalExposureSettings Settings => settings;

        public void Configure(ThermalExposureSettings newSettings)
        {
            settings = newSettings;
        }

        /// <summary>
        /// Rebuilds active cold source counts across all keys affected by the supplied cold sources
        /// plus optional direct per-key cold weights (e.g. FrostGale/Blizzard/Hailstorm tiles).
        /// Each localized source contributes at most +1 to any affected key.
        /// </summary>
        public void RebuildColdCoverage(
            IEnumerable<TKey> coldSourceKeys,
            Func<TKey, IEnumerable<TKey>> affectedKeysSelector,
            IList<TKey> changedKeysOut = null,
            IReadOnlyDictionary<TKey, int> directKeyColdWeights = null)
        {
            scratchSourceCounts.Clear();

            if (coldSourceKeys != null && affectedKeysSelector != null)
            {
                foreach (TKey sourceKey in coldSourceKeys)
                {
                    IEnumerable<TKey> affected = affectedKeysSelector(sourceKey);
                    if (affected == null) continue;

                    scratchSeenPerSource.Clear();
                    foreach (TKey targetKey in affected)
                    {
                        if (!scratchSeenPerSource.Add(targetKey)) continue;
                        scratchSourceCounts.TryGetValue(targetKey, out int current);
                        scratchSourceCounts[targetKey] = current + 1;
                    }
                }
            }

            if (directKeyColdWeights != null)
            {
                foreach (var pair in directKeyColdWeights)
                {
                    if (pair.Value <= 0) continue;
                    scratchSourceCounts.TryGetValue(pair.Key, out int current);
                    scratchSourceCounts[pair.Key] = current + pair.Value;
                }
            }

            scratchKeys.Clear();
            foreach (TKey key in entries.Keys) scratchKeys.Add(key);
            foreach (TKey key in scratchSourceCounts.Keys)
            {
                if (!entries.ContainsKey(key)) scratchKeys.Add(key);
            }

            for (int i = 0; i < scratchKeys.Count; i++)
            {
                TKey key = scratchKeys[i];
                scratchSourceCounts.TryGetValue(key, out int newCount);

                entries.TryGetValue(key, out Entry existing);
                TileThermalSnapshot before = BuildSnapshot(existing);

                if (existing == null)
                {
                    if (newCount <= 0) continue;
                    existing = new Entry { ColdSourceCount = newCount };
                    entries[key] = existing;
                }
                else
                {
                    existing.ColdSourceCount = newCount;
                }

                TileThermalSnapshot after = BuildSnapshot(existing);
                if (existing.IsInert) entries.Remove(key);

                if (HasSignificantStateChange(before, after))
                    changedKeysOut?.Add(key);
            }
        }

        /// <summary>
        /// Advances exposure accumulation, decay, and warmth shields strictly by positive active play time.
        /// Non-positive delta is ignored (guarantees zero progress when paused or offline).
        /// </summary>
        public void Tick(float playDeltaSeconds, IList<TKey> changedKeysOut = null)
        {
            if (playDeltaSeconds <= 0f || float.IsNaN(playDeltaSeconds) || float.IsInfinity(playDeltaSeconds))
                return;

            if (entries.Count == 0) return;

            scratchKeys.Clear();
            foreach (TKey key in entries.Keys) scratchKeys.Add(key);

            float maxExposure = settings.ChillThresholdSeconds * 2f;

            for (int i = 0; i < scratchKeys.Count; i++)
            {
                TKey key = scratchKeys[i];
                if (!entries.TryGetValue(key, out Entry entry)) continue;

                TileThermalSnapshot before = BuildSnapshot(entry);

                if (entry.WarmthShieldRemainingSeconds > 0f)
                {
                    entry.WarmthShieldRemainingSeconds = Math.Max(0f, entry.WarmthShieldRemainingSeconds - playDeltaSeconds);
                }

                bool shielded = entry.WarmthShieldRemainingSeconds > 0f;
                if (!shielded && entry.ColdSourceCount > 0)
                {
                    float rate = Math.Min(
                        entry.ColdSourceCount * settings.ChillExposureRatePerSource,
                        settings.ChillMaxExposureRate);
                    entry.ExposureSeconds = Math.Min(maxExposure, entry.ExposureSeconds + rate * playDeltaSeconds);
                }
                else if (entry.ExposureSeconds > 0f)
                {
                    entry.ExposureSeconds = Math.Max(0f, entry.ExposureSeconds - settings.ChillDecayRatePerSecond * playDeltaSeconds);
                }

                TileThermalSnapshot after = BuildSnapshot(entry);
                if (entry.IsInert) entries.Remove(key);

                if (HasSignificantStateChange(before, after))
                    changedKeysOut?.Add(key);
            }
        }

        /// <summary>
        /// Applies thermal warmth to the specified keys: resets chill exposure immediately
        /// and grants or refreshes a temporary warmth shield with no overdose penalty.
        /// </summary>
        public void ApplyWarmth(
            IEnumerable<TKey> keys,
            float shieldDurationSeconds = -1f,
            IList<TKey> changedKeysOut = null)
        {
            if (keys == null) return;

            float duration = shieldDurationSeconds < 0f
                ? settings.DefaultWarmthShieldSeconds
                : Math.Max(0f, shieldDurationSeconds);

            scratchSeenPerSource.Clear();
            foreach (TKey key in keys)
            {
                if (!scratchSeenPerSource.Add(key)) continue;

                entries.TryGetValue(key, out Entry entry);
                TileThermalSnapshot before = BuildSnapshot(entry);

                if (entry == null)
                {
                    if (duration <= 0f) continue;
                    entry = new Entry();
                    entries[key] = entry;
                }

                entry.ExposureSeconds = 0f;
                if (duration > entry.WarmthShieldRemainingSeconds)
                    entry.WarmthShieldRemainingSeconds = duration;

                TileThermalSnapshot after = BuildSnapshot(entry);
                if (entry.IsInert) entries.Remove(key);

                if (HasSignificantStateChange(before, after) || before.ExposureSeconds > 0f || duration > 0f)
                    changedKeysOut?.Add(key);
            }
        }

        public bool TryGetState(TKey key, out TileThermalSnapshot snapshot)
        {
            if (entries.TryGetValue(key, out Entry entry))
            {
                snapshot = BuildSnapshot(entry);
                return true;
            }
            snapshot = TileThermalSnapshot.Neutral;
            return false;
        }

        public TileThermalSnapshot GetStateOrNeutral(TKey key)
        {
            return TryGetState(key, out TileThermalSnapshot snapshot) ? snapshot : TileThermalSnapshot.Neutral;
        }

        public float GetHarvestSpeedMultiplier(TKey key)
        {
            return TryGetState(key, out TileThermalSnapshot snapshot) && snapshot.IsChilled
                ? settings.ChilledHarvestSpeedMultiplier
                : 1f;
        }

        public void FillChilledKeys(IList<TKey> destination)
        {
            if (destination == null) return;
            destination.Clear();
            foreach (var pair in entries)
            {
                TileThermalSnapshot snap = BuildSnapshot(pair.Value);
                if (snap.IsChilled) destination.Add(pair.Key);
            }
        }

        public void FillShieldedKeys(IList<TKey> destination)
        {
            if (destination == null) return;
            destination.Clear();
            foreach (var pair in entries)
            {
                if (pair.Value.WarmthShieldRemainingSeconds > 0f) destination.Add(pair.Key);
            }
        }

        public void ExportRecords(IList<ThermalEntryRecord<TKey>> destination)
        {
            if (destination == null) return;
            destination.Clear();
            foreach (var pair in entries)
            {
                Entry e = pair.Value;
                if (e.ExposureSeconds <= 0.0001f && e.WarmthShieldRemainingSeconds <= 0.0001f) continue;
                destination.Add(new ThermalEntryRecord<TKey>(pair.Key, e.ExposureSeconds, e.WarmthShieldRemainingSeconds));
            }
        }

        public void ImportRecords(IEnumerable<ThermalEntryRecord<TKey>> records)
        {
            if (records == null) return;
            foreach (var record in records)
            {
                if (record.ExposureSeconds <= 0.0001f && record.WarmthShieldRemainingSeconds <= 0.0001f) continue;
                if (!entries.TryGetValue(record.Key, out Entry entry))
                {
                    entry = new Entry();
                    entries[record.Key] = entry;
                }
                entry.ExposureSeconds = Math.Max(0f, record.ExposureSeconds);
                entry.WarmthShieldRemainingSeconds = Math.Max(0f, record.WarmthShieldRemainingSeconds);
            }
        }

        public void Clear()
        {
            entries.Clear();
            scratchSourceCounts.Clear();
            scratchKeys.Clear();
            scratchSeenPerSource.Clear();
        }

        private TileThermalSnapshot BuildSnapshot(Entry entry)
        {
            if (entry == null) return TileThermalSnapshot.Neutral;

            bool shielded = entry.WarmthShieldRemainingSeconds > 0f;
            float intensity = 0f;
            if (!shielded && entry.ColdSourceCount > 0)
            {
                // 1 adjacent ice block -> 0.65 intensity; 2+ blocks -> smoothly reaches 1.0.
                intensity = entry.ColdSourceCount == 1
                    ? 0.65f
                    : Math.Min(1f, 0.65f + (entry.ColdSourceCount - 1) * 0.35f);
            }

            float ratio = settings.ChillThresholdSeconds > 0f
                ? entry.ExposureSeconds / settings.ChillThresholdSeconds
                : 0f;

            return new TileThermalSnapshot(
                entry.ColdSourceCount,
                intensity,
                entry.ExposureSeconds,
                ratio,
                entry.WarmthShieldRemainingSeconds);
        }

        private static bool HasSignificantStateChange(TileThermalSnapshot before, TileThermalSnapshot after)
        {
            return before.IsChilled != after.IsChilled ||
                   before.IsWarmthShielded != after.IsWarmthShielded ||
                   before.IsOverExposureThreshold != after.IsOverExposureThreshold ||
                   before.ColdSourceCount != after.ColdSourceCount ||
                   Math.Abs(before.ChillIntensity - after.ChillIntensity) > 0.01f;
        }
    }
}
