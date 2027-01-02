using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using XboxAuthNet.Game.Msal;

namespace SDVGLauncher.Services;

public class AuthService
{
    private readonly string? _clientId;
    private readonly string? _tokenPath;
    public bool CanAuthenticate => _clientId is not null;

    public AuthService()
    {
        // Only Windows currently has an approved secure session-store implementation.
        // Never fall back to plaintext sessions on other operating systems.
        if (!OperatingSystem.IsWindows()) return;
        if (!Guid.TryParse(Environment.GetEnvironmentVariable("SDVG_MICROSOFT_CLIENT_ID"), out var clientId)
            || clientId == Guid.Empty) return;
        _clientId = clientId.ToString("D");
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SDVGLauncher");
        _tokenPath = Path.Combine(dir, $"msauth-{clientId:N}.dat");
    }

    public async Task<MSession?> LoginAsync()
    {
        if (_clientId is null) return null;
        var app = await MsalClientHelper.BuildApplicationWithCache(_clientId);
        var loginHandler = JELoginHandlerBuilder.BuildDefault();
        var authenticator = loginHandler.CreateAuthenticatorWithNewAccount(default);
        authenticator.AddMsalOAuth(app, msal => msal.SystemBrowser());
        authenticator.AddXboxAuthForJE(xbox => xbox.Basic());
        authenticator.AddJEAuthenticator();

        var session = await authenticator.ExecuteForLauncherAsync();
        if (!IsMinecraftProfile(session)) return null;
        SaveSession(session);
        return session;
    }

    private static bool IsMinecraftProfile(MSession? session) =>
        session is not null
        && !string.IsNullOrWhiteSpace(session.Username)
        && Guid.TryParse(session.UUID, out var uuid)
        && uuid != Guid.Empty
        && !string.IsNullOrWhiteSpace(session.AccessToken);

    public MSession? LoadSession()
    {
        if (_tokenPath is null || !File.Exists(_tokenPath)) return null;
        try
        {
            var bytes = File.ReadAllBytes(_tokenPath);
            var unprotected = ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser);
            try
            {
                var data = JsonSerializer.Deserialize<SessionData>(unprotected);
                if (data is null) return null;
                var session = new MSession { Username = data.Username, UUID = data.UUID, AccessToken = data.AccessToken };
                return IsMinecraftProfile(session) ? session : null;
            }
            finally { CryptographicOperations.ZeroMemory(unprotected); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or JsonException)
        {
            return null;
        }
    }

    private void SaveSession(MSession session)
    {
        if (_tokenPath is null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(_tokenPath)!);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new SessionData
        {
            Username = session.Username ?? "",
            UUID = session.UUID ?? "",
            AccessToken = session.AccessToken ?? ""
        });
        var temporaryPath = _tokenPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var encrypted = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(temporaryPath, encrypted);
            File.Move(temporaryPath, _tokenPath, true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    public void Clear()
    {
        if (_tokenPath is null) return;
        try { File.Delete(_tokenPath); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private sealed class SessionData
    {
        public string Username { get; set; } = "";
        public string UUID { get; set; } = "";
        public string AccessToken { get; set; } = "";
    }
}
