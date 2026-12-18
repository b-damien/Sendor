using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sendor.App.Models;
using Sendor.App.Services;

namespace Sendor.App.ViewModels;

public partial class AuthViewModel : ObservableObject
{
    private readonly SendorApiClient _api;
    private readonly Func<ServiceConnectionStatus> _getServiceStatus;
    private readonly Func<Task> _refreshServiceStatusAsync;
    private readonly Func<UserSession, Task> _onAuthenticatedAsync;

    [ObservableProperty] private bool _isRegisterMode;
    [ObservableProperty] private string _emailInput = string.Empty;
    [ObservableProperty] private string _passwordInput = string.Empty;
    [ObservableProperty] private string _nameShownInput = string.Empty;
    [ObservableProperty] private string _loginError = string.Empty;
    [ObservableProperty] private bool _hasLoginError;

    public AuthViewModel(
        SendorApiClient api,
        Func<ServiceConnectionStatus> getServiceStatus,
        Func<Task> refreshServiceStatusAsync,
        Func<UserSession, Task> onAuthenticatedAsync)
    {
        _api = api;
        _getServiceStatus = getServiceStatus;
        _refreshServiceStatusAsync = refreshServiceStatusAsync;
        _onAuthenticatedAsync = onAuthenticatedAsync;
    }

    [RelayCommand]
    private void SwitchToRegister()
    {
        IsRegisterMode = true;
        ClearError();
    }

    [RelayCommand]
    private void SwitchToLogin()
    {
        IsRegisterMode = false;
        ClearError();
    }

    public void ClearError()
    {
        LoginError = string.Empty;
        HasLoginError = false;
    }

    private void ShowError(string message)
    {
        LoginError = message;
        HasLoginError = true;
    }

    [RelayCommand]
    public async Task LoginAsync()
    {
        ClearError();
        if (string.IsNullOrWhiteSpace(EmailInput) || string.IsNullOrWhiteSpace(PasswordInput))
        {
            ShowError("Please check your email and password.");
            return;
        }

        try
        {
            UserSession? user = await _api.LoginAsync(EmailInput, PasswordInput);
            if (user is null)
            {
                await _refreshServiceStatusAsync();
                string message = _getServiceStatus() == ServiceConnectionStatus.Offline
                    ? "Connection failed. Make sure the API service is running."
                    : "Please check your email and password.";
                ShowError(message);
                return;
            }

            await _onAuthenticatedAsync(user);
        }
        catch
        {
            await _refreshServiceStatusAsync();
            ShowError("Please check your email and password.");
        }
    }

    [RelayCommand]
    public async Task RegisterAsync()
    {
        ClearError();
        if (string.IsNullOrWhiteSpace(EmailInput) || string.IsNullOrWhiteSpace(PasswordInput))
        {
            ShowError("Please check your email and password.");
            return;
        }

        try
        {
            UserSession? user = await _api.RegisterAsync(EmailInput, PasswordInput, NameShownInput);
            if (user is null)
            {
                await _refreshServiceStatusAsync();
                string message = _getServiceStatus() == ServiceConnectionStatus.Offline
                    ? "Connection failed. Make sure the API service is running."
                    : "Unable to create account.";
                ShowError(message);
                return;
            }

            await _onAuthenticatedAsync(user);
        }
        catch
        {
            await _refreshServiceStatusAsync();
            ShowError("Connection failed. Make sure the API service is running.");
        }
    }
}