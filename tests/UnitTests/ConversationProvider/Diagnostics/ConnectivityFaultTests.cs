using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Diagnostics;

using System.Net.Sockets;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Diagnostics;

public class ConnectivityFaultTests
{
    [Fact]
    public void ABrokenConnection_IsTransient()
    {
        // Act & Assert
        ConnectivityFault.IsTransient(new SocketException((int)SocketError.TimedOut)).Should().BeTrue();
        ConnectivityFault.IsTransient(new IOException("Unable to read data from the transport connection")).Should().BeTrue();
    }

    [Fact]
    public void ABrokenConnectionInsideAnotherFailure_IsTransient()
    {
        // Arrange
        var exception = new InvalidOperationException("Login.Proceed failed", new SocketException((int)SocketError.ConnectionReset));

        // Act & Assert
        ConnectivityFault.IsTransient(exception).Should().BeTrue();
    }

    [Fact]
    public void AnyOtherFailure_IsNotTransient() =>
        ConnectivityFault.IsTransient(new InvalidOperationException("PHONE_CODE_INVALID")).Should().BeFalse();

    [Fact]
    public void ACancellation_IsNotTransient_EvenOverABrokenConnection()
    {
        // Arrange — the walk stops at the outer cancellation, so a cancelled download is never tried again.
        var exception = new OperationCanceledException("cancelled", new SocketException((int)SocketError.ConnectionReset));

        // Act & Assert
        ConnectivityFault.IsTransient(new TaskCanceledException()).Should().BeFalse();
        ConnectivityFault.IsTransient(exception).Should().BeFalse();
    }
}
