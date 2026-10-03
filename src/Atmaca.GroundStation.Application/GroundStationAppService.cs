using Atmaca.GroundStation.Localization;
using Volo.Abp.Application.Services;

namespace Atmaca.GroundStation;

/* Inherit your application services from this class.
 */
public abstract class GroundStationAppService : ApplicationService
{
    protected GroundStationAppService()
    {
        LocalizationResource = typeof(GroundStationResource);
    }
}
