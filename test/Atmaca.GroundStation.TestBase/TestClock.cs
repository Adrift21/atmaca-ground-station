using System;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Timing;

namespace Atmaca.GroundStation;

/// <summary>
/// Runs the integration tests at a fixed point of the project timeline: 1 October 2026 (UTC), before the demo data of
/// November and December 2026. With the real time, demo scripts and sessions would move from the future into the past
/// while the project runs (from 8 November 2026 an upload "now" would already find a demo script) and tests would
/// start to fail on a date. The clock keeps ticking from that epoch, so creation times still increase. It follows the
/// wall clock, including time the machine sleeps during a test run: tests must not assume a narrow window after the epoch.
/// </summary>
[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(IClock))]
public class TestClock : Clock
{
    public static readonly DateTime Epoch = new(2026, 10, 1, 9, 0, 0, DateTimeKind.Utc);

    private static readonly DateTime StartedAt = DateTime.UtcNow;

    public TestClock(
        IOptions<AbpClockOptions> options,
        ICurrentTimezoneProvider currentTimezoneProvider,
        ITimezoneProvider timezoneProvider)
        : base(options, currentTimezoneProvider, timezoneProvider)
    {
    }

    public override DateTime Now => Epoch + (DateTime.UtcNow - StartedAt);
}
