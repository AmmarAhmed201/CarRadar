namespace CarRadar.Settings;

public static class CarRadarSettings
{
    private const string Prefix = "CarRadar";

    /// <summary>Default upper price filter, in EGP.</summary>
    public const string BudgetMaxEgp = Prefix + ".BudgetMaxEgp";

    /// <summary>Comma-separated governorate codes (CAI,GIZ) preselected in the listings filter. Empty = all.</summary>
    public const string DefaultGovernorates = Prefix + ".DefaultGovernorates";

    public const string DigestEnabled = Prefix + ".DigestEnabled";
    public const string DigestEmail = Prefix + ".DigestEmail";
    public const string TelegramBotToken = Prefix + ".TelegramBotToken";
    public const string TelegramChatId = Prefix + ".TelegramChatId";

    public const string MissedRunsBeforeRemoved = Prefix + ".MissedRunsBeforeRemoved";
    public const string BestValueThresholdPercent = Prefix + ".BestValueThresholdPercent";

    public const decimal BudgetMaxEgpDefault = 500_000m;
}
