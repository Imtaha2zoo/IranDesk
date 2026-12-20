using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IranDesk.Core.Abstractions;
using IranDesk.Core.Models;
using IranDesk.Core.Services;
using IranDesk.Core.Exceptions;
using IranDesk.Core.Models;
using IranDesk.UI.Resources;

namespace IranDesk.UI.ViewModels;

public partial class LoginViewModel : ObservableObject
{
    private readonly MessengerClient _client;

    public LoginViewModel(MessengerClient client)
    {
        _client = client;
    }

    public event Action<AuthResult>? LoginSucceeded;
    public event Action? CodeVerifiedNeedsSecondPassword;

    [ObservableProperty] private string _phone = "";
    [ObservableProperty] private string _code = "";
    [ObservableProperty] private string _secondPassword = "";
    [ObservableProperty] private LoginStage _stage = LoginStage.EnterCode;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string? _sentToPhone;
    [ObservableProperty] private string? _passwordHint;

    partial void OnSentToPhoneChanged(string? value)
    {
        OnPropertyChanged(nameof(CodeSentText));
    }

    public string CodeSentText => string.IsNullOrWhiteSpace(SentToPhone)
        ? ""
        : $"کد تأیید به شماره {SentToPhone} ارسال شد";

    private string? _phoneCodeHash;
    private bool _flowConnected;

    public bool ShowPhoneStage => Stage == LoginStage.EnterCode && !IsBusy;
    public bool ShowCodeStage => Stage == LoginStage.EnterCode && SentToPhone is not null && !IsBusy;
    public bool ShowPasswordStage => Stage == LoginStage.EnterSecondPassword && !IsBusy;
    public bool ShowBusy => IsBusy;

    partial void OnStageChanged(LoginStage value)
    {
        OnPropertyChanged(nameof(ShowPhoneStage));
        OnPropertyChanged(nameof(ShowCodeStage));
        OnPropertyChanged(nameof(ShowPasswordStage));
    }
    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowPhoneStage));
        OnPropertyChanged(nameof(ShowCodeStage));
        OnPropertyChanged(nameof(ShowPasswordStage));
        OnPropertyChanged(nameof(ShowBusy));
    }

    private static bool IsValidIranianMobile(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        return digits.Length == 11 && digits.StartsWith("09") || digits.Length == 10 && digits.StartsWith("9");
    }

    [RelayCommand]
    private async Task SendCodeAsync(CancellationToken ct)
    {
        ErrorMessage = null;
        if (!IsValidIranianMobile(Phone))
        {
            ErrorMessage = PersianText.InvalidPhoneFormat;
            return;
        }
        IsBusy = true;
        Stage = LoginStage.EnterCode;
        try
        {
            var challenge = await _client.StartLoginAsync(Phone, ct);
            _phoneCodeHash = challenge.PhoneCodeHash;
            SentToPhone = challenge.Phone ?? Phone;
            Stage = LoginStage.EnterCode;
        }
        catch (AuthException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (AdapterNetworkException)
        {
            ErrorMessage = PersianText.NetworkError;
        }
        catch (IranDeskException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message.Length > 200 ? PersianText.NetworkError : ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task VerifyCodeAsync(CancellationToken ct)
    {
        ErrorMessage = null;
        if (string.IsNullOrWhiteSpace(Code))
        {
            ErrorMessage = PersianText.EnterCodeFirst;
            return;
        }
        IsBusy = true;
        try
        {
            var result = await _client.VerifyCodeAsync(Code, _phoneCodeHash, ct);
            HandleAuthResult(result);
        }
        catch (AuthException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (AdapterNetworkException)
        {
            ErrorMessage = PersianText.NetworkError;
        }
        catch (IranDeskException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SubmitSecondPasswordAsync(CancellationToken ct)
    {
        ErrorMessage = null;
        if (string.IsNullOrWhiteSpace(SecondPassword))
        {
            ErrorMessage = PersianText.EnterPasswordFirst;
            return;
        }
        IsBusy = true;
        try
        {
            var result = await _client.SubmitSecondPasswordAsync(SecondPassword, ct);
            HandleAuthResult(result);
        }
        catch (AuthException ex)
        {
            ErrorMessage = ex.Message;
        }
        catch (IranDeskException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ResendCodeAsync(CancellationToken ct)
    {
        ErrorMessage = null;
        IsBusy = true;
        try
        {
            var challenge = await _client.StartLoginAsync(Phone, ct);
            _phoneCodeHash = challenge.PhoneCodeHash;
            SentToPhone = challenge.Phone ?? Phone;
            Code = "";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message.Length > 200 ? PersianText.NetworkError : ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void HandleAuthResult(AuthResult result)
    {
        if (result.Success)
        {
            Stage = LoginStage.Authenticated;
            LoginSucceeded?.Invoke(result);
            return;
        }
        if (result.NextStage == LoginStage.EnterSecondPassword)
        {
            Stage = LoginStage.EnterSecondPassword;
            SecondPassword = "";
            CodeVerifiedNeedsSecondPassword?.Invoke();
            return;
        }
        ErrorMessage = result.ErrorMessage ?? PersianText.GenericError;
    }
}
