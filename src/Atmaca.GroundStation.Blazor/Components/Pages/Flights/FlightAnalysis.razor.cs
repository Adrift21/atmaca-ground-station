using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Atmaca.GroundStation.Blazor.Components.Shared;
using Atmaca.GroundStation.Flights;
using Atmaca.GroundStation.Metrics;
using Atmaca.GroundStation.Permissions;
using Atmaca.GroundStation.Pilots;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Volo.Abp.Domain.Entities;

namespace Atmaca.GroundStation.Blazor.Components.Pages.Flights;

public partial class FlightAnalysis
{
    /// <summary>Path colours by flight mode, shared by the map and its legend.</summary>
    private static readonly IReadOnlyDictionary<FlightMode, string> ModeColors = new Dictionary<FlightMode, string>
    {
        [FlightMode.Easy] = "#2B5FD9",
        [FlightMode.Normal] = "#0F9DB0",
        [FlightMode.Sport] = "#C2399A",
        [FlightMode.Rth] = "#E07A00",
        [FlightMode.Land] = "#7A3FD1",
        [FlightMode.Unknown] = "#8A93A6"
    };

    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    [Parameter]
    public int Number { get; set; }

    [Inject]
    private IFlightAppService FlightAppService { get; set; } = null!;

    [Inject]
    private IFlightLogAppService FlightLogAppService { get; set; } = null!;

    [Inject]
    private IJSRuntime JS { get; set; } = null!;

    [Inject]
    private IOptions<MapOptions> MapOptions { get; set; } = null!;

    private FlightAnalysisDto? Flight { get; set; }
    private bool NotFound { get; set; }
    private bool CanEdit { get; set; }
    private bool IsAnalysing => Flight?.LogStatus is FlightLogStatus.Decoding or FlightLogStatus.Analysing;
    private FlightSegmentStatisticsDto? Range { get; set; }
    private string? ViewError { get; set; }
    /// <summary>Position in <c>Flight.Events</c> of the event the cursor is pinned to.</summary>
    private int? SelectedEvent { get; set; }
    private IReadOnlyList<MetricRow> MetricRows { get; set; } = [];
    private IReadOnlyList<FlightMode> ModesFlown { get; set; } = [];

    private string? NotesText { get; set; }
    private string? TagsText { get; set; }
    private bool NotesSaved { get; set; }
    private IReadOnlyList<string> NoteErrors { get; set; } = [];

    private ElementReference MapElement { get; set; }
    private ElementReference ChartsElement { get; set; }

    private IJSObjectReference? _module;
    private IJSObjectReference? _view;
    private DotNetObjectReference<FlightAnalysis>? _selfReference;
    private bool _viewPending;
    private int _loadedNumber;
    private CancellationTokenSource? _polling;

    protected override async Task OnInitializedAsync()
    {
        CanEdit = await AuthorizationService.IsGrantedAsync(GroundStationPermissions.Flights.Edit);
    }

    protected override async Task OnParametersSetAsync()
    {
        SetPageHeader(L["FlightAnalysis:Title"], $"{L["Menu:Flights"]} › #{Number}");
        if (Number != _loadedNumber)
        {
            _loadedNumber = Number;
            await LoadAsync();
        }
    }

    private async Task LoadAsync()
    {
        StopPolling();
        await DisposeViewAsync();
        Range = null;
        ViewError = null;
        SelectedEvent = null;
        NotesSaved = false;
        NoteErrors = [];
        try
        {
            Flight = await FlightAppService.GetAnalysisAsync(Number);
            NotFound = false;
        }
        catch (EntityNotFoundException)
        {
            Flight = null;
            NotFound = true;
            return;
        }

        NotesText = Flight.Notes;
        TagsText = Flight.Tags;
        MetricRows = BuildMetricRows(Flight.Metrics);
        ModesFlown = Flight.Telemetry?.Mode.Distinct().ToList() ?? [];
        _viewPending = true;
        if (IsAnalysing)
        {
            StartPolling();
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_viewPending || Flight == null)
        {
            return;
        }

        _viewPending = false;
        try
        {
            _module ??= await JS.InvokeAsync<IJSObjectReference>("import", "./js/flight-analysis.js");
            _selfReference ??= DotNetObjectReference.Create(this);
            _view = await _module.InvokeAsync<IJSObjectReference>("create", MapElement,
                Flight.Telemetry == null ? null : ChartsElement, BuildViewData(Flight), BuildViewOptions(), _selfReference);
        }
        catch (JSDisconnectedException)
        {
            // The browser left the page while the map was being built.
        }
        catch (JSException exception)
        {
            // A drawing error must not end the circuit: the metrics and events stay usable.
            Logger.LogWarning(exception, "The map or the charts of flight #{Number} could not be drawn.", Flight.Number);
            ViewError = exception.Message;
            StateHasChanged();
        }
    }

    // ---------------------------------------------------------------- called from the browser

    [JSInvokable]
    public async Task OnRangeSelected(double from, double to)
    {
        if (Flight == null)
        {
            return;
        }

        try
        {
            Range = await FlightAppService.GetSegmentStatisticsAsync(Flight.Id, from, to);
        }
        catch (Exception exception)
        {
            Range = null;
            await HandleErrorAsync(exception);
        }

        await InvokeAsync(StateHasChanged);
    }

    [JSInvokable]
    public Task OnRangeCleared()
    {
        Range = null;
        return InvokeAsync(StateHasChanged);
    }

    /// <summary>A marker or the path was clicked on the map; null: no event of the list is pinned.</summary>
    [JSInvokable]
    public Task OnEventSelected(int? eventIndex)
    {
        SelectedEvent = eventIndex;
        return InvokeAsync(StateHasChanged);
    }

    // ---------------------------------------------------------------- user actions

    /// <summary>Pins the cursor at the event; the same event again removes the pin (like its marker on the map).</summary>
    private async Task SelectEventAsync(int eventIndex)
    {
        var pinned = _view == null
            ? SelectedEvent != eventIndex
            : await _view.InvokeAsync<bool>("selectEvent", eventIndex);
        SelectedEvent = pinned ? eventIndex : null;
    }

    private async Task ResetZoomAsync()
    {
        Range = null;
        if (_view != null)
        {
            await _view.InvokeVoidAsync("resetZoom", false);
        }
    }

    private async Task SaveNotesAsync()
    {
        UpdateFlightNotesDto? saved = null;
        NoteErrors = await SubmitAsync(async () =>
            saved = await FlightAppService.UpdateNotesAsync(Flight!.Id, new UpdateFlightNotesDto { Notes = NotesText, Tags = TagsText }));
        if (saved != null)
        {
            Flight!.Notes = NotesText = saved.Notes;
            Flight.Tags = TagsText = saved.Tags;
            NotesSaved = true;
        }
    }

    // ---------------------------------------------------------------- UC-20 20.0.E2: analysis still running

    private void StartPolling()
    {
        var polling = _polling = new CancellationTokenSource();
        _ = PollAsync(Flight!.FlightLogId, polling.Token);
    }

    private async Task PollAsync(Guid logId, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                var finished = false;
                await InvokeAsync(async () =>
                {
                    var log = await FlightLogAppService.GetAsync(logId);
                    if (log.Status is not (FlightLogStatus.Decoding or FlightLogStatus.Analysing) && !cancellationToken.IsCancellationRequested)
                    {
                        finished = true;
                        await LoadAsync();
                        StateHasChanged();
                    }
                });
                if (finished)
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            await InvokeAsync(() => HandleErrorAsync(exception));
        }
    }

    private void StopPolling()
    {
        _polling?.Cancel();
        _polling?.Dispose();
        _polling = null;
    }

    public async ValueTask DisposeAsync()
    {
        StopPolling();
        await DisposeViewAsync();
        try
        {
            if (_module != null)
            {
                await _module.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
        }

        _selfReference?.Dispose();
    }

    private async Task DisposeViewAsync()
    {
        if (_view == null)
        {
            return;
        }

        try
        {
            await _view.InvokeVoidAsync("dispose");
            await _view.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
        }

        _view = null;
    }

    // ---------------------------------------------------------------- data for the browser

    private object BuildViewData(FlightAnalysisDto flight)
    {
        var t = flight.Telemetry;
        return new
        {
            Telemetry = t == null
                ? null
                : new
                {
                    t.Time, t.Latitude, t.Longitude, t.Altitude, t.GroundSpeed, t.Distance, t.Voltage, t.Current, t.Charge,
                    Mode = t.Mode.Select(ModeKey).ToArray()
                },
            ModeColors = ModeColors.ToDictionary(p => ModeKey(p.Key), p => p.Value),
            Home = new { Lat = flight.HomeLatitude, Lon = flight.HomeLongitude },
            Touchdown = flight.TouchdownLatitude == null
                ? null
                : new { Lat = flight.TouchdownLatitude, Lon = flight.TouchdownLongitude },
            Fence = flight.ParameterSet == null
                ? null
                : new
                {
                    Radius = flight.ParameterSet.FenceRadius,
                    Release = flight.ParameterSet.ReleaseRadius,
                    // Guest flights are about the fence: keep the whole circle in view.
                    Focus = flight.ParameterSet.Type == PilotType.Guest
                },
            Events = flight.Events.Select(e => new
            {
                e.Time,
                Label = EventLabel(e),
                Tone = EventTone(e.Type),
                Lat = e.Latitude,
                Lon = e.Longitude,
                // Arming and touchdown already have the home and touchdown symbols.
                Marker = e.Type is not (FlightEventType.Arm or FlightEventType.Disarm)
            }).ToArray(),
            Charts = new[]
            {
                Chart("altitude", "FlightAnalysis:ChartAltitude", "m", "#2B5FD9"),
                Chart("distance", "FlightAnalysis:ChartDistance", "m", "#E07A00"),
                Chart("groundSpeed", "FlightAnalysis:ChartSpeed", "m/s", "#0F9DB0"),
                Chart("voltage", "FlightAnalysis:ChartVoltage", "V", "#1E9E6A"),
                Chart("current", "FlightAnalysis:ChartCurrent", "A", "#D64545"),
                Chart("charge", "FlightAnalysis:ChartCharge", "mAh", "#7A3FD1")
            }
        };
    }

    private object Chart(string key, string titleKey, string unit, string color) =>
        new { Key = key, Title = L[titleKey].Value, Unit = unit, Color = color };

    private object BuildViewOptions() => new
    {
        MapOptions.Value.TileUrl,
        MapOptions.Value.Attribution,
        MapOptions.Value.MaxZoom,
        Texts = new
        {
            Home = L["FlightAnalysis:Home"].Value,
            Touchdown = L["FlightAnalysis:Touchdown"].Value,
            TilesUnavailable = L["FlightAnalysis:TilesUnavailable"].Value
        }
    };

    private static string ModeKey(FlightMode mode) => mode.ToString().ToUpperInvariant();

    // ---------------------------------------------------------------- header

    private string Summary
    {
        get
        {
            var parts = new List<string> { GsFormat.DateTime(Local(Flight!.StartTime)) };
            if (Flight.PilotName != null)
            {
                parts.Add(Flight.PilotType == PilotType.Guest ? $"{Flight.PilotName} {L["Flights:GuestSuffix"]}" : Flight.PilotName);
            }

            if (Flight.BatteryLabel != null)
            {
                parts.Add(Flight.BatteryLabel);
            }

            if (Flight.ParameterSet != null)
            {
                parts.Add(ParameterSetName);
            }

            return string.Join(" · ", parts);
        }
    }

    private string ParameterSetName => Flight!.ParameterSet == null
        ? L["FlightAnalysis:None"]
        : $"{Flight.ParameterSet.Name} v{Flight.ParameterSet.Version}";

    private string Totals => L["FlightAnalysis:TotalsText", GsFormat.Duration(Flight!.Duration),
        GsFormat.Metres(Flight.MaxDistance), GsFormat.Metres(Flight.MaxAltitude), Number0(Flight.ConsumedMah)];

    private string ResultCss => Flight!.OverallResult switch
    {
        FlightResult.Pass => "ok",
        FlightResult.Fail or FlightResult.Crash => "bad",
        FlightResult.Warnings => "warn",
        _ => "grey"
    };

    private string ResultText
    {
        get
        {
            var tested = Flight!.Metrics.Count(m => m.Passed != null);
            var failed = Flight.Metrics.Count(m => m.Passed == false);
            return Flight.OverallResult switch
            {
                FlightResult.Pass => L["FlightAnalysis:ResultPass"],
                FlightResult.Fail when failed > 0 => L["FlightAnalysis:ResultFail", failed, tested],
                FlightResult.Fail => L["FlightAnalysis:ResultFailFinding"],
                FlightResult.Warnings => L["FlightAnalysis:ResultWarnings"],
                FlightResult.NotEvaluated => L["FlightAnalysis:ResultNotEvaluated"],
                _ => L[$"Enum:FlightResult.{Flight.OverallResult}"]
            };
        }
    }

    // ---------------------------------------------------------------- events

    private string EventLabel(FlightEventDto flightEvent)
    {
        var label = L[$"Event:{flightEvent.Type}"].Value;
        var reason = flightEvent.Type is FlightEventType.ModeChange or FlightEventType.Override
                     && Enum.TryParse<FlightMode>(flightEvent.Reason, ignoreCase: true, out var mode)
            ? L[$"Enum:FlightMode.{mode}"].Value
            : flightEvent.Reason;
        return string.IsNullOrEmpty(reason) ? label : $"{label} · {reason}";
    }

    private static string EventTone(FlightEventType type) => type switch
    {
        FlightEventType.RthStart or FlightEventType.FenceBreach => "warn",
        FlightEventType.FenceRelease => "ok",
        FlightEventType.LinkLost or FlightEventType.Failsafe => "bad",
        FlightEventType.Arm or FlightEventType.Landing or FlightEventType.Override => "info",
        _ => "grey"
    };

    // ---------------------------------------------------------------- metrics panel (mock-up layout)

    private sealed record MetricRow(string Label, string Value, string? Hint, string Tag, string TagCss);

    private IReadOnlyList<MetricRow> BuildMetricRows(IReadOnlyList<FlightMetricDto> metrics)
    {
        var byName = metrics.GroupBy(m => m.Name).ToDictionary(g => g.Key, g => g.First());
        var used = new HashSet<string>();
        var rows = new List<MetricRow>();

        FlightMetricDto? Take(string name)
        {
            if (!byName.TryGetValue(name, out var metric))
            {
                return null;
            }

            used.Add(name);
            return metric;
        }

        void AddSingle(string name)
        {
            if (Take(name) is { } metric)
            {
                rows.Add(Single(metric));
            }
        }

        void AddPair(string label, string first, string second, string? extraHint = null)
        {
            var a = Take(first);
            var b = Take(second);
            if (a != null && b != null)
            {
                rows.Add(Pair(label, a, b, extraHint));
            }
            else if ((a ?? b) is { } single)
            {
                rows.Add(Single(single));
            }
        }

        var hover = Take(MetricNames.HoverSegmentDuration);
        AddPair(L["FlightAnalysis:MetricHoverDrift"], MetricNames.HoverDriftRms, MetricNames.HoverDriftMax,
            hover == null ? null : L["FlightAnalysis:LongestHover", Number0(hover.Value)].Value);
        AddSingle(MetricNames.AltitudeHoldRms);
        AddSingle(MetricNames.FenceResponse);
        AddPair(L["FlightAnalysis:MetricFenceOvershoot"], MetricNames.FenceOvershootHorizontal, MetricNames.FenceOvershootVertical);
        AddSingle(MetricNames.BatteryThresholdError);
        AddSingle(MetricNames.LandingError);
        AddSingle(MetricNames.FailsafeResponse);

        // Like the mock-up: charge used, with the remaining capacity as the pass/fail tag.
        var charge = Take(MetricNames.ChargeUsed);
        var remaining = Take(MetricNames.RemainingCapacity);
        if (charge != null)
        {
            rows.Add(remaining == null
                ? Single(charge)
                : new MetricRow(L[$"Metric:{charge.Name}"], ValueText(charge),
                    L["FlightAnalysis:Left", Number0(remaining.Threshold ?? 0)],
                    $"{Number0(remaining.Value)} %", TagCss(remaining.Passed)));
        }
        else if (remaining != null)
        {
            rows.Add(Single(remaining));
        }

        AddSingle(MetricNames.ReturnCost);
        rows.AddRange(metrics.Where(m => !used.Contains(m.Name)).Select(Single));
        return rows;
    }

    private MetricRow Single(FlightMetricDto metric) => new(
        L[$"Metric:{metric.Name}"],
        ValueText(metric),
        metric.Threshold == null
            ? L["FlightAnalysis:Informational"]
            : $"{Comparison(metric)} {Plain(metric.Threshold.Value)} {metric.Unit}",
        TagText(metric.Passed),
        TagCss(metric.Passed));

    private MetricRow Pair(string label, FlightMetricDto a, FlightMetricDto b, string? extraHint)
    {
        var hints = new List<string>();
        if (a.Threshold != null && b.Threshold != null)
        {
            hints.Add($"{Comparison(a)} {Plain(a.Threshold.Value)} / {Plain(b.Threshold.Value)} {a.Unit}");
        }

        if (extraHint != null)
        {
            hints.Add(extraHint);
        }

        bool? passed = a.Passed == false || b.Passed == false ? false
            : a.Passed == true || b.Passed == true ? true
            : null;
        return new MetricRow(label, $"{Format(a)} / {Format(b)} {a.Unit}", hints.Count == 0 ? null : string.Join(" · ", hints),
            TagText(passed), TagCss(passed));
    }

    private static string ValueText(FlightMetricDto metric) => $"{Format(metric)} {metric.Unit}";

    private static string Format(FlightMetricDto metric) => metric.Unit switch
    {
        "mAh" => Number0(metric.Value),
        "%" => metric.Value.ToString("0", Culture),
        "mAh/m" => metric.Value.ToString("0.00", Culture),
        _ => Math.Abs(metric.Value) >= 100 ? metric.Value.ToString("0", Culture) : metric.Value.ToString("0.0", Culture)
    };

    private static string Comparison(FlightMetricDto metric) => MetricDefinitions.Find(metric.Name)?.Comparison switch
    {
        ThresholdComparison.AtLeast => "≥",
        ThresholdComparison.WithinPlusMinus => "±",
        _ => "≤"
    };

    private string TagText(bool? passed) => passed switch
    {
        true => L["Enum:FlightResult.Pass"].Value.ToUpperInvariant(),
        false => L["Enum:FlightResult.Fail"].Value.ToUpperInvariant(),
        null => L["FlightAnalysis:None"]
    };

    private static string TagCss(bool? passed) => passed switch
    {
        true => "ok",
        false => "bad",
        null => "grey"
    };

    private static string Plain(double value) => value.ToString("0.##", Culture);

    private static string Number0(double value) => value.ToString("#,0", Culture);

    private static string Number1(double value) => value.ToString("0.0", Culture);

    private static string Number2(double value) => value.ToString("0.00", Culture);
}
