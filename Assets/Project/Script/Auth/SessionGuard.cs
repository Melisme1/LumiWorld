using UnityEngine;
using UnityEngine.SceneManagement;

public static class SessionGuard
{
    public const string ExpiredMessage = "Your session expired. Please log in again.";
    public const string ReplacedMessage = "Your game session ended because this account switched to another device.";
    public static bool Blocked { get; private set; }
    private static string pendingMessage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Install()
    {
        pendingMessage = null;
        Blocked = false;
        ApiClient.SessionExpired -= Reject;
        ApiClient.SessionExpired += Reject;
    }

    internal static void Accept() => Blocked = false;
    internal static void Notice(string message) => pendingMessage = message;

    public static string TakeMessage()
    {
        var message = pendingMessage;
        pendingMessage = null;
        return message;
    }

    internal static void Reject(ApiError error)
    {
        if (Blocked) return;
        // Block before AccountChanging, OnDestroy and scene callbacks. No final save after revocation.
        Blocked = true;
        pendingMessage = error?.Code == "GAME_SESSION_REPLACED" ? ReplacedMessage :
            error?.Code == "SAVE_REVIEW" ? "Your local progress is safe. Sign in again to check the cloud save." :
            error?.Code == "ACCOUNT_SUSPENDED" ? "This account has been suspended." : ExpiredMessage;
        GameDialogUI.CloseWithoutAction();
        LoadingScreen.Hide();
        AuthScreen.OpenRegisterNext = false;
        MainMenuController.CancelPendingNewGame();
        AuthSession.LogOut();
        SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded("Login") ? "Login" : "MainMenu");
    }
}
