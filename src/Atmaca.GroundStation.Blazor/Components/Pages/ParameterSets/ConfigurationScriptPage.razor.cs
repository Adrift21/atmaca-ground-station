using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Blazor.Components.Shared;
using Atmaca.GroundStation.ParameterSets;
using Atmaca.GroundStation.Permissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Atmaca.GroundStation.Blazor.Components.Pages.ParameterSets;

public partial class ConfigurationScriptPage
{
    [Parameter]
    public Guid SetId { get; set; }

    /// <summary>A recorded script to show.</summary>
    [SupplyParameterFromQuery(Name = "script")]
    public Guid? ScriptId { get; set; }

    [Inject]
    private IConfigurationScriptAppService ScriptAppService { get; set; } = null!;

    [Inject]
    private IJSRuntime JS { get; set; } = null!;

    private ScriptOptionsDto? Options { get; set; }
    private ConfigurationScriptDto? Script { get; set; }
    private ScriptDiffDto? Diff { get; set; }
    private string? DiffMessage { get; set; }
    private string FirmwareSeries { get; set; } = string.Empty;
    private Guid DroneId { get; set; }
    private int FirstSlot { get; set; }
    private bool CanGenerate { get; set; }
    private bool Busy { get; set; }
    private bool Copied { get; set; }

    /// <summary>True after "Generate" on this page, null when a recorded script was opened.</summary>
    private bool? JustGenerated { get; set; }

    private IReadOnlyList<string> Errors { get; set; } = [];
    private string? _loadedKey;

    private ScriptTemplateDto? SelectedTemplate => Options?.Templates.FirstOrDefault(t => t.FirmwareSeries == FirmwareSeries);

    private IEnumerable<string> ScriptLines => Script!.Text.TrimEnd('\n').Split('\n');

    /// <summary>24.0.E1: the drone is recorded with a firmware that the selected template does not cover.</summary>
    private string? DroneFirmwareNote
    {
        get
        {
            var drone = Options?.Drones.FirstOrDefault(d => d.Id == DroneId);
            var template = SelectedTemplate;
            if (drone?.FirmwareVersion == null || template == null || drone.TemplateId == template.Id)
            {
                return null;
            }

            return L["Script:DroneFirmware", drone.Name, drone.FirmwareVersion, template.DisplayName];
        }
    }

    protected override async Task OnInitializedAsync()
    {
        CanGenerate = await AuthorizationService.IsGrantedAsync(GroundStationPermissions.Scripts.Generate);
    }

    protected override async Task OnParametersSetAsync()
    {
        var key = $"{SetId}|{ScriptId}";
        if (key == _loadedKey)
        {
            return;
        }

        _loadedKey = key;
        Options = await ScriptAppService.GetOptionsAsync(SetId);
        SetPageHeader(L["Script:Title"], $"{L["Menu:SafetyParameters"]} › {Options.SetName} › {L["ParameterSets:Script"]}");
        FirmwareSeries = Options.Templates.FirstOrDefault()?.FirmwareSeries ?? string.Empty;
        DroneId = Options.Drones.FirstOrDefault()?.Id ?? Guid.Empty;
        FirstSlot = Options.DefaultFirstSlot;
        Diff = null;
        DiffMessage = null;
        Errors = [];
        JustGenerated = null;
        Script = ScriptId == null ? null : await ScriptAppService.GetAsync(ScriptId.Value);
        if (Script != null)
        {
            FirstSlot = Script.FirstSlot;
        }
    }

    private async Task GenerateAsync()
    {
        Busy = true;
        ConfigurationScriptDto? generated = null;
        Errors = await SubmitAsync(async () => generated = await ScriptAppService.GenerateAsync(SetId,
            new GenerateConfigurationScriptDto { DroneId = DroneId, FirmwareVersion = FirmwareSeries, FirstSlot = FirstSlot }));
        Busy = false;
        if (generated == null)
        {
            return;
        }

        Script = generated;
        JustGenerated = true;
        Diff = null;
        DiffMessage = null;
        Options = await ScriptAppService.GetOptionsAsync(SetId);
        _loadedKey = $"{SetId}|{generated.Id}";
        NavigationManager.NavigateTo($"/parameter-sets/{SetId}/script?script={generated.Id}", replace: true);
    }

    private async Task ToggleDiffAsync()
    {
        if (Diff != null || DiffMessage != null)
        {
            Diff = null;
            DiffMessage = null;
            return;
        }

        Diff = await ScriptAppService.GetDiffAsync(Script!.Id);
        DiffMessage = Diff == null
            ? L["Script:NoPrevious"]
            : L["Script:DiffSummary", Diff.PreviousSetVersion, GsFormat.DateTime(Local(Diff.PreviousGeneratedAt)), Diff.Added, Diff.Removed];
    }

    private async Task CopyAsync()
    {
        await JS.InvokeVoidAsync("navigator.clipboard.writeText", Script!.Text);
        Copied = true;
    }

    private static string LineCss(string line) => line switch
    {
        _ when line.StartsWith('#') => "c",
        _ when line.StartsWith("set ", StringComparison.Ordinal) => "s",
        _ when line.StartsWith("logic ", StringComparison.Ordinal) => "l",
        "save" => "k",
        _ => string.Empty
    };

    private static string DiffCss(string kind) => kind switch
    {
        "+" => "add",
        "-" => "del",
        _ => "same"
    };
}
