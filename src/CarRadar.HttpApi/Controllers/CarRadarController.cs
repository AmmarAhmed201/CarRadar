using CarRadar.Localization;
using Volo.Abp.AspNetCore.Mvc;

namespace CarRadar.Controllers;

/* Inherit your controllers from this class.
 */
public abstract class CarRadarController : AbpControllerBase
{
    protected CarRadarController()
    {
        LocalizationResource = typeof(CarRadarResource);
    }
}
