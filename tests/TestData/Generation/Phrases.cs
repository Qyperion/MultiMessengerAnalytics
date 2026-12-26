namespace MultiMessengerAnalytics.TestData.Generation;

internal enum Language
{
    English,
    Ukrainian,
}

/// <summary>Everyday sentences written for the made-up world, none taken from a real conversation: enough of them, and
/// natural enough, for common words, languages and writing styles to come out of the text.</summary>
internal static class Phrases
{
    public static readonly string[] English =
    [
        "I just got home from work.", "The weather is lovely today.", "Did you see the message from the landlord?",
        "We should try that new bakery on the corner.", "My train was late again this morning.",
        "I finally finished the book you recommended.", "Let me know when you are free this weekend.",
        "The meeting ran over by an hour.", "I am making soup tonight, want some?", "Can you send me the photos from the trip?",
        "The cat knocked over my plant again.", "I think it will rain later.", "We need to buy milk and bread.",
        "My sister is visiting next week.", "That film was much better than I expected.", "I have a dentist appointment on Thursday.",
        "Shall we go for a walk after dinner?", "I am running a bit late, sorry.", "The concert tickets go on sale tomorrow.",
        "I fixed the bike, it rides fine now.", "Work has been really busy lately.", "I found a nice cafe near the river.",
        "Did you remember to call your mother?", "The new phone arrived today.", "I am thinking of learning to play the guitar.",
        "It is so cold that the windows froze.", "The kids loved the museum.", "I cannot believe it is already Friday.",
        "We could cook pasta tonight.", "The garden needs watering.", "I will be there in ten minutes.",
        "Thanks for helping me move the sofa.", "My laptop keeps restarting for no reason.", "The bus stop moved to the other street.",
        "I booked the table for seven.", "Have you tried the new tea I bought?", "Our neighbours are painting their fence.",
        "I slept badly last night.", "The library is closed on Mondays now.", "Let us meet at the usual place.",
        "I lost my umbrella somewhere in town.", "The market had fresh strawberries today.", "My boss liked the presentation.",
        "I am going to the gym before work.", "Do not forget your keys this time.", "The road to the lake is closed for repairs.",
        "I made a playlist for the drive.", "It was nice to see everyone yesterday.", "I really need a holiday.",
        "The washing machine is making a strange noise.", "We should plan something for her birthday.", "I am learning to bake bread.",
        "The internet was down all afternoon.", "I will call you after the meeting.", "The sunset over the hills was amazing.",
        "Can you pick up the parcel from the post office?", "I started running in the mornings.", "My favourite shop is closing down.",
        "The exam went better than I feared.", "We are out of coffee again.", "How was your day?", "What are you doing tonight?",
        "I miss the summer already.", "The new episode comes out on Sunday.", "Remind me to water the flowers.",
        "The trip took four hours in the end.", "I bought new running shoes.", "Everything is ready for tomorrow.",
    ];

    public static readonly string[] Ukrainian =
    [
        "Я щойно повернулася з роботи.", "Сьогодні чудова погода.", "Ти бачив повідомлення від господаря квартири?",
        "Треба спробувати ту нову пекарню на розі.", "Мій потяг знову запізнився зранку.",
        "Я нарешті дочитала книжку, яку ти радив.", "Напиши, коли будеш вільний на вихідних.", "Нарада затягнулася на годину.",
        "Сьогодні варю суп, хочеш трохи?", "Можеш скинути фото з поїздки?", "Кіт знову перекинув мій вазон.",
        "Здається, пізніше піде дощ.", "Треба купити молоко й хліб.", "Наступного тижня приїде моя сестра.",
        "Фільм виявився набагато кращим, ніж я думав.", "У четвер я йду до стоматолога.", "Може, прогуляємося після вечері?",
        "Я трохи запізнююся, вибач.", "Квитки на концерт з'являться завтра.", "Я полагодив велосипед, тепер їздить чудово.",
        "Останнім часом на роботі дуже багато справ.", "Я знайшла затишну кав'ярню біля річки.", "Ти не забув зателефонувати мамі?",
        "Новий телефон приїхав сьогодні.", "Думаю почати вчитися грати на гітарі.", "Так холодно, що вікна замерзли.",
        "Дітям дуже сподобався музей.", "Не віриться, що вже п'ятниця.", "Можемо приготувати пасту на вечерю.",
        "Сад треба полити.", "Буду за десять хвилин.", "Дякую, що допоміг перенести диван.",
        "Мій ноутбук постійно перезавантажується.", "Зупинку перенесли на іншу вулицю.", "Я забронювала столик на сьому.",
        "Ти вже скуштував новий чай, який я купила?", "Сусіди фарбують свій паркан.", "Я погано спав цієї ночі.",
        "Бібліотека тепер зачинена по понеділках.", "Зустріньмося на звичному місці.", "Я десь у місті загубила парасольку.",
        "На ринку сьогодні була свіжа полуниця.", "Керівникові сподобалася моя презентація.", "Перед роботою піду в спортзал.",
        "Цього разу не забудь ключі.", "Дорогу до озера закрили на ремонт.", "Я склав плейлист для поїздки.",
        "Було приємно всіх побачити вчора.", "Мені так потрібна відпустка.", "Пральна машина дивно шумить.",
        "Треба щось придумати на її день народження.", "Я вчуся пекти хліб.", "Інтернету не було весь день.",
        "Зателефоную тобі після наради.", "Захід сонця над пагорбами був неймовірний.", "Можеш забрати посилку з пошти?",
        "Я почала бігати зранку.", "Моя улюблена крамниця закривається.", "Іспит пройшов краще, ніж я боялася.",
        "У нас знову закінчилася кава.", "Як минув твій день?", "Що робиш сьогодні ввечері?", "Я вже сумую за літом.",
        "Нова серія виходить у неділю.", "Нагадай мені полити квіти.", "Дорога зрештою забрала чотири години.",
        "Я купив нові кросівки.", "Усе готово на завтра.",
    ];

    public static readonly string[] EnglishReplies =
    [
        "ok", "Sure!", "haha", "Yes", "No way", "Thanks!", "Got it", "lol", "Good night", "See you", "Agreed", "Nice",
        "Oh no", "Sounds good", "Same here", "Maybe later", "On my way",
    ];

    public static readonly string[] UkrainianReplies =
    [
        "Ок", "Так", "Ні", "Дякую!", "Ага", "Ха-ха", "Добраніч", "До зустрічі", "Згода", "Супер", "Ой", "Звісно",
        "Може, пізніше", "Вже йду", "Я теж",
    ];

    public static readonly string[] Greetings = ["Hi everyone!", "Hello all, glad to be here.", "Thanks for adding me!"];

    public static readonly string[] UkrainianGreetings = ["Привіт усім!", "Вітаю, радий бути тут.", "Дякую, що додали!"];

    public static readonly string[] Emoji = ["😊", "😂", "👍", "❤️", "🙏", "😅", "🎉", "🔥", "😴", "☕", "🌧", "🌞", "😮", "🤔", "👏"];

    public static readonly string[] ReactionEmoji = ["👍", "❤", "😂", "🔥", "😮", "😢", "🙏", "🎉"];

    public static readonly string[] Links =
    [
        "https://example.org/recipes/bread", "https://example.com/tickets/concert", "https://example.net/maps/lake",
        "https://example.org/books/autumn-list", "https://example.com/weather/week",
    ];

    private static readonly string[] EnglishHashtags = ["#weekend", "#recipe", "#travel", "#books"];

    private static readonly string[] UkrainianHashtags = ["#вихідні", "#подорож"];

    public static readonly (string Name, string MimeType)[] Files =
    [
        ("notes.pdf", "application/pdf"), ("plan.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
        ("budget.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"), ("photos.zip", "application/zip"),
    ];

    private static readonly (string Question, string[] Options)[] EnglishPolls =
    [
        ("Where shall we meet on Saturday?", ["The park", "The cafe", "My place"]),
        ("Which book next month?", ["A mystery", "Something funny", "A classic"]),
        ("Pizza or sushi?", ["Pizza", "Sushi"]),
    ];

    private static readonly (string Question, string[] Options)[] UkrainianPolls =
    [
        ("Коли збираємося?", ["У п'ятницю", "У суботу", "У неділю"]),
        ("Що робимо з парканом?", ["Фарбуємо", "Міняємо", "Лишаємо як є"]),
    ];

    public static readonly string[] Forecasts =
    [
        "Tomorrow: sunny, 18°C, light wind.", "Tomorrow: rain in the afternoon, 11°C.", "Tomorrow: cloudy, 7°C, no rain.",
        "Tomorrow: snow in the morning, -3°C.",
    ];

    public static string[] Sentences(Language language) => language == Language.English ? English : Ukrainian;

    public static string[] Replies(Language language) => language == Language.English ? EnglishReplies : UkrainianReplies;

    public static string[] Hellos(Language language) => language == Language.English ? Greetings : UkrainianGreetings;

    public static (string Question, string[] Options)[] Polls(Language language) => language == Language.English ? EnglishPolls : UkrainianPolls;

    /// <summary>A tag is picked by no one's language, so a world of both has the tags of both in every chat.</summary>
    public static string[] Hashtags(WorldLanguages languages) => languages == WorldLanguages.English ? EnglishHashtags : BothHashtags;

    private static readonly string[] BothHashtags = [.. EnglishHashtags, .. UkrainianHashtags];
}
