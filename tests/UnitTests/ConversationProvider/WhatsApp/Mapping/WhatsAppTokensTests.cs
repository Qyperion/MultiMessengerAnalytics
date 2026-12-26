using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.Mapping;

public class WhatsAppTokensTests
{
    private const string Thumbnail = "/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAAgGBgcGBQgHBwcJCQgKDBQNDAsLDBkSEw8UHRofHh0aHBwgJC4nICIsIxwcKDcpLDA0";

    // Each marker in every language a list knows it in: the phones', then Web's.
    public static TheoryData<WhatsAppSource, string, WhatsAppMedia, string?> MediaMarkers => new()
    {
        { WhatsAppSource.Android, "<Медіа пропущено>", WhatsAppMedia.Other, null },
        { WhatsAppSource.Android, "<Media omitted>", WhatsAppMedia.Other, null },
        { WhatsAppSource.Android, "<Без медиафайлов>", WhatsAppMedia.Other, null },
        { WhatsAppSource.Android, "ОПИТУВАННЯ:\nTest poll\nВАРІАНТ: 1 (\u200E0 голосів)\nВАРІАНТ: 2 (\u200E1 голос)\n", WhatsAppMedia.Poll, "Test poll" },
        { WhatsAppSource.Android, "POLL:\nWhere?\nOPTION: Station (1 vote)\nOPTION: Bridge (0 votes)", WhatsAppMedia.Poll, "Where?" },
        { WhatsAppSource.Android, "POLL:\nWhere?\n\nOr when?\nOPTION: Station (1 vote)\nOPTION: Bridge (0 votes)", WhatsAppMedia.Poll, "Where?" },
        { WhatsAppSource.Android, "UMFRAGE:\nWohin?\nOPTION: Bahnhof (1 Stimme)\nOPTION: Brücke (0 Stimmen)", WhatsAppMedia.Poll, "Wohin?" },
        { WhatsAppSource.Android, "розташування: https://maps.google.com/?q=50.35,30.92", WhatsAppMedia.Location, null },
        { WhatsAppSource.Android, "location: https://maps.google.com/?q=50.35,30.92", WhatsAppMedia.Location, null },
        { WhatsAppSource.Android, "местоположение: https://maps.google.com/?q=50.35,30.92", WhatsAppMedia.Location, null },
        { WhatsAppSource.Android, "Standort: https://maps.google.com/?q=50.35,30.92", WhatsAppMedia.Location, null },
        { WhatsAppSource.Android, "live location shared", WhatsAppMedia.Location, null },
        { WhatsAppSource.IPhone, $"{Lrm}image omitted", WhatsAppMedia.Photo, null },
        { WhatsAppSource.IPhone, $"{Lrm}video omitted", WhatsAppMedia.Video, null },
        { WhatsAppSource.IPhone, $"{Lrm}audio omitted", WhatsAppMedia.Voice, null },
        { WhatsAppSource.IPhone, $"{Lrm}sticker omitted", WhatsAppMedia.Sticker, null },
        { WhatsAppSource.IPhone, $"{Lrm}GIF omitted", WhatsAppMedia.Gif, null },
        { WhatsAppSource.IPhone, $"{Lrm}Contact card omitted", WhatsAppMedia.Contact, null },
        { WhatsAppSource.IPhone, $"{Lrm}зображення відсутнє", WhatsAppMedia.Photo, null },
        { WhatsAppSource.IPhone, $"{Lrm}відео відсутнє", WhatsAppMedia.Video, null },
        { WhatsAppSource.IPhone, $"{Lrm}аудіо відсутнє", WhatsAppMedia.Voice, null },
        { WhatsAppSource.IPhone, $"{Lrm}Картка контакту відсутня", WhatsAppMedia.Contact, null },
        { WhatsAppSource.IPhone, $"{Lrm}Наклейку не додано", WhatsAppMedia.Sticker, null },
        { WhatsAppSource.IPhone, $"{Lrm}GIF-анімацію пропущено", WhatsAppMedia.Gif, null },
        { WhatsAppSource.IPhone, $"{Lrm}изображение отсутствует", WhatsAppMedia.Photo, null },
        { WhatsAppSource.IPhone, $"{Lrm}видео отсутствует", WhatsAppMedia.Video, null },
        { WhatsAppSource.IPhone, $"{Lrm}аудиофайл отсутствует", WhatsAppMedia.Voice, null },
        { WhatsAppSource.IPhone, $"{Lrm}GIF отсутствует", WhatsAppMedia.Gif, null },
        { WhatsAppSource.IPhone, $"{Lrm}Карточка контакта отсутствует", WhatsAppMedia.Contact, null },
        { WhatsAppSource.IPhone, $"{Lrm}стикер не добавлен", WhatsAppMedia.Sticker, null },
        { WhatsAppSource.IPhone, $"{Lrm}Location: https://maps.google.com/?q=51.5021456,-0.127397", WhatsAppMedia.Location, null },
        { WhatsAppSource.IPhone, $"{Lrm}Розташування: https://maps.google.com/?q=51.5021456,-0.127397", WhatsAppMedia.Location, null },
        { WhatsAppSource.IPhone, $"{Lrm}Местоположение: https://maps.google.com/?q=51.5021456,-0.127397", WhatsAppMedia.Location, null },
        { WhatsAppSource.IPhone, $"{Lrm}POLL:\nWhere?\n{Lrm}OPTION: Station (1 vote)\n{Lrm}OPTION: Bridge (0 votes)", WhatsAppMedia.Poll, "Where?" },
    };

    public static TheoryData<WhatsAppSource, string, WhatsAppMedia, string?> WebMediaMarkers => new()
    {
        { WhatsAppSource.Web, "<зображення пропущено> Test", WhatsAppMedia.Photo, "Test" },
        { WhatsAppSource.Web, "<GIF пропущено>", WhatsAppMedia.Gif, null },
        { WhatsAppSource.Web, "<наклейку пропущено>", WhatsAppMedia.Sticker, null },
        { WhatsAppSource.Web, "<документ пропущено> Test file", WhatsAppMedia.File, "Test file" },
        { WhatsAppSource.Web, "<відео пропущено>", WhatsAppMedia.Video, null },
        { WhatsAppSource.Web, "<аудіо пропущено>", WhatsAppMedia.Audio, null },
        { WhatsAppSource.Web, "<голосове повідомлення пропущено>", WhatsAppMedia.Voice, null },
        { WhatsAppSource.Web, "<відеоповідомлення пропущено>", WhatsAppMedia.VideoMessage, null },
        { WhatsAppSource.Web, "<медіафайли пропущено>", WhatsAppMedia.Other, null },
        { WhatsAppSource.Web, "<Картку контакту пропущено>", WhatsAppMedia.Contact, null },
        { WhatsAppSource.Web, "<Розташування пропущено>", WhatsAppMedia.Location, null },
        { WhatsAppSource.Web, "<Геодані пропущено>", WhatsAppMedia.Location, null },
        { WhatsAppSource.Web, "5 контактів поширено", WhatsAppMedia.Contact, null },
        { WhatsAppSource.Web, "2 контакти поширено", WhatsAppMedia.Contact, null },
        { WhatsAppSource.Web, "1 контакт поширено", WhatsAppMedia.Contact, null },
        { WhatsAppSource.Web, "<Повідомлення ШІ>", WhatsAppMedia.Other, null },
        { WhatsAppSource.Web, "Геодані: 50.35, 30.92 - https://maps.google.com/?q=50.35,30.92", WhatsAppMedia.Location, null },
        { WhatsAppSource.Web, "<image omitted> two\nlines", WhatsAppMedia.Photo, "two\nlines" },
        { WhatsAppSource.Web, "<video omitted>", WhatsAppMedia.Video, null },
        { WhatsAppSource.Web, "<audio omitted>", WhatsAppMedia.Audio, null },
        { WhatsAppSource.Web, "<voice message omitted>", WhatsAppMedia.Voice, null },
        { WhatsAppSource.Web, "<video message omitted>", WhatsAppMedia.VideoMessage, null },
        { WhatsAppSource.Web, "<GIF omitted>", WhatsAppMedia.Gif, null },
        { WhatsAppSource.Web, "<sticker omitted>", WhatsAppMedia.Sticker, null },
        { WhatsAppSource.Web, "<document omitted>", WhatsAppMedia.File, null },
        { WhatsAppSource.Web, "<media omitted>", WhatsAppMedia.Other, null },
        { WhatsAppSource.Web, "<media omitted> Test", WhatsAppMedia.Other, "Test" },
        { WhatsAppSource.Web, "<Contact card omitted>", WhatsAppMedia.Contact, null },
        { WhatsAppSource.Web, "<Location omitted>", WhatsAppMedia.Location, null },
        { WhatsAppSource.Web, "<Live location omitted>", WhatsAppMedia.Location, null },
        { WhatsAppSource.Web, "3 contacts shared", WhatsAppMedia.Contact, null },
        { WhatsAppSource.Web, "1 contact shared", WhatsAppMedia.Contact, null },
        { WhatsAppSource.Web, "<event_creation message>", WhatsAppMedia.Other, null },
        { WhatsAppSource.Web, "<groups_v4_invite message>", WhatsAppMedia.Other, null },
        { WhatsAppSource.Web, "<AI message>", WhatsAppMedia.Other, null },
        { WhatsAppSource.Web, "<Zap>", WhatsAppMedia.Other, null },
        { WhatsAppSource.Web, "<Повідомлення (event_creation)>", WhatsAppMedia.Other, null },
        { WhatsAppSource.Web, "Опитування: Test poll\n    - 1\n    - 2", WhatsAppMedia.Poll, "Test poll" },
        { WhatsAppSource.Web, "Poll: Where?\n    - Station\n    - Bridge", WhatsAppMedia.Poll, "Where?" },
        { WhatsAppSource.Web, "Umfrage: Wohin?\n    - Bahnhof\n    - Brücke", WhatsAppMedia.Poll, "Wohin?" },
        { WhatsAppSource.Web, "Контакт: BEGIN:VCARD\nVERSION:3.0\nFN:Daria\nEND:VCARD", WhatsAppMedia.Contact, null },
        { WhatsAppSource.Web, "Contact: BEGIN:VCARD\nVERSION:3.0\nFN:Daria\nEND:VCARD", WhatsAppMedia.Contact, null },
        { WhatsAppSource.Web, "Kontakt: BEGIN:VCARD\nVERSION:3.0\nFN:Daria\nEND:VCARD", WhatsAppMedia.Contact, null },
        { WhatsAppSource.Web, $"{Thumbnail}: Розташування: 50.35, 30.92 - https://maps.google.com/?q=50.35,30.92", WhatsAppMedia.Location, null },
        { WhatsAppSource.Web, $"{Thumbnail}: Standort: 50.35, 30.92 - https://maps.google.com/?q=50.35,30.92", WhatsAppMedia.Location, null },
        { WhatsAppSource.Web, "Location: 50.35, 30.92 - https://maps.google.com/?q=50.35,30.92", WhatsAppMedia.Location, null },
        { WhatsAppSource.Web, "Live location: 50.35, 30.92 - https://maps.google.com/?q=50.35,30.92", WhatsAppMedia.Location, null },
    };

    [Theory]
    [MemberData(nameof(MediaMarkers))]
    [MemberData(nameof(WebMediaMarkers))]
    public async Task ReadAsync_MarkerInPlaceOfMedia_GivesItsKind_WhatFollowsItBeingTheText(
        WhatsAppSource source, string text, WhatsAppMedia media, string? caption)
    {
        // Act
        var entry = await ReadMessageAsync(source, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Media = media, Text = caption });
    }

    [Theory]
    [InlineData(WhatsAppSource.Android, "\u200EDaria.vcf (файл вкладено)", WhatsAppMedia.Contact, "Daria.vcf", null)]
    [InlineData(WhatsAppSource.Android, "\u200EDaria.vcf (файл добавлен)", WhatsAppMedia.Contact, "Daria.vcf", null)]
    [InlineData(WhatsAppSource.Android, "IMG-20261119-WA0001.jpg (file attached)\nAt the lake", WhatsAppMedia.Photo, "IMG-20261119-WA0001.jpg", "At the lake")]
    [InlineData(WhatsAppSource.Android, "VID-20261119-WA0002.mp4 (file attached)", WhatsAppMedia.Video, "VID-20261119-WA0002.mp4", null)]
    [InlineData(WhatsAppSource.Android, "PTT-20261119-WA0003.opus (file attached)", WhatsAppMedia.Voice, "PTT-20261119-WA0003.opus", null)]
    [InlineData(WhatsAppSource.Android, "AUD-20261119-WA0004.mp3 (file attached)", WhatsAppMedia.Audio, "AUD-20261119-WA0004.mp3", null)]
    [InlineData(WhatsAppSource.Android, "STK-20261119-WA0005.webp (file attached)", WhatsAppMedia.Sticker, "STK-20261119-WA0005.webp", null)]
    [InlineData(WhatsAppSource.Android, "DOC-20261119-WA0006.pdf (file attached)", WhatsAppMedia.File, "DOC-20261119-WA0006.pdf", null)]
    [InlineData(WhatsAppSource.IPhone, "\u200E<attached: 00000035-PHOTO-2022-03-27-21-41-55.jpg>", WhatsAppMedia.Photo, "00000035-PHOTO-2022-03-27-21-41-55.jpg", null)]
    [InlineData(WhatsAppSource.IPhone, "At the lake \u200E<attached: 00000036-VIDEO-2022-03-27-21-42-00.mp4>", WhatsAppMedia.Video, "00000036-VIDEO-2022-03-27-21-42-00.mp4", "At the lake")]
    [InlineData(WhatsAppSource.IPhone, "\u200E<attached: 00000037-GIF-2022-03-27-21-42-10.mp4>", WhatsAppMedia.Gif, "00000037-GIF-2022-03-27-21-42-10.mp4", null)]
    [InlineData(WhatsAppSource.IPhone, "\u200E<додано: 00000038-AUDIO-2022-03-27-21-42-20.opus>", WhatsAppMedia.Voice, "00000038-AUDIO-2022-03-27-21-42-20.opus", null)]
    [InlineData(WhatsAppSource.IPhone, "\u200E<attached: 00000039-AUDIO-2022-03-27-21-42-30.m4a>", WhatsAppMedia.Audio, "00000039-AUDIO-2022-03-27-21-42-30.m4a", null)]
    [InlineData(WhatsAppSource.IPhone, "Resume.pdf • \u200E2 pages \u200E<attached: 00000040-Resume.pdf>", WhatsAppMedia.File, "00000040-Resume.pdf", null)]
    [InlineData(WhatsAppSource.IPhone, "archive.zip \u200E<attached: 00000041-archive.zip>", WhatsAppMedia.File, "00000041-archive.zip", null)]
    [InlineData(WhatsAppSource.IPhone, "Here it is \u200E<attached: 00000042-Resume.pdf>", WhatsAppMedia.File, "00000042-Resume.pdf", "Here it is")]
    [InlineData(WhatsAppSource.IPhone, "Resume.pdf • \u200E2 pages \u200Edocument omitted", WhatsAppMedia.File, "Resume.pdf", null)]
    [InlineData(WhatsAppSource.IPhone, "archive.zip \u200Edocument omitted", WhatsAppMedia.File, "archive.zip", null)]
    [InlineData(WhatsAppSource.IPhone, "Plan.pdf • \u200E2 сторінки \u200Eдокумент пропущено", WhatsAppMedia.File, "Plan.pdf", null)]
    [InlineData(WhatsAppSource.Android, "Trip plan.pdf (file attached)", WhatsAppMedia.File, "Trip plan.pdf", null)]
    [InlineData(WhatsAppSource.Web, "Trip plan.pdf (file attached) read it", WhatsAppMedia.File, "Trip plan.pdf", "read it")]
    [InlineData(WhatsAppSource.IPhone, "Plan.pdf • \u200E2 страницы \u200Eдокумент отсутствует", WhatsAppMedia.File, "Plan.pdf", null)]
    [InlineData(WhatsAppSource.Web, "IMG-20261119-WA0001.jpg (file attached) At the lake", WhatsAppMedia.Photo, "IMG-20261119-WA0001.jpg", "At the lake")]
    [InlineData(WhatsAppSource.Web, "Resume.pdf (file attached)", WhatsAppMedia.File, "Resume.pdf", null)]
    [InlineData(WhatsAppSource.Web, "IMG-20261119-WA0001.jpg (файл вкладено) На озері", WhatsAppMedia.Photo, "IMG-20261119-WA0001.jpg", "На озері")]
    public async Task ReadAsync_FileTheLineNames_GivesItsKindByTheName(
        WhatsAppSource source, string text, WhatsAppMedia media, string fileName, string? caption)
    {
        // Act
        var entry = await ReadMessageAsync(source, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Media = media, FileName = fileName, Text = caption });
    }

    [Theory]
    [InlineData(WhatsAppSource.IPhone, "they wrote document omitted")]
    [InlineData(WhatsAppSource.IPhone, "POLL:")]
    [InlineData(WhatsAppSource.Android, "POLL:\nwho is in?")]
    [InlineData(WhatsAppSource.Android, "Here is my CV (file attached)")]
    [InlineData(WhatsAppSource.Web, "Poll: pizza or sushi?")]
    [InlineData(WhatsAppSource.Web, "Here is my CV (file attached) thanks")]
    [InlineData(WhatsAppSource.Web, "Hello. Here is my CV (file attached)")]
    public async Task ReadAsync_WordsOfAMarkerSomeoneTyped_StayText(WhatsAppSource source, string text)
    {
        // Act
        var entry = await ReadMessageAsync(source, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Media = WhatsAppMedia.None, FileName = (string?)null, Text = text });
    }

    [Theory]
    [InlineData("At the lake \u200Eimage omitted", WhatsAppMedia.Photo, "At the lake")]
    [InlineData("At the lake \u200Evideo omitted", WhatsAppMedia.Video, "At the lake")]
    [InlineData("Listen \u200Eaudio omitted", WhatsAppMedia.Voice, "Listen")]
    [InlineData("For you \u200Esticker omitted", WhatsAppMedia.Sticker, "For you")]
    [InlineData("Ha \u200EGIF omitted", WhatsAppMedia.Gif, "Ha")]
    [InlineData("two\nlines \u200Eimage omitted", WhatsAppMedia.Photo, "two\nlines")]
    [InlineData("@\u2068Daria\u2069 \u200Eimage omitted", WhatsAppMedia.Photo, "@Daria")]
    [InlineData("На озері \u200Eзображення відсутнє", WhatsAppMedia.Photo, "На озері")]
    public async Task ReadAsync_IPhoneCaptionBeforeAMarkerOfMediaLeftOut_IsTheMediasCaption(string text, WhatsAppMedia media, string caption)
    {
        // Act
        var entry = await ReadMessageAsync(WhatsAppSource.IPhone, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Media = media, Text = caption });
    }

    [Theory]
    [InlineData("\u200EBild weggelassen", WhatsAppMedia.Other, null, null, "Bild weggelassen")]
    [InlineData("Am See \u200EBild weggelassen", WhatsAppMedia.Other, "Am See", null, "Bild weggelassen")]
    [InlineData("Plan.pdf • \u200E2 Seiten \u200EDokument weggelassen", WhatsAppMedia.File, null, "Plan.pdf", "Dokument weggelassen")]
    [InlineData("\u200E<Anhang: 00000035-PHOTO-2022-03-27-21-41-55.jpg>", WhatsAppMedia.Photo, null, "00000035-PHOTO-2022-03-27-21-41-55.jpg", null)]
    public async Task ReadAsync_IPhoneLineOfMediaInWordsNoListKnows_IsAMessageWithMedia(
        string text, WhatsAppMedia media, string? caption, string? fileName, string? unknownMarker)
    {
        // Act
        var chat = await ReadAsync(ArchiveOf(WhatsAppSource.IPhone, Lrm + MessageOf(WhatsAppSource.IPhone, text)));

        // Assert
        chat.Entries.Single().Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Media = media, Text = caption, FileName = fileName });
        chat.Diagnostics.UnknownMarkers.Should().Equal(unknownMarker is null ? [] : [unknownMarker]);
    }

    [Theory]
    [InlineData("Nachrichten und Anrufe sind Ende-zu-Ende-verschlüsselt.")]
    [InlineData("Sprachanruf. \u200E43 Sek.")]
    [InlineData("Du hast diese Nachricht gelöscht.")]
    public async Task ReadAsync_IPhoneLineOfItsOwnInWordsNoListKnows_WithoutTheMarkOfMedia_IsALineOfTheService(string text)
    {
        // Act
        var entry = await ReadMessageAsync(WhatsAppSource.IPhone, Lrm + text);

        // Assert
        entry.Kind.Should().Be(WhatsAppEntryKind.Service);
    }

    [Theory]
    [InlineData("They wrote image omitted")]
    [InlineData("Was it a video omitted")]
    public async Task ReadAsync_IPhoneTextEndingInTheWordsOfAMarker_WithoutItsMarkOfDirection_StaysText(string text)
    {
        // Act
        var entry = await ReadMessageAsync(WhatsAppSource.IPhone, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Media = WhatsAppMedia.None, Text = text });
    }

    [Theory]
    [InlineData(WhatsAppSource.Android, "Ви видалили це повідомлення")]
    [InlineData(WhatsAppSource.Android, "Це повідомлення видалено")]
    [InlineData(WhatsAppSource.Android, "You deleted this message")]
    [InlineData(WhatsAppSource.Android, "This message was deleted")]
    [InlineData(WhatsAppSource.Android, "Вы удалили данное сообщение")]
    [InlineData(WhatsAppSource.Android, "Данное сообщение удалено")]
    [InlineData(WhatsAppSource.Web, "Ви видалили це повідомлення")]
    [InlineData(WhatsAppSource.Web, "Це повідомлення було видалено")]
    [InlineData(WhatsAppSource.Web, "You deleted this message")]
    [InlineData(WhatsAppSource.Web, "This message was deleted")]
    [InlineData(WhatsAppSource.IPhone, "\u200EYou deleted this message.")]
    [InlineData(WhatsAppSource.IPhone, "\u200EThis message was deleted.")]
    [InlineData(WhatsAppSource.IPhone, "\u200EВи видалили це повідомлення.")]
    [InlineData(WhatsAppSource.IPhone, "\u200EЦе повідомлення було видалено.")]
    [InlineData(WhatsAppSource.IPhone, "\u200EВы удалили данное сообщение.")]
    [InlineData(WhatsAppSource.IPhone, "\u200EДанное сообщение удалено.")]
    public async Task ReadAsync_MessageDeletedByItsAuthor_IsUnsent_WithoutText(WhatsAppSource source, string text)
    {
        // Act
        var entry = await ReadMessageAsync(source, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Unsent, Text = (string?)null });
    }

    [Theory]
    [InlineData(WhatsAppSource.Web, "You deleted this message as admin")]
    [InlineData(WhatsAppSource.Web, "This message was deleted by admin Daria")]
    [InlineData(WhatsAppSource.Web, "This message was deleted by an admin")]
    [InlineData(WhatsAppSource.Web, "Ви видалили це повідомлення від імені адміністратора")]
    [InlineData(WhatsAppSource.Web, "Адміністратор Daria видалив це повідомлення")]
    [InlineData(WhatsAppSource.Web, "Адміністратор видалив це повідомлення")]
    [InlineData(WhatsAppSource.IPhone, "\u200EЦе повідомлення видалив адміністратор (Daria).")]
    [InlineData(WhatsAppSource.IPhone, "\u200EАдміністратор видалив це повідомлення.")]
    public async Task ReadAsync_MessageDeletedByAnAdmin_IsApartFromOneItsAuthorDeleted(WhatsAppSource source, string text)
    {
        // Act
        var entry = await ReadMessageAsync(source, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.DeletedByAdmin, Text = (string?)null });
    }

    [Theory]
    [InlineData(WhatsAppSource.Android, "See you <Це повідомлення було відредаговано>")]
    [InlineData(WhatsAppSource.Android, "See you <This message was edited>")]
    [InlineData(WhatsAppSource.Android, "See you <Сообщение изменено>")]
    [InlineData(WhatsAppSource.IPhone, "See you \u200E<This message was edited>")]
    public async Task ReadAsync_MarkOfAnEdit_LeavesTheText_AndMarksTheEntry(WhatsAppSource source, string text)
    {
        // Act
        var entry = await ReadMessageAsync(source, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Text = "See you", IsEdited = true, IsForwarded = false });
    }

    [Theory]
    [InlineData("[Forwarded] See you")]
    [InlineData("[Forwarded many times] See you")]
    [InlineData("[Переслано] See you")]
    [InlineData("[Переслано багато разів] See you")]
    public async Task ReadAsync_WebMarkOfForwarding_LeavesTheText_AndMarksTheEntry(string text)
    {
        // Act
        var entry = await ReadMessageAsync(WhatsAppSource.Web, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Text = "See you", IsForwarded = true, IsEdited = false });
    }

    [Theory]
    [InlineData(WhatsAppSource.Android, "Waiting for this message")]
    [InlineData(WhatsAppSource.Android, "null")]
    [InlineData(WhatsAppSource.Web, "Waiting for this message. This may take a while.")]
    [InlineData(WhatsAppSource.Web, "<This message could not be exported>")]
    [InlineData(WhatsAppSource.IPhone, "\u200EYou received a view once message. For added privacy, you can only open it on your phone.")]
    [InlineData(WhatsAppSource.IPhone, "\u200EWaiting for this message. This may take a while.")]
    [InlineData(WhatsAppSource.Web, "Очікування повідомлення. Це може зайняти деякий час.")]
    [InlineData(WhatsAppSource.Web, "<Не вдалося експортувати повідомлення>")]
    [InlineData(WhatsAppSource.IPhone, "\u200EВи отримали одноразове повідомлення. З міркувань конфіденційності його можна відкрити лише на телефоні.")]
    public async Task ReadAsync_MediaThatNeverCameOrCouldBeSeenOnce_IsAPlaceholderOfNoKind(WhatsAppSource source, string text)
    {
        // Act
        var entry = await ReadMessageAsync(source, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Media = WhatsAppMedia.Other, Text = (string?)null });
    }

    [Theory]
    [InlineData(WhatsAppSource.Web)]
    [InlineData(WhatsAppSource.IPhone)]
    public async Task ReadAsync_TheWordAndroidWritesForAPhotoSeenOnce_IsTextInAnotherExport(WhatsAppSource source)
    {
        // Act
        var entry = await ReadMessageAsync(source, "null");

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Media = WhatsAppMedia.None, Text = "null" });
    }

    [Theory]
    [InlineData("Open this link to join my WhatsApp Group: https://chat.whatsapp.com/AbCdEf123")]
    [InlineData("Open this link to join my WhatsApp Community: https://chat.whatsapp.com/AbCdEf123")]
    [InlineData("Відкрийте посилання, щоб приєднатися до моєї групи у WhatsApp: https://chat.whatsapp.com/AbCdEf123")]
    [InlineData("Перейдіть за посиланням, щоб приєднатися до моєї спільноти у WhatsApp: https://chat.whatsapp.com/AbCdEf123")]
    public async Task ReadAsync_IPhoneInvitationIntoAGroup_IsTheTextOfWhoSentIt(string text)
    {
        // Act
        var entry = await ReadMessageAsync(WhatsAppSource.IPhone, Lrm + text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Author = "Alex", Media = WhatsAppMedia.None, Text = text });
    }

    [Theory]
    [InlineData("You created group “Hike”")]
    [InlineData("Alex added Daria")]
    [InlineData("You pinned a message")]
    [InlineData("Messages and calls are end-to-end encrypted. Only people in this chat can read, listen to, or share them.")]
    public async Task ReadAsync_IPhoneLineOfItsOwnWithAnAuthor_IsALineOfTheService(string text)
    {
        // Act
        var entry = await ReadMessageAsync(WhatsAppSource.IPhone, Lrm + text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Service, Author = "Alex", Text = (string?)null });
    }

    [Theory]
    [InlineData(WhatsAppSource.Android, "Missed voice call", WhatsAppCallKind.Voice, true, null)]
    [InlineData(WhatsAppSource.Android, "Missed video call", WhatsAppCallKind.Video, true, null)]
    [InlineData(WhatsAppSource.Android, "Пропущений аудіодзвінок", WhatsAppCallKind.Voice, true, null)]
    [InlineData(WhatsAppSource.Android, "Пропущенный аудиозвонок", WhatsAppCallKind.Voice, true, null)]
    [InlineData(WhatsAppSource.IPhone, "\u200EПропущений відеодзвінок", WhatsAppCallKind.Video, true, null)]
    [InlineData(WhatsAppSource.IPhone, "\u200EПропущений груповий аудіодзвінок", WhatsAppCallKind.Group, true, null)]
    [InlineData(WhatsAppSource.IPhone, "\u200EMissed voice call", WhatsAppCallKind.Voice, true, null)]
    [InlineData(WhatsAppSource.IPhone, "\u200EVoice call, \u200E43 sec", WhatsAppCallKind.Voice, false, "43 sec")]
    [InlineData(WhatsAppSource.IPhone, "\u200EVoice call, \u200ENo answer", WhatsAppCallKind.Voice, false, "No answer")]
    [InlineData(WhatsAppSource.IPhone, "\u200EVideo call, \u200E\u200E2 min • \u200E3 joined", WhatsAppCallKind.Video, false, "2 min • 3 joined")]
    [InlineData(WhatsAppSource.IPhone, "\u200ESilenced voice call, \u200EFocus mode", WhatsAppCallKind.Voice, true, "Focus mode")]
    [InlineData(WhatsAppSource.IPhone, "\u200EMissed voice call, \u200ETap to call back", WhatsAppCallKind.Voice, true, "Tap to call back")]
    [InlineData(WhatsAppSource.IPhone, "\u200EMissed video call, \u200ETap to call back", WhatsAppCallKind.Video, true, "Tap to call back")]
    [InlineData(WhatsAppSource.IPhone, "\u200EMissed voice call, \u200EClick to call back", WhatsAppCallKind.Voice, true, "Click to call back")]
    [InlineData(WhatsAppSource.IPhone, "\u200EMissed video call", WhatsAppCallKind.Video, true, null)]
    [InlineData(WhatsAppSource.IPhone, "\u200EMissed video call, \u200E\u200E12 min • \u200E3 joined", WhatsAppCallKind.Video, true, "12 min • 3 joined")]
    [InlineData(WhatsAppSource.IPhone, "\u200EGroup call, \u200E4 invited", WhatsAppCallKind.Group, false, "4 invited")]
    [InlineData(WhatsAppSource.IPhone, "\u200EMissed group call, \u200E4 invited", WhatsAppCallKind.Group, true, "4 invited")]
    [InlineData(WhatsAppSource.IPhone, "\u200EVoice call, \u200EAnswered on other device", WhatsAppCallKind.Voice, false, "Answered on other device")]
    [InlineData(WhatsAppSource.IPhone, "\u200EVideo call, \u200EEnded", WhatsAppCallKind.Video, false, "Ended")]
    [InlineData(WhatsAppSource.IPhone, "\u200EVideo call, \u200ENo answer", WhatsAppCallKind.Video, false, "No answer")]
    [InlineData(WhatsAppSource.IPhone, "\u200EVoice call, \u200E\u200E12 sec • \u200E2 joined", WhatsAppCallKind.Voice, false, "12 sec • 2 joined")]
    public async Task ReadAsync_Call_IsWhatItsLineSays(WhatsAppSource source, string text, WhatsAppCallKind kind, bool isMissed, string? outcome)
    {
        // Act
        var entry = await ReadMessageAsync(source, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Call, Author = "Alex", Call = new WhatsAppCall(kind, isMissed, outcome) });
    }

    [Theory]
    [InlineData(WhatsAppSource.IPhone, "Missed voice call, call me back")]
    [InlineData(WhatsAppSource.IPhone, "Voice call, tomorrow?")]
    [InlineData(WhatsAppSource.IPhone, "Missed voice call")]
    [InlineData(WhatsAppSource.Android, "Missed voice call, call me back")]
    [InlineData(WhatsAppSource.Android, "Voice call, tomorrow?")]
    public async Task ReadAsync_WordsOfACallSomeoneWrote_StayText(WhatsAppSource source, string text)
    {
        // Act
        var entry = await ReadMessageAsync(source, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Text = text, Call = (WhatsAppCall?)null });
    }

    [Theory]
    [InlineData("[Call]")]
    [InlineData("[Дзвінок]")]
    [InlineData("[Call: Voice call]")]
    [InlineData("[Дзвінок: без відповіді]")]
    public async Task ReadAsync_WebCall_IsALineOfTheServiceOfNoKind(string line)
    {
        // Act
        var chat = await ReadAsync(WebArchive(Lines($"{WebDate}- {line}")));

        // Assert
        chat.Entries.Single().Should().BeEquivalentTo(new
        {
            Kind = WhatsAppEntryKind.Call,
            Author = (string?)null,
            Call = new WhatsAppCall(WhatsAppCallKind.Unknown, IsMissed: false, Outcome: null),
        });
    }

    [Theory]
    [InlineData(WhatsAppSource.Web, "<Повідомлення (album)>")]
    [InlineData(WhatsAppSource.Web, "<Message (album)>")]
    [InlineData(WhatsAppSource.Web, "<album message>")]
    public async Task ReadAsync_WebAlbumWrapper_IsOnlyCounted(WhatsAppSource source, string text)
    {
        // Act
        var entry = await ReadMessageAsync(source, text);

        // Assert
        entry.Kind.Should().Be(WhatsAppEntryKind.AlbumWrapper);
    }

    [Theory]
    [InlineData("image (file attached) At the lake", WhatsAppMedia.Photo, "At the lake")]
    [InlineData("voice message (file attached)", WhatsAppMedia.Voice, null)]
    [InlineData("відео (файл вкладено)", WhatsAppMedia.Video, null)]
    [InlineData("голосове повідомлення (файл вкладено)", WhatsAppMedia.Voice, null)]
    [InlineData("media (file attached)", WhatsAppMedia.Other, null)]
    public async Task ReadAsync_WebFileAttachedUnderTheWordOfItsKind_IsMediaOfThatKind_WithoutAFileName(string text, WhatsAppMedia media, string? caption)
    {
        // Act
        var entry = await ReadMessageAsync(WhatsAppSource.Web, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Media = media, FileName = (string?)null, Text = caption });
    }

    [Theory]
    [InlineData("GIF attached", null)]
    [InlineData("GIF attached Ha", "Ha")]
    [InlineData("GIF вкладено", null)]
    public async Task ReadAsync_WebGifAttached_IsAGif_WithItsCaption(string text, string? caption)
    {
        // Act
        var entry = await ReadMessageAsync(WhatsAppSource.Web, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Media = WhatsAppMedia.Gif, Text = caption });
    }

    [Theory]
    [InlineData(WhatsAppSource.Android, "<Щось нове сталося>")]
    [InlineData(WhatsAppSource.Web, "<wideo pominięto>")]
    [InlineData(WhatsAppSource.Web, "<albums>")]
    public async Task ReadAsync_TextWhollyInAngleBracketsNoListKnows_StaysText_AndIsAnUnknownMarkerOnceItRepeats(WhatsAppSource source, string text)
    {
        // Act
        var chat = await ReadAsync(ArchiveOf(source, MessageOf(source, text) + MessageOf(source, text)));

        // Assert
        chat.Entries.Should().HaveCount(2).And.AllSatisfy(entry =>
            entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Media = WhatsAppMedia.None, Text = text }));
        chat.Diagnostics.UnknownMarkers.Should().Equal(text);
        chat.Diagnostics.UnknownMarkerMessages.Should().Be(2);
    }

    [Theory]
    [InlineData("@\u2068Daria\u2069 see https://example.org #hike", "@Daria see https://example.org #hike")]
    [InlineData("@380671234567 come", "@380671234567 come")]
    public async Task ReadAsync_MentionsLinksAndHashtags_StayInTheText_WithoutMarksOfDirection(string text, string expected)
    {
        // Act
        var entry = await ReadMessageAsync(WhatsAppSource.Web, text);

        // Assert
        entry.Text.Should().Be(expected);
    }

    [Theory]
    [InlineData(WhatsAppSource.IPhone, "Location: we meet at noon")]
    [InlineData(WhatsAppSource.Android, "Poll: who comes?")]
    [InlineData(WhatsAppSource.Web, "Note: BEGIN with this")]
    [InlineData(WhatsAppSource.Web, "Location: we meet at noon")]
    [InlineData(WhatsAppSource.Web, "Note: the bridge - https://example.org")]
    [InlineData(WhatsAppSource.Web, "3 contacts later")]
    [InlineData(WhatsAppSource.Web, "GIFs attached")]
    public async Task ReadAsync_TextStartingAsAMarkerDoes_StaysText(WhatsAppSource source, string text)
    {
        // Act
        var entry = await ReadMessageAsync(source, text);

        // Assert
        entry.Should().BeEquivalentTo(new { Kind = WhatsAppEntryKind.Message, Media = WhatsAppMedia.None, Text = text });
    }
}
