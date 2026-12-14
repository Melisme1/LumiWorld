using System.Diagnostics;
using System.IO.Pipes;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Security.Principal;
using System.Text;

namespace Lumi.Distribution;

public sealed class LauncherAccount
{
    public const string Site="https://lumiworld-tanh.vercel.app";
    readonly HttpClient http;
    readonly string endpoint;
    string? bearer;
    public string? Username {get;private set;}
    public LauncherAccount(HttpClient client,string site=Site)
    {
        if(site!=Site && site!="http://127.0.0.1:18084") throw new ArgumentException("Invalid game server");
        http=client;
        endpoint=site+"/api/v1/auth/";
    }
    record LoginResult(string Username,string AccessToken);
    record TicketResult(string Ticket);

    public async Task Login(string username,string password,CancellationToken ct)
    {
        using var result=await http.PostAsJsonAsync(endpoint+"launcher/login",new{username=username.Trim(),password},ct);
        if(!result.IsSuccessStatusCode)throw new InvalidOperationException((int)result.StatusCode switch {
            401=>"Tên đăng nhập hoặc mật khẩu chưa đúng.",403=>"Tài khoản đang bị khóa.",
            429=>"Thử lại sau một phút.",_=>"Chưa thể đăng nhập. Vui lòng thử lại."});
        var data=await result.Content.ReadFromJsonAsync<LoginResult>(ct);
        if(string.IsNullOrEmpty(data?.AccessToken)||string.IsNullOrEmpty(data.Username))
            throw new InvalidDataException("Phản hồi đăng nhập không hợp lệ.");
        bearer=data.AccessToken;
        Username=data.Username;
    }

    public async Task<bool> Logout(CancellationToken ct)
    {
        if(bearer==null)return true;
        using var request=new HttpRequestMessage(HttpMethod.Post,endpoint+"logout-current");
        request.Headers.Authorization=new("Bearer",bearer);
        Forget();
        try
        {
            using var response=await http.SendAsync(request,ct);
            return response.IsSuccessStatusCode;
        }
        catch(Exception e) when(e is HttpRequestException or OperationCanceledException){return false;}
    }

    private void Forget(){bearer=null;Username=null;}

    internal async Task<string> Ticket(CancellationToken ct)
    {
        if(bearer==null)throw new InvalidOperationException("Hãy đăng nhập lại.");
        using var request=new HttpRequestMessage(HttpMethod.Post,endpoint+"launcher/ticket");
        request.Headers.Authorization=new("Bearer",bearer);
        using var response=await http.SendAsync(request,ct);
        if((int)response.StatusCode is 401 or 403) Forget();
        if(!response.IsSuccessStatusCode) throw new InvalidOperationException("Không lấy được vé. Hãy đăng nhập trong game.");
        var data=await response.Content.ReadFromJsonAsync<TicketResult>(ct);
        if(data?.Ticket is not {Length:64} ticket || !ticket.All(Uri.IsHexDigit))
            throw new InvalidDataException("Vé không hợp lệ.");
        return ticket;
    }
}

// Only the random pipe name goes to the child. Issue the ticket once that process is ready.
public sealed class GameLoginPipe:IDisposable
{
    readonly string name="LumiWorld-"+Guid.NewGuid().ToString("N");
    readonly NamedPipeServerStream server;
    public GameLoginPipe()
    {
        server=new(name,PipeDirection.Out,1,PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly|PipeOptions.FirstPipeInstance);
    }
    public void Attach(ProcessStartInfo child)=>child.Environment["LUMIWORLD_LOGIN_PIPE"]=name;

    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out uint id);

    public async Task Send(LauncherAccount account,Process child,CancellationToken ct)
    {
        await server.WaitForConnectionAsync(ct);
        if(!GetNamedPipeClientProcessId(server.SafePipeHandle,out var id)||id!=child.Id||child.HasExited)
            throw new IOException("Không xác minh được tiến trình game.");
        var ticket=await account.Ticket(ct);
        await server.WriteAsync(Encoding.ASCII.GetBytes(ticket),ct);
        await server.FlushAsync(ct);
    }
    public void Dispose()=>server.Dispose();
}
