using System;
using System.Collections;
using System.Globalization;
using UnityEngine;

// A pending login belongs only to this attempt. Persist only the server's active grant.
internal static class GameSession
{
    internal static int Epoch { get; private set; }
    internal static bool Ending { get; private set; }
    internal static bool Verified => !Ending && verified && AuthSession.IsLoggedIn && !SessionGuard.Blocked;
    internal static bool Ready => Verified && worldLoaded;
    internal static bool WorldLoaded => worldLoaded;
    private static bool verified, checking, worldLoaded;
    private static float nextBeat, checkDeadline;
    private static int probe;
    private static int checkVersion;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void Reset()
    {
        Epoch++;
        Ending = checking = worldLoaded = false;
        Recheck();
    }

    internal static void BeginLogout()
    {
        // Old callbacks and the heartbeat must not race the scoped logout response.
        Epoch++;
        Ending = true;
        checking = verified = false;
    }

    internal static void Recheck()
    {
        checkVersion++;
        verified = false;
        nextBeat = 0;
    }

    internal static void WorldReady()
    {
        worldLoaded = true;
        GemWallet.Refresh();
        GemWallet.SyncAchievementRewards();
    }

    internal static bool AllowEconomy(Action<bool, string> done)
    {
        if (Ready && !SaveSync.SavesSuspended) return true;
        done?.Invoke(false, "Reconnect and verify your game session first.");
        return false;
    }

    internal static bool Due => (!checking || Time.realtimeSinceStartup >= checkDeadline) && !Ending && !SessionGuard.Blocked &&
        Time.realtimeSinceStartup >= nextBeat && !string.IsNullOrEmpty(AuthSession.AccessToken);

    internal static IEnumerator Verify(bool force = false)
    {
        if (Ending || SessionGuard.Blocked || string.IsNullOrEmpty(AuthSession.AccessToken)) yield break;
        if (!AuthSession.IsLoggedIn || AuthSession.Generation <= 0)
        {
            SessionGuard.Reject(null);
            yield break;
        }
        int epoch = Epoch;
        if (checking)
        {
            // A scene object running a previous check can disappear while waiting for HTTP.
            while (checking && epoch == Epoch && Time.realtimeSinceStartup < checkDeadline) yield return null;
            if (epoch != Epoch || !checking) yield break;
            verified = false;
        }
        if (!force && !Due) yield break;
        int version = checkVersion;
        int current = ++probe;
        checkDeadline = Time.realtimeSinceStartup + ApiClient.TimeoutSeconds + 2f;
        checking = true;
        try
        {
            AuthResponse reply = null;
            ApiError error = null;
            yield return ApiClient.SessionCall("game/heartbeat", AuthSession.AccessToken, "{}",
                r => reply = r, e => error = e);
            if (epoch != Epoch || current != probe) yield break;
            if (error != null && (error.StatusCode == 401 || error.Code == "ACCOUNT_SUSPENDED" || error.Code == "SESSION_SCOPE"))
            {
                SessionGuard.Reject(error);
                yield break;
            }
            if (version != checkVersion) yield break;
            verified = reply != null && reply.state == "active" && reply.generation == AuthSession.Generation;
            nextBeat = Time.realtimeSinceStartup + (verified ? 30f : 5f);
        }
        finally { if (epoch == Epoch && current == probe) checking = false; }
    }

    [Serializable] private class Confirmation { public string challengeId; }

    internal static IEnumerator Acquire(AuthResponse pending, Action<string> done)
    {
        if (pending == null || string.IsNullOrEmpty(pending.accessToken) || string.IsNullOrEmpty(pending.playerId))
        {
            done("Invalid sign-in response. Please log in again.");
            yield break;
        }

        int epoch = Epoch;
        AuthResponse active = null;
        ApiError error = null;
        string token = pending.accessToken;
        yield return ApiClient.SessionCall("game/start", token, "{}", r => active = r, e => error = e);
        if (epoch != Epoch) yield break;
        if (error?.Code == "GAME_SESSION_ACTIVE" && Guid.TryParse(error.Problem?.challengeId, out _))
        {
            ProblemDetails ask = error.Problem;
            string sync = DateTimeOffset.TryParse(ask.lastSyncAt, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var time) ? time.ToLocalTime().ToString("dd/MM/yyyy HH:mm") : "Unavailable";
            bool? choice = null;
            GameDialogUI.ShowConfirm(
                "This account is playing on " + (ask.deviceLabel ?? "another device") +
                ".\nLast cloud save: " + sync +
                "\nSwitching ends that session. Unsynced progress may be missing here.",
                () => choice = true, () => choice = false, "Switch devices?", "Switch to this device", "Cancel");
            GameDialogUI.FocusCancel();
            float deadline = Time.realtimeSinceStartup + 60f;
            while (choice == null && GameDialogUI.IsAnyOpen && Time.realtimeSinceStartup < deadline)
                yield return null;
            if (epoch != Epoch) yield break;
            if (choice != true)
            {
                if (choice == null) GameDialogUI.CloseWithoutAction();
                yield return ApiClient.SessionCall("logout-current", token, "{}", _ => { }, _ => { });
                done(choice == null ? "The switch request expired. Please log in again." : "Switch cancelled. The other device can keep playing.");
                yield break;
            }
            error = null;
            string json = JsonUtility.ToJson(new Confirmation { challengeId = ask.challengeId });
            yield return ApiClient.SessionCall("game/confirm", token, json, r => active = r, e => error = e);
        }
        if (epoch != Epoch) yield break;
        // Never replay a transfer after an ambiguous response.
        if (error != null && (error.IsNetworkError || error.StatusCode >= 500))
            yield return ApiClient.SessionCall("game/status", token, null, r => active = r, e => error = e);
        if (epoch != Epoch) yield break;
        if (active == null || active.state != "active" || active.generation <= 0 ||
            active.playerId != pending.playerId || string.IsNullOrEmpty(active.accessToken))
        {
            done(error?.Code == "GAME_CONFIRM_STALE"
                ? "That switch request is no longer valid. Please log in again."
                : "Could not verify your game session. Check your connection and log in again.");
            yield break;
        }
        SessionGuard.Accept();
        AuthSession.Save(active);
        verified = true;
        nextBeat = Time.realtimeSinceStartup + 30f;
        done(null);
    }
}
