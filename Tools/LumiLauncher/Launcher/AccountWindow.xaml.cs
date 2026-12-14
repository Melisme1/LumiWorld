using Lumi.Distribution;
using System.Windows;

namespace LumiWorld.Launcher;

public partial class AccountWindow:Window
{
    readonly LauncherAccount account;
    readonly CancellationTokenSource lifetime=new();
    public AccountWindow(LauncherAccount account)
    {
        this.account=account;
        InitializeComponent();
        Loaded+=(_,_)=>User.Focus();
        Closed+=(_,_)=>{lifetime.Cancel();Secret.Clear();};
    }
    async void SignIn(object sender,RoutedEventArgs e)
    {
        if(User.Text.Trim().Length<3 || Secret.Password.Length==0)
        { Notice.Text="Nhập tên tài khoản và mật khẩu.";return; }
        Submit.IsEnabled=false;
        Notice.Text="Đang đăng nhập…";
        try
        {
            var login=account.Login(User.Text,Secret.Password,lifetime.Token);
            Secret.Clear();
            await login;
            if(IsVisible)DialogResult=true;
        }
        catch(InvalidOperationException ex){Notice.Text=ex.Message;}
        catch(Exception){Notice.Text="Không kết nối được máy chủ. Hãy thử lại.";}
        finally{Submit.IsEnabled=true;}
    }
}
