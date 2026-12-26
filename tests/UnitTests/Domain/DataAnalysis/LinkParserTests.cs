using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.Models;

using System.Diagnostics;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis;

public class LinkParserTests
{
    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("a.")]
    [InlineData(".com")]
    [InlineData("http://")]
    [InlineData("a:b")]
    [InlineData("user@host")]
    [InlineData("3.14 says hi")]
    [InlineData("still.three.words and more")]
    [InlineData("dots....commas,,,, ...")]
    [InlineData("a.a.a.a.a.a.a.a.a.a.a.a.a.a.a.a.a.a.a.a")]
    public void ParseLinks_NeverThrows_OnAdversarialInput(string text)
    {
        // Arrange & Act
        var act = () => LinkParser.ParseLinks(text);

        // Assert
        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" https://example.com/path?a=b#part")]
    public void ParseLinks_LongUnbrokenText_DoesNotScanEachSuffix(string linkSuffix)
    {
        var ordinaryText = new string('a', 40_000);

        var started = Stopwatch.GetTimestamp();
        var result = LinkParser.ParseLinks(ordinaryText + linkSuffix);
        var elapsed = Stopwatch.GetElapsedTime(started);

        elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));
        if (linkSuffix.Length == 0)
        {
            result.Links.Should().BeEmpty();
            result.TextWithoutLinks.Should().Be(ordinaryText);
        }
        else
        {
            result.Links.Should().ContainSingle().Which.Url.Should().Be(linkSuffix.TrimStart());
            result.TextWithoutLinks.Should().Be(ordinaryText + " ");
        }
    }

    [Theory]
    [InlineData("go to example.com now")]
    [InlineData("visit http://user:pass@sub.example.co.uk:8080/path?a=b&c=d end")]
    [InlineData("links a.com and b.org here")]
    public void ParseLinks_EveryExtractedLink_HasDottedHost(string text)
    {
        // Arrange & Act
        var result = LinkParser.ParseLinks(text);

        // Assert
        result.Links.Should().NotBeEmpty();
        result.Links.Should().OnlyContain(link => link.Host.Contains('.'));
    }

    [Fact]
    public void ParseLinks_KeepsNonTldDottedRuns_AndExtractsRealLinks()
    {
        // Arrange & Act
        var result = LinkParser.ParseLinks("price 3.14 on example.com exactly");

        // Assert
        result.Links.Should().ContainSingle()
            .Which.Host.Should().Be("example.com");
        result.TextWithoutLinks.Should().Contain("3.14");
        result.TextWithoutLinks.Should().NotContain("example.com");
    }

    [Theory]
    [InlineData("https://shop.example.com.ua/tv_model_55x/p12345678/#tab=all", "shop.example.com.ua")]
    [InlineData("https://dev.azure.com/contoso/Sample%20Project/_git/Sample.Project.OrderService/pullrequest/1234", "dev.azure.com")]
    [InlineData("https://prod.liveshare.vsengsaas.visualstudio.com/join?0A1B2C3D4E5F60718293A4B5C6D7E8F90A1B", "prod.liveshare.vsengsaas.visualstudio.com")]
    [InlineData("https://github.com/example/ExpressionParser/wiki/Getting-Started#small-scripts", "github.com")]
    public void ParseLinks_KeepsWholeUrl_WithFragmentEncodingAndBareQuery(string url, string expectedHost)
    {
        // Arrange & Act
        var result = LinkParser.ParseLinks(url);

        // Assert
        var link = result.Links.Should().ContainSingle().Subject;
        link.Url.Should().Be(url);
        link.Host.Should().Be(expectedHost);
        result.TextWithoutLinks.Should().BeEmpty();
    }

    [Theory]
    [InlineData("see example.com/path.", "example.com/path")]
    [InlineData("(visit example.com/foo)", "example.com/foo")]
    [InlineData("is it example.com?", "example.com")]
    [InlineData("end with example.com/a?b=c!", "example.com/a?b=c")]
    [InlineData("ref en.wikipedia.org/wiki/Foo_(bar) here", "en.wikipedia.org/wiki/Foo_(bar)")]
    [InlineData("(ref example.com/Foo_(bar)))!", "example.com/Foo_(bar)")]
    public void ParseLinks_TrimsTrailingSentencePunctuation_ButKeepsBalancedBrackets(string text, string expectedUrl)
    {
        // Arrange & Act
        var result = LinkParser.ParseLinks(text);

        // Assert
        result.Links.Should().ContainSingle()
            .Which.Url.Should().Be(expectedUrl);
    }

    [Theory]
    [InlineData("see example.com/path.", "example.com/path")]
    [InlineData("#до https://example.com/#intro #після", "https://example.com/#intro")]
    [InlineData("great #summer.it was", "summer.it")]
    public void ParseLinks_RangeOfALink_IsWhereItsUrlStandsInTheText(string text, string expectedUrl)
    {
        // Arrange & Act
        var result = LinkParser.ParseLinks(text);

        // Assert
        var range = result.LinkRanges.Should().ContainSingle().Subject;
        text[range].Should().Be(expectedUrl);
        result.IsWithinALink(range.Start.Value).Should().BeTrue();
        result.IsWithinALink(range.End.Value - 1).Should().BeTrue();
        result.IsWithinALink(range.Start.Value - 1).Should().BeFalse();
        result.IsWithinALink(range.End.Value).Should().BeFalse();
    }

    [Theory]
    [InlineData("write to ann@example.com today", "write to  today")]
    [InlineData("write to ann.b@example.com today", "write to  today")]
    [InlineData("write to ann.me+news@sub.example.co.uk today", "write to  today")]
    [InlineData("пиши на олена@приклад.укр сьогодні", "пиши на  сьогодні")]
    [InlineData("look at @ann.me and @studio.design", "look at @ and @")]
    public void ParseLinks_AMailAddressOrAHandle_IsNoLink_AndStaysOutOfWords(string text, string expectedRest)
    {
        // Arrange & Act
        var result = LinkParser.ParseLinks(text);

        // Assert
        result.Links.Should().BeEmpty();
        result.LinkRanges.Should().BeEmpty();
        result.TextWithoutLinks.Should().Be(expectedRest);
    }

    [Theory]
    [InlineData("ann.b@example.com or example.org/ann", "example.org/ann")]
    [InlineData("@ann.me https://t.me/@ann.me", "https://t.me/@ann.me")]
    [InlineData("https://example.com/@ann.me/post by @ann.me", "https://example.com/@ann.me/post")]
    [InlineData("ann@example.com https://ann.b:secret@example.org/x", "https://ann.b:secret@example.org/x")]
    public void ParseLinks_ALinkBesideAnAddress_OrWithAnAtSignOfItsOwn_IsKept(string text, string expectedUrl)
    {
        // Arrange & Act
        var result = LinkParser.ParseLinks(text);

        // Assert
        result.Links.Should().ContainSingle().Which.Url.Should().Be(expectedUrl);
        text[result.LinkRanges.Should().ContainSingle().Subject].Should().Be(expectedUrl);
    }

    [Fact]
    public void ResolveLinks_UsesTextUrlTarget_NotAnchorText()
    {
        // Arrange
        var text = "click here";
        var entity = new TextEntity { Type = TextEntityType.TextUrl, Offset = 0, Length = 5, Url = "https://example.com/secret" };
        var message = new Message { Text = text, Entities = [entity] };

        // Act
        var links = LinkParser.ResolveLinks(message, LinkParser.ParseLinks(text));

        // Assert
        var link = links.Should().ContainSingle().Subject;
        link.Url.Should().Be("https://example.com/secret");
        link.Host.Should().Be("example.com");
    }

    [Fact]
    public void ResolveLinks_UsesUrlEntitySpan()
    {
        // Arrange
        const string url = "https://sub.example.co.uk/path?a=b";
        var text = $"see {url} here";
        var entity = new TextEntity { Type = TextEntityType.Url, Offset = text.IndexOf(url, StringComparison.Ordinal), Length = url.Length };
        var message = new Message { Text = text, Entities = [entity] };

        // Act
        var links = LinkParser.ResolveLinks(message, LinkParser.ParseLinks(text));

        // Assert
        var link = links.Should().ContainSingle().Subject;
        link.Url.Should().Be(url);
        link.Host.Should().Be("sub.example.co.uk");
    }

    [Fact]
    public void ResolveLinks_EntitiesPresentButNoLinkEntity_ReturnsEmpty()
    {
        // Arrange & Act
        var text = "example.com in bold";
        var entity = new TextEntity { Type = TextEntityType.Other, Offset = 0, Length = 11 };
        var message = new Message { Text = text, Entities = [entity] };

        // Assert
        LinkParser.ResolveLinks(message, LinkParser.ParseLinks(text)).Should().BeEmpty();
    }

    [Fact]
    public void ResolveLinks_SourceMarkingOnlyMentions_ReadsTheLinksOfTheText()
    {
        // Arrange
        var text = "@Alex see example.com";
        var mention = new TextEntity { Type = TextEntityType.MentionName, Offset = 0, Length = 5, UserId = "1" };
        var message = new Message { Text = text, Entities = [mention] };

        // Act
        var links = LinkParser.ResolveLinks(message, LinkParser.ParseLinks(text), entitiesAreComplete: false);

        // Assert
        links.Should().ContainSingle().Which.Host.Should().Be("example.com");
    }

    [Fact]
    public void ResolveLinks_NoEntities_FallsBackToHeuristic()
    {
        // Arrange
        var text = "go to example.com now";
        var regexResult = LinkParser.ParseLinks(text);
        var message = new Message { Text = text };

        // Act
        var links = LinkParser.ResolveLinks(message, regexResult);

        // Assert
        links.Should().BeSameAs(regexResult.Links);
        links.Should().ContainSingle().Which.Host.Should().Be("example.com");
    }

    [Theory]
    [InlineData("ASP.NET")]
    [InlineData("ML.NET")]
    [InlineData("System.IO")]
    [InlineData("M.Sc")]
    [InlineData("Foo.Bar.NET")]
    public void ParseLinks_ProductName_IsNoLink_ButStaysOutOfWords(string name)
    {
        // Arrange & Act
        var result = LinkParser.ParseLinks($"we moved to {name} today");

        // Assert
        result.Links.Should().BeEmpty();
        result.LinkRanges.Should().BeEmpty();
        result.TextWithoutLinks.Should().Be("we moved to  today");
    }

    [Theory]
    [InlineData("ASP.NET")]
    [InlineData("ML.NET")]
    [InlineData("System.IO")]
    [InlineData("M.Sc")]
    [InlineData("Foo.Bar.NET")]
    public void ResolveLinks_UrlEntityProductName_IsNoLink(string name)
    {
        // Arrange
        var text = $"we moved to {name} today";
        var entity = new TextEntity { Type = TextEntityType.Url, Offset = text.IndexOf(name, StringComparison.Ordinal), Length = name.Length };
        var message = new Message { Text = text, Entities = [entity] };

        // Act & Assert
        LinkParser.ResolveLinks(message, LinkParser.ParseLinks(text)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("nuget.org")]
    [InlineData("Z.ai")]
    [InlineData("github.com")]
    [InlineData("Fabrika.space")]
    [InlineData("https://ASP.NET/core")]
    [InlineData("www.ASP.NET")]
    [InlineData("asp.net/core")]
    public void ParseLinks_SiteTypedBareOrFullAddress_IsLink(string url)
    {
        // Arrange & Act
        var result = LinkParser.ParseLinks($"see {url} today");

        // Assert
        result.Links.Should().ContainSingle().Which.Url.Should().Be(url);
    }

    [Theory]
    [InlineData("nuget.org")]
    [InlineData("Z.ai")]
    [InlineData("github.com")]
    [InlineData("Fabrika.space")]
    [InlineData("https://ASP.NET/core")]
    [InlineData("www.ASP.NET")]
    [InlineData("asp.net/core")]
    public void ResolveLinks_UrlEntitySiteTypedBareOrFullAddress_IsLink(string url)
    {
        // Arrange
        var text = $"see {url} today";
        var entity = new TextEntity { Type = TextEntityType.Url, Offset = text.IndexOf(url, StringComparison.Ordinal), Length = url.Length };
        var message = new Message { Text = text, Entities = [entity] };

        // Act & Assert
        LinkParser.ResolveLinks(message, LinkParser.ParseLinks(text)).Should().ContainSingle().Which.Url.Should().Be(url);
    }

    [Theory]
    [InlineData("https://dotnet.microsoft.com/apps/aspnet")]
    [InlineData("ASP.NET")]
    public void ResolveLinks_TextUrlOnProductNameAnchor_IsLink(string target)
    {
        // Arrange
        const string text = "ASP.NET";
        var entity = new TextEntity { Type = TextEntityType.TextUrl, Offset = 0, Length = text.Length, Url = target };
        var message = new Message { Text = text, Entities = [entity] };

        // Act & Assert
        LinkParser.ResolveLinks(message, LinkParser.ParseLinks(text)).Should().ContainSingle().Which.Url.Should().Be(target);
    }

    [Theory]
    [InlineData("https://приклад.укр", "приклад.укр")]
    [InlineData("приклад.укр", "приклад.укр")]
    [InlineData("https://xn--80aikifvh.xn--j1amh", "xn--80aikifvh.xn--j1amh")]
    [InlineData("https://приклад.укр/сторінка?мова=uk#розділ", "приклад.укр")]
    [InlineData("https://example.com", "example.com")]
    public void ParseLinks_InternationalOrAsciiDomain_IsLink_AndItsWordsLeaveTheText(string url, string expectedHost)
    {
        // Arrange & Act
        var result = LinkParser.ParseLinks($"дивись {url}, будь ласка");

        // Assert
        var link = result.Links.Should().ContainSingle().Subject;
        link.Url.Should().Be(url);
        link.Host.Should().Be(expectedHost);
        result.TextWithoutLinks.Should().Be("дивись , будь ласка");
    }

    [Theory]
    [InlineData("https://приклад.укр", "приклад.укр")]
    [InlineData("https://xn--80aikifvh.xn--j1amh", "xn--80aikifvh.xn--j1amh")]
    public void ResolveLinks_UrlEntityOnInternationalOrAsciiDomain_IsLink_AndItsWordsLeaveTheText(string url, string expectedHost)
    {
        // Arrange
        var text = $"дивись {url} сьогодні";
        var entity = new TextEntity { Type = TextEntityType.Url, Offset = text.IndexOf(url, StringComparison.Ordinal), Length = url.Length };
        var message = new Message { Text = text, Entities = [entity] };
        var regexResult = LinkParser.ParseLinks(text);

        // Act
        var links = LinkParser.ResolveLinks(message, regexResult);

        // Assert
        var link = links.Should().ContainSingle().Subject;
        link.Url.Should().Be(url);
        link.Host.Should().Be(expectedHost);
        regexResult.TextWithoutLinks.Should().Be("дивись  сьогодні");
    }

    [Theory]
    [InlineData("https://приклад.укр/сторінка", "приклад.укр")]
    [InlineData("https://xn--80aikifvh.xn--j1amh/page", "xn--80aikifvh.xn--j1amh")]
    public void ResolveLinks_TextUrlToInternationalOrAsciiDomain_IsLink_AndTheAnchorTextStays(string target, string expectedHost)
    {
        // Arrange
        const string text = "наш сайт";
        var entity = new TextEntity { Type = TextEntityType.TextUrl, Offset = 4, Length = 4, Url = target };
        var message = new Message { Text = text, Entities = [entity] };
        var regexResult = LinkParser.ParseLinks(text);

        // Act
        var links = LinkParser.ResolveLinks(message, regexResult);

        // Assert
        var link = links.Should().ContainSingle().Subject;
        link.Url.Should().Be(target);
        link.Host.Should().Be(expectedHost);
        regexResult.TextWithoutLinks.Should().Be(text);
    }

    [Theory]
    [InlineData("приклад.невідоме")]
    [InlineData("Привіт.Як справи")]
    public void ParseLinks_UnknownInternationalEnding_IsOrdinaryText(string text)
    {
        // Arrange & Act
        var result = LinkParser.ParseLinks(text);

        // Assert
        result.Links.Should().BeEmpty();
        result.TextWithoutLinks.Should().Be(text);
    }

    [Theory]
    [InlineData("shop.amazon")]
    [InlineData("band.music")]
    [InlineData("firm.llp")]
    public void ParseLinks_EndingOfTheRootZone_IsLink(string url)
    {
        // Arrange & Act
        var result = LinkParser.ParseLinks($"see {url} today");

        // Assert
        result.Links.Should().ContainSingle().Which.Url.Should().Be(url);
    }

    [Theory]
    [InlineData("all done.off we go")]
    [InlineData("a rubber.duck")]
    public void ParseLinks_EndingRetiredFromTheRootZone_IsOrdinaryText(string text)
    {
        // Arrange & Act
        var result = LinkParser.ParseLinks(text);

        // Assert
        result.Links.Should().BeEmpty();
        result.TextWithoutLinks.Should().Be(text);
    }

    [Theory]
    [InlineData(TextEntityType.Url, "")]
    [InlineData(TextEntityType.TextUrl, "https://example.notatld/page")]
    public void ResolveLinks_LinkTheSourceMarked_KeepsAnEndingTheListLacks(TextEntityType type, string target)
    {
        // Arrange
        const string text = "example.notatld";
        var entity = new TextEntity { Type = type, Offset = 0, Length = text.Length, Url = target };
        var message = new Message { Text = text, Entities = [entity] };
        var regexResult = LinkParser.ParseLinks(text);

        // Act
        var links = LinkParser.ResolveLinks(message, regexResult);

        // Assert
        links.Should().ContainSingle().Which.Host.Should().Be("example.notatld");
        regexResult.Links.Should().BeEmpty();
    }

    [Theory]
    [InlineData("\u0301укр")]
    [InlineData("яяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяяя")]
    public void ParseLinks_EndingIdnaRejects_IsNoLink_AndTheRestOfTheMessageStillParses(string ending)
    {
        // Arrange
        var text = $"приклад.{ending} і example.com";

        // Act
        var result = LinkParser.ParseLinks(text);

        // Assert
        result.Links.Should().ContainSingle().Which.Host.Should().Be("example.com");
        result.TextWithoutLinks.Should().Be($"приклад.{ending} і ");
    }

    [Theory]
    [InlineData("https://example.com/x", "example.com")]
    [InlineData("https://приклад.укр/x", "приклад.укр")]
    [InlineData("http://a.co.uk", "a.co.uk")]
    [InlineData("tg://user?id=42", null)]
    [InlineData("mailto:name", null)]
    [InlineData("mailto:ann.b@example.com", null)]
    [InlineData("https://ann.b:secret@example.com/x", "example.com")]
    [InlineData("not a url", null)]
    public void ResolveLinks_TextUrl_CountsUnderItsDottedHost_AndIsNoLinkWithoutOne(string target, string? expectedHost)
    {
        // Arrange
        const string text = "here";
        var entity = new TextEntity { Type = TextEntityType.TextUrl, Offset = 0, Length = text.Length, Url = target };
        var message = new Message { Text = text, Entities = [entity] };

        // Act
        var links = LinkParser.ResolveLinks(message, LinkParser.ParseLinks(text));

        // Assert
        links.Select(link => link.Host).Should().Equal(expectedHost is null ? [] : [expectedHost]);
    }

    [Theory]
    [InlineData("nuget.org", "nuget.org")]
    [InlineData("NuGet.org", "nuget.org")]
    [InlineData("www.nuget.org", "nuget.org")]
    [InlineData("WWW.NuGet.org", "nuget.org")]
    [InlineData("preview.nuget.org", "preview.nuget.org")]
    [InlineData("www.gov.ua", "gov.ua")]
    [InlineData("www.ua", "www.ua")]
    [InlineData("www2.example.com", "www2.example.com")]
    public void SiteOf_IgnoresCaseAndALeadingWww(string host, string expected)
    {
        // Act & Assert
        LinkParser.SiteOf(host).Should().Be(expected);
    }

    [Theory]
    [InlineData("m.habr.com", "habr.com")]
    [InlineData("mobile.x.com", "x.com")]
    [InlineData("www.m.habr.com", "habr.com")]
    [InlineData("M.Habr.com", "habr.com")]
    [InlineData("m.me", "m.me")]
    [InlineData("mobile.de", "mobile.de")]
    [InlineData("msk.example.com", "msk.example.com")]
    [InlineData("www.ua", "www.ua")]
    [InlineData("youtu.be", "youtube.com")]
    [InlineData("www.youtu.be", "youtube.com")]
    [InlineData("redd.it", "reddit.com")]
    [InlineData("fb.me", "facebook.com")]
    [InlineData("i.redd.it", "i.redd.it")]
    [InlineData("music.youtube.com", "music.youtube.com")]
    public void SiteGroupOf_PutsTheMirrorsOfASiteTogether(string host, string expected)
    {
        // Act & Assert
        LinkParser.SiteGroupOf(host).Should().Be(expected);
    }

    [Theory]
    [InlineData("m.habr.com")]
    [InlineData("mobile.x.com")]
    [InlineData("youtu.be")]
    public void SiteOf_KeepsMirrorsApart_AsTheStoredKeysOfSharedLinksDo(string host)
    {
        // Act & Assert
        LinkParser.SiteOf(host).Should().Be(host);
    }
}
