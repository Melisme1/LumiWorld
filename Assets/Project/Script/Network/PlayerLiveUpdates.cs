using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// SignalR JSON server-to-client messages, Long Polling transport through the stable website.
// No inventory or save data arrives here. Always reconcile from the authenticated REST API.
internal sealed class PlayerLiveUpdates : MonoBehaviour
{
    private const string Route = "/api/v1/inbox/live";
    private const char Separator = '\u001e';
    [Serializable] private class Negotiation { public string connectionToken; }
    [Serializable] private class Message { public int type; public string target; public string[] arguments; }

    internal static int Offers { get; private set; }
    internal static int Market { get; private set; }
    internal static int Islands { get; private set; }
    internal static int Visited { get; private set; }
    internal static bool Connected { get; private set; }

    private IEnumerator Start()
    {
        while (true)
        {
            while (!GameSession.Ready || SaveSync.SavesSuspended) yield return null;
            int epoch = GameSession.Epoch;
            yield return Connect(epoch);
            Connected = false;
            if (epoch == GameSession.Epoch) yield return new WaitForSecondsRealtime(3);
        }
    }

    private static UnityWebRequest Request(string path, string data = null)
    {
        var req = new UnityWebRequest(ApiClient.BaseUrl + Route + path, data == null ? "GET" : "POST");
        req.downloadHandler = new DownloadHandlerBuffer();
        if (data != null)
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(data));
            req.SetRequestHeader("Content-Type","text/plain;charset=UTF-8");
        }
        req.SetRequestHeader("Authorization","Bearer " + AuthSession.AccessToken);
        req.redirectLimit = 0;
        req.timeout = 20;
        return req;
    }

    private static IEnumerator Send(UnityWebRequest req, int epoch)
    {
        UnityWebRequestAsyncOperation op;
        try { op = req.SendWebRequest(); }
        catch (InvalidOperationException) { yield break; }
        while (!op.isDone)
        {
            if (epoch != GameSession.Epoch || SessionGuard.Blocked || GameSession.Ending)
            {
                req.Abort();
                yield break;
            }
            yield return null;
        }
        if (epoch == GameSession.Epoch && (req.responseCode == 401 || req.responseCode == 403))
            GameSession.Recheck();
    }

    private static T Parse<T>(string text) where T : class
    {
        try { return JsonUtility.FromJson<T>(text); }
        catch (ArgumentException) { return null; }
    }

    private static IEnumerator Connect(int epoch)
    {
        string path;
        using (var negotiate = Request("/negotiate?negotiateVersion=1","{}"))
        {
            yield return Send(negotiate,epoch);
            if (epoch != GameSession.Epoch || negotiate.responseCode != 200) yield break;
            var token = Parse<Negotiation>(negotiate.downloadHandler.text)?.connectionToken;
            if (string.IsNullOrEmpty(token)) yield break;
            path = "?id=" + UnityWebRequest.EscapeURL(token);
        }
        using (var initial = Request(path))
        {
            yield return Send(initial,epoch);
            if (epoch != GameSession.Epoch || initial.responseCode != 200) yield break;
        }
        using (var handshake = Request(path,"{\"protocol\":\"json\",\"version\":1}" + Separator))
        {
            yield return Send(handshake,epoch);
            if (epoch != GameSession.Epoch || handshake.responseCode != 200) yield break;
        }

        float lastPing = Time.realtimeSinceStartup;
        while (epoch == GameSession.Epoch && !GameSession.Ending && !SessionGuard.Blocked)
        {
            using (var poll = Request(path))
            {
                yield return Send(poll,epoch);
                if (epoch != GameSession.Epoch || poll.result != UnityWebRequest.Result.Success ||
                    poll.responseCode != 200) yield break;
                foreach (string frame in poll.downloadHandler.text.Split(Separator))
                {
                    if (frame.Length == 0) continue;
                    if (!Connected)
                    {
                        if (frame != "{}") yield break;
                        Connected = true;
                        Refresh();
                        continue;
                    }
                    var msg = Parse<Message>(frame);
                    if (msg == null || msg.type == 7) yield break;
                    if (msg.type != 1) continue;
                    switch (msg.target)
                    {
                        case "Refresh": Refresh(); break;
                        case "Inbox": Offers++; InboxSync.RequestSync(); break;
                        case "Market": Market++; break;
                        case "Island":
                            Islands++;
                            if (VisitSession.Active && msg.arguments?.Length == 1 &&
                                msg.arguments[0] == VisitSession.OwnerId) Visited++;
                            break;
                    }
                }
            }
            if (Time.realtimeSinceStartup - lastPing >= 10)
            {
                using (var ping = Request(path,"{\"type\":6}" + Separator))
                {
                    yield return Send(ping,epoch);
                    if (ping.responseCode != 200) yield break;
                }
                lastPing = Time.realtimeSinceStartup;
            }
        }
    }

    private static void Refresh()
    {
        Offers++;
        Market++;
        Islands++;
        InboxSync.RequestSync();
    }
}
