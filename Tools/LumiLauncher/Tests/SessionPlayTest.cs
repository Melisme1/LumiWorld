using System.Diagnostics;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Lumi.Distribution;

internal static class SessionPlayTest
{
    internal static async Task Run(string[] args)
    {
        const string origin = "http://127.0.0.1:18084";
        const string other = "http://127.0.0.1:18085";
        string project = Path.GetFullPath(args[2]);
        string log = Path.GetFullPath(args[3]);
        bool cancel = args[4]=="cancel";
        if (!File.ReadAllText(Path.Combine(project,"ProjectSettings/ProjectSettings.asset")).Contains("productName: S2QA"))
            throw new InvalidOperationException("Requires the isolated Unity QA project.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        var ct = timeout.Token;
        using var api = new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false});
        if ((await api.GetFromJsonAsync<JsonElement>(origin+"/health",ct)).GetProperty("instance").GetString()!="stage-s1-18084" ||
            (await api.GetStringAsync(other+"/session-lab.txt",ct)).Trim()!="local-s1") throw new Exception("Wrong lab.");
        var username="S2"+Guid.NewGuid().ToString("N")[..10];
        var password=Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        async Task<JsonElement> Call(string path, object? body=null, string? bearer=null, int status=200, string verb="POST")
        {
            using var req=new HttpRequestMessage(new HttpMethod(verb),other+"/api/v1/"+path);
            if(body!=null) req.Content=JsonContent.Create(body);
            if(path=="trades") req.Headers.Add("Idempotency-Key",Guid.NewGuid().ToString("N"));
            if(bearer!=null) req.Headers.Authorization=new("Bearer",bearer);
            using var res=await api.SendAsync(req,ct);
            if((int)res.StatusCode!=status) throw new Exception(path+" returned "+(int)res.StatusCode);
            return await res.Content.ReadFromJsonAsync<JsonElement>(ct);
        }
        async Task<string> Login(string label)=>(await Call("auth/game/login",new{username,password,deviceLabel=label})).GetProperty("accessToken").GetString()!;
        var id=(await Call("auth/register",new{username,password,confirmPassword=password,acceptTerms=true,birthYear=1999})).GetProperty("playerId").GetString();
        var a=(await Call("auth/game/start",null,await Login("QA-PC-A"))).GetProperty("accessToken").GetString()!;
        await Call("saves/me",new{baseRevision=0,world=new{version=1,playerId=id,initializeNewWorld=true},economy=new{}},a,200,"PUT");
        var launcher=new LauncherAccount(api,origin);
        await launcher.Login(username,password,ct);
        var info=new ProcessStartInfo(args[1]){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
        foreach(string arg in new[]{"-batchmode","-projectPath",project,"-executeMethod","SessionPlayCheck.Begin","-logFile",log})
            info.ArgumentList.Add(arg);
        string signal=log+"."+Guid.NewGuid().ToString("N");
        info.Environment["LUMI_EDITOR_LOGIN_QA"]="1";
        info.Environment["S2_MODE"]=args[4];
        info.Environment["S2_NAME"]=username;
        info.Environment["S2_FIXTURE"]=password;
        info.Environment["S2_SIGNAL"]=signal;
        using var pipe=new GameLoginPipe();
        pipe.Attach(info);
        using var editor=Process.Start(info)!;
        async Task Wait(string step)
        {
            while(!File.Exists(signal+"."+step))
            {
                if(editor.HasExited || File.Exists(signal+".fail")) throw new Exception("Play Mode stopped at "+step);
                await Task.Delay(80,ct);
            }
        }
        await pipe.Send(launcher,editor,ct);
        Console.WriteLine("PASS real launcher pipe to Unity");
        if(args[4]=="stale")
        {
            await Wait("conflict");
            var pc=await Login("QA-PC-C");
            var ask=(await Call("auth/game/start",null,pc,409)).GetProperty("challengeId").GetString();
            var current=(await Call("auth/game/confirm",new{challengeId=ask},pc)).GetProperty("accessToken").GetString()!;
            File.WriteAllText(signal+".taken","");
            await editor.WaitForExitAsync(ct);
            if(editor.ExitCode!=0 || !File.Exists(signal+".pass"))throw new Exception("Stale confirmation failed");
            await Call("auth/game/heartbeat",null,current);
            Console.WriteLine(File.ReadAllText(signal+".pass"));
            Console.WriteLine("PASS C retains game after stale B confirmation");
            return;
        }
        if(cancel)
        {
            await Wait("cancel");
            await Call("auth/game/heartbeat",null,a);
            Console.WriteLine("PASS cancel preserved A");
            File.WriteAllText(signal+".continue","");
        }
        await Wait("active");
        var lost=await Call("auth/game/heartbeat",null,a,401);
        if(lost.GetProperty("code").GetString()!="GAME_SESSION_REPLACED") throw new Exception("wrong rejection");
        if(!await launcher.Logout(ct))throw new Exception("launcher logout");
        Console.WriteLine("PASS A fenced, launcher signed out");
        File.WriteAllText(signal+".logout","");
        if (!cancel)
        {
            await Wait("listening");
            var sender="rt"+Guid.NewGuid().ToString("N")[..10];
            await Call("auth/register",new{username=sender,password,confirmPassword=password,acceptTerms=true,birthYear=1999});
            var grant=(await Call("auth/game/login",new{username=sender,password})).GetProperty("accessToken").GetString();
            var from=(await Call("auth/game/start",null,grant)).GetProperty("accessToken").GetString();
            await Call("trades",new{toPlayerId=id,offerCardId="card.creature_fox",offerCount=1,
                requestCardId="card.creature_deer",requestCount=1},from,201);
        }
        await Wait("offline");
        var third=await Login("QA-PC-C");
        var challenge=(await Call("auth/game/start",null,third,409)).GetProperty("challengeId").GetString();
        var winner=(await Call("auth/game/confirm",new{challengeId=challenge},third)).GetProperty("accessToken").GetString()!;
        var atSwitch=(await Call("saves/me",null,winner,200,"GET")).GetProperty("revision").GetInt64();
        if (atSwitch < 3) throw new Exception("continuous edits did not reach server");
        File.WriteAllText(signal+".switched","");
        await editor.WaitForExitAsync(ct);
        if(editor.ExitCode!=0 || !File.Exists(signal+".pass"))throw new Exception("Unity check failed");
        var save=await Call("saves/me",null,winner,200,"GET");
        if(save.GetProperty("revision").GetInt64()!=atSwitch)throw new Exception("stale client wrote to server");
        Console.WriteLine($"PASS C retains revision {atSwitch} after takeover");
        Console.WriteLine(File.ReadAllText(signal+".pass"));
    }
}
