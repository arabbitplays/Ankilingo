using System;
using Ankilingo.Models.accounts;

namespace Ankilingo.Models.shopping;

public class ShoppingService
{
    public const int StreakFreezePrice = 200;

    public ShoppingService()
    {
    }

    public bool BuyStreakFreezes(Account account, int count)
    {
        ArgumentNullException.ThrowIfNull(account);
        if (count <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "Count must be positive.");
        }

        int remainingCapacity = Account.MaxStreakFreezes - account.StreakFreezes;
        if (remainingCapacity < count)
        {
            return false;
        }

        long totalCost = (long)StreakFreezePrice * count;
        if (account.Coins < totalCost)
        {
            return false;
        }

        if (totalCost > 0)
        {
            account.AddCoins(-(int)totalCost);
        }

        account.AddStreakFreezes(count);
        return true;
    }
}
