namespace MultiMessengerAnalytics.Infrastructure.DAL.Exceptions;

public class VersionMismatchException : Exception
{
    public VersionMismatchException()
    {
    }

    public VersionMismatchException(string message)
        : base(message)
    {
    }
}
