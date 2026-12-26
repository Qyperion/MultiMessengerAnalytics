using AntDesign;

using AwesomeAssertions;

using BlazorECharts;
using BlazorECharts.Options;
using BlazorECharts.Values;
using BlazorECharts.Values.Signatures;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using OneOf;

using System.Text.Json;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class SafeEChartTests
{
    private const string FlagFontFamily = "\"Twemoji Country Flags\"";

    [Fact]
    public void TheDefaults_DrawFlagsWithTheFontThePagesLoad()
    {
        // Act
        var probe = new Probe(new ActivityThemeRiver(), new ChartOptions());

        // Assert
        EChartJson.Write(probe.ChartDefaults).GetProperty("textStyle").GetProperty("fontFamily").GetString()
            .Should().StartWith(FlagFontFamily);
        string wwwroot = RepositoryFiles.PathOf("src", "Application", "wwwroot");
        File.ReadAllText(Path.Combine(wwwroot, "css", "fonts.css")).Should().Contain($"font-family: {FlagFontFamily};");
        File.ReadAllText(Path.Combine(wwwroot, "js", "flag-font.js")).Should().Contain($"'{FlagFontFamily}'");
        File.Exists(Path.Combine(wwwroot, "fonts", "TwemojiCountryFlags.woff2")).Should().BeTrue();
    }

    [Fact]
    public void TheDefaults_GiveTheButtonThatSavesTheChartAsAPicture_NamedAfterItsOwner()
    {
        // Act
        var probe = new Probe(new ActivityThemeRiver(), new ChartOptions());

        // Assert
        var feature = EChartJson.Write(probe.ChartDefaults).GetProperty("toolbox").GetProperty("feature");
        var save = feature.GetProperty("saveAsImage");
        save.GetProperty("name").GetString().Should().Be("activity-theme-river");
        save.GetProperty("title").GetString().Should().Be(EChartSaving.ButtonTitle);
        save.GetProperty("type").GetString().Should().Be("png");
        save.GetProperty("pixelRatio").GetInt32().Should().Be(2);
        save.GetProperty("backgroundColor").GetString().Should().Be("#fff", "a transparent picture reads black in most viewers");
        feature.TryGetProperty("dataView", out _).Should().BeFalse("its table shows raw numbers and dates");
    }

    [Fact]
    public void TheButton_NamesItselfInATooltip_InsteadOfACaptionUnderTheIcon()
    {
        // Act
        var probe = new Probe(new ActivityThemeRiver(), new ChartOptions());

        // Assert
        var json = EChartJson.Write(probe.ChartDefaults);
        var toolbox = json.GetProperty("toolbox");
        toolbox.GetProperty("showTitle").GetBoolean().Should().BeFalse("ECharts' caption lands on a legend in the corner");
        toolbox.GetProperty("tooltip").GetProperty("show").GetBoolean().Should().BeTrue();
        EChartSaving.Toolbox("chart").Tooltip!.Formatter!.Value.TryGet(out JsFunction<ToolboxComponentOptionTooltipFormatterAlternativeSignature>? formatter)
            .Should().BeTrue();
        formatter.Should().Be(ChartCallbacks.ButtonTitle);
        var tooltip = json.GetProperty("tooltip");
        tooltip.ValueKind.Should().Be(JsonValueKind.Array, "a chart's own tooltip object replaces an array whole instead of merging into it");
        tooltip[0].GetProperty("trigger").GetString()
            .Should().Be("none", "the button's tooltip needs the chart's, which must not start showing on marks");
    }

    [Fact]
    public void AGivenFileName_ReplacesTheOwnersName()
    {
        // Act
        var probe = new Probe(new ActivityThemeRiver(), new ChartOptions(), WordCloudChart.FileName);

        // Assert
        EChartJson.Write(probe.ChartDefaults).GetProperty("toolbox").GetProperty("feature").GetProperty("saveAsImage").GetProperty("name").GetString()
            .Should().Be("word-cloud");
    }

    [Fact]
    public void TheDefaults_StayTheSameObject_ForTheNextOptions()
    {
        // Arrange
        var probe = new Probe(new ActivityThemeRiver(), new ChartOptions());
        var first = probe.ChartDefaults;

        // Act
        probe.Render(new ChartOptions());

        // Assert
        probe.ChartDefaults.Should().BeSameAs(first, "new defaults would apply to the chart as new options do");
    }

    [Fact]
    public void TheChartsOwnOptions_AreLeftAsTheyAre()
    {
        // Arrange
        var options = new ChartOptions();

        // Act
        _ = new Probe(new MemberRaceChart(), options);

        // Assert
        var json = EChartJson.Write(options);
        json.TryGetProperty("toolbox", out _).Should().BeFalse();
        json.TryGetProperty("tooltip", out _).Should().BeFalse();
    }

    [Fact]
    public void AChartWithoutOptions_IsLeftAlone()
    {
        // Act
        var act = () => new Probe(new ActivityThemeRiver(), options: null);

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void AChartWithoutOptions_ShowsItsEmptyText_InPlaceOfTheChart()
    {
        // Act
        var drawn = TreeProbe.Draw(options: null, emptyText: "Nothing to draw.");

        // Assert
        drawn.Component.Should().Be<Empty>();
        drawn.Parameters[nameof(Empty.Description)].Should().BeAssignableTo<IOneOf>().Which.Value.Should().Be("Nothing to draw.");
    }

    [Fact]
    public void AChartWithoutOptionsOrEmptyText_IsDrawnEmpty()
    {
        // Act
        var drawn = TreeProbe.Draw(options: null, emptyText: null);

        // Assert
        drawn.Component.Should().Be<EChart>();
    }

    [Fact]
    public void AChartWithOptions_IsDrawn_WhateverItsEmptyText()
    {
        // Arrange
        var options = new ChartOptions();

        // Act
        var drawn = TreeProbe.Draw(options, emptyText: "Nothing to draw.");

        // Assert
        drawn.Component.Should().Be<EChart>();
        drawn.Parameters[nameof(EChart.Options)].Should().BeSameAs(options);
    }

    private sealed class Probe : SafeEChartComponent
    {
        public Probe(IComponent owner, ChartOptions? options, string? fileName = null)
        {
            Owner = owner;
            FileName = fileName;
            Render(options);
        }

        public ChartOptions ChartDefaults => Defaults;

        public void Render(ChartOptions? options)
        {
            Options = options;
            OnParametersSet();
        }
    }

    private sealed class TreeProbe : SafeEChart
    {
        private TreeProbe(ChartOptions? options, string? emptyText)
        {
            Owner = new ActivityThemeRiver();
            Options = options;
            EmptyText = emptyText;
            OnParametersSet();
        }

#pragma warning disable BL0006 // Without a browser, the render tree is the only place the drawn component can be read.
        public static (Type Component, Dictionary<string, object> Parameters) Draw(ChartOptions? options, string? emptyText)
        {
            var tree = new RenderTreeBuilder();
            new TreeProbe(options, emptyText).BuildRenderTree(tree);
            var frames = tree.GetFrames();
            var drawn = frames.Array.Take(frames.Count).SkipWhile(frame => frame.FrameType != RenderTreeFrameType.Component).ToList();
            var parameters = drawn
                .Skip(1)
                .TakeWhile(frame => frame.FrameType == RenderTreeFrameType.Attribute)
                .ToDictionary(frame => frame.AttributeName, frame => frame.AttributeValue);
            return (drawn[0].ComponentType, parameters);
        }
#pragma warning restore BL0006
    }
}
