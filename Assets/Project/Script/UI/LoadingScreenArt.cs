using UnityEngine;

/// <summary>
/// Art used by the loading screen. The asset lives at Resources/LoadingScreenArt so the sprite is
/// included in player builds without a scene reference.
/// </summary>
[CreateAssetMenu(menuName = "LumiWorld/Loading Screen Art", fileName = "LoadingScreenArt")]
public sealed class LoadingScreenArt : ScriptableObject
{
    public const string ResourcePath = "LoadingScreenArt";

    [Tooltip("Full-screen background, scaled to cover the screen.")]
    public Sprite background;

    private static LoadingScreenArt cached;
    private static bool searched;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cached = null;
        searched = false;
    }

    public static Sprite Background => Art != null ? Art.background : null;

    private static LoadingScreenArt Art
    {
        get
        {
            if (!searched)
            {
                cached = Resources.Load<LoadingScreenArt>(ResourcePath);
                searched = true;
            }
            return cached;
        }
    }
}
