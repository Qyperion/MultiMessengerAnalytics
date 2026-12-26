using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

using MultiMessengerAnalytics.Hosting.Extensions;
using MultiMessengerAnalytics.Hosting.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

public sealed class FileSavingEndpointTests : IDisposable
{
    private readonly TemporaryDirectory _downloads = TemporaryDirectory.Create();

    public void Dispose() => _downloads.Dispose();

    [Fact]
    public async Task AFile_IsSaved_UnderTheNameOfItsHeader_WhateverItsSize()
    {
        // Arrange
        var context = Request("%D0%9E%D0%BA%D1%81%D0%B0%D0%BD%D0%B0%20%231.csv", "a,b");

        // Act
        await FileSavingEndpointExtensions.SaveAsync(context, new DownloadsFolder(_downloads.DirectoryPath));

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status204NoContent);
        context.Features.GetRequiredFeature<IHttpMaxRequestBodySizeFeature>().MaxRequestBodySize.Should().BeNull();
        var file = Directory.GetFiles(_downloads.DirectoryPath).Should().ContainSingle().Which;
        Path.GetFileName(file).Should().Be("Оксана #1.csv");
        (await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken)).Should().Be("a,b");
    }

    [Fact]
    public async Task ARequestWithoutAName_IsTurnedDown()
    {
        // Arrange
        var context = Request(name: null, "a,b");

        // Act
        await FileSavingEndpointExtensions.SaveAsync(context, new DownloadsFolder(_downloads.DirectoryPath));

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        Directory.GetFiles(_downloads.DirectoryPath).Should().BeEmpty();
    }

    [Fact]
    public async Task AFolderThatTakesNoFile_IsToldToThePage()
    {
        // Arrange — a file stands where the folder should be.
        var taken = Path.Combine(_downloads.DirectoryPath, "Downloads");
        await File.WriteAllTextAsync(taken, "not a folder", TestContext.Current.CancellationToken);
        var context = Request("chart.png", "picture");

        // Act
        await FileSavingEndpointExtensions.SaveAsync(context, new DownloadsFolder(taken));

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
    }

    private static DefaultHttpContext Request(string? name, string body)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        if (name is not null)
            context.Request.Headers[FileSavingEndpointExtensions.NameHeader] = name;
        context.Features.Set<IHttpMaxRequestBodySizeFeature>(new BodySizeLimit());
        return context;
    }

    private sealed class BodySizeLimit : IHttpMaxRequestBodySizeFeature
    {
        public bool IsReadOnly => false;

        public long? MaxRequestBodySize { get; set; } = 1;
    }
}
