using CarRadar.Localization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;

namespace CarRadar.Permissions;

public class CarRadarPermissionDefinitionProvider : PermissionDefinitionProvider
{
    public override void Define(IPermissionDefinitionContext context)
    {
        var group = context.AddGroup(CarRadarPermissions.GroupName, L("Permission:CarRadar"));

        var listings = group.AddPermission(CarRadarPermissions.Listings.Default, L("Permission:Listings"));
        listings.AddChild(CarRadarPermissions.Listings.CreateManual, L("Permission:Listings.CreateManual"));

        group.AddPermission(CarRadarPermissions.Sources.Manage, L("Permission:Sources.Manage"));
        group.AddPermission(CarRadarPermissions.Dashboard, L("Permission:Dashboard"));
    }

    private static LocalizableString L(string name)
    {
        return LocalizableString.Create<CarRadarResource>(name);
    }
}
