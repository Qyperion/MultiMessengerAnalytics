using System.Net.Sockets;

namespace MultiMessengerAnalytics.ConversationProvider.Diagnostics;

public static class ConnectivityFault
{
    public static bool IsTransient(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is OperationCanceledException)
                return false;

            if (current is SocketException or IOException)
                return true;
        }

        return false;
    }
}
