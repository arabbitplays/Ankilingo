using System;
using NLog;

namespace Ankilingo.Models.accounts;

public class ShoppingService
{
    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
    public const int StreakFreezePrice = 200;

    public bool BuyStreakFreezes(Account account, int count)
    {
        ArgumentNullException.ThrowIfNull(account);
        if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count), count, "Count must be positive.");

        var remainingCapacity = Account.MaxStreakFreezes - account.StreakFreezes;
        if (remainingCapacity < count)
        {
            Logger.Info("Streak freeze purchase declined: account is at capacity.");
            return false;
        }

        var totalCost = (long)StreakFreezePrice * count;
        if (account.Coins < totalCost)
        {
            Logger.Info("Streak freeze purchase declined: insufficient coins.");
            return false;
        }

        if (totalCost > 0) account.AddCoins(-(int)totalCost);

        account.AddStreakFreezes(count);
        Logger.Info("Purchased {0} streak freeze(s) for {1} coins.", count, totalCost);
        return true;
    }
}
