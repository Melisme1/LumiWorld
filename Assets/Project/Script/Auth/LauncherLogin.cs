using System;
using System.Collections;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

internal static class LauncherLogin
{
    [Serializable] private sealed class Request { public string ticket; }
    private static string pipe;
    internal static bool Pending => pipe != null;
    internal static bool UseServer { get; private set; }
    internal static string TestServer { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        AuthSession.ResetLaunch();
        pipe = TestServer = null;
        UseServer = false;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
#if UNITY_EDITOR
        if (Application.isBatchMode && Environment.GetEnvironmentVariable("LUMI_EDITOR_LOGIN_QA") == "1")
        {
            TestServer = "http://127.0.0.1:18084";
            UseServer = true;
            if (Application.companyName != "LumiSessionLab" || Application.productName != "S2QA" ||
                Environment.GetEnvironmentVariable("S2_PERSIST") != "1")
                AuthSession.BeginLaunch();
        }
#endif
        var name = Environment.GetEnvironmentVariable("LUMIWORLD_LOGIN_PIPE");
        if (string.IsNullOrEmpty(name)) return;
        Environment.SetEnvironmentVariable("LUMIWORLD_LOGIN_PIPE", null);
        if (!name.StartsWith("LumiWorld-", StringComparison.Ordinal) ||
            !Guid.TryParseExact(name.Substring(10), "N", out _)) return;
        pipe = name;
        UseServer = true;
        AuthSession.BeginLaunch();
#endif
    }

#if UNITY_EDITOR
    internal static void SimulateDisconnect(bool offline)
    {
        if (Application.isBatchMode && TestServer != null && Application.productName == "S2QA")
            TestServer = offline ? "http://127.0.0.1:0" : "http://127.0.0.1:18084";
    }
#endif

    internal static void ReleaseServer()
    {
        if (TestServer == null) UseServer = false;
    }

    internal static IEnumerator Exchange()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        string name = pipe;
        var read = Task.Run(() =>
        {
            using (var stream = new System.IO.Pipes.NamedPipeClientStream(".", name,
                System.IO.Pipes.PipeDirection.In, System.IO.Pipes.PipeOptions.None,
                System.Security.Principal.TokenImpersonationLevel.Identification))
            {
                stream.Connect(5000);
                var bytes = new byte[64];
                for (int n = 0; n < bytes.Length;)
                {
                    int count = stream.Read(bytes, n, bytes.Length - n);
                    if (count == 0) throw new EndOfStreamException();
                    n += count;
                }
                return Encoding.ASCII.GetString(bytes);
            }
        });
        float until = Time.realtimeSinceStartup + 25f;
        while (!read.IsCompleted && Time.realtimeSinceStartup < until) yield return null;
        if (read.Status == TaskStatus.RanToCompletion)
        {
            AuthResponse pending = null;
            yield return ApiClient.Post<Request, AuthResponse>("/api/v1/auth/launcher/exchange",
                new Request { ticket = read.Result }, false, r => pending = r, _ => { });
            if (pending != null) yield return GameSession.Acquire(pending, SessionGuard.Notice);
        }
        else if (read.IsFaulted) Debug.LogWarning("Launcher pipe unavailable: " + read.Exception.GetBaseException().GetType().Name);
        pipe = null;
        if (!AuthSession.IsLoggedIn) ReleaseServer();
#endif
        yield break;
    }
}
