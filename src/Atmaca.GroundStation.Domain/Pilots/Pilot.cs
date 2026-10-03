using System;
using System.Diagnostics.CodeAnalysis;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Atmaca.GroundStation.Pilots;

/// <summary>
/// A person who flies ATMACA (RAD Table 40). Created through <see cref="PilotManager"/>, which assigns the
/// <see cref="Number"/> and checks the profile and parameter-set rules.
/// <para>
/// Two ways to remove a pilot: <b>delete</b> (soft delete) takes the pilot out of the lists and assignments, but
/// the flights keep showing who flew them; <b><see cref="Erase"/></b> removes the personal data on a KVKK request
/// and leaves only "Pilot #n" — also for a deleted pilot.
/// </para>
/// </summary>
public class Pilot : FullAuditedAggregateRoot<Guid>
{
    /// <summary>1, 2, 3 … in order of creation; never reused. Used for the anonymous name "Pilot #n".</summary>
    public int Number { get; private set; }

    public string Name { get; private set; }

    public PilotType Type { get; private set; }

    /// <summary>Transmitter profile (ATMACA-OWNER / ATMACA-GUEST).</summary>
    public Guid? PilotProfileId { get; private set; }

    /// <summary>Assigned safety parameter set version.</summary>
    public Guid? SafetyParameterSetId { get; private set; }

    /// <summary>Confirmed SHGM pilot registration (NFR-L1).</summary>
    public bool ShgmRegistered { get; private set; }

    public DateTime? RegistrationDate { get; private set; }

    /// <summary>Explicit consent to store flight data (KVKK, NFR-L5).</summary>
    public bool DataConsent { get; private set; }

    public DateTime? DataConsentDate { get; private set; }

    public bool IsErased { get; private set; }

    /// <summary>"Pilot #n".</summary>
    public string AnonymousName => FormatAnonymousName(Number);

    /// <summary>
    /// Name shown everywhere outside the pilot administration (flights, sets, filters): without consent the
    /// flights are not linked to the pilot by name (UC-17 exception 17.0.E1), after an erase only "Pilot #n" exists.
    /// </summary>
    public string DisplayName => DataConsent ? Name : AnonymousName;

    protected Pilot()
    {
        Name = null!;
    }

    internal Pilot(Guid id, int number, string name, PilotType type)
        : base(id)
    {
        Number = Check.Range(number, nameof(number), 1, int.MaxValue);
        SetName(name);
        Type = type;
    }

    public static string FormatAnonymousName(int number) => string.Format(PilotConsts.AnonymousNameFormat, number);

    [MemberNotNull(nameof(Name))]
    public Pilot SetName(string name)
    {
        EnsureNotErased();
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), PilotConsts.MaxNameLength);
        return this;
    }

    /// <summary>Use <see cref="PilotManager.ChangeAsync"/> to keep the guest rules.</summary>
    internal Pilot SetType(PilotType type)
    {
        EnsureNotErased();
        Type = type;
        return this;
    }

    /// <summary>Use <see cref="PilotManager.ChangeAsync"/> to keep the guest rules.</summary>
    internal Pilot AssignProfile(Guid? pilotProfileId)
    {
        EnsureNotErased();
        PilotProfileId = pilotProfileId;
        return this;
    }

    /// <summary>Use <see cref="PilotManager.ChangeAsync"/> to keep the guest rules.</summary>
    internal Pilot AssignParameterSet(Guid? safetyParameterSetId)
    {
        EnsureNotErased();
        SafetyParameterSetId = safetyParameterSetId;
        return this;
    }

    public Pilot SetShgmRegistration(bool registered, DateTime? registrationDate)
    {
        EnsureNotErased();
        ShgmRegistered = registered;
        RegistrationDate = registered ? registrationDate : null;
        return this;
    }

    public Pilot SetDataConsent(bool consent, DateTime? consentDate)
    {
        EnsureNotErased();
        DataConsent = consent;
        DataConsentDate = consent ? consentDate : null;
        return this;
    }

    /// <summary>
    /// Removes the personal data on request (UC-17 alternative 17.2). The record keeps only "Pilot #n", so the
    /// linked flights are anonymised. Cannot be undone; an erased pilot cannot be edited.
    /// </summary>
    public void Erase()
    {
        Name = AnonymousName;
        ShgmRegistered = false;
        RegistrationDate = null;
        DataConsent = false;
        DataConsentDate = null;
        IsErased = true;
    }

    private void EnsureNotErased()
    {
        if (IsErased)
        {
            throw new BusinessException(GroundStationDomainErrorCodes.PilotErased).WithData("Name", Name);
        }
    }
}
