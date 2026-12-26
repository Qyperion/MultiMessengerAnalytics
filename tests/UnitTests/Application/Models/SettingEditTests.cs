using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class SettingEditTests
{
    [Fact]
    public void Steps_CollectIntoOneChange_OfTheLastValue()
    {
        var edit = new SettingEdit();
        edit.Receive(60);

        edit.Edit(61);
        edit.Edit(62);
        edit.Edit(63);

        edit.Shown.Should().Be(63);
        edit.TakeChange().Should().Be(63);
        edit.TakeChange().Should().BeNull();
        edit.Shown.Should().Be(63);
    }

    [Fact]
    public void StepsBackToTheSavedValue_AreNoChange()
    {
        var edit = new SettingEdit();
        edit.Receive(60);

        edit.Edit(61);
        edit.Edit(60);

        edit.TakeChange().Should().BeNull();
        edit.Shown.Should().Be(60);
    }

    [Fact]
    public void TheSameSavedValueAgain_KeepsAnEditNotHandedOnYet()
    {
        var edit = new SettingEdit();
        edit.Receive(60);
        edit.Edit(61);

        edit.Receive(60);

        edit.Shown.Should().Be(61);
        edit.TakeChange().Should().Be(61);
    }

    [Fact]
    public void ASavedValueThatMoved_ReplacesTheEdit()
    {
        var edit = new SettingEdit();
        edit.Receive(47);
        edit.Edit(48);

        edit.Receive(60);

        edit.Shown.Should().Be(60);
        edit.TakeChange().Should().BeNull();
    }

    [Fact]
    public void TheHandedOnValue_ComingBackAsTheSavedOne_ChangesNothing()
    {
        var edit = new SettingEdit();
        edit.Receive(60);
        edit.Edit(61);
        edit.TakeChange();

        edit.Receive(61);

        edit.Shown.Should().Be(61);
        edit.TakeChange().Should().BeNull();
    }
}
