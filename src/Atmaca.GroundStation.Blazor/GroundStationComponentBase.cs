using Atmaca.GroundStation.Localization;
using Volo.Abp.AspNetCore.Components;

namespace Atmaca.GroundStation.Blazor;

public abstract class GroundStationComponentBase : AbpComponentBase
{
    protected GroundStationComponentBase()
    {
        LocalizationResource = typeof(GroundStationResource);
    }
}
