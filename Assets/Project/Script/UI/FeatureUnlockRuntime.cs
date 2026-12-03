using System;
using System.Collections.Generic;
using UnityEngine;

public enum GameFeatureId
{
    AutoFeeding = 0,
    CreationLab = 1
}

public readonly struct FeatureUnlockAnnouncement
{
    public readonly GameFeatureId Feature;
    public readonly string Title;
    public readonly string Subtitle;
    public readonly string GlyphId;

    public FeatureUnlockAnnouncement(GameFeatureId feature, string title, string subtitle, string glyphId)
    {
        Feature = feature;
        Title = title;
        Subtitle = subtitle;
        GlyphId = glyphId;
    }
}

public readonly struct BuildingUpgradeAnnouncement
{
    public readonly string LockToken;
    public readonly BuildingFunctionKind FunctionKind;
    public readonly int NewLevel;
    public readonly string Title;
    public readonly string Subtitle;
    public readonly string GlyphId;

    public BuildingUpgradeAnnouncement(
        string lockToken,
        BuildingFunctionKind functionKind,
        int newLevel,
        string title,
        string subtitle,
        string glyphId)
    {
        LockToken = lockToken;
        FunctionKind = functionKind;
        NewLevel = newLevel;
        Title = title;
        Subtitle = subtitle;
        GlyphId = glyphId;
    }
}

/// <summary>
/// Tracks which major HUD gameplay features are locked or unlocked based on world building milestones.
/// Fires OnFeatureUnlocked exactly when a player newly unlocks a feature so HUD can present the unlock effect.
/// Designed cleanly to support future gated HUD tools and progression milestones.
/// </summary>
[DefaultExecutionOrder(-150)]
public sealed class FeatureUnlockRuntime : MonoBehaviour
{
    private static FeatureUnlockRuntime instance;
    private static bool isQuitting;

    public static bool HasInstance => instance != null && !isQuitting;

    public static FeatureUnlockRuntime Instance
    {
        get
        {
            if (isQuitting) return null;
            if (instance == null && Application.isPlaying)
            {
                instance = FindAnyObjectByType<FeatureUnlockRuntime>();
                if (instance == null)
                {
                    var go = new GameObject("FeatureUnlockRuntime");
                    instance = go.AddComponent<FeatureUnlockRuntime>();
                    DontDestroyOnLoad(go);
                }
            }
            return instance;
        }
    }

    public event Action OnFeatureLocksChanged;
    public event Action<FeatureUnlockAnnouncement> OnFeatureUnlocked;
    public event Action<BuildingUpgradeAnnouncement> OnBuildingUpgraded;

    private readonly HashSet<GameFeatureId> unlocked = new HashSet<GameFeatureId>();
    private readonly HashSet<GameFeatureId> pendingUnlockCeremonies = new HashSet<GameFeatureId>();
    private readonly HashSet<string> activeCeremonyTokens = new HashSet<string>(StringComparer.Ordinal);
    private bool subscribed;

    public bool IsUnlockSequenceActive => pendingUnlockCeremonies.Count > 0 || activeCeremonyTokens.Count > 0;
    public bool IsPendingCeremony(GameFeatureId feature) => pendingUnlockCeremonies.Contains(feature);

    public void BeginUnlockCeremony(GameFeatureId feature)
    {
        if (pendingUnlockCeremonies.Add(feature))
        {
            OnFeatureLocksChanged?.Invoke();
        }
    }

    public void EndUnlockCeremony(GameFeatureId feature)
    {
        if (pendingUnlockCeremonies.Remove(feature))
        {
            OnFeatureLocksChanged?.Invoke();
        }
    }

    public void BeginCeremonyToken(string token)
    {
        if (!string.IsNullOrEmpty(token)) activeCeremonyTokens.Add(token);
    }

    public void EndCeremonyToken(string token)
    {
        if (!string.IsNullOrEmpty(token)) activeCeremonyTokens.Remove(token);
    }

    public void ClearPendingCeremonies()
    {
        bool hadFeatures = pendingUnlockCeremonies.Count > 0;
        pendingUnlockCeremonies.Clear();
        activeCeremonyTokens.Clear();
        if (hadFeatures)
            OnFeatureLocksChanged?.Invoke();
    }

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
        EnsureSubscribed();
    }

    private void Start()
    {
        EnsureSubscribed();
        EvaluateCompletedBuildings(notifyUnlock: false);
    }

    private void OnApplicationQuit() => isQuitting = true;

    private void OnDestroy()
    {
        if (subscribed && BuildingConstructionRuntime.HasInstance)
        {
            BuildingConstructionRuntime.Instance.OnBuildingConstructionCompleted -= HandleBuildingCompleted;
            BuildingConstructionRuntime.Instance.OnConstructionStateChanged -= HandleConstructionStateChanged;
        }
        if (instance == this) instance = null;
    }

    private void EnsureSubscribed()
    {
        if (subscribed || !Application.isPlaying) return;
        var bcr = BuildingConstructionRuntime.Instance;
        if (bcr == null) return;
        bcr.OnBuildingConstructionCompleted -= HandleBuildingCompleted;
        bcr.OnBuildingConstructionCompleted += HandleBuildingCompleted;
        bcr.OnConstructionStateChanged -= HandleConstructionStateChanged;
        bcr.OnConstructionStateChanged += HandleConstructionStateChanged;
        subscribed = true;
    }

    public bool IsUnlocked(GameFeatureId feature)
    {
        // Keep feature locked until its completion/unlock presentation finishes.
        if (pendingUnlockCeremonies.Contains(feature)) return false;
        if (unlocked.Contains(feature)) return true;

        BuildingFunctionKind requiredKind = GetRequiredBuildingKind(feature);
        if (requiredKind == BuildingFunctionKind.None) return true;

        var bcr = BuildingConstructionRuntime.HasInstance ? BuildingConstructionRuntime.Instance : null;
        if (bcr != null && bcr.HasAnyCompletedBuilding(requiredKind))
        {
            return true;
        }
        return false;
    }

    public static BuildingFunctionKind GetRequiredBuildingKind(GameFeatureId feature)
    {
        switch (feature)
        {
            case GameFeatureId.AutoFeeding: return BuildingFunctionKind.AutoFeeding;
            case GameFeatureId.CreationLab: return BuildingFunctionKind.Breeding;
            default: return BuildingFunctionKind.None;
        }
    }

    public static string GetLockTooltip(GameFeatureId feature)
    {
        switch (feature)
        {
            case GameFeatureId.AutoFeeding:
                return "Locked — Build a Granary Post";
            case GameFeatureId.CreationLab:
                return "Locked — Build a Breeding Tower";
            default:
                return "Locked";
        }
    }

    public static string GetLockedMessage(GameFeatureId feature)
    {
        switch (feature)
        {
            case GameFeatureId.AutoFeeding:
                return "Auto Feeding is locked. Place and finish building your first Granary Post to unlock it!";
            case GameFeatureId.CreationLab:
                return "Creation Lab is locked. Buy and finish building a Breeding Tower from the Card Shop to unlock it!";
            default:
                return "This feature is currently locked.";
        }
    }

    public static FeatureUnlockAnnouncement GetAnnouncement(GameFeatureId feature)
    {
        switch (feature)
        {
            case GameFeatureId.AutoFeeding:
                return new FeatureUnlockAnnouncement(
                    GameFeatureId.AutoFeeding,
                    "Auto Feeding Unlocked!",
                    "Granary Posts can now feed nearby habitats automatically.",
                    "G-06");
            case GameFeatureId.CreationLab:
                return new FeatureUnlockAnnouncement(
                    GameFeatureId.CreationLab,
                    "Creation Lab Unlocked!",
                    "Your Breeding Tower is ready to fuse new creatures.",
                    "G-07");
            default:
                return new FeatureUnlockAnnouncement(feature, "Feature Unlocked!", string.Empty, "G-12");
        }
    }

    private void HandleBuildingCompleted(BuildingConstructionRuntime.CompletionInfo info)
    {
        if (info.CompletedLevel < 1) return;

        bool newlyUnlockedFeature = false;
        if (info.FunctionKind == BuildingFunctionKind.AutoFeeding)
            newlyUnlockedFeature = TryUnlockFeature(GameFeatureId.AutoFeeding, notifyUnlock: true);
        else if (info.FunctionKind == BuildingFunctionKind.Breeding)
            newlyUnlockedFeature = TryUnlockFeature(GameFeatureId.CreationLab, notifyUnlock: true);

        if (!newlyUnlockedFeature && !info.WasInitialBuild && info.CompletedLevel >= 2)
        {
            NotifyBuildingUpgraded(info);
        }
    }

    private void NotifyBuildingUpgraded(BuildingConstructionRuntime.CompletionInfo info)
    {
        if (OnBuildingUpgraded == null) return;

        int lv = Mathf.Max(2, info.CompletedLevel);
        string name = !string.IsNullOrEmpty(info.DisplayName) ? info.DisplayName : "Building";
        string token = $"Upgrade_{info.ClusterKey}_{lv}";
        string glyphId;
        string subtitle;

        if (info.FunctionKind == BuildingFunctionKind.Breeding)
        {
            glyphId = "G-07";
            int chambers = BuildingRules.GetUnlockedBreedingChambers(lv);
            int speedBonus = BuildingRules.GetBreedingSpeedBonusPercent(lv);
            subtitle = $"Chambers: {chambers}/3 unlocked · Breeding Duration -{speedBonus}%";
        }
        else if (info.FunctionKind == BuildingFunctionKind.AutoFeeding)
        {
            glyphId = "G-06";
            int aura = BuildingRules.GetAuraRadius(info.BuildingTypeId, lv);
            int slots = BuildingRules.GetUnlockedFoodSlots(info.BuildingTypeId, lv);
            subtitle = $"Aura Range: {aura} hex · Auto-Feed Slots: {slots}/3";
        }
        else
        {
            glyphId = "G-17";
            subtitle = $"{name} reached Level {lv}!";
        }

        activeCeremonyTokens.Add(token);
        OnBuildingUpgraded?.Invoke(new BuildingUpgradeAnnouncement(
            token,
            info.FunctionKind,
            lv,
            $"{name} · Lv. {lv}",
            subtitle,
            glyphId));
    }

    private void HandleConstructionStateChanged()
    {
        OnFeatureLocksChanged?.Invoke();
    }

    public void EvaluateCompletedBuildings(bool notifyUnlock)
    {
        var bcr = BuildingConstructionRuntime.HasInstance ? BuildingConstructionRuntime.Instance : BuildingConstructionRuntime.Instance;
        if (bcr == null) return;

        if (bcr.HasAnyCompletedBuilding(BuildingFunctionKind.AutoFeeding))
            TryUnlockFeature(GameFeatureId.AutoFeeding, notifyUnlock);
        if (bcr.HasAnyCompletedBuilding(BuildingFunctionKind.Breeding))
            TryUnlockFeature(GameFeatureId.CreationLab, notifyUnlock);

        OnFeatureLocksChanged?.Invoke();
    }

    private bool TryUnlockFeature(GameFeatureId feature, bool notifyUnlock)
    {
        if (!unlocked.Add(feature)) return false;

        bool willPresent = notifyUnlock && OnFeatureUnlocked != null;
        if (willPresent)
        {
            // Lock interactions immediately from the moment construction finishes until presentation ends.
            pendingUnlockCeremonies.Add(feature);
        }

        WorldSaveSystem.MarkDirty();
        OnFeatureLocksChanged?.Invoke();

        if (willPresent)
        {
            OnFeatureUnlocked?.Invoke(GetAnnouncement(feature));
        }
        return true;
    }

    public void CaptureForSave(List<string> savedIds)
    {
        if (savedIds == null) return;
        savedIds.Clear();
        foreach (GameFeatureId id in unlocked)
        {
            savedIds.Add(id.ToString());
        }
    }

    public void RestoreFromSave(List<string> savedIds, bool notifyNewUnlocks)
    {
        EnsureSubscribed();
        unlocked.Clear();
        if (savedIds != null)
        {
            for (int i = 0; i < savedIds.Count; i++)
            {
                if (Enum.TryParse(savedIds[i], true, out GameFeatureId parsed))
                {
                    unlocked.Add(parsed);
                }
            }
        }

        // Silent catch-up for existing completed buildings (legacy saves) vs newly offline-completed builds.
        EvaluateCompletedBuildings(notifyUnlock: notifyNewUnlocks);
    }
}
