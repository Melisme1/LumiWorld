#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections;
using System.Reflection;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

public sealed class LauncherPlayCheck : MonoBehaviour
{
    const string Local = "http://127.0.0.1:18083";
    static bool Enabled => Application.isBatchMode && Environment.GetEnvironmentVariable("LUMI_EDITOR_LOGIN_QA")=="1"
        && Environment.GetCommandLineArgs().Contains("LauncherPlayCheck.Begin");
    public static void Begin()
    {
        if(!Enabled)throw new InvalidOperationException("Editor test only");
        bool direct=string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LUMIWORLD_LOGIN_PIPE"));
        EditorSceneManager.OpenScene(direct?"Assets/Scenes/Login.unity":"Assets/Scenes/MainMenu.unity");
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if(!Enabled)return;
        var go=new GameObject("LauncherPlayCheck");
        DontDestroyOnLoad(go);
        go.AddComponent<LauncherPlayCheck>();
    }
    [Serializable] class Profile { public string playerId=""; public string username=""; }
    static T Field<T>(object o,string name)=>(T)o.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(o);
    static void End(bool ok,string note)
    {
        File.WriteAllText(Environment.GetEnvironmentVariable("LUMI_EDITOR_LOGIN_RESULT"),(ok?"PASS ":"FAIL ")+note);
        EditorApplication.Exit(ok?0:1);
    }
    IEnumerator Start()
    {
        if(Environment.GetEnvironmentVariable("LUMI_EDITOR_EXPECT_FALLBACK")=="1")
        {
            var deadline=Time.realtimeSinceStartup+18f;
            while(SceneManager.GetActiveScene().name!="Login" && Time.realtimeSinceStartup<deadline)yield return null;
            yield return null;
            End(!AuthSession.IsLoggedIn && FindFirstObjectByType<AuthScreen>()!=null,"unavailable pipe -> manual Login, no account selected");
            yield break;
        }
        bool direct=SceneManager.GetActiveScene().name=="Login";
        string expected="LauncherQA";
        if(direct)
        {
            // Isolate this test from the editor user's stored standalone login.
            AuthSession.BeginLaunch();
            yield return null;
            string password=Guid.NewGuid().ToString("N");
            expected="Direct"+Guid.NewGuid().ToString("N").Substring(0,8);
            bool ok=false;
            yield return ApiClient.Post<RegisterRequest,AuthResponse>("/api/v1/auth/register",
                new RegisterRequest {username=expected,password=password,confirmPassword=password,birthYear=2000,acceptTerms=true},
                false,_=>ok=true,_=>{});
            if(!ok){End(false,"QA registration");yield break;}
            var screen=FindFirstObjectByType<AuthScreen>();
            Field<TMP_InputField>(screen,"usernameField").text=expected;
            Field<TMP_InputField>(screen,"passwordField").text=password;
            Field<Button>(screen,"submitButton").onClick.Invoke();
        }
        float until=Time.realtimeSinceStartup+40f;
        while((!AuthSession.IsLoggedIn || SceneManager.GetActiveScene().name!="MainMenu") && Time.realtimeSinceStartup<until)
            yield return null;
        if(!AuthSession.IsLoggedIn || AuthSession.Username!=expected || ApiClient.BaseUrl!=Local)
        {End(false,"expected login in MainMenu, got "+SceneManager.GetActiveScene().name);yield break;}
        bool same=false;
        yield return ApiClient.Get<Profile>("/api/v1/auth/me",true,
            m=>same=m.playerId==AuthSession.PlayerId && m.username==expected,_=>{});
        var menu=FindFirstObjectByType<MainMenuController>();
        var label=Field<TMP_Text>(menu,"accountText");
        yield return new WaitForSecondsRealtime(1);
        End(same && label!=null && label.text.Contains(expected),
            (direct?"direct form":"launcher")+" -> MainMenu account label and authenticated /me");
    }
}
#endif
