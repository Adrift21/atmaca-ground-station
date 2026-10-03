using System;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Settings;
using Volo.Abp.Timing;

namespace Atmaca.GroundStation.Blazor;

/// <summary>
/// Converts between UTC (database) and the user's time zone (setting Abp.Timing.TimeZone, default
/// Europe/Istanbul). ABP's time-zone middleware only applies to HTTP requests, not to the events of a
/// Blazor Server circuit, so the pages use this scoped service instead of <c>IClock.ConvertToUserTime</c>.
/// </summary>
public class UserTimeZone : IScopedDependency
{
    private readonly ISettingProvider _settingProvider;
    private TimeZoneInfo? _timeZone;

    public UserTimeZone(ISettingProvider settingProvider)
    {
        _settingProvider = settingProvider;
    }

    private TimeZoneInfo TimeZone => _timeZone ?? TimeZoneInfo.Utc;

    public async Task EnsureLoadedAsync()
    {
        if (_timeZone != null)
        {
            return;
        }

        var id = await _settingProvider.GetOrNullAsync(TimingSettingNames.TimeZone);
        _timeZone = !string.IsNullOrWhiteSpace(id) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)
            ? zone
            : TimeZoneInfo.Utc;
    }

    public DateTime ToLocal(DateTime utc)
    {
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZone);
    }

    public DateTime ToUtc(DateTime local)
    {
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), TimeZone);
    }
}
