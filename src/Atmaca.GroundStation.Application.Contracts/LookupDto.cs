using System;

namespace Atmaca.GroundStation;

/// <summary>Id and display name for drop-down lists.</summary>
public class LookupDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;
}
