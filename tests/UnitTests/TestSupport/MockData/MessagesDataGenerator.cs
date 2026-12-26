namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

public static class MessagesDataGenerator
{
    private static int[] MessagesCounts { get; } = [10, 100, 1000, 5000];

    public static IEnumerable<object[]> GetRandomMessages()
    {
        return MessagesCounts
            .Select(count => MessagesBuilder.GenerateDialog(count).Build())
            .Select(messages => new object[] { messages });
    }

    public static IEnumerable<object[]> GetForwardedMessages()
    {
        return MessagesCounts
            .Select(count => MessagesBuilder.GenerateDialog(count).WithForwarded().Build())
            .Select(messages => new object[] { messages });
    }

    public static IEnumerable<object[]> GetMessagesWithEmptyText()
    {
        return MessagesCounts
            .Select(count => MessagesBuilder.GenerateDialog(count).WithEmptyText().Build())
            .Select(messages => new object[] { messages });
    }

    public static IEnumerable<object[]> GetMessagesWithNullText()
    {
        return MessagesCounts
            .Select(count => MessagesBuilder.GenerateDialog(count).WithNullText().Build())
            .Select(messages => new object[] { messages });
    }
}
