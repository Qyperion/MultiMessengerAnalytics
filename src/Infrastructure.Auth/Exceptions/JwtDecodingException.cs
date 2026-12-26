namespace MultiMessengerAnalytics.Infrastructure.Auth.Exceptions;

public class JwtDecodingException(string message, Exception? innerException = null) : Exception(message, innerException);
