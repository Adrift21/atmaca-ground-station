using System;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace Atmaca.GroundStation.Pilots;

public class PilotTests
{
    private static Pilot NewPilot(string name = "elif", int number = 5) =>
        new Pilot(Guid.NewGuid(), number, name, PilotType.Guest)
            .SetShgmRegistration(true, new DateTime(2026, 11, 20))
            .SetDataConsent(true, new DateTime(2026, 11, 20));

    [Fact]
    public void Erase_Removes_Personal_Data_And_Keeps_The_Number()
    {
        var setId = Guid.NewGuid();
        var pilot = NewPilot().AssignParameterSet(setId);

        pilot.Erase();

        pilot.Name.ShouldBe("Pilot #5");
        pilot.Number.ShouldBe(5);
        pilot.IsErased.ShouldBeTrue();
        pilot.ShgmRegistered.ShouldBeFalse();
        pilot.RegistrationDate.ShouldBeNull();
        pilot.DataConsent.ShouldBeFalse();
        pilot.DataConsentDate.ShouldBeNull();
        pilot.SafetyParameterSetId.ShouldBe(setId);
        pilot.DisplayName.ShouldBe("Pilot #5");
    }

    [Fact]
    public void Erased_Pilot_Cannot_Be_Edited()
    {
        var pilot = NewPilot();
        pilot.Erase();

        Should.Throw<BusinessException>(() => pilot.SetName("elif")).Code
            .ShouldBe(GroundStationDomainErrorCodes.PilotErased);
        Should.Throw<BusinessException>(() => pilot.SetDataConsent(true, DateTime.UtcNow));
        Should.Throw<BusinessException>(() => pilot.AssignParameterSet(Guid.NewGuid()));
    }

    [Fact]
    public void Without_Consent_The_Display_Name_Is_Anonymous()
    {
        var pilot = NewPilot("umut", 3);
        pilot.DisplayName.ShouldBe("umut");

        pilot.SetDataConsent(false, null);

        pilot.DisplayName.ShouldBe("Pilot #3");
        pilot.Name.ShouldBe("umut");
        pilot.DataConsentDate.ShouldBeNull();
    }

    [Fact]
    public void Registration_Date_Is_Dropped_When_Not_Registered()
    {
        var pilot = NewPilot().SetShgmRegistration(false, new DateTime(2026, 11, 20));

        pilot.ShgmRegistered.ShouldBeFalse();
        pilot.RegistrationDate.ShouldBeNull();
    }

    [Fact]
    public void Name_And_Number_Are_Required()
    {
        Should.Throw<ArgumentException>(() => new Pilot(Guid.NewGuid(), 1, " ", PilotType.Owner));
        Should.Throw<ArgumentException>(() => new Pilot(Guid.NewGuid(), 0, "kaan", PilotType.Owner));
    }
}
