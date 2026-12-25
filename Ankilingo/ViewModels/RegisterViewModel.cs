using System;
using Ankilingo.Models.accounts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class RegisterViewModel : ViewModelBase
{
    private readonly AccountService? _accountService;
    private readonly Action<AccountInfo>? _onRegistered;

    public RegisterViewModel()
    {
    }

    public RegisterViewModel(AccountService accountService, Action<AccountInfo> onRegistered)
    {
        _accountService = accountService;
        _onRegistered = onRegistered;
    }

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ErrorMessage { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasError { get; private set; }

    [RelayCommand]
    private void Register()
    {
        if (_accountService is null || _onRegistered is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            ErrorMessage = "Please enter a name.";
            HasError = true;
            return;
        }

        ErrorMessage = string.Empty;
        HasError = false;

        Account account = _accountService.CreateAccount(Name.Trim());
        AccountInfo info = _accountService.GetAccountInfo(account);
        _onRegistered(info);
    }
}
