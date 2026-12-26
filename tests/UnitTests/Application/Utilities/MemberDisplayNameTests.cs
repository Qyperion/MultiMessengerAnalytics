using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class MemberDisplayNameTests
{
    [Fact]
    public void Of_ANamelessAccount_ReadsNoNameAndItsId()
    {
        // Arrange
        var user = new User { Id = TestPeople.NamelessMemberId };

        // Act & Assert
        MemberDisplayName.Of(user).Should().Be($"No name · {TestPeople.NamelessMemberId}");
        user.FullName.Should().Be(TestPeople.NamelessMemberId, "the id fallback of FullName itself stays");
    }

    [Fact]
    public void Of_ANamedAccount_KeepsItsName()
    {
        // Arrange
        var user = new User { Id = "1", FirstName = "Mara", LastName = "Member" };

        // Act & Assert
        MemberDisplayName.Of(user).Should().Be("Mara Member");
    }

    [Fact]
    public void Of_IsIdempotent()
    {
        // Act & Assert
        MemberDisplayName.Of("No name · 42", "42").Should().Be("No name · 42");
    }

    [Theory]
    [InlineData("Bob", "Bob")]
    [InlineData("42", "No name · 42")]
    [InlineData(null, "No name · 42")]
    [InlineData("", "No name · 42")]
    [InlineData("  ", "No name · 42")]
    public void OfResult_WritesAResultWithoutAName_OutByItsId(string? name, string expected)
    {
        // Act & Assert
        MemberDisplayName.OfResult(name, "42").Should().Be(expected);
    }

    [Theory]
    [InlineData("u1", "Ann")]
    [InlineData("u2", "—")]
    [InlineData("u3", "—")]
    public void FromMap_NamesAMappedMember_AndDashesAnIdTheMapNamesNoOneBy(string userId, string expected)
    {
        // Arrange
        var nameById = new Dictionary<string, string> { ["u1"] = "Ann", ["u3"] = " " };

        // Act & Assert
        MemberDisplayName.FromMap(nameById, userId).Should().Be(expected);
    }

    [Theory]
    [InlineData("42", "42", "42")]
    [InlineData("No name · 42", "42", "42")]
    [InlineData("Bob", "42", null)]
    [InlineData("42", null, null)]
    public void NamelessIdOf_FindsTheIdBehindARawOrWrittenOutName(string name, string? id, string? expected)
    {
        // Act & Assert
        MemberDisplayName.NamelessIdOf(name, id).Should().Be(expected);
    }

    [Fact]
    public void GroupPresentation_WritesANamelessMemberOut_ByEveryResolver()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(userCount: 4, includeServiceMessages: false);
        users[2] = users[2] with { FirstName = string.Empty, LastName = string.Empty };
        var context = new GroupPresentationContext(
            new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group));
        var nameless = context.UsersStatistics.Single(stats => stats.MemberId == "g3");

        // Act & Assert
        GroupPresentationContext.ResolveMemberName(nameless).Should().Be("No name · g3");
        context.ResolveUserName("g3").Should().Be("No name · g3");
        context.DisplayNameOf("g3").Should().Be("No name · g3");
        context.DisplayNameOf("User1 Member01").Should().Be("User1 Member01");
    }

    [Fact]
    public void OfScope_NamesTheAggregateLikeItsSeries_AndAMemberByName()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b");

        // Act & Assert
        MemberDisplayName.OfScope(stats.WholeDialogStatistics).Should().Be(ChartStatistics.AllSeriesName);
        MemberDisplayName.OfScope(stats.UsersStatistics.Single(scope => scope.User is { Id: "a" })).Should().Be("A");
    }

    [Fact]
    public void SeriesDisplayName_WritesANamelessMemberOut_AndKeepsTheAggregate()
    {
        // Act & Assert
        new ChartSeries(TestPeople.NamelessMemberId, TestPeople.NamelessMemberId, []).DisplayName.Should().Be($"No name · {TestPeople.NamelessMemberId}");
        new ChartSeries("Mara Member", "1", []).DisplayName.Should().Be("Mara Member");
        new ChartSeries(ChartStatistics.AllSeriesName, null, []).DisplayName.Should().Be("All");
        new TrendSeries(TestPeople.NamelessMemberId, TestPeople.NamelessMemberId, []).DisplayName.Should().Be($"No name · {TestPeople.NamelessMemberId}");
    }

    [Theory]
    [InlineData(TestPeople.NamelessMemberId, TestPeople.NamelessMemberId, $"No name · {TestPeople.NamelessMemberId}")]
    [InlineData("", TestPeople.NamelessMemberId, $"No name · {TestPeople.NamelessMemberId}")]
    [InlineData("Pat", TestPeople.PartnerId, "Pat")]
    public void ResolveChatName_WritesAChatWithANamelessPartnerOut(string name, string dialogId, string expected)
    {
        // Act & Assert
        GlobalPresentationContext.ResolveChatName(name, dialogId).Should().Be(expected);
    }

    [Theory]
    [InlineData("", "", $"No name · {TestPeople.NamelessMemberId}")]
    [InlineData("Pat", "", "Pat")]
    [InlineData("Mara", "Member", "Mara Member")]
    public void Of_AProviderUser_WritesTheEmptyNameOfANamelessAccountOut(string firstName, string lastName, string expected)
    {
        // Arrange
        var user = new DtoUser { Id = TestPeople.NamelessMemberId, FirstName = firstName, LastName = lastName };

        // Act & Assert
        MemberDisplayName.Of(user).Should().Be(expected);
    }

    [Fact]
    public void DisplayTitle_NamesAPrivateChatAfterItsPartner_AndKeepsAGroupTitle()
    {
        // Arrange
        var nameless = ConversationDescriptor.FromDialog(new DtoDialog { Id = TestPeople.NamelessMemberId, Recipient = new DtoUser { Id = TestPeople.NamelessMemberId } });
        var named = ConversationDescriptor.FromDialog(new DtoDialog { Id = TestPeople.PartnerId, Recipient = new DtoUser { Id = TestPeople.PartnerId, FirstName = "Pat" } });
        var group = ConversationDescriptor.FromChat(new DtoChat { Id = TestPeople.GroupChatId, Title = "Group One" });

        // Act & Assert
        nameless.DisplayTitle.Should().Be($"No name · {TestPeople.NamelessMemberId}");
        named.DisplayTitle.Should().Be("Pat");
        group.DisplayTitle.Should().Be("Group One");
    }
}
