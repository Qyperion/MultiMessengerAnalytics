using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Services;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class FileUploadBrokerTests
{
    [Fact]
    public void Open_GivesEveryTicket256RandomBits()
    {
        // Arrange
        var broker = new FileUploadBroker();

        // Act
        using var first = broker.Open();
        using var second = broker.Open();

        // Assert
        first.Id.Should().MatchRegex("^[0-9A-F]{64}$");
        second.Id.Should().NotBe(first.Id);
    }

    [Fact]
    public void TryTake_WorksOnce()
    {
        // Arrange
        var broker = new FileUploadBroker();
        using var ticket = broker.Open();

        // Act
        var first = broker.TryTake(ticket.Id, out var taken);
        var second = broker.TryTake(ticket.Id, out _);

        // Assert
        first.Should().BeTrue();
        taken.Should().BeSameAs(ticket);
        second.Should().BeFalse();
    }

    [Fact]
    public void TryTake_TurnsDownAnUnknownTicket()
    {
        // Arrange
        var broker = new FileUploadBroker();
        using var ticket = broker.Open();

        // Act
        var taken = broker.TryTake(new string('0', 64), out _);

        // Assert
        taken.Should().BeFalse();
    }

    [Fact]
    public async Task TryTake_TurnsDownATicketNobodyWaitsForAnyMore()
    {
        // Arrange
        var broker = new FileUploadBroker();
        var ticket = broker.Open();

        // Act
        ticket.Dispose();

        // Assert
        broker.TryTake(ticket.Id, out _).Should().BeFalse();
        await ticket.Invoking(waiting => waiting.Upload).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Accept_HandsTheBodyOver_AndHoldsTheRequestUntilTheOwnerIsDone()
    {
        // Arrange
        var broker = new FileUploadBroker();
        var ticket = broker.Open();
        var body = new MemoryStream(Encoding.UTF8.GetBytes("{\"chats\":{}}"));

        // Act
        var request = ticket.Accept(body, body.Length, CancellationToken.None);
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
    }

    [Fact]
    public async Task Cancel_FailsTheNextReadAsCanceled()
    {
        // Arrange
        var broker = new FileUploadBroker();
        using var ticket = broker.Open();
        _ = ticket.Accept(new MemoryStream(new byte[16]), 16, CancellationToken.None);
        var upload = await ticket.Upload;

        // Act
        ticket.Cancel();
        var read = async () => await upload.Content.ReadAsync(new byte[8], TestContext.Current.CancellationToken);

        // Assert
        await read.Should().ThrowAsync<OperationCanceledException>();
        ticket.IsBrokenOff.Should().BeFalse("the reading was called off");
    }

    [Fact]
    public async Task ARequestThatBreaksOff_FailsTheReadAsCanceled_WhateverTheServerThrows()
    {
        // Arrange
        var broker = new FileUploadBroker();
        using var ticket = broker.Open();
        using var aborted = new CancellationTokenSource();
        _ = ticket.Accept(new BrokenOffStream(aborted), null, aborted.Token);
        var upload = await ticket.Upload;

        // Act
        var read = async () => await upload.Content.ReadAsync(new byte[8], TestContext.Current.CancellationToken);

        // Assert
        (await read.Should().ThrowAsync<OperationCanceledException>()).Which.InnerException.Should().BeOfType<IOException>();
        ticket.IsBrokenOff.Should().BeTrue();
    }

    [Fact]
    public async Task ABodyThatFailsOnItsOwn_IsBrokenOffAsWell()
    {
        // Arrange
        var broker = new FileUploadBroker();
        using var ticket = broker.Open();
        _ = ticket.Accept(new BrokenOffStream(aborted: null), null, CancellationToken.None);
        var upload = await ticket.Upload;

        // Act
        var read = async () => await upload.Content.ReadAsync(new byte[8], TestContext.Current.CancellationToken);

        // Assert
        (await read.Should().ThrowAsync<OperationCanceledException>()).Which.InnerException.Should().BeOfType<IOException>();
        ticket.IsBrokenOff.Should().BeTrue();
    }

    private sealed class BrokenOffStream(CancellationTokenSource? aborted) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            aborted?.Cancel();
            throw new IOException("The client reset the request stream.");
        }
    }
}
