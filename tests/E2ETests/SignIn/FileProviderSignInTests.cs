using Microsoft.Playwright;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.TestData.Worlds;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.SignIn;

/// <summary>The sign-in of each file provider besides Telegram's export, on a host of its own: the files it turns down
/// are logged as warnings, which the walks on the shared host would take for the host's faults. Each test signs in an
/// account of its own owner, as a sign-in of an account the host already holds joins it.</summary>
public class FileProviderSignInTests(OwnHostPage app) : E2ETest(app), IClassFixture<OwnHostPage>
{
    [E2EFact]
    public async Task AnInstagramArchiveOfGroupsThatNamesNoProfile_AsksWhoseItIs_AndSignsInAsTheAuthorPicked()
    {
        // Arrange
        var owner = new Person(7101, "Casey", "Morrow");
        var archive = InstagramExport.Write(new World(owner, [GroupOf(TinyWorld.Create(owner))]), withProfile: false);
        await Context.ClearCookiesAsync();
        await SignInPage.OpenFileStepAsync(Page, InstagramConversationProviderInfo.MessengerDisplayName, way: null);

        // Act
        await SignInPage.ChooseFilesAsync(Page, [ExportSignIn.Payload(archive)]);
        await Expect(SignInPage.OwnerQuestion(Page)).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = SignInPage.ImportTimeoutMilliseconds });
        await SignInPage.FinishImportAsync(Page, owner.FullName);
        await ContinueAsync();

        // Assert
        await Expect(AppShell.HomeGreeting(Page)).ToHaveTextAsync(owner.FullName);
    }

    [E2EFact]
    public async Task TheSecondPartOfAMessengerExport_AddedFromTheSummary_JoinsTheFirst_AfterAGoBackThatKeepsIt()
    {
        // Arrange
        var owner = new Person(7102, "Drew", "Calder");
        var world = BeforeAndAfterEncryption(owner);
        var encrypted = ExportSignIn.MessengerPart(MessengerExportParts.SecureStorage);
        var addEncrypted = SignInPage.AddPartButton(Page, encrypted.AddLabel);
        await Context.ClearCookiesAsync();
        await SignInPage.OpenFileStepAsync(Page, MessengerConversationProviderInfo.MessengerDisplayName, way: null);
        await SignInPage.ImportAsync(Page, [ExportSignIn.Payload(MessengerExport.Account(world))], owner.FullName);
        var taken = await SignInPage.SummaryFact(Page, "Taken").InnerTextAsync();

        // Act
        await addEncrypted.ClickAsync();
        await SignInPage.BackLink(Page, "Back to the summary").ClickAsync();
        await Expect(SignInPage.SummaryFact(Page, "Taken")).ToHaveTextAsync(taken);
        await addEncrypted.ClickAsync();
        await SignInPage.ImportAsync(Page, [ExportSignIn.Payload(MessengerExport.SecureStorage(world))], owner.FullName);
        await Expect(addEncrypted).ToHaveCountAsync(0);
        await ContinueAsync();
        await AppShell.MenuItem(Page, "Private chats").ClickAsync();

        // Assert
        await Expect(ConversationList.Row(Page, OldPartner.FullName)).ToBeVisibleAsync();
        await Expect(ConversationList.Row(Page, TinyWorld.Partner.FullName)).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task ASignalFileThatIsNotText_IsTurnedDown_AndTheExportThenSignsInWithoutAskingWhoseItIs()
    {
        // Arrange
        var owner = new Person(7103, "Elin", "Marsh");
        var world = TinyWorld.Create(owner);
        var archive = new FilePayload { Name = "main.jsonl", MimeType = "application/octet-stream", Buffer = InstagramExport.Write(world).Content };
        await Context.ClearCookiesAsync();
        await SignInPage.OpenFileStepAsync(Page, SignalConversationProviderInfo.MessengerDisplayName, way: null);

        // Act
        var rejection = await SignInPage.RejectAsync(Page, [archive]);
        await SignInPage.ImportAsync(Page, [ExportSignIn.Payload(SignalHistoryExport.Write(world))], owner: null);
        await ContinueAsync();

        // Assert
        Assert.Contains(Sentence(new SignalConversationProviderInfo().ImportGuide.OtherExportFormat), rejection, StringComparison.Ordinal);
        await Expect(AppShell.HomeGreeting(Page)).ToHaveTextAsync(owner.FullName);
    }

    [E2EFact]
    public async Task WhatsAppChatsOfSeveralDevices_ChosenAtOnce_AreImportedTogether()
    {
        // Arrange
        var owner = new Person(7104, "Frankie", "Dale");
        var world = TinyWorld.Create(owner);
        var signIn = ExportSignIn.WhatsApp(world, [(PrivateChatOf(world), WhatsAppDevice.Android), (GroupOf(world), WhatsAppDevice.IPhone)]);
        await Context.ClearCookiesAsync();
        await SignInPage.OpenFileStepAsync(Page, signIn.Messenger, signIn.Way);

        // Act
        await SignInPage.ImportAsync(Page, signIn.Files, owner: null);
        await ContinueAsync();

        // Assert
        await AppShell.MenuItem(Page, "Private chats").ClickAsync();
        await Expect(ConversationList.Row(Page, TinyWorld.Partner.FullName)).ToBeVisibleAsync();
        await AppShell.MenuItem(Page, "Groups").ClickAsync();
        await Expect(ConversationList.Row(Page, TinyWorld.GroupName)).ToBeVisibleAsync();
    }

    [E2ETheory]
    [InlineData(InstagramConversationProviderInfo.MessengerDisplayName)]
    [InlineData(MessengerConversationProviderInfo.MessengerDisplayName)]
    [InlineData(WhatsAppConversationProviderInfo.MessengerDisplayName)]
    public async Task AnExportOfAnotherMessenger_IsTurnedDownWithTheProvidersSentence_AndTheRightFileThenSignsIn(string messenger)
    {
        // Arrange
        var (owner, foreign, guide, right) = ForeignAndRight(messenger);
        await Context.ClearCookiesAsync();
        await SignInPage.OpenFileStepAsync(Page, messenger, way: null);

        // Act
        var rejection = await SignInPage.RejectAsync(Page, [ExportSignIn.Payload(foreign)]);
        await SignInPage.ImportAsync(Page, [ExportSignIn.Payload(right)], owner.FullName);
        await ContinueAsync();

        // Assert
        Assert.Contains(Sentence(guide.OtherMessenger), rejection, StringComparison.Ordinal);
        await Expect(AppShell.HomeGreeting(Page)).ToHaveTextAsync(owner.FullName);
    }

    private static Person OldPartner { get; } = new(7150, "Ola", "Wren");

    private static (Person Owner, ExportedFile Foreign, FileImportGuide Guide, ExportedFile Right) ForeignAndRight(string messenger) => messenger switch
    {
        InstagramConversationProviderInfo.MessengerDisplayName => WithOwner(
            new Person(7106, "Indy", "Brook"),
            owner => MessengerExport.Account(BeforeAndAfterEncryption(owner)),
            new InstagramConversationProviderInfo().ImportGuide,
            owner => InstagramExport.Write(TinyWorld.Create(owner))),
        MessengerConversationProviderInfo.MessengerDisplayName => WithOwner(
            new Person(7107, "Jamie", "Pole"),
            owner => InstagramExport.Write(TinyWorld.Create(owner)),
            new MessengerConversationProviderInfo().ImportGuide,
            owner => MessengerExport.SecureStorage(TinyWorld.Create(owner))),
        _ => WithOwner(
            new Person(7108, "Kit", "Ashby"),
            owner => InstagramExport.Write(TinyWorld.Create(owner)),
            new WhatsAppConversationProviderInfo().ImportGuide,
            owner => WhatsAppChatExport.Write(TinyWorld.Create(owner), PrivateChatOf(TinyWorld.Create(owner)), WhatsAppDevice.Android)),
    };

    private static (Person, ExportedFile, FileImportGuide, ExportedFile) WithOwner(
        Person owner, Func<Person, ExportedFile> foreign, FileImportGuide guide, Func<Person, ExportedFile> right) =>
        (owner, foreign(owner), guide, right(owner));

    /// <summary>The tiny world with a chat from before Messenger's end-to-end encryption, so that each of its archives
    /// holds a chat.</summary>
    private static World BeforeAndAfterEncryption(Person owner)
    {
        var tiny = TinyWorld.Create(owner);
        var first = MessengerExport.EncryptedFromUtc.AddMonths(-8);
        Entry[] history = [.. Enumerable.Range(0, 12).Select(index => new Message(index % 2 == 0 ? owner : OldPartner, first.AddHours(index * 5), $"Note {index + 1}"))];
        return tiny with { Chats = [.. tiny.Chats, new Chat(OldPartner.Id, ChatKind.Private, OldPartner.FullName, [owner, OldPartner], history)] };
    }

    private static Chat PrivateChatOf(World world) => world.Chats.Single(chat => chat.Kind == ChatKind.Private);

    private static Chat GroupOf(World world) => world.Chats.Single(chat => chat.Kind == ChatKind.Group);

    private static string Sentence(string? sentence) => sentence ?? throw new InvalidOperationException("The guide has no sentence for this.");

    private async Task ContinueAsync()
    {
        await SignInPage.ContinueButton(Page).ClickAsync();
        await FirstRunDialog.CompleteIfAskedAsync(Page, FirstRunChoices.Default);
    }
}
