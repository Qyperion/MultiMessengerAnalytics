namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;

/// <summary>Android from exports of the owner's account, its missed calls from the app's own texts; Web from its code;
/// iPhone from its own texts of 2023 and other people's exports in public repositories. The app's older texts word a
/// group's events otherwise than its exports do, so Android's stay unknown, and so does how a member leaves on iPhone: a
/// line worded anew since then would keep the member forever.</summary>
internal static class Ukrainian
{
    public static WhatsAppLanguage Language { get; } = new()
    {
        Code = "uk",
        You = new(Android: Words.NotWritten, Web: Words.Of("Ви"), IPhone: Words.Unknown),
        Someone = SourceWords.Unknown,
        ChatFilePrefix = new(Android: Words.Of("Бесіда WhatsApp із користувачем "), Web: Words.NotWritten, IPhone: Words.NotWritten),
        ArchiveNamePrefix = new(Android: Words.NotWritten, Web: Words.NotWritten, IPhone: Words.Unknown),
        MediaOmitted = new(Android: Words.Of("<Медіа пропущено>"), Web: Words.Of("<медіафайли пропущено>"), IPhone: Words.Unknown),
        PhotoOmitted = new(Android: Words.NotWritten, Web: Words.Of("<зображення пропущено>"), IPhone: Words.Of("зображення відсутнє")),
        VideoOmitted = new(Android: Words.NotWritten, Web: Words.Of("<відео пропущено>"), IPhone: Words.Of("відео відсутнє")),
        AudioOmitted = new(Android: Words.NotWritten, Web: Words.Of("<аудіо пропущено>"), IPhone: Words.Of("аудіо відсутнє")),
        VoiceOmitted = new(Android: Words.NotWritten, Web: Words.Of("<голосове повідомлення пропущено>"), IPhone: Words.Unknown),
        VideoMessageOmitted = new(Android: Words.NotWritten, Web: Words.Of("<відеоповідомлення пропущено>"), IPhone: Words.Unknown),
        GifOmitted = new(Android: Words.NotWritten, Web: Words.Of("<GIF пропущено>"), IPhone: Words.Of("GIF-анімацію пропущено")),
        StickerOmitted = new(Android: Words.NotWritten, Web: Words.Of("<наклейку пропущено>"), IPhone: Words.Of("Наклейку не додано")),
        DocumentOmitted = new(Android: Words.NotWritten, Web: Words.Of("<документ пропущено>"), IPhone: Words.Of("документ пропущено")),
        ContactOmitted = new(Android: Words.NotWritten, Web: Words.Of("<Картку контакту пропущено>"), IPhone: Words.Of("Картка контакту відсутня")),
        LocationOmitted = new(Android: Words.Unknown, Web: Words.Of("<Розташування пропущено>", "<Геодані пропущено>"), IPhone: Words.Unknown),
        FileAttached = new(Android: Words.Of("файл вкладено"), Web: Words.Of("файл вкладено"), IPhone: Words.Of("додано")),
        GifAttached = new(Android: Words.NotWritten, Web: Words.Of("GIF вкладено"), IPhone: Words.NotWritten),
        Poll = new(Android: Words.Of("ОПИТУВАННЯ:"), Web: Words.Of("Опитування"), IPhone: Words.Unknown),
        Contact = new(Android: Words.NotWritten, Web: Words.Of("Контакт"), IPhone: Words.NotWritten),
        ContactsShared = new(
            Android: Words.Unknown,
            Web: Words.Of("контактів поширено", "контакт поширено", "контакти поширено"),
            IPhone: Words.Unknown),
        Location = new(Android: Words.Of("розташування"), Web: Words.Of("Розташування", "Геодані"), IPhone: Words.Of("Розташування")),
        LiveLocation = SourceWords.Unknown,
        Deleted = new(
            Android: Words.Of("Ви видалили це повідомлення", "Це повідомлення видалено"),
            Web: Words.Of("Ви видалили це повідомлення", "Це повідомлення було видалено"),
            IPhone: Words.Of("Ви видалили це повідомлення.", "Це повідомлення було видалено.")),
        DeletedByAdmin = new(
            Android: Words.Unknown,
            Web: Words.Of(
                "Ви видалили це повідомлення від імені адміністратора", "Адміністратор {name} видалив це повідомлення",
                "Адміністратор видалив це повідомлення"),
            IPhone: Words.Of(
                "Ви видалили це повідомлення від імені адміністратора", "Це повідомлення видалив адміністратор ({name}).",
                "Адміністратор видалив це повідомлення.")),
        Edited = new(Android: Words.Of("<Це повідомлення було відредаговано>"), Web: Words.NotWritten, IPhone: Words.Unknown),
        Forwarded = new(Android: Words.NotWritten, Web: Words.Of("[Переслано багато разів]", "[Переслано]"), IPhone: Words.NotWritten),
        Waiting = new(
            Android: Words.Unknown,
            Web: Words.Of("Очікування повідомлення. Це може зайняти деякий час."),
            IPhone: Words.Of("Очікування повідомлення. Це може зайняти деякий час.")),
        NotExported = new(Android: Words.Unknown, Web: Words.Of("<Не вдалося експортувати повідомлення>"), IPhone: Words.Unknown),
        OtherKind = new(Android: Words.Unknown, Web: Words.Of("<Повідомлення ({kind})>", "<Повідомлення ШІ>", "<Zap>"), IPhone: Words.Unknown),
        Invitation = new(
            Android: Words.Unknown,
            Web: Words.Unknown,
            IPhone: Words.Of(
                "Відкрийте посилання, щоб приєднатися до моєї групи у WhatsApp: ",
                "Перейдіть за посиланням, щоб приєднатися до моєї спільноти у WhatsApp: ")),
        ViewOnce = new(
            Android: Words.NotWritten,
            Web: Words.NotWritten,
            IPhone: Words.Of("Ви отримали одноразове повідомлення", "Отримано одноразове повідомлення")),
        MissedVoiceCall = new(Android: Words.Of("Пропущений аудіодзвінок"), Web: Words.NotWritten, IPhone: Words.Of("Пропущений аудіодзвінок")),
        MissedVideoCall = new(Android: Words.Of("Пропущений відеодзвінок"), Web: Words.NotWritten, IPhone: Words.Of("Пропущений відеодзвінок")),
        MissedGroupCall = new(
            Android: Words.Unknown,
            Web: Words.NotWritten,
            IPhone: Words.Of("Пропущений груповий аудіодзвінок", "Пропущений груповий відеодзвінок")),
        VoiceCall = new(Android: Words.Unknown, Web: Words.NotWritten, IPhone: Words.Unknown),
        VideoCall = new(Android: Words.Unknown, Web: Words.NotWritten, IPhone: Words.Unknown),
        SilencedVoiceCall = new(Android: Words.Unknown, Web: Words.NotWritten, IPhone: Words.Unknown),
        GroupCall = new(Android: Words.Unknown, Web: Words.NotWritten, IPhone: Words.Unknown),
        CallSeconds = new(Android: Words.NotWritten, Web: Words.NotWritten, IPhone: Words.Unknown),
        CallMinutes = new(Android: Words.NotWritten, Web: Words.NotWritten, IPhone: Words.Unknown),
        CallHours = new(Android: Words.NotWritten, Web: Words.NotWritten, IPhone: Words.Unknown),
        CallAnsweredElsewhere = new(Android: Words.NotWritten, Web: Words.NotWritten, IPhone: Words.Unknown),
        Call = new(Android: Words.NotWritten, Web: Words.Of("[Дзвінок]"), IPhone: Words.NotWritten),
        Encryption = new(
            Android: Words.Of("Повідомлення та дзвінки захищено наскрізним шифруванням."),
            Web: Words.Of("Повідомлення й дзвінки захищено наскрізним шифруванням."),
            IPhone: Words.Of("Повідомлення й дзвінки захищено наскрізним шифруванням.")),
        ChatWithSelf = new(
            Android: Words.Of("Повідомлення, надіслані собі, захищено наскрізним шифруванням."),
            Web: Words.NotWritten,
            IPhone: Words.Of("Повідомлення, надіслані собі, захищено наскрізним шифруванням.")),
        GroupCreated = new(
            Android: Words.Of("Ви створили цю групу"),
            Web: Words.Of("{name} створює групу"),
            IPhone: Words.Of("{name} створив(-ла) групу «{title}»", "{name} створив(-ла) цю групу", "Ви створили цю групу")),
        MemberAdded = new(
            Android: Words.Of("Додано {name}"),
            Web: Words.Of("{by} додає {name}"),
            IPhone: Words.Of("{by} додав(-ла) вас", "{by} додав(-ла) {name}", "Ви додали {name}", "{name} доданий(-а)")),
        MemberLeft = new(Android: Words.Unknown, Web: Words.Of("{name} вийшли"), IPhone: Words.Unknown),
        MemberRemoved = new(Android: Words.Unknown, Web: Words.Of("{by} вилучає {name}"), IPhone: Words.Unknown),
        JoinedByLink = new(
            Android: Words.Unknown,
            Web: Words.Of("{name} приєдналися за посиланням"),
            IPhone: Words.Of("{name} приєднався(-лася) до групи, використавши запрошення", "{name} приєднався(-лась) через ваше запрошення")),
        AdminChanged = new(
            Android: Words.Unknown,
            Web: Words.Of("{by} призначає {name} адміністраторами", "{by} позбавляє {name} прав адміністратора"),
            IPhone: Words.Of("Тепер ви адміністратор", "Ви більше не адміністратор")),
        GroupRenamed = new(
            Android: Words.Unknown,
            Web: Words.Of("{by} змінює назву групи на «{title}»"),
            IPhone: Words.Of("Учасник {by} змінив тему на «{title}»", "Ви змінили тему на «{title}»")),
        NamesJoinedBy = new(Android: Words.Unknown, Web: Words.Of(" та ", ", "), IPhone: Words.Unknown),
        MorePeople = SourceWords.Unknown,
        GroupIconChanged = new(
            Android: Words.Unknown,
            Web: Words.Of("{by} змінює значок групи"),
            IPhone: Words.Of("{by} змінив(-ла) значок групи", "Ви змінили значок групи")),
        GroupDescriptionChanged = new(
            Android: Words.Unknown,
            Web: Words.Of("{by} змінює опис групи", "{by} очищує опис групи"),
            IPhone: Words.Of("{by} змінив(-ла) опис групи{rest}", "Ви змінили опис групи{rest}")),
        Pinned = new(Android: Words.Of("Ви закріпили повідомлення"), Web: Words.NotWritten, IPhone: Words.Unknown),
        SecurityCodeChanged = new(
            Android: Words.Unknown,
            Web: Words.Of("Код безпеки {name} змінився.{rest}", "Код безпеки змінився.{rest}"),
            IPhone: Words.Of("Код безпеки з контактом {name} змінився{rest}", "Код безпеки з контактом змінився{rest}")),
        SystemNotice = new(Android: Words.NotWritten, Web: Words.Of("[Системне сповіщення]"), IPhone: Words.NotWritten),
        CutShort = new(Android: Words.NotWritten, Web: Words.Of("Деякі попередні повідомлення можуть бути недоступні."), IPhone: Words.NotWritten),
        PhotoName = new(Android: Words.NotWritten, Web: Words.Of("Зображення"), IPhone: Words.NotWritten),
        VideoName = new(Android: Words.NotWritten, Web: Words.Of("Відео"), IPhone: Words.NotWritten),
        AudioName = new(Android: Words.NotWritten, Web: Words.Of("Аудіо"), IPhone: Words.NotWritten),
        VoiceName = new(Android: Words.NotWritten, Web: Words.Of("Голосове повідомлення"), IPhone: Words.NotWritten),
        VideoMessageName = new(Android: Words.NotWritten, Web: Words.Of("Відеоповідомлення"), IPhone: Words.NotWritten),
        DocumentName = new(Android: Words.NotWritten, Web: Words.Of("Документ"), IPhone: Words.NotWritten),
        StickerName = new(Android: Words.NotWritten, Web: Words.Of("Наклейка"), IPhone: Words.NotWritten),
    };
}
