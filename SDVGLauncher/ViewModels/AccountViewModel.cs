using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SDVGLauncher.Services;

namespace SDVGLauncher.ViewModels;

public partial class AccountViewModel : ViewModelBase
{
    private readonly AuthService _auth = new();
    private readonly SettingsStore _store = new();
    private static readonly HttpClient AvatarHttp = new() { Timeout = TimeSpan.FromSeconds(10) };

    [ObservableProperty] private Bitmap? _avatar;

    private async Task LoadAvatarAsync(string uuid)
    {
        try
        {
            var bytes = await AvatarHttp.GetByteArrayAsync($"https://mc-heads.net/avatar/{Uri.EscapeDataString(uuid)}/96");
            if (bytes.Length == 0) return;
            using var ms = new MemoryStream(bytes);
            var bmp = new Bitmap(ms);
            await Dispatcher.UIThread.InvokeAsync(() => Avatar = bmp);
        }
        catch { }
    }

    [ObservableProperty] private bool _isLoggedIn;
    [ObservableProperty] private string _accountName = "";
    [ObservableProperty] private string _accountInitial = "?";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _isBusy = false;
    [ObservableProperty] private string _offlineNick = "Player";

    public bool CanLogin => !IsBusy;

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(CanLogin));
        LoginCommand.NotifyCanExecuteChanged();
    }

    public AccountViewModel()
    {
        var s = _store.Load();
        OfflineNick = string.IsNullOrWhiteSpace(s.OfflineNick) ? "Player" : s.OfflineNick;
        LoadSession();
    }

    private void LoadSession()
    {
        var saved = _auth.LoadSession();
        Avatar = null;
        if (saved is not null)
        {
            IsLoggedIn = true;
            AccountName = string.IsNullOrWhiteSpace(saved.Username) ? "Игрок" : saved.Username!;
            AccountInitial = AccountName[..1].ToUpper();
            Status = "Вы вошли через Microsoft. Ник из аккаунта используется при запуске игры.";
            if (!string.IsNullOrWhiteSpace(saved.UUID))
                _ = LoadAvatarAsync(saved.UUID!);
        }
        else
        {
            IsLoggedIn = false;
            AccountName = "Требуется вход";
            AccountInitial = string.IsNullOrWhiteSpace(OfflineNick) ? "?" : OfflineNick.Trim()[..1].ToUpper();
            Status = _auth.CanAuthenticate ? "Для запуска войдите в Microsoft с купленной Minecraft Java." : "Вход пока не настроен в этой сборке.";
        }
    }

    [RelayCommand(CanExecute = nameof(CanLogin))]
    private async Task LoginAsync()
    {
        if (IsBusy) return;
        if (!_auth.CanAuthenticate)
        {
            Status = "Вход пока не настроен: сборке нужен одобренный идентификатор приложения Microsoft.";
            return;
        }
        IsBusy = true;
        Status = "Откройте браузер и войдите в аккаунт Microsoft...";
        try
        {
            var session = await _auth.LoginAsync();
            if (session is null)
            {
                Status = "Вход отменён";
                return;
            }
            IsLoggedIn = true;
            AccountName = string.IsNullOrWhiteSpace(session.Username) ? "Игрок" : session.Username!;
            AccountInitial = AccountName[..1].ToUpper();
            Status = $"Вход выполнен: {AccountName}";
            if (!string.IsNullOrWhiteSpace(session.UUID))
                _ = LoadAvatarAsync(session.UUID!);
        }
        catch (Exception)
        {
            Status = "Не удалось войти. Проверьте подключение и доступ к Minecraft Java в аккаунте.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Logout()
    {
        _auth.Clear();
        LoadSession();
        Status = "Вы вышли из аккаунта Microsoft";
    }

    [RelayCommand]
    private void SaveOfflineNick()
    {
        var s = _store.Load();
        s.OfflineNick = string.IsNullOrWhiteSpace(OfflineNick) ? "Player" : OfflineNick.Trim();
        OfflineNick = s.OfflineNick;
        _store.Save(s);
        if (!IsLoggedIn)
        {
            AccountName = "Требуется вход";
            AccountInitial = OfflineNick[..1].ToUpper();
        }
        Status = $"Оффлайн-ник сохранён: {OfflineNick}";
    }
}
