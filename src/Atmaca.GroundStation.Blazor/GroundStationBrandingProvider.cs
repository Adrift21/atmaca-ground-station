using Microsoft.Extensions.Localization;
using Atmaca.GroundStation.Localization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Ui.Branding;

namespace Atmaca.GroundStation.Blazor;

[Dependency(ReplaceServices = true)]
public class GroundStationBrandingProvider : DefaultBrandingProvider
{
    private IStringLocalizer<GroundStationResource> _localizer;

    public GroundStationBrandingProvider(IStringLocalizer<GroundStationResource> localizer)
    {
        _localizer = localizer;
    }

    public override string AppName => _localizer["AppName"];
}
