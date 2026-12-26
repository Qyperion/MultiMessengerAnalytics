using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

internal static class CharacterizationDialog
{
    public const string AliceId = ConversationScript.AliceId;
    public const string BobId = ConversationScript.BobId;

    private const string LongParagraph =
        "Here is a much longer message that deliberately crosses the long-message threshold so the length " +
        "distribution and lexical-diversity metrics have something substantial to chew on, with several " +
        "clauses, commas, and ordinary words spread across the whole sentence until it is clearly past two " +
        "hundred characters in total length overall.";

    private static readonly string[] Questions =
        ["are you free tonight?", "did you see the email?", "what time works for you?", "can you call me back?"];

    // Months present per year — some months are skipped to leave calendar gaps and silences.
    private static readonly (int Year, int[] Months)[] Calendar =
    [
        (2021, [1, 2, 3, 5, 6, 9, 11]),
        (2022, [1, 4, 7, 8, 12]),
        (2023, [2, 3, 6, 10]),
    ];

    public static (IReadOnlyList<Message> Messages, List<User> Users) Build()
    {
        var users = new List<User>
        {
            new() { Id = AliceId, FirstName = "Alice", LastName = "Anderson" },
            new() { Id = BobId, FirstName = "Bob", LastName = "Brown" },
        };

        var writer = new ScriptWriter(new Random(73));
        foreach (var (year, months) in Calendar)
        {
            foreach (var month in months)
                writer.WriteMonth(year, month);
        }

        return (writer.Messages, users);
    }

    // Every draw from the seeded generator happens in the same order as the snapshots were taken with.
    private sealed class ScriptWriter(Random rng)
    {
        private readonly FixtureContent _content = new(rng, Questions, LongParagraph);
        private readonly ConversationScript _script = new(new DateTime(2021, 1, 4, 8, 0, 0, DateTimeKind.Utc));
        private string? _lastId;
        private int _turn;

        public IReadOnlyList<Message> Messages => _script.Messages;

        public void WriteMonth(int year, int month)
        {
            var activeDays = 3 + month % 4;
            for (var day = 0; day < activeDays; day++)
            {
                // The morning start is far past the session and initiative thresholds.
                var dayOfMonth = 1 + (day * 5 + month) % 25;
                _script.SetTime(new DateTime(year, month, dayOfMonth, 8, 0, 0, DateTimeKind.Utc));

                WriteBurst();
                if (day % 3 == 0)
                    WriteCall(day);
            }
        }

        private void WriteBurst()
        {
            var burst = 6 + rng.Next(0, 10);
            for (var i = 0; i < burst; i++)
            {
                var gap = 20 + rng.Next(0, 40);
                // Occasionally split the day into a second session with a >45 min pause.
                WriteMessage(i == burst / 2 ? 60 * 60 : gap);
            }
        }

        private void WriteMessage(int gap)
        {
            _turn++;
            // Monologue runs: every so often one user sends several messages in a row.
            var sender = _turn % 17 < 4 ? AliceId : _turn % 2 == 0 ? AliceId : BobId;

            var (text, media, mediaSize) = _content.Next();
            var reply = _lastId is not null && _turn % 6 == 0 ? _lastId : null;
            var forwarded = _turn % 23 == 0;
            double? editMinutes = _turn % 19 == 0 ? 2 + _turn % 5 : null;
            var reactions = _turn % 7 == 0 ? _content.Reactions() : null;

            _lastId = sender == AliceId
                ? _script.A(text, gap, forwarded, reply, media, mediaSize, editMinutes, reactions)
                : _script.B(text, gap, forwarded, reply, media, mediaSize, editMinutes, reactions);
        }

        private void WriteCall(int day)
        {
            var caller = day % 2 == 0 ? AliceId : BobId;
            _lastId = (_turn % 5) switch
            {
                0 => _script.AudioCall(caller, durationSeconds: 0, gapSec: 90),     // missed
                1 => _script.VideoCall(caller, durationSeconds: 0, gapSec: 90),     // missed
                2 => _script.AudioCall(caller, durationSeconds: 120 + _turn % 300, gapSec: 90),
                _ => _script.VideoCall(caller, durationSeconds: 300 + _turn % 600, gapSec: 90),
            };
        }
    }
}
