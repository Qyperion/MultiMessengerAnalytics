using AntDesign;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Services.Export;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs;

public class ExportMessagesButtonTests
{
    [Fact]
    public async Task Export_FileNameUsesGregorianDateUnderThaiCulture()
    {
        var jsInvoker = new RecordingJsInvoker();
        var button = new TestButton(jsInvoker);

        using var culture = CultureScope.Use("th-TH");
        var dateBeforeExport = DateTime.Today;

        await button.ExportAsync();

        const string prefix = "dialog_p_";
        const string extension = ".json";
        var fileName = jsInvoker.DownloadedFiles.Should().ContainSingle().Subject;
        fileName.Should().StartWith(prefix).And.EndWith(extension);
        var fileDate = DateTime.ParseExact(fileName.AsSpan()[prefix.Length..^extension.Length],
            "yyyyMMdd_HHmmss", CultureInfo.InvariantCulture).Date;
        fileDate.Should().BeOnOrAfter(dateBeforeExport).And.BeOnOrBefore(DateTime.Today);
    }

    [Fact]
    public async Task Export_WhenTheDownloadFails_ReportsTheErrorAndLetsTheExportRunAgain()
    {
        // Arrange
        var jsInvoker = new RecordingJsInvoker { DownloadFailure = new InvalidOperationException("JS interop failed") };
        var button = new TestButton(jsInvoker);

        // Act
        await button.ExportAsync();

        // Assert
        button.Notifications.Should().ContainSingle()
            .Which.Type.Should().Be(NotificationType.Error);
        button.GetIsExporting().Should().BeFalse();

        jsInvoker.DownloadFailure = null;
        await button.ExportAsync();

        jsInvoker.DownloadedFiles.Should().ContainSingle();
        button.Notifications.Last().Type.Should().Be(NotificationType.Success);
    }

    private sealed class TestButton : ExportMessagesButtonComponent
    {
        public TestButton(IJSInvoker jsInvoker)
        {
            AppState = new ScopedAppState();
            ExportService = new ExportService();
            JsInvoker = jsInvoker;
            DialogId = "p";
            DialogName = "Private";
            History = DialogStatsFixture.BuildPrivate();
        }

        public List<(string Message, NotificationType Type)> Notifications { get; } = [];

        protected override Task NotifyAsync(string message, NotificationType type = NotificationType.Info, string? description = null, string? key = null)
        {
            Notifications.Add((message, type));
            return Task.CompletedTask;
        }

        public Task ExportAsync() => ExportMessagesAsync();

        public bool GetIsExporting() => IsExporting;
    }
}
