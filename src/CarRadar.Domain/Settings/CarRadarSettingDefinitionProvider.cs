using System.Globalization;
using CarRadar.Listings;
using CarRadar.Localization;
using Volo.Abp.Localization;
using Volo.Abp.Settings;

namespace CarRadar.Settings;

public class CarRadarSettingDefinitionProvider : SettingDefinitionProvider
{
    public override void Define(ISettingDefinitionContext context)
    {
        context.Add(
            new SettingDefinition(CarRadarSettings.BudgetMaxEgp,
                CarRadarSettings.BudgetMaxEgpDefault.ToString(CultureInfo.InvariantCulture),
                L("Setting:BudgetMaxEgp"), isVisibleToClients: true),
            new SettingDefinition(CarRadarSettings.DefaultGovernorates, string.Empty,
                L("Setting:DefaultGovernorates"), isVisibleToClients: true),
            new SettingDefinition(CarRadarSettings.DigestEnabled, "true",
                L("Setting:DigestEnabled")),
            new SettingDefinition(CarRadarSettings.DigestEmail, string.Empty,
                L("Setting:DigestEmail")),
            new SettingDefinition(CarRadarSettings.TelegramBotToken, string.Empty,
                L("Setting:TelegramBotToken"), isEncrypted: true),
            new SettingDefinition(CarRadarSettings.TelegramChatId, string.Empty,
                L("Setting:TelegramChatId")),
            new SettingDefinition(CarRadarSettings.MissedRunsBeforeRemoved,
                ListingConsts.DefaultMissedRunsBeforeRemoved.ToString(CultureInfo.InvariantCulture),
                L("Setting:MissedRunsBeforeRemoved")),
            new SettingDefinition(CarRadarSettings.BestValueThresholdPercent, "15",
                L("Setting:BestValueThresholdPercent"), isVisibleToClients: true)
        );
    }

    private static LocalizableString L(string name) => LocalizableString.Create<CarRadarResource>(name);
}
