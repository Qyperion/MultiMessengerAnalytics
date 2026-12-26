using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

/// <param name="BotName">The bot's "@username" or name as the latest message gave it; its id when none did.</param>
public sealed record BotUse(string BotId, string BotName, int Messages);

public sealed record CommandUse(string Command, int Uses);

/// <summary>The messages a person wrote through an inline bot, and the bot commands they typed; a forward is neither.</summary>
public sealed class BotUsageStatistics
{
    private readonly Dictionary<string, int> _messagesByBot;
    private readonly Dictionary<string, int> _usesByCommand;

    public int MessagesCount { get; }
    public int ViaBotCount { get; }

    /// <summary>0..1; null without a message.</summary>
    public double? ViaBotShare => MessagesCount > 0 ? (double)ViaBotCount / MessagesCount : null;

    /// <summary>Most used first.</summary>
    public IReadOnlyList<BotUse> Bots { get; }

    /// <summary>Most used first; "/start@some_bot" counts as "/start".</summary>
    public IReadOnlyList<CommandUse> Commands { get; }

    public int CommandsCount { get; }

    public BotUsageStatistics(IReadOnlyCollection<Message> messages)
    {
        _messagesByBot = new Dictionary<string, int>(StringComparer.Ordinal);
        _usesByCommand = new Dictionary<string, int>(StringComparer.Ordinal);
        var botNames = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var message in messages)
        {
            if (message.IsForwarded)
                continue;

            if (!string.IsNullOrEmpty(message.ViaBotId))
            {
                ViaBotCount++;
                _messagesByBot[message.ViaBotId] = _messagesByBot.GetValueOrDefault(message.ViaBotId) + 1;
                if (!string.IsNullOrEmpty(message.ViaBotName))
                    botNames[message.ViaBotId] = message.ViaBotName;
            }

            foreach (var entity in message.Entities)
            {
                if (entity.Type == TextEntityType.BotCommand && CommandOf(entity.SliceOf(message.Text)) is { } command)
                    _usesByCommand[command] = _usesByCommand.GetValueOrDefault(command) + 1;
            }
        }

        MessagesCount = messages.Count;
        Bots = _messagesByBot
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => new BotUse(entry.Key, botNames.GetValueOrDefault(entry.Key, entry.Key), entry.Value))
            .ToList();
        Commands = _usesByCommand
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => new CommandUse(entry.Key, entry.Value))
            .ToList();
        CommandsCount = _usesByCommand.Values.Sum();
    }

    public int MessagesThrough(string botId) => _messagesByBot.GetValueOrDefault(botId);

    public int UsesOf(string command) => _usesByCommand.GetValueOrDefault(command);

    private static string? CommandOf(string? slice)
    {
        if (string.IsNullOrEmpty(slice))
            return null;

        int at = slice.IndexOf('@', StringComparison.Ordinal);
        return (at > 0 ? slice[..at] : slice).ToLowerInvariant();
    }
}
