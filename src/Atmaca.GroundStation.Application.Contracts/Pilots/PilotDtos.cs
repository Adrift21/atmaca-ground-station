using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Auditing;

namespace Atmaca.GroundStation.Pilots;

public class PilotDto
{
    public Guid Id { get; set; }

    public int Number { get; set; }

    public string Name { get; set; } = string.Empty;

    public PilotType Type { get; set; }

    public Guid? PilotProfileId { get; set; }

    public Guid? SafetyParameterSetId { get; set; }

    public bool ShgmRegistered { get; set; }

    /// <summary>UTC.</summary>
    public DateTime? RegistrationDate { get; set; }

    public bool DataConsent { get; set; }

    /// <summary>UTC.</summary>
    public DateTime? DataConsentDate { get; set; }

    public bool IsErased { get; set; }
}

/// <summary>Pilot form (UC-17 step 5).</summary>
public class CreateUpdatePilotDto
{
    /// <summary>Personal data: excluded from the audit log so that an erase leaves no copy (KVKK).</summary>
    [Required]
    [StringLength(PilotConsts.MaxNameLength)]
    [DisableAuditing]
    public string Name { get; set; } = string.Empty;

    public PilotType Type { get; set; } = PilotType.Guest;

    [Required]
    public Guid? PilotProfileId { get; set; }

    [Required]
    public Guid? SafetyParameterSetId { get; set; }

    public bool ShgmRegistered { get; set; }

    /// <summary>UTC.</summary>
    public DateTime? RegistrationDate { get; set; }

    public bool DataConsent { get; set; }

    /// <summary>UTC.</summary>
    public DateTime? DataConsentDate { get; set; }
}

public class GetPilotListInput
{
    /// <summary>Also list deleted pilots (e.g. to erase their data on a KVKK request).</summary>
    public bool IncludeDeleted { get; set; }
}

public class PilotFormOptionsDto
{
    public List<PilotProfileLookupDto> Profiles { get; set; } = [];

    /// <summary>Latest version of every set, plus the pilot's current version if it is older.</summary>
    public List<ParameterSetLookupDto> ParameterSets { get; set; } = [];
}

public class PilotProfileLookupDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public PilotType Type { get; set; }
}

public class ParameterSetLookupDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Version { get; set; }

    public PilotType Type { get; set; }

    public bool IsLatest { get; set; }
}
