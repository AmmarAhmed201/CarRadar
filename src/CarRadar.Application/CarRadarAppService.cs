using CarRadar.Localization;
using Volo.Abp.Application.Services;

namespace CarRadar;

/* Inherit your application services from this class.
 */
public abstract class CarRadarAppService : ApplicationService
{
    protected CarRadarAppService()
    {
        LocalizationResource = typeof(CarRadarResource);
    }
}
