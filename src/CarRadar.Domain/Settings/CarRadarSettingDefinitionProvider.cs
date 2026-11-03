using Volo.Abp.Settings;

namespace CarRadar.Settings;

public class CarRadarSettingDefinitionProvider : SettingDefinitionProvider
{
    public override void Define(ISettingDefinitionContext context)
    {
        //Define your own settings here. Example:
        //context.Add(new SettingDefinition(CarRadarSettings.MySetting1));
    }
}
