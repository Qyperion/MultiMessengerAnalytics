using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

namespace MultiMessengerAnalytics.Application.Utilities;

public static class CodeResendText
{
    public static string Label(CodeChannel channel, TimeSpan wait, string messenger)
    {
        var action = channel switch
        {
            CodeChannel.Sms => "Send the code by SMS",
            CodeChannel.Call => "Call me with the code",
            CodeChannel.Fragment => "Send the code to Fragment",
            CodeChannel.Email => "Send the code by email",
            CodeChannel.App => $"Send the code to the {messenger} app",
            _ => "Send the code again",
        };

        if (wait <= TimeSpan.Zero)
            return action;

        var seconds = (int)Math.Ceiling(wait.TotalSeconds);
        return $"{action} (in {seconds / 60}:{seconds % 60:00})";
    }
}
