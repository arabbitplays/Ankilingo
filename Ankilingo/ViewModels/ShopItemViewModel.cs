using System;
using System.IO;
using System.Windows.Input;
using Ankilingo.Models.helper;
using Ankilingo.Models.helper.sprites;
using Ankilingo.Models.shop;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.Input;

namespace Ankilingo.ViewModels;

public sealed class ShopItemViewModel : ViewModelBase
{
    private readonly Shop _shop;
    private bool _previewInitialized;
    private Bitmap? _preview;

    public ShopItemViewModel(Shop shop, ShopItem item, Action<ShopItemViewModel> buy)
    {
        _shop = shop ?? throw new ArgumentNullException(nameof(shop));
        Item = item ?? throw new ArgumentNullException(nameof(item));
        BuyCommand = new RelayCommand(() => buy(this));
    }

    public ShopItem Item { get; }
    public ICommand BuyCommand { get; }

    public string Name => Item.Name;
    public string DisplayName => Item.DisplayName;
    public string Icon => Item.ItemType switch
    {
        ItemType.HelperSkin => "🐱",
        ItemType.HelperAccessory => "🎩",
        ItemType.Consumable => Item.Name == ShopFactory.DoubleXpBoostName ? "⚡" : "❄️",
        _ => "🛍️",
    };
    public bool IsConsumable => Item.ItemType == ItemType.Consumable;
    public bool IsOwned => Item.OwnedCount > 0;
    public bool IsSelected => _shop.IsSelected(Item);
    public bool IsMaxed => Item.OwnedCount >= Item.MaxOwnedCount;
    public bool IsActionEnabled => !IsSelected && _shop.CanBuy(Item);

    public string? PreviewPath => Item.ItemType == ItemType.HelperSkin
        ? new HelperSpriteSet(Item.Name).GetSpritePath(SpriteType.NEUTRAL)
        : null;

    public Bitmap? Preview
    {
        get
        {
            if (_previewInitialized) return _preview;

            _previewInitialized = true;
            if (PreviewPath is null || !File.Exists(PreviewPath)) return _preview;

            try
            {
                _preview = new Bitmap(PreviewPath);
            }
            catch
            {
                _preview = null;
            }

            return _preview;
        }
    }

    public bool HasPreview => Preview is not null;

    public string PrizeDisplay => Item.Prize == 0 ? "Free" : $"{Item.Prize} Marx";
    public string ActionLabel
    {
        get
        {
            if (IsConsumable)
            {
                if (Item.Name == ShopFactory.DoubleXpBoostName)
                    return IsMaxed ? "Active" : "Buy";
                return IsMaxed ? "Maxed" : "Buy";
            }
            if (IsSelected) return "Selected";
            return IsOwned ? "Select" : "Buy";
        }
    }
}
