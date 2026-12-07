using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Card art for the obstacle hand shown while visiting another island, looked up by disaster kind
/// ("ForestFire", "Cyclone", ...). The asset lives at Resources/VisitObstacleCardArt so the art is
/// included in player builds. A kind without art falls back to the drawn card frame.
/// </summary>
[CreateAssetMenu(menuName = "LumiWorld/Visit Obstacle Card Art", fileName = "VisitObstacleCardArt")]
public sealed class VisitObstacleCardArt : ScriptableObject
{
    public const string ResourcePath = "VisitObstacleCardArt";

    [Serializable]
    public sealed class Entry
    {
        [Tooltip("Disaster kind sent to the server, e.g. ForestFire, Cyclone, Drought, BarrenLand, Obstacle.")]
        public string kind;
        public Sprite art;
    }

    [SerializeField] private List<Entry> entries = new List<Entry>();

    private static VisitObstacleCardArt cached;
    private static bool searched;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cached = null;
        searched = false;
    }

    public static Sprite Find(string kind)
    {
        if (!searched)
        {
            cached = Resources.Load<VisitObstacleCardArt>(ResourcePath);
            searched = true;
        }
        if (cached == null || string.IsNullOrWhiteSpace(kind)) return null;

        string key = kind.Trim();
        foreach (Entry entry in cached.entries)
        {
            if (entry != null && entry.art != null &&
                string.Equals(entry.kind, key, StringComparison.OrdinalIgnoreCase))
                return entry.art;
        }
        return null;
    }
}
