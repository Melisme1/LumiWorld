using System.Diagnostics;
using Lumi.Distribution;

static class LoginTest
{
    public static async Task Run(string[] args)
    {
        using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false});
        var account=new LauncherAccount(http,"http://127.0.0.1:18083");
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(5));
        var ct=timeout.Token;
        var info=new ProcessStartInfo(args[1]){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
        foreach(var arg in new[]{"-batchmode","-projectPath",args[2],"-executeMethod","LauncherPlayCheck.Begin","-logFile",args[3]})
            info.ArgumentList.Add(arg);
        bool direct=args[4]=="direct";
        info.Environment["LUMI_EDITOR_LOGIN_QA"]="1";
        info.Environment["LUMI_EDITOR_LOGIN_RESULT"]=args[3]+".result";
        using var pipe=new GameLoginPipe();
        bool missing=args[4]=="missing";
        if(missing)
        {
            info.Environment["LUMIWORLD_LOGIN_PIPE"]="LumiWorld-"+Guid.NewGuid().ToString("N");
            info.Environment["LUMI_EDITOR_EXPECT_FALLBACK"]="1";
        }
        if(!direct && !missing)
        {
            await account.Login("LauncherQA",Console.ReadLine()!,ct);
            if(account.Username!="LauncherQA")throw new Exception("Login failed");
            Console.WriteLine("PASS launcher login");
            pipe.Attach(info);
        }
        using var editor=Process.Start(info)!;
        Console.WriteLine("Editor PID "+editor.Id);
        var started=editor.StartTime.ToUniversalTime();
        var exit=editor.WaitForExitAsync(ct);
        if(!direct && !missing)
        {
            var send=pipe.Send(account,editor,ct);
            if(await Task.WhenAny(send,exit)==send)
            {
                await send;
                Console.WriteLine("PASS local pipe delivered ticket to Unity process");
            }
        }
        await exit;
        if(editor.ExitCode!=0 || File.GetLastWriteTimeUtc(args[3]+".result")<started ||
            !File.ReadAllText(args[3]+".result").StartsWith("PASS "))throw new Exception("Play Mode failed");
        Console.WriteLine(File.ReadAllText(args[3]+".result"));
    }
}
