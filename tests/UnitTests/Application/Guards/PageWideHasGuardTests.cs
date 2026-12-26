using AwesomeAssertions;

using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Guards;

/// <summary>Chrome checks a :has() whose subject holds the whole page against all of it on every change of the page, so
/// with a chat's tabs open each chart update grew many times slower. A rule on the page's root looks only down a line of
/// children (:has(> …)), or the layout puts a class on the root instead.</summary>
public partial class PageWideHasGuardTests
{
    private static readonly string[] BuildOutputs = ["bin", "obj"];

    private const string VendoredAssets = "wwwroot/lib";

    [Fact]
    public void NoStyleSheet_SearchesTheWholePageWithHas()
    {
        // Arrange
        var application = RepositoryFiles.PathOf("src", "Application");

        // Act
        var offenders = Directory.EnumerateFiles(application, "*.css", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(application, path).Replace(Path.DirectorySeparatorChar, '/'))
            .Where(file => !file.StartsWith(VendoredAssets, StringComparison.Ordinal)
                && !BuildOutputs.Any(output => file.StartsWith(output + "/", StringComparison.Ordinal)))
            .SelectMany(file => PageWideHas().Matches(Comment().Replace(File.ReadAllText(Path.Combine(application, file)), string.Empty))
                .Select(match => $"{file}: {match.Value}"))
            .ToList();

        // Assert
        offenders.Should().BeEmpty();
    }

    [Theory]
    [InlineData("body:has(.global-picker-footer) .ant-back-top {")]
    [InlineData(".ant-design-pro:has(.app-no-footer) .app-footer {")]
    [InlineData(".ant-design-pro.screen-lg:has(.app-no-sidebar) .ant-pro-sider,")]
    [InlineData("html:has(.ant-modal-open) {")]
    [InlineData("body:not(:has(.marker)) {")]
    public void PageWideHas_FindsADescendantSearchFromThePageRoot(string css) =>
        PageWideHas().IsMatch(css).Should().BeTrue();

    [Theory]
    [InlineData("body:has(> div > .ant-modal-root.ant-modal-open > .ant-modal-mask),")]
    [InlineData(".ant-design-pro.app-no-footer .app-footer {")]
    [InlineData(".kpi-card.ant-card:has(.kpi-card__action) {")]
    [InlineData("body .ant-pro-sider-menu > .ant-menu-item:has(a[href=\"/settings\"]) {")]
    [InlineData(".app-no-back-top ~ .ant-back-top {")]
    public void PageWideHas_LeavesOtherSelectorsAlone(string css) =>
        PageWideHas().IsMatch(css).Should().BeFalse();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"(?<![\w.#-])(?:html|body|:root|\.ant-design-pro)(?:[.#][\w-]+|\[[^\]]*\])*(?::not\()?:has\(\s*(?!>)")]
    private static partial Regex PageWideHas();
}
