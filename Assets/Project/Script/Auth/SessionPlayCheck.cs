#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;

// Run only by Tools/LumiLauncher/Tests SessionPlayTest in the isolated QA copy.
public sealed class SessionPlayCheck : MonoBehaviour
{
    static string Signal => Environment.GetEnvironmentVariable("S2_SIGNAL");
    static bool Enabled => Application.isBatchMode && Application.productName=="S2QA" &&
        Application.companyName=="LumiSessionLab" && Environment.GetEnvironmentVariable("LUMI_EDITOR_LOGIN_QA")=="1"
        && Environment.GetCommandLineArgs().Contains("SessionPlayCheck.Begin") && !string.IsNullOrEmpty(Signal);
    public static void Begin()
    {
        if (!Enabled) throw new InvalidOperationException("QA only");
        EditorSceneManager.OpenScene(Environment.GetEnvironmentVariable("S2_MODE")=="persist"
            ? "Assets/Scenes/Login.unity" : "Assets/Scenes/MainMenu.unity");
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!Enabled) return;
        var go = new GameObject("SessionPlayCheck");
        DontDestroyOnLoad(go);
        go.AddComponent<SessionPlayCheck>();
    }

    private string evidence="";
    private float deadline;
    private string step="launcher prompt";
    static T Field<T>(object o,string name) => (T)o.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(o);
    static void SignalStep(string step) => File.WriteAllText(Signal+"."+step,"");
    static bool Sent(string step) => File.Exists(Signal+"."+step);
    void Update()
    {
        if(deadline>0 && Time.realtimeSinceStartup>deadline) Check(false,"timeout at "+step);
    }
    void Check(bool ok,string description)
    {
        if(!ok)
        {
            File.WriteAllText(Signal+".fail",description);
            EditorApplication.Exit(1);
            throw new InvalidOperationException(description);
        }
        evidence+="PASS "+description+"\n";
        Debug.Log("[Session QA] "+description);
    }

    IEnumerator Reopen(string name, bool resume)
    {
        step=resume?"reject saved token":"fresh login";
        while(SceneManager.GetActiveScene().name!="Login")yield return null;
        yield return null;
        var form=FindAnyObjectByType<AuthScreen>();
        if(resume)
        {
            Check(SessionGuard.Blocked && !AuthSession.IsLoggedIn &&
                Field<TMP_Text>(form,"messageText").text==SessionGuard.ReplacedMessage,"reopen checks persisted grant before play");
        }
        Field<TMP_InputField>(form,"usernameField").text=name;
        Field<TMP_InputField>(form,"passwordField").text=Environment.GetEnvironmentVariable("S2_FIXTURE");
        Field<Button>(form,"submitButton").onClick.Invoke();
        if(resume)
        {
            step="new confirmation";
            while(!GameDialogUI.IsAnyOpen)yield return null;
            yield return null;
            GameObject.Find("ConfirmBtn").GetComponent<Button>().onClick.Invoke();
        }
        step="standalone menu";
        while(!AuthSession.IsLoggedIn || SceneManager.GetActiveScene().name!="MainMenu")yield return null;
        yield return null;
        var menu=FindAnyObjectByType<MainMenuController>();
        while(Field<SaveSync.CloudSaveState>(menu,"saveState")==SaveSync.CloudSaveState.Unknown)yield return null;
        string id=AuthSession.PlayerId;
        if(!resume)
        {
            Check(AuthSession.Generation==1 && Field<SaveSync.CloudSaveState>(menu,"saveState")==SaveSync.CloudSaveState.Missing,
                "fresh standalone session has no save");
            bool created=false;
            yield return SaveSync.StartNewGame((ok,_)=>created=ok,true);
            Check(created,"new game created on verified session");
            SceneManager.LoadScene("MapBuilding");
            while(SceneManager.GetActiveScene().name!="MapBuilding")yield return null;
            yield return null;
            string path=Path.Combine(Application.persistentDataPath,"world_"+id+".json");
            File.WriteAllText(path,"{\"version\":1,\"offlineMarker\":true}");
            SaveSync.QueueUpload();
            Check(PlayerPrefs.GetInt("SavePending_"+id)==1,"offline changes pending before exit");
        }
        else
        {
            Check(AuthSession.Generation==3 && SaveSync.NeedsReview(id),"new grant marks older changes for review");
            bool loaded=false;
            yield return SaveSync.PullBeforePlay(()=>loaded=true);
            var saved=File.ReadAllText(Path.Combine(Application.persistentDataPath,"world_"+id+".json"));
            Check(loaded && saved.Contains("cloudMarker") && !saved.Contains("offlineMarker") &&
                PlayerPrefs.GetString("SaveRevision_"+id)=="2","re-login pulls revision 2 without replaying old save");
            var archived=Directory.GetFiles(Path.Combine(Application.persistentDataPath,"SessionReview"),
                "world_"+id+".json",SearchOption.AllDirectories);
            Check(archived.Any(f=>File.ReadAllText(f).Contains("offlineMarker")),"offline payload intact in review archive");
            bool ended=false;
            yield return SaveSync.Logout(ok=>ended=ok);
            Check(ended && !AuthSession.IsLoggedIn,"scoped game logout acknowledged");
        }
        File.WriteAllText(Signal+".pass",evidence);
        EditorApplication.Exit(0);
    }

    IEnumerator Start()
    {
        deadline=Time.realtimeSinceStartup+100;
        string name=Environment.GetEnvironmentVariable("S2_NAME");
        Check(ApiClient.BaseUrl=="http://127.0.0.1:18084" && Application.persistentDataPath.EndsWith("S2QA"),"isolated storage and loopback");
        if(Environment.GetEnvironmentVariable("S2_PERSIST")=="1")
        {
            yield return Reopen(name,Environment.GetEnvironmentVariable("S2_MODE")=="resume");
            yield break;
        }
        while (!GameDialogUI.IsAnyOpen) yield return null;
        yield return null;
        var msg=GameObject.Find("MessageSurface/Message").GetComponent<TMP_Text>();
        Canvas.ForceUpdateCanvases();
        msg.ForceMeshUpdate();
        Check(msg.gameObject.activeInHierarchy && !msg.isTextOverflowing && msg.textInfo.characterCount>50,
            "confirmation text fits rendered TMP bounds");
        Check(!AuthSession.IsLoggedIn && msg.text.Contains("QA-PC-A") && msg.text.Contains("Unsynced"),"pending cannot play, device and sync warning visible");
        Check(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject==GameObject.Find("CancelBtn"),"cancel focused by default");
        if(Environment.GetEnvironmentVariable("S2_MODE")=="stale")
        {
            SignalStep("conflict");
            step="third client";
            while(!Sent("taken"))yield return null;
            GameObject.Find("ConfirmBtn").GetComponent<Button>().onClick.Invoke();
            step="stale confirmation";
            while(SceneManager.GetActiveScene().name!="Login")yield return null;
            yield return null;
            Check(!AuthSession.IsLoggedIn && !GameDialogUI.IsAnyOpen &&
                Field<TMP_Text>(FindAnyObjectByType<AuthScreen>(),"messageText").text.Contains("no longer valid"),
                "stale confirmation rejected without automatic retry");
            File.WriteAllText(Signal+".pass",evidence);
            EditorApplication.Exit(0);
            yield break;
        }
        if(Environment.GetEnvironmentVariable("S2_MODE")=="cancel")
        {
            GameObject.Find("CancelBtn").GetComponent<Button>().onClick.Invoke();
            step="cancel";
            while(SceneManager.GetActiveScene().name!="Login")yield return null;
            yield return null;
            Check(!AuthSession.IsLoggedIn,"launcher cancellation returns to Login");
            SignalStep("cancel");
            while(!Sent("continue"))yield return null;
            var form=FindAnyObjectByType<AuthScreen>();
            Field<TMP_InputField>(form,"usernameField").text=name;
            Field<TMP_InputField>(form,"passwordField").text=Environment.GetEnvironmentVariable("S2_FIXTURE");
            Field<Button>(form,"submitButton").onClick.Invoke();
            step="direct game prompt";
            while(!GameDialogUI.IsAnyOpen)yield return null;
            yield return null;
            Check(!AuthSession.IsLoggedIn,"direct pending cannot play");
        }
        GameObject.Find("ConfirmBtn").GetComponent<Button>().onClick.Invoke();
        step="confirm";
        while(!AuthSession.IsLoggedIn || SceneManager.GetActiveScene().name!="MainMenu")yield return null;
        yield return null;
        Check(AuthSession.Generation==2 && AuthSession.Username==name && !GameDialogUI.IsAnyOpen,"one confirmation grants generation 2");
        SignalStep("active");
        while(!Sent("logout"))yield return null;
        yield return GameSession.Verify(true);
        Check(GameSession.Verified,"game still active after launcher logout");
        string id=AuthSession.PlayerId;
        string path=Path.Combine(Application.persistentDataPath,"world_"+id+".json");
        step="cloud check";
        var menu=FindAnyObjectByType<MainMenuController>();
        while(Field<SaveSync.CloudSaveState>(menu,"saveState")!=SaveSync.CloudSaveState.Exists)yield return null;
        LauncherLogin.SimulateDisconnect(true);
        GameSession.Recheck();
        var state=SaveSync.CloudSaveState.Missing;
        yield return SaveSync.CheckCloudSave(s=>state=s);
        Check(state==SaveSync.CloudSaveState.Unknown && AuthSession.IsLoggedIn,"offline read is not new game or logout");
        LauncherLogin.SimulateDisconnect(false);
        GameSession.Recheck();
        menu.OnPlay();
        step="MapBuilding";
        while(SceneManager.GetActiveScene().name!="MapBuilding")yield return null;
        yield return null;
        Check(GameSession.Ready && File.Exists(path) && PlayerPrefs.GetString("SaveRevision_"+id)=="1","Continue loads cloud revision 1 in MapBuilding");
        var sync=FindAnyObjectByType<SaveSync>();
        bool offline=Environment.GetEnvironmentVariable("S2_MODE")=="cancel";
        Check(SaveSync.CanReplay(id,2) && !SaveSync.CanReplay(id,1) && !SaveSync.CanReplay("other",2),
            "market and trade retries require matching player and generation");
        // Hold an already issued, authenticated GET until a different generation owns the game.
        bool late=false;
        var get=ApiClient.GetText("/api/v1/auth/me",true,_=>late=true,_=>late=true);
        Check(get.MoveNext(),"prepare delayed reply");
        var send=(IEnumerator)get.Current;
        Check(send.MoveNext(),"start delayed reply");
        yield return send.Current;
        Check(send.MoveNext(),"request sent");
        yield return send.Current;
        if (offline)
        {
            LauncherLogin.SimulateDisconnect(true);
            sync.SendMessage("OnApplicationFocus",false);
            yield return GameSession.Verify(true);
        }
        SaveSync.QueueUpload();
        Check((!offline || !GameSession.Verified) && PlayerPrefs.GetInt("SavePending_"+id)==1,"pending local save retained");
        SignalStep("offline");
        step="forced logout";
        while(!Sent("switched"))yield return null;
        LauncherLogin.SimulateDisconnect(false);
        if (offline) sync.SendMessage("OnApplicationFocus",true);
        else yield return GameSession.Verify(true);
        while(SceneManager.GetActiveScene().name!="Login")yield return null;
        yield return new WaitForSecondsRealtime(0.5f);
        var login=FindAnyObjectByType<AuthScreen>();
        Check(!AuthSession.IsLoggedIn && SessionGuard.Blocked && SaveSync.SavesSuspended,"old game blocked on resume");
        Check(Field<TMP_Text>(login,"messageText").text==SessionGuard.ReplacedMessage &&
            SessionGuard.TakeMessage()==null,"one replacement notice in Login");
        while(send.MoveNext()) yield return send.Current;
        while(get.MoveNext()) yield return get.Current;
        Check(!late,"late old reply discarded");
        int refused=0;
        Action<bool,string> reject=(ok,_)=>{if(!ok)refused++;};
        MarketSync.Buy(null,reject);
        TradeSync.Accept(null,reject);
        GemWallet.Spend(1,"sessionQA",reject);
        Check(refused==3,"no market, trade or Gem action after loss");
        SaveSync.QueueUpload();
        Check(PlayerPrefs.GetInt("SavePending_"+id)==0,"revoked session cannot requeue");
        string review=Path.Combine(Application.persistentDataPath,"SessionReview");
        Check(Directory.GetFiles(review,"review.json",SearchOption.AllDirectories).Any(file=>{
            string json=File.ReadAllText(file);
            return json.Contains(id) && json.Contains("\"generation\": 2") && json.Contains("\"revision\": 1") &&
                File.Exists(Path.Combine(Path.GetDirectoryName(file),Path.GetFileName(path)));
        }),"review copy bound to player, generation and revision");
        File.WriteAllText(Signal+".pass",evidence);
        EditorApplication.Exit(0);
    }
}
#endif
