using System;
using Ankilingo.Models.Accounts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class RegisterViewModel : ViewModelBase
{
    private readonly AccountRegistry? _accountRegistry;
    private readonly Action<Account>? _onRegistered;

    public RegisterViewModel()
    {
    }

    /// <param name="onRegistered">Receives the new account, to log it in.</param>
    public RegisterViewModel(AccountRegistry accountRegistry, Action<Account> onRegistered)
    {
        _accountRegistry = accountRegistry ?? throw new ArgumentNullException(nameof(accountRegistry));
        _onRegistered = onRegistered ?? throw new ArgumentNullException(nameof(onRegistered));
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
        if (_accountRegistry is null || _onRegistered is null)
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

        _onRegistered(_accountRegistry.CreateAccount(Name));
    }
}
