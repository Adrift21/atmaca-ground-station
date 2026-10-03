using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Atmaca.GroundStation.Blazor.Components.Shared;
using Atmaca.GroundStation.ParameterSets;
using Atmaca.GroundStation.Permissions;
using Atmaca.GroundStation.Pilots;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

namespace Atmaca.GroundStation.Blazor.Components.Pages.ParameterSets;

public partial class ParameterSetEditor
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    [Parameter]
    public Guid? Id { get; set; }

    /// <summary>"Copy" of UC-23 step 3: the form starts with the values of this version and a new name.</summary>
    [SupplyParameterFromQuery]
    public Guid? CopyFrom { get; set; }

    [Inject]
    private ISafetyParameterSetAppService ParameterSetAppService { get; set; } = null!;

    /// <summary>The version shown; null for a new set.</summary>
    private SafetyParameterSetDto? Set { get; set; }

    /// <summary>The version a new set is copied from.</summary>
    private SafetyParameterSetDto? Source { get; set; }

    private SafetyParameterValuesDto? Values { get; set; }
    private string Name { get; set; } = string.Empty;
    private PilotType Type { get; set; } = PilotType.Guest;
    private bool CanEdit { get; set; }
    private bool Dirty { get; set; }
    private bool Busy { get; set; }
    private IReadOnlyList<ParameterViolationDto> Violations { get; set; } = [];
    private HashSet<string> InvalidFields { get; set; } = [];
    private IReadOnlyList<string> SaveErrors { get; set; } = [];
    private bool SuggestionOpen { get; set; }
    private ReturnCostSuggestionDto? Suggestion { get; set; }
    private string? KHint { get; set; }
    private string? _loadedKey;

    /// <summary>The form is for a new set (also while a copy is edited) until a stored version is loaded.</summary>
    private bool IsNew => Set == null;

    private bool Editable => CanEdit && (IsNew || Set!.IsLatest);

    private string Subtitle => IsNew
        ? Source == null
            ? L["ParameterSetEditor:New"]
            : L["ParameterSetEditor:CopiedFrom", Source.Name, Source.Version]
        : Set!.CreatedBy == null
            ? L["ParameterSetEditor:VersionInfoNoAuthor", Set.Version, GsFormat.DateTime(Local(Set.CreatedAt))]
            : L["ParameterSetEditor:VersionInfo", Set.Version, GsFormat.DateTime(Local(Set.CreatedAt)), Set.CreatedBy];

    protected override async Task OnInitializedAsync()
    {
        CanEdit = await AuthorizationService.IsGrantedAsync(GroundStationPermissions.ParameterSets.Edit);
    }

    protected override async Task OnParametersSetAsync()
    {
        var key = $"{Id}|{CopyFrom}";
        if (key == _loadedKey)
        {
            return;
        }

        _loadedKey = key;

        // Blazor renders again at the first await below: hide the form until the new data is there.
        Values = null;
        Dirty = false;
        SaveErrors = [];
        KHint = null;
        Set = null;
        Source = null;
        if (Id != null)
        {
            Set = await ParameterSetAppService.GetAsync(Id.Value);
            Name = Set.Name;
            Type = Set.Type;
            Values = Set.Values;
            SetPageHeader(L["ParameterSetEditor:Title"], $"{L["Menu:SafetyParameters"]} › {Set.Name} v{Set.Version}");
        }
        else if (CopyFrom != null)
        {
            Source = await ParameterSetAppService.GetAsync(CopyFrom.Value);
            Name = L["ParameterSetEditor:CopyName", Source.Name];
            Type = Source.Type;
            Values = Source.Values;
            Dirty = true;
            SetPageHeader(L["ParameterSetEditor:NewTitle"], $"{L["Menu:SafetyParameters"]} › {Name}");
        }
        else
        {
            Name = string.Empty;
            Type = PilotType.Guest;
            Values = await ParameterSetAppService.GetDefaultsAsync(Type);
            Dirty = true;
            SetPageHeader(L["ParameterSetEditor:NewTitle"], L["Menu:SafetyParameters"]);
        }

        await ValidateAsync(markDirty: false);
    }

    private void MarkDirty() => Dirty = true;

    private async Task OnTypeChangedAsync()
    {
        Values = await ParameterSetAppService.GetDefaultsAsync(Type);
        await ValidateAsync();
    }

    private Task ValidateAsync() => ValidateAsync(markDirty: true);

    private async Task ValidateAsync(bool markDirty)
    {
        if (markDirty)
        {
            Dirty = true;
            SaveErrors = [];
        }

        Violations = await ParameterSetAppService.ValidateAsync(new ValidateSafetyParameterSetDto { Type = Type, Values = Values! });
        InvalidFields = Violations.Select(v => v.Field).ToHashSet();
    }

    private bool IsInvalid(string field) => InvalidFields.Contains(field);

    private async Task SaveAsync()
    {
        await ValidateAsync(markDirty: false);
        if (Violations.Count > 0)
        {
            return;
        }

        Busy = true;
        SafetyParameterSetDto? saved = null;
        SaveErrors = await SubmitAsync(async () => saved = IsNew
            ? await ParameterSetAppService.CreateAsync(new CreateSafetyParameterSetDto { Name = Name, Type = Type, Values = Values! })
            : await ParameterSetAppService.CreateVersionAsync(Set!.Id, Values!));
        Busy = false;
        if (saved != null)
        {
            NavigationManager.NavigateTo($"/parameter-sets/{saved.Id}");
        }
    }

    // ---------------------------------------------------------------- Suggest k (UC-23 23.1)

    private async Task OpenSuggestionAsync()
    {
        Suggestion = await ParameterSetAppService.GetReturnCostSuggestionAsync(new GetReturnCostSuggestionInput
        {
            NominalCapacity = Values!.NominalCapacityC
        });
        SuggestionOpen = true;
    }

    private async Task UseSuggestionAsync()
    {
        Values!.ReturnCostK = Suggestion!.Median!.Value;
        KHint = L["ParameterSetEditor:KEstimated", Suggestion.Flights.Count];
        SuggestionOpen = false;
        await ValidateAsync();
    }

    // ---------------------------------------------------------------- formatting

    private static string N(double value) => value.ToString("0.##", Culture);

    private static string K(double value) => value.ToString("0.00", Culture);

    private static string M(double metres) => N(metres) + " m";

    private string Between(double min, double max, string unit) =>
        L["ParameterSetEditor:Range", N(min), N(max) + (unit == "%" ? " %" : " " + unit)];
}
