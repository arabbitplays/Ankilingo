using System;
using System.Collections.ObjectModel;
using System.Linq;
using Ankilingo.Models.accounts;
using Ankilingo.Models.helper;
using Ankilingo.Models.shop;
using Ankilingo.Services.Helper;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public partial class ShopViewModel : ViewModelBase
{
    private readonly Shop _shop;
    private readonly HelperService? _helperService;
    private readonly Action? _goBack;
    private ItemType _selectedItemType = ItemType.HelperSkin;

    public ShopViewModel()
    {
        _shop = new Shop(Account.Create("Design"), Array.Empty<ShopItem>());
        RefreshItems();
    }

    public ShopViewModel(
        Shop shop,
        AccountService? accountService,
        HelperService? helperService,
        Action? goBack)
    {
        _shop = shop ?? throw new ArgumentNullException(nameof(shop));
        _helperService = helperService;
        _goBack = goBack;
        RefreshItems();
    }

    public ObservableCollection<ShopItemViewModel> Items { get; } = [];

    public int Coins => _shop.Account.Coins;
    public string CoinsDisplay => $"{Coins} Marx";
    public bool HasItems => Items.Count > 0;

    public bool IsSkinsTabSelected => _selectedItemType == ItemType.HelperSkin;
    public bool IsAccessoriesTabSelected => _selectedItemType == ItemType.HelperAccessory;
    public bool IsConsumablesTabSelected => _selectedItemType == ItemType.Consumable;

    public string EmptyMessage => _selectedItemType switch
    {
        ItemType.HelperSkin => "No helper skins available.",
        ItemType.HelperAccessory => "No helper accessories available yet.",
        ItemType.Consumable => "No consumables available.",
        _ => "Nothing available.",
    };

    [RelayCommand]
    private void ShowSkins() => SelectTab(ItemType.HelperSkin);

    [RelayCommand]
    private void ShowAccessories() => SelectTab(ItemType.HelperAccessory);

    [RelayCommand]
    private void ShowConsumables() => SelectTab(ItemType.Consumable);

    [RelayCommand]
    private void GoBack() => _goBack?.Invoke();

    [RelayCommand]
    private void Buy(ShopItemViewModel? item)
    {
        if (item is null) return;

        bool isPaidPurchase = item.Item.ItemType == ItemType.Consumable || item.Item.OwnedCount == 0;
        if (!_shop.Buy(item.Item)) return;

        if (item.Item.ItemType == ItemType.HelperSkin)
        {
            _helperService?.SetSpriteSet(item.Item.Name);
        }

        if (isPaidPurchase)
        {
            _helperService?.Show(HelperIds.ItemBought);
        }

        RefreshItems();
    }

    private void SelectTab(ItemType itemType)
    {
        if (_selectedItemType == itemType) return;

        _selectedItemType = itemType;
        OnPropertyChanged(nameof(IsSkinsTabSelected));
        OnPropertyChanged(nameof(IsAccessoriesTabSelected));
        OnPropertyChanged(nameof(IsConsumablesTabSelected));
        OnPropertyChanged(nameof(EmptyMessage));
        RefreshItems();
    }

    private void RefreshItems()
    {
        Items.Clear();
        foreach (ShopItem item in _shop.Items.Where(item => item.ItemType == _selectedItemType))
        {
            Items.Add(new ShopItemViewModel(_shop, item, Buy));
        }

        OnPropertyChanged(nameof(Coins));
        OnPropertyChanged(nameof(CoinsDisplay));
        OnPropertyChanged(nameof(HasItems));
    }
}
