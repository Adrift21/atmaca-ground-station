using Atmaca.GroundStation.Localization;
using Volo.Abp.AspNetCore.Mvc;

namespace Atmaca.GroundStation.Controllers;

/* Inherit your controllers from this class.
 */
public abstract class GroundStationController : AbpControllerBase
{
    protected GroundStationController()
    {
        LocalizationResource = typeof(GroundStationResource);
    }
}
