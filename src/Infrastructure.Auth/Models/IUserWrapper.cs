namespace MultiMessengerAnalytics.Infrastructure.Auth.Models;

public interface IUserWrapper
{
    UserPrincipal? User { get; set; }
}
