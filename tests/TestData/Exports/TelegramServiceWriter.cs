using MultiMessengerAnalytics.TestData.Scenario;

using System.Text.Json;

namespace MultiMessengerAnalytics.TestData.Exports;

/// <summary>The export's lines of the service: calls, changes of a group's members and title, pins and other events of
/// the chat, each under the one who made it as <c>actor</c>.</summary>
internal static class TelegramServiceWriter
{
    public static void WriteCall(Utf8JsonWriter json, Call call)
    {
        TelegramDesktopExport.WritePerson(json, "actor", call.Author);
        if (call.Kind == CallKind.Group)
        {
            json.WriteString("action", "group_call");
            json.WriteNumber("duration", (long)call.Length.TotalSeconds);
        }
        else
        {
            // The export does not say whether a call had video.
            json.WriteString("action", "phone_call");
            json.WriteString("discard_reason", call.Outcome switch
            {
                CallOutcome.Missed => "missed",
                CallOutcome.Declined => "busy",
                CallOutcome.Dropped => "disconnect",
                _ => "hangup",
            });
            if (call.Length > TimeSpan.Zero)
                json.WriteNumber("duration_seconds", (long)call.Length.TotalSeconds);
        }

        WriteNoText(json);
    }

    public static void WriteGroupEvent(Utf8JsonWriter json, GroupEvent change)
    {
        TelegramDesktopExport.WritePerson(json, "actor", change.Author);
        switch (change.Change)
        {
            case GroupChange.Created:
                json.WriteString("action", "create_group");
                json.WriteString("title", change.Title);
                WriteMembers(json, change.Members);
                break;
            case GroupChange.Added:
                json.WriteString("action", "invite_members");
                WriteMembers(json, change.Members);
                break;
            case GroupChange.JoinedByLink:
                json.WriteString("action", "join_group_by_link");
                json.WriteString("inviter", "Group");
                break;
            case GroupChange.Left:
                // Leaving is the leaver removing themself.
                json.WriteString("action", "remove_members");
                WriteMembers(json, [change.Author]);
                break;
            case GroupChange.Removed:
                json.WriteString("action", "remove_members");
                WriteMembers(json, change.Members);
                break;
            case GroupChange.Renamed:
                json.WriteString("action", "edit_group_title");
                json.WriteString("title", change.Title);
                break;
        }

        WriteNoText(json);
    }

    public static void WritePin(Utf8JsonWriter json, Pin pin, long pinnedId)
    {
        TelegramDesktopExport.WritePerson(json, "actor", pin.Author);
        json.WriteString("action", "pin_message");
        json.WriteNumber("message_id", pinnedId);
        WriteNoText(json);
    }

    public static void WriteChatEvent(Utf8JsonWriter json, ChatEvent happened)
    {
        TelegramDesktopExport.WritePerson(json, "actor", happened.Author);
        switch (happened.Kind)
        {
            case ChatEventKind.PhotoChanged:
                json.WriteString("action", "edit_group_photo");
                json.WriteString("photo", TelegramMessageWriter.NotIncluded);
                json.WriteNumber("width", 640);
                json.WriteNumber("height", 640);
                break;
            case ChatEventKind.ThemeChanged:
                json.WriteString("action", "edit_chat_theme");
                json.WriteString("emoticon", happened.Theme);
                break;
            case ChatEventKind.TimerChanged when happened.Timer is { } timer:
                json.WriteString("action", "set_messages_ttl");
                json.WriteNumber("period", (long)timer.TotalSeconds);
                break;
            case ChatEventKind.ScreenshotTaken:
                json.WriteString("action", "take_screenshot");
                break;
            case ChatEventKind.GroupCallInvite:
                json.WriteString("action", "invite_to_group_call");
                WriteMembers(json, happened.Invited);
                break;
        }

        WriteNoText(json);
    }

    private static void WriteMembers(Utf8JsonWriter json, IReadOnlyList<Person> members)
    {
        json.WriteStartArray("members");
        foreach (var member in members)
            json.WriteStringValue(member.HasName ? member.FullName : null);
        json.WriteEndArray();
    }

    private static void WriteNoText(Utf8JsonWriter json)
    {
        json.WriteString("text", string.Empty);
        json.WriteStartArray("text_entities");
        json.WriteEndArray();
    }
}
