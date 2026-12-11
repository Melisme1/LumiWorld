using System;
using System.Collections.Generic;
using UnityEngine;
using LumiWorld.Acs;
using LumiWorld.Acs.TimeSystem;

/// <summary>
/// Runtime state for a building cluster's construction / upgrade lifecycle.
/// Separates timer and operational level state from UI, 3D visuals, and economy rules.
/// Backed by LumiWorld.Acs.TimeSystem.TimerService so pause & offline policies match core time rules.
/// </summary>
[DefaultExecutionOrder(-200)]
public sealed class BuildingConstructionRuntime : MonoBehaviour
{
    private static BuildingConstructionRuntime instance;
    private static bool isQuitting;

    public static bool HasInstance => instance != null && !isQuitting;

    public static BuildingConstructionRuntime Instance
    {
        get
        {
            if (isQuitting) return null;
            if (instance == null && Application.isPlaying)
            {
                instance = FindAnyObjectByType<BuildingConstructionRuntime>();
                if (instance == null)
                {
                    var go = new GameObject("BuildingConstructionRuntime");
                    instance = go.AddComponent<BuildingConstructionRuntime>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    [Serializable]
    public sealed class Entry
    {
        public string clusterKey;
        public string buildingTypeId;
        public string displayName;
        public BuildingFunctionKind functionKind;
        public int completedLevel;
        public int targetLevel;
        public string timerId;
        public float totalDurationSeconds;
        public bool isConstructing;
    }

    public readonly struct CompletionInfo
    {
        public readonly string ClusterKey;
        public readonly string BuildingTypeId;
        public readonly string DisplayName;
        public readonly BuildingFunctionKind FunctionKind;
        public readonly int CompletedLevel;
        public readonly bool WasInitialBuild;

        public CompletionInfo(string clusterKey, string buildingTypeId, string displayName, BuildingFunctionKind functionKind, int completedLevel, bool wasInitialBuild)
        {
            ClusterKey = clusterKey;
            BuildingTypeId = buildingTypeId;
            DisplayName = displayName;
            FunctionKind = functionKind;
            CompletedLevel = completedLevel;
            WasInitialBuild = wasInitialBuild;
        }
    }

    public event Action OnConstructionStateChanged;
    public event Action<CompletionInfo> OnBuildingConstructionCompleted;

    private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
    private readonly List<CompletionInfo> pendingCompletions = new List<CompletionInfo>();
    private readonly List<string> cleanupBuffer = new List<string>();
    private TimerService timers;
    private bool initialized;
    private bool hasSavedState;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        instance = null;
        isQuitting = false;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        isQuitting = false;
        if (transform.parent == null) DontDestroyOnLoad(gameObject);
        EnsureTimers();
    }

    private void OnApplicationQuit() => isQuitting = true;

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void EnsureTimers()
    {
        if (timers != null) return;
        timers = new TimerService(GameTimeRuntime.Instance.Clock);
        initialized = true;
    }

    private void Update()
    {
        if (!initialized) EnsureTimers();
        if (entries.Count == 0) return;

        timers.Tick();
        pendingCompletions.Clear();

        foreach (var kv in entries)
        {
            Entry entry = kv.Value;
            if (entry == null || !entry.isConstructing || string.IsNullOrEmpty(entry.timerId))
                continue;

            if (!timers.Contains(entry.timerId))
            {
                bool wasInitial = entry.completedLevel <= 0;
                entry.completedLevel = Mathf.Max(1, entry.targetLevel);
                entry.isConstructing = false;
                pendingCompletions.Add(new CompletionInfo(
                    entry.clusterKey, entry.buildingTypeId, entry.displayName, entry.functionKind, entry.completedLevel, wasInitial));
                continue;
            }

            TimerRecord rec = timers.Read(entry.timerId);
            if (rec.isCompleted || timers.TryConsumeSignals(entry.timerId, out _))
            {
                bool wasInitial = entry.completedLevel <= 0;
                entry.completedLevel = Mathf.Max(1, entry.targetLevel);
                entry.isConstructing = false;
                timers.Cancel(entry.timerId);
                pendingCompletions.Add(new CompletionInfo(
                    entry.clusterKey, entry.buildingTypeId, entry.displayName, entry.functionKind, entry.completedLevel, wasInitial));
            }
        }

        if (pendingCompletions.Count > 0)
        {
            for (int i = 0; i < pendingCompletions.Count; i++)
            {
                CompletionInfo info = pendingCompletions[i];
                if (SettlementClusterManager.Instance != null)
                {
                    SettlementClusterManager.Instance.OnBuildingConstructionFinished(info.ClusterKey, info.CompletedLevel);
                }
                OnBuildingConstructionCompleted?.Invoke(info);
            }

            WorldSaveSystem.MarkDirty();
            OnConstructionStateChanged?.Invoke();
        }
    }

    public static string MakeTimerId(string clusterKey) => "bld:" + (clusterKey ?? string.Empty);

    public Entry GetEntry(string clusterKey)
    {
        if (string.IsNullOrEmpty(clusterKey)) return null;
        return entries.TryGetValue(clusterKey, out var entry) ? entry : null;
    }

    public bool IsUnderConstruction(string clusterKey)
    {
        return !string.IsNullOrEmpty(clusterKey) &&
               entries.TryGetValue(clusterKey, out var entry) &&
               entry != null &&
               entry.isConstructing;
    }

    public bool IsInitialConstruction(string clusterKey)
    {
        return !string.IsNullOrEmpty(clusterKey) &&
               entries.TryGetValue(clusterKey, out var entry) &&
               entry != null &&
               entry.isConstructing &&
               entry.completedLevel <= 0;
    }

    public int GetEffectiveCompletedLevel(string clusterKey, int fallbackClusterLevel)
    {
        if (!string.IsNullOrEmpty(clusterKey) && entries.TryGetValue(clusterKey, out var entry) && entry != null)
        {
            return Mathf.Max(0, entry.completedLevel);
        }
        return Mathf.Max(1, fallbackClusterLevel);
    }

    public int GetTargetLevel(string clusterKey, int fallbackClusterLevel)
    {
        if (!string.IsNullOrEmpty(clusterKey) && entries.TryGetValue(clusterKey, out var entry) && entry != null)
        {
            return Mathf.Max(1, entry.targetLevel);
        }
        return Mathf.Max(1, fallbackClusterLevel);
    }

    public float GetRemainingSeconds(string clusterKey)
    {
        EnsureTimers();
        Entry entry = GetEntry(clusterKey);
        if (entry == null || !entry.isConstructing || string.IsNullOrEmpty(entry.timerId) || !timers.Contains(entry.timerId))
            return 0f;

        TimerRecord rec = timers.Read(entry.timerId);
        return Mathf.Max(0f, (float)rec.remainingSeconds);
    }

    public float GetProgress01(string clusterKey)
    {
        Entry entry = GetEntry(clusterKey);
        if (entry == null || !entry.isConstructing) return 1f;
        float total = Mathf.Max(0.01f, entry.totalDurationSeconds);
        float rem = GetRemainingSeconds(clusterKey);
        return Mathf.Clamp01(1f - (rem / total));
    }

    public bool HasAnyCompletedBuilding(BuildingFunctionKind functionKind)
    {
        if (SettlementClusterManager.Instance != null)
        {
            var clusters = SettlementClusterManager.Instance.GetAllBuildingClusters();
            for (int i = 0; i < clusters.Count; i++)
            {
                var c = clusters[i];
                if (c == null || c.FunctionKind != functionKind) continue;
                if (GetEffectiveCompletedLevel(c.ClusterKey, c.Level) >= 1)
                    return true;
            }
            return false;
        }

        foreach (var kv in entries)
        {
            var e = kv.Value;
            if (e != null && e.functionKind == functionKind && e.completedLevel >= 1)
                return true;
        }
        return false;
    }

    public int GetHighestCompletedLevel(BuildingFunctionKind functionKind)
    {
        int best = 0;
        if (SettlementClusterManager.Instance != null)
        {
            var clusters = SettlementClusterManager.Instance.GetAllBuildingClusters();
            for (int i = 0; i < clusters.Count; i++)
            {
                var c = clusters[i];
                if (c == null || c.FunctionKind != functionKind) continue;
                int eff = GetEffectiveCompletedLevel(c.ClusterKey, c.Level);
                if (eff > best) best = eff;
            }
            return best;
        }

        foreach (var kv in entries)
        {
            var e = kv.Value;
            if (e != null && e.functionKind == functionKind && e.completedLevel > best)
                best = e.completedLevel;
        }
        return best;
    }

    public int GetHighestCompletedLevel(string buildingTypeId)
    {
        int best = 0;
        if (SettlementClusterManager.Instance != null)
        {
            var clusters = SettlementClusterManager.Instance.GetAllBuildingClusters();
            for (int i = 0; i < clusters.Count; i++)
            {
                var c = clusters[i];
                if (c == null || !string.Equals(c.BuildingTypeId, buildingTypeId, StringComparison.OrdinalIgnoreCase)) continue;
                int eff = GetEffectiveCompletedLevel(c.ClusterKey, c.Level);
                if (eff > best) best = eff;
            }
        }
        return best;
    }

    /// <summary>
    /// Ensures a cluster has a completed baseline entry (used when loading legacy saves without construction records).
    /// </summary>
    public void EnsureCompletedEntry(string clusterKey, string buildingTypeId, string displayName, BuildingFunctionKind functionKind, int level)
    {
        if (string.IsNullOrEmpty(clusterKey)) return;
        if (entries.ContainsKey(clusterKey)) return;

        entries[clusterKey] = new Entry
        {
            clusterKey = clusterKey,
            buildingTypeId = buildingTypeId,
            displayName = displayName,
            functionKind = functionKind,
            completedLevel = Mathf.Max(1, level),
            targetLevel = Mathf.Max(1, level),
            timerId = string.Empty,
            totalDurationSeconds = 0f,
            isConstructing = false
        };
    }

    /// <summary>
    /// Starts or replaces a construction/upgrade countdown for the given building cluster.
    /// Offline policy is always Advance so builds continue while away, while pause freezes in-session.
    /// </summary>
    public void StartConstruction(
        string clusterKey,
        string buildingTypeId,
        string displayName,
        BuildingFunctionKind functionKind,
        int completedLevelBefore,
        int targetLevel,
        float durationSeconds)
    {
        if (string.IsNullOrEmpty(clusterKey)) return;
        EnsureTimers();

        string timerId = MakeTimerId(clusterKey);
        if (timers.Contains(timerId)) timers.Cancel(timerId);

        int safeTarget = Mathf.Max(1, targetLevel);
        int safeCompleted = Mathf.Clamp(completedLevelBefore, 0, safeTarget - 1);

        if (durationSeconds <= 0.01f)
        {
            entries[clusterKey] = new Entry
            {
                clusterKey = clusterKey,
                buildingTypeId = buildingTypeId,
                displayName = displayName,
                functionKind = functionKind,
                completedLevel = safeTarget,
                targetLevel = safeTarget,
                timerId = string.Empty,
                totalDurationSeconds = 0f,
                isConstructing = false
            };

            OnBuildingConstructionCompleted?.Invoke(new CompletionInfo(
                clusterKey, buildingTypeId, displayName, functionKind, safeTarget, safeCompleted <= 0));
            OnConstructionStateChanged?.Invoke();
            WorldSaveSystem.MarkDirty();
            return;
        }

        timers.StartCountdown(timerId, durationSeconds, OfflineTimerPolicy.Advance);
        entries[clusterKey] = new Entry
        {
            clusterKey = clusterKey,
            buildingTypeId = buildingTypeId,
            displayName = displayName,
            functionKind = functionKind,
            completedLevel = safeCompleted,
            targetLevel = safeTarget,
            timerId = timerId,
            totalDurationSeconds = durationSeconds,
            isConstructing = true
        };

        WorldSaveSystem.MarkDirty();
        OnConstructionStateChanged?.Invoke();
    }

    /// <summary>
    /// Handles merging of ClusterExpansion keys when placing an adjacent tile:
    /// preserves the highest operational CompletedLevel among merged clusters and begins construction for the new target level.
    /// </summary>
    public void BeginClusterExpansionConstruction(
        IReadOnlyList<string> previousKeys,
        string newClusterKey,
        string buildingTypeId,
        string displayName,
        BuildingFunctionKind functionKind,
        int newTargetLevel,
        float durationSeconds)
    {
        if (string.IsNullOrEmpty(newClusterKey)) return;
        EnsureTimers();

        int maxCompleted = 0;
        if (previousKeys != null)
        {
            for (int i = 0; i < previousKeys.Count; i++)
            {
                string prev = previousKeys[i];
                if (string.IsNullOrEmpty(prev)) continue;
                if (entries.TryGetValue(prev, out Entry oldEntry) && oldEntry != null)
                {
                    if (oldEntry.completedLevel > maxCompleted) maxCompleted = oldEntry.completedLevel;
                    if (!string.IsNullOrEmpty(oldEntry.timerId)) timers.Cancel(oldEntry.timerId);
                    if (!string.Equals(prev, newClusterKey, StringComparison.Ordinal))
                        entries.Remove(prev);
                }
            }
        }

        if (entries.TryGetValue(newClusterKey, out Entry selfEntry) && selfEntry != null)
        {
            if (selfEntry.completedLevel > maxCompleted) maxCompleted = selfEntry.completedLevel;
            if (!string.IsNullOrEmpty(selfEntry.timerId)) timers.Cancel(selfEntry.timerId);
        }

        StartConstruction(
            newClusterKey,
            buildingTypeId,
            displayName,
            functionKind,
            completedLevelBefore: maxCompleted,
            targetLevel: newTargetLevel,
            durationSeconds: durationSeconds);
    }

    public void PruneClustersNotIn(HashSet<string> validClusterKeys)
    {
        if (validClusterKeys == null) return;
        cleanupBuffer.Clear();
        foreach (var kv in entries)
        {
            if (!validClusterKeys.Contains(kv.Key))
                cleanupBuffer.Add(kv.Key);
        }
        for (int i = 0; i < cleanupBuffer.Count; i++)
        {
            string key = cleanupBuffer[i];
            if (entries.TryGetValue(key, out Entry e) && e != null && !string.IsNullOrEmpty(e.timerId))
                timers?.Cancel(e.timerId);
            entries.Remove(key);
        }
    }

    public void CaptureForSave(BuildingConstructionSaveData data)
    {
        if (data == null) return;
        EnsureTimers();
        timers.Tick();

        data.saved = true;
        data.timerSnapshotJson = TimerSnapshotJson.Serialize(timers.Capture());
        data.records.Clear();

        foreach (var kv in entries)
        {
            Entry e = kv.Value;
            if (e == null || string.IsNullOrEmpty(e.clusterKey)) continue;
            data.records.Add(new BuildingConstructionRecord
            {
                clusterKey = e.clusterKey,
                buildingTypeId = e.buildingTypeId,
                displayName = e.displayName,
                functionKind = (int)e.functionKind,
                completedLevel = e.completedLevel,
                targetLevel = e.targetLevel,
                timerId = e.timerId,
                totalDurationSeconds = e.totalDurationSeconds,
                isConstructing = e.isConstructing
            });
        }
    }

    public void RestoreFromSave(BuildingConstructionSaveData data, double maxOfflineSeconds = 30.0 * 86400.0)
    {
        EnsureTimers();
        entries.Clear();
        timers.Clear();
        hasSavedState = data != null && data.saved;

        if (!hasSavedState)
        {
            // Legacy save without construction section: treat all restored buildings as completed.
            SyncMissingClustersFromWorldAsCompleted();
            OnConstructionStateChanged?.Invoke();
            return;
        }

        if (!string.IsNullOrEmpty(data.timerSnapshotJson))
        {
            try
            {
                TimerSnapshot snap = TimerSnapshotJson.Deserialize(data.timerSnapshotJson);
                if (snap != null && snap.version == TimerSnapshot.CurrentVersion)
                {
                    timers.Restore(snap, Math.Max(0.0, maxOfflineSeconds));
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BuildingConstructionRuntime] Failed to restore timer snapshot: {ex.Message}");
            }
        }

        var offlineCompleted = new List<CompletionInfo>();
        if (data.records != null)
        {
            for (int i = 0; i < data.records.Count; i++)
            {
                var r = data.records[i];
                if (r == null || string.IsNullOrEmpty(r.clusterKey)) continue;

                var entry = new Entry
                {
                    clusterKey = r.clusterKey,
                    buildingTypeId = r.buildingTypeId,
                    displayName = r.displayName,
                    functionKind = (BuildingFunctionKind)r.functionKind,
                    completedLevel = r.completedLevel,
                    targetLevel = Mathf.Max(1, r.targetLevel),
                    timerId = r.timerId,
                    totalDurationSeconds = r.totalDurationSeconds,
                    isConstructing = r.isConstructing
                };

                if (entry.isConstructing)
                {
                    bool finished = string.IsNullOrEmpty(entry.timerId) || !timers.Contains(entry.timerId);
                    if (!finished)
                    {
                        TimerRecord rec = timers.Read(entry.timerId);
                        if (rec.isCompleted || timers.TryConsumeSignals(entry.timerId, out _))
                            finished = true;
                    }

                    if (finished)
                    {
                        bool wasInitial = entry.completedLevel <= 0;
                        entry.completedLevel = Mathf.Max(1, entry.targetLevel);
                        entry.isConstructing = false;
                        if (!string.IsNullOrEmpty(entry.timerId)) timers.Cancel(entry.timerId);
                        offlineCompleted.Add(new CompletionInfo(
                            entry.clusterKey, entry.buildingTypeId, entry.displayName, entry.functionKind, entry.completedLevel, wasInitial));
                    }
                }

                entries[entry.clusterKey] = entry;
            }
        }

        SyncMissingClustersFromWorldAsCompleted();

        for (int i = 0; i < offlineCompleted.Count; i++)
        {
            var info = offlineCompleted[i];
            SettlementClusterManager.Instance?.OnBuildingConstructionFinished(info.ClusterKey, info.CompletedLevel);
            OnBuildingConstructionCompleted?.Invoke(info);
        }

        OnConstructionStateChanged?.Invoke();
    }

    private void SyncMissingClustersFromWorldAsCompleted()
    {
        if (SettlementClusterManager.Instance == null) return;
        var all = SettlementClusterManager.Instance.GetAllBuildingClusters();
        for (int i = 0; i < all.Count; i++)
        {
            var c = all[i];
            if (c == null || string.IsNullOrEmpty(c.ClusterKey)) continue;
            if (!entries.ContainsKey(c.ClusterKey))
            {
                EnsureCompletedEntry(c.ClusterKey, c.BuildingTypeId, c.DisplayName, c.FunctionKind, c.Level);
            }
        }
    }
}
