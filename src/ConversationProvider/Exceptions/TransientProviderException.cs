namespace MultiMessengerAnalytics.ConversationProvider.Exceptions;

/// <summary>A call failed for a reason that passes on its own, so the same call is worth making again.</summary>
public sealed class TransientProviderException(Exception innerException) : Exception(innerException.Message, innerException);
