using Microsoft.Extensions.Localization;
using CarRadar.Localization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Ui.Branding;

namespace CarRadar;

[Dependency(ReplaceServices = true)]
public class CarRadarBrandingProvider : DefaultBrandingProvider
{
    private IStringLocalizer<CarRadarResource> _localizer;

    public CarRadarBrandingProvider(IStringLocalizer<CarRadarResource> localizer)
    {
        _localizer = localizer;
    }

    public override string AppName => _localizer["AppName"];

    public override string? LogoUrl => "~/images/logo/leptonxlite/logo-light-thumbnail.png";

    public override string? LogoIconUrl => "~/images/logo/leptonxlite/logo-dark-thumbnail.png";
}
