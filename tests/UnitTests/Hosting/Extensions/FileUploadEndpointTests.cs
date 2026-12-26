using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Hosting.Extensions;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Hosting.Extensions;

public class FileUploadEndpointTests
{
    [Fact]
    public async Task AnUnknownTicket_IsNotFound_AndItsBodyIsNeverRead()
    {
        // Arrange
        var broker = new FileUploadBroker();
        using var waiting = broker.Open();
        var body = new CountingStream("{}");
        var context = Request(broker, new string('A', 64), body);

        // Act
        await FileUploadEndpointExtensions.ReceiveAsync(context);

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
        body.Reads.Should().Be(0);
        waiting.Upload.IsCompleted.Should().BeFalse();
    }

    [Fact]
    public async Task AWaitingTicket_GetsTheBody_AndTheRequestStaysOpenUntilItsOwnerIsDone()
    {
        // Arrange
        var broker = new FileUploadBroker();
        var ticket = broker.Open();
        var context = Request(broker, ticket.Id, new CountingStream("{\"chats\":{}}"));

        // Act
        var request = FileUploadEndpointExtensions.ReceiveAsync(context);
        var upload = await ticket.Upload;
        using var reader = new StreamReader(upload.Content);
        var text = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
        var openWhileRead = !request.IsCompleted;
        ticket.Dispose();
        await request;

        // Assert
        text.Should().Be("{\"chats\":{}}");
        upload.Length.Should().Be(12);
        openWhileRead.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status204NoContent);
    }

    [Fact]
    public async Task ATicket_WorksOnce()
    {
        // Arrange
        var broker = new FileUploadBroker();
        var ticket = broker.Open();
        var first = FileUploadEndpointExtensions.ReceiveAsync(Request(broker, ticket.Id, new CountingStream("{}")));
        var again = Request(broker, ticket.Id, new CountingStream("{}"));

        // Act
        await FileUploadEndpointExtensions.ReceiveAsync(again);
        ticket.Dispose();
        await first;

        // Assert
        again.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task TheBodySizeLimit_IsLiftedOnlyForAnAcceptedUpload()
    {
        // Arrange
        var broker = new FileUploadBroker();
        var ticket = broker.Open();
        var accepted = Request(broker, ticket.Id, new CountingStream("{}"));
        var turnedDown = Request(broker, new string('B', 64), new CountingStream("{}"));

        // Act
        var request = FileUploadEndpointExtensions.ReceiveAsync(accepted);
        await FileUploadEndpointExtensions.ReceiveAsync(turnedDown);
        ticket.Dispose();
        await request;

        // Assert
        accepted.Features.GetRequiredFeature<IHttpMaxRequestBodySizeFeature>().MaxRequestBodySize.Should().BeNull();
        turnedDown.Features.GetRequiredFeature<IHttpMaxRequestBodySizeFeature>().MaxRequestBodySize.Should().Be(BodySizeLimit.Default);
    }

    private static DefaultHttpContext Request(FileUploadBroker broker, string ticketId, Stream body)
    {
        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddSingleton(broker).BuildServiceProvider(),
        };
        context.Request.Method = HttpMethods.Post;
        context.Request.RouteValues[AppRoutes.ImportUploadTicketParameter] = ticketId;
        context.Request.Body = body;
        context.Request.ContentLength = body.Length;
        context.Features.Set<IHttpMaxRequestBodySizeFeature>(new BodySizeLimit());
        return context;
    }

    private sealed class BodySizeLimit : IHttpMaxRequestBodySizeFeature
    {
        public const long Default = 30_000_000;

        public bool IsReadOnly => false;

        public long? MaxRequestBodySize { get; set; } = Default;
    }

    private sealed class CountingStream(string content) : MemoryStream(Encoding.UTF8.GetBytes(content))
    {
        public int Reads { get; private set; }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Reads++;
            return base.ReadAsync(buffer, cancellationToken);
        }
    }
}
