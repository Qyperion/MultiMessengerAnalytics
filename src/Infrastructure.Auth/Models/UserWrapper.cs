namespace MultiMessengerAnalytics.Infrastructure.Auth.Models;

public class UserWrapper : IUserWrapper
{
    public UserPrincipal? User { get; set; }
}
