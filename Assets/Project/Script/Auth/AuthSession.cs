using System;
using System.Globalization;
using UnityEngine;

/// <summary>
/// The logged-in player, kept across launches. Any system that calls the API
/// gets the token from here — ApiClient attaches it automatically.
///
/// Stored in PlayerPrefs, which on Windows is the registry in plain text.
/// Normal for a game session token, but never store the password here.
/// </summary>
public static class AuthSession
{
    private const string GenerationKey = "lumi.auth.generation";
    public static long Generation => launched != null ? launched.generation :
        long.TryParse(PlayerPrefs.GetString(GenerationKey, ""), out long value) ? value : 0;

    private const string TokenKey = "lumi.auth.token";
    private const string PlayerIdKey = "lumi.auth.playerId";
    private const string UsernameKey = "lumi.auth.username";
    private const string DisplayNameKey = "lumi.auth.displayName";
    private const string ExpiresAtKey = "lumi.auth.expiresAt";

    // Treat the token as expired a little early, so a request never leaves
    // with a token that dies in flight.
    private static readonly TimeSpan ExpirySkew = TimeSpan.FromSeconds(60);

    // A launcher session never overwrites the player's standalone login.
    private static AuthResponse launched;
    internal static void BeginLaunch() => launched = new AuthResponse();
    internal static void ResetLaunch() => launched = null;
    public static string AccessToken => launched != null ? launched.accessToken ?? "" : PlayerPrefs.GetString(TokenKey, "");
    public static string PlayerId => launched != null ? launched.playerId ?? "" : PlayerPrefs.GetString(PlayerIdKey, "");
    public static string Username => launched != null ? launched.username ?? "" : PlayerPrefs.GetString(UsernameKey, "");
    public static string DisplayName => launched != null ? launched.displayName ?? "" : PlayerPrefs.GetString(DisplayNameKey, "");

    public static bool IsLoggedIn
    {
        get
        {
            if (string.IsNullOrEmpty(AccessToken))
                return false;

            // InvariantCulture matters: on a Vietnamese Windows locale the default
            // culture can misread an ISO timestamp.
            bool parsed = DateTimeOffset.TryParse(
                launched != null ? launched.expiresAt : PlayerPrefs.GetString(ExpiresAtKey, ""),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal,
                out DateTimeOffset expiresAt);

            if (!parsed)
                return false;

            return DateTimeOffset.UtcNow < expiresAt - ExpirySkew;
        }
    }

    /// <summary>
    /// Raised just before the account changes (login as a different player, or log out),
    /// while PlayerId still names the old account, so per-account state can be flushed and dropped.
    /// </summary>
    public static event Action AccountChanging;

    public static void Save(AuthResponse response)
    {
        if (response == null || string.IsNullOrEmpty(response.accessToken))
        {
            Debug.LogWarning("AuthSession: refusing to save an empty auth response.");
            return;
        }

        if (AccessToken != response.accessToken)
        {
            GameSession.Reset();
            AccountChanging?.Invoke();
        }

        if (launched != null) { launched = response; return; }
        PlayerPrefs.SetString(GenerationKey, response.generation.ToString(CultureInfo.InvariantCulture));
        PlayerPrefs.SetString(TokenKey, response.accessToken);
        PlayerPrefs.SetString(PlayerIdKey, response.playerId ?? "");
        PlayerPrefs.SetString(UsernameKey, response.username ?? "");
        PlayerPrefs.SetString(DisplayNameKey, response.displayName ?? "");
        PlayerPrefs.SetString(ExpiresAtKey, response.expiresAt ?? "");
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Forgets the session but keeps the username, so the login form can
    /// prefill it next time.
    /// </summary>
    public static void LogOut()
    {
        GameSession.Reset();
        if (!string.IsNullOrEmpty(PlayerId)) AccountChanging?.Invoke();

        if (launched != null)
        {
            launched = new AuthResponse { username = Username };
            LauncherLogin.ReleaseServer();
            return;
        }
        PlayerPrefs.DeleteKey(GenerationKey);
        PlayerPrefs.DeleteKey(TokenKey);
        PlayerPrefs.DeleteKey(PlayerIdKey);
        PlayerPrefs.DeleteKey(DisplayNameKey);
        PlayerPrefs.DeleteKey(ExpiresAtKey);
        PlayerPrefs.Save();
    }
}
