using System;
using System.Diagnostics.CodeAnalysis;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Atmaca.GroundStation.TestSessions;

/// <summary>
/// A planned or completed field test with objectives, weather, observer and linked flights (UC-22).
/// Flights refer to the session through <c>Flight.TestSessionId</c>.
/// </summary>
public class TestSession : FullAuditedAggregateRoot<Guid>
{
    public string Name { get; private set; }

    /// <summary>Planned or actual start of the session.</summary>
    public DateTime Date { get; private set; }

    public string Field { get; private set; }

    /// <summary>Objectives, usually success-criteria IDs such as "SC-6, SC-7".</summary>
    public string? Objectives { get; private set; }

    /// <summary>Mean wind speed in km/h.</summary>
    public double? WindSpeed { get; private set; }

    /// <summary>Temperature in °C.</summary>
    public double? Temperature { get; private set; }

    /// <summary>Safety observer (NFR-L3).</summary>
    public string? Observer { get; private set; }

    public TestSessionStatus Status { get; private set; }

    public string? Notes { get; private set; }

    protected TestSession()
    {
        Name = null!;
        Field = null!;
    }

    public TestSession(Guid id, string name, DateTime date, string field)
        : base(id)
    {
        SetName(name);
        SetDate(date);
        SetField(field);
        Status = TestSessionStatus.Planned;
    }

    [MemberNotNull(nameof(Name))]
    public TestSession SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), TestSessionConsts.MaxNameLength);
        return this;
    }

    public TestSession SetDate(DateTime date)
    {
        Date = date;
        return this;
    }

    [MemberNotNull(nameof(Field))]
    public TestSession SetField(string field)
    {
        Field = Check.NotNullOrWhiteSpace(field, nameof(field), TestSessionConsts.MaxFieldLength);
        return this;
    }

    public TestSession SetObjectives(string? objectives)
    {
        Objectives = Check.Length(objectives, nameof(objectives), TestSessionConsts.MaxObjectivesLength);
        return this;
    }

    public TestSession SetObserver(string? observer)
    {
        Observer = Check.Length(observer, nameof(observer), TestSessionConsts.MaxObserverLength);
        return this;
    }

    public TestSession SetConditions(double? windSpeed, double? temperature)
    {
        WindSpeed = windSpeed;
        Temperature = temperature;
        return this;
    }

    public TestSession SetNotes(string? notes)
    {
        Notes = Check.Length(notes, nameof(notes), TestSessionConsts.MaxNotesLength);
        return this;
    }

    public void Complete()
    {
        Status = TestSessionStatus.Completed;
    }

    public void Cancel()
    {
        Status = TestSessionStatus.Cancelled;
    }
}
