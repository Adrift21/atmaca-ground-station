using System;
using System.Collections.Generic;
using Atmaca.GroundStation.ParameterSets;

namespace Atmaca.GroundStation.Pilots;

public class PilotListItemDto
{
    public Guid Id { get; set; }

    public int Number { get; set; }

    public string Name { get; set; } = string.Empty;

    public PilotType Type { get; set; }

    public string? ProfileName { get; set; }

    public string? ParameterSetName { get; set; }

    public int? ParameterSetVersion { get; set; }

    /// <summary>Version of the pilot's set loaded on each drone; a warning while it is not the pilot's version.</summary>
    public List<ParameterSetLoadDto> ParameterSetDrones { get; set; } = [];

    public bool ShgmRegistered { get; set; }

    public DateTime? RegistrationDate { get; set; }

    public bool DataConsent { get; set; }

    public bool IsErased { get; set; }

    public bool IsDeleted { get; set; }
}
