using CarRadar.Localization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;
using Volo.Abp.MultiTenancy;

namespace CarRadar.Permissions;

public class CarRadarPermissionDefinitionProvider : PermissionDefinitionProvider
{
    public override void Define(IPermissionDefinitionContext context)
    {
        var myGroup = context.AddGroup(CarRadarPermissions.GroupName);

        //Define your own permissions here. Example:
        //myGroup.AddPermission(CarRadarPermissions.MyPermission1, L("Permission:MyPermission1"));
    }

    private static LocalizableString L(string name)
    {
        return LocalizableString.Create<CarRadarResource>(name);
    }
}
