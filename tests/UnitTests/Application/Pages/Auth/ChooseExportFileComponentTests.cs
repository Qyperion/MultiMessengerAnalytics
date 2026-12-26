using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Pages.Auth;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Auth;

public class ChooseExportFileComponentTests
{
    private const string UploadPrefix = "/import/upload/";

    private static readonly FileImportGuide WhatsAppGuide = new WhatsAppConversationProviderInfo().ImportGuide;

    private static readonly ChosenFileInfo Export = new("result.json", 12);

    [Fact]
    public async Task AChosenFile_GetsAOneTimeAddress_AndItsBodyGoesToTheSignInAsAStream()
    {
        // Arrange
        var broker = new FileUploadBroker();
        FileImportAuthProvider? received = null;
        (string? Name, long? Length, string Text) read = default;
        var step = new TestStep(broker, async provider =>
        {
            received = (FileImportAuthProvider)provider;
            using var file = await received.Files!.SendAsync(0, CancellationToken.None);
            using var reader = new StreamReader(file.Content);
            read = (file.Name, file.Length, await reader.ReadToEndAsync());
        });
        await step.AfterFirstRender();
        var requests = step.AnswerWith(broker, "{\"chats\":{}}");

        // Act
        var taken = await step.ChooseFiles([new ChosenFileInfo("result.JSON", 12)]);
        await step.Import;
        await Task.WhenAll(requests);

        // Assert
        taken.Should().BeTrue();
        read.Should().Be(("result.JSON", 12, "{\"chats\":{}}"));
        received!.Progress.Should().NotBeNull();
        step.Busy.Should().BeFalse();
        step.BackCalls.Should().Be(0);
        var address = step.Input.Sent.Should().ContainSingle().Which.Address;
        address.Should().StartWith(UploadPrefix);
        broker.TryTake(address[UploadPrefix.Length..], out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AChosenFile_GoesWithItsName_AndTheZoneOfTheSession_OrOfTheBrowserBeforeItHasOne(bool hasSessionZone)
    {
        // Arrange
        var sessionZone = TimeZoneInfo.CreateCustomTimeZone("Test +05:30", TimeSpan.FromMinutes(330), "Test +05:30", "Test +05:30");
        FileImportAuthProvider? received = null;
        var step = new TestStep(
            new FileUploadBroker(), provider => Received(provider, out received), browserTimeZoneId: "Asia/Tokyo", hasSessionZone ? sessionZone : null);
        await step.AfterFirstRender();

        // Act
        await step.ChooseFiles([new ChosenFileInfo("Team chat.json", 2)]);
        await step.Import;

        // Assert
        received!.Files!.Names.Should().Equal("Team chat.json");
        received.TimeZone.Should().Be(hasSessionZone ? sessionZone : BrowserTimeZone.Resolve("Asia/Tokyo"));
    }

    [Fact]
    public async Task TheBrowser_IsAskedForItsZone_BeforeTheInputTakesFiles()
    {
        // Arrange
        var step = new TestStep(new FileUploadBroker(), _ => Task.CompletedTask, browserTimeZoneId: "Asia/Tokyo");

        // Act
        await step.AfterFirstRender();

        // Assert
        step.Js.InputsWhenAskedForTheZone.Should().Be(0);
        step.Js.FileUploadInputs.Should().ContainSingle();
    }

    [Theory]
    [InlineData(0, 0, null, "Sending the file to the app")]
    [InlineData(1, 0, "Weekend hike", "0 messages in 1 chat · reading Weekend hike")]
    [InlineData(1, 2, null, "2 messages in 1 chat")]
    public async Task TheStateLine_WhileNothingIsCounted_SaysTheFileIsSent_WithTheBarOfBytes(
        int conversations, long messages, string? chat, string expected)
    {
        // Arrange
        TestStep? step = null;
        string? shown = null;
        var hasPercent = false;
        step = new TestStep(new FileUploadBroker(), provider =>
        {
            ((FileImportAuthProvider)provider).Progress!.Report(new FileImportProgress(1_000, 4_000, conversations, messages, chat));
            (shown, hasPercent) = (step!.State, step.ShowsPercent);
            return Task.CompletedTask;
        });
        await step.AfterFirstRender();

        // Act
        await step.ChooseFiles([Export]);
        await step.Import;

        // Assert
        shown.Should().Be(expected);
        hasPercent.Should().BeTrue();
    }

    [Fact]
    public async Task TheFileBeingRead_IsNamedWithItsSize_AndWithItsPlaceOnlyAmongSeveral()
    {
        // Arrange
        var broker = new FileUploadBroker();
        List<string?> labels = [];
        TestStep? step = null;
        step = new TestStep(broker, async provider =>
        {
            labels.Add(step!.Label);
            using var file = await ((FileImportAuthProvider)provider).Files!.SendAsync(0, CancellationToken.None);
            labels.Add(step.Label);
        }, guide: WhatsAppGuide);
        await step.AfterFirstRender();
        step.AnswerWith(broker, "chat");

        // Act
        await step.ChooseFiles([new ChosenFileInfo("Alex.zip", 6)]);
        await step.Import;
        await step.ChooseFiles([new ChosenFileInfo("Alex.zip", 6), new ChosenFileInfo("Hike.zip", 6)]);
        await step.Import;

        // Assert
        var alone = $"Alex.zip · {(ByteSize)6}";
        labels.Should().Equal(alone, alone, "2 files", $"File 1 of 2 · {alone}");
    }

    [Fact]
    public async Task ASecondFile_IsNotTakenWhileTheFirstIsRead()
    {
        // Arrange
        var isRead = new TaskCompletionSource();
        var step = new TestStep(new FileUploadBroker(), _ => isRead.Task);
        await step.AfterFirstRender();
        await step.ChooseFiles([Export]);

        // Act
        var second = await step.ChooseFiles([Export]);
        isRead.SetResult();
        await step.Import;

        // Assert
        second.Should().BeFalse();
    }

    [Fact]
    public async Task AFileChosenBeforeTheStepHoldsItsInput_IsNotTaken()
    {
        // Arrange
        var step = new TestStep(new FileUploadBroker(), _ => Task.CompletedTask);

        // Act
        var taken = await step.ChooseFiles([Export]);

        // Assert
        taken.Should().BeFalse();
        step.Busy.Should().BeFalse();
    }

    [Fact]
    public async Task ANewFile_ClearsTheErrorOfTheOneBefore()
    {
        // Arrange
        var step = new TestStep(new FileUploadBroker(), _ => Task.CompletedTask);
        await step.AfterFirstRender();
        await step.ChooseFiles([new ChosenFileInfo("messages.html", 2_000)]);
        var errorBefore = step.ShownError;

        // Act
        await step.ChooseFiles([Export]);

        // Assert
        errorBefore.Should().Be(step.Guide.WrongFileType);
        step.ShownError.Should().BeNull();
    }

    [Fact]
    public async Task Cancel_BeforeTheFileArrives_WithdrawsTheAddress_AndLeavesTheSignIn()
    {
        // Arrange
        var broker = new FileUploadBroker();
        var step = new TestStep(broker, SendFirstFile);
        await step.AfterFirstRender();
        var address = step.AwaitSend();
        await step.ChooseFiles([Export]);
        var ticketId = (await address)[UploadPrefix.Length..];

        // Act
        await step.CancelImport();
        await step.Import;

        // Assert
        broker.TryTake(ticketId, out _).Should().BeFalse();
        step.BackCalls.Should().Be(1);
        step.ShownError.Should().BeNull();
    }

    [Fact]
    public async Task TheEndOfTheRequest_AfterTheFileWasRead_ChangesNothing()
    {
        // Arrange
        var broker = new FileUploadBroker();
        var step = new TestStep(broker, SendFirstFile);
        await step.AfterFirstRender();
        step.AnswerWith(broker, "{}");
        await step.ChooseFiles([Export]);
        await step.Import;

        // Act
        await step.ChosenFileEnded(step.Input.Sent.Single().Address, delivered: true);

        // Assert
        step.ShownError.Should().BeNull();
    }

    [Fact]
    public async Task LeavingTheStep_WithdrawsTheAddress_AndReleasesTheInput()
    {
        // Arrange
        var broker = new FileUploadBroker();
        var step = new TestStep(broker, SendFirstFile);
        await step.AfterFirstRender();
        var address = step.AwaitSend();
        await step.ChooseFiles([Export]);
        var ticketId = (await address)[UploadPrefix.Length..];

        // Act
        await step.DisposeAsync();

        // Assert
        broker.TryTake(ticketId, out _).Should().BeFalse();
        step.Input.IsStopped.Should().BeTrue();
    }

    [Fact]
    public async Task SeveralChosenFiles_GoToTheSignInAsOneStep_EachSentOnlyWhenAskedFor_UnderATicketOfItsOwn()
    {
        // Arrange
        var broker = new FileUploadBroker();
        var contents = new List<string>();
        IReadOnlyList<string>? names = null;
        var step = new TestStep(broker, async provider =>
        {
            var files = ((FileImportAuthProvider)provider).Files!;
            names = files.Names;
            for (var index = 0; index < files.Names.Count; index++)
            {
                using var file = await files.SendAsync(index, CancellationToken.None);
                using var reader = new StreamReader(file.Content);
                contents.Add($"{file.Name}={await reader.ReadToEndAsync()}");
            }
        }, guide: WhatsAppGuide);
        await step.AfterFirstRender();
        var input = step.Js.FileUploadInputs.Single();
        var requests = new List<Task>();
        input.OnSend = (index, address) =>
        {
            requests.Add(Post(broker, address, $"chat {index}"));
            return true;
        };

        // Act
        var taken = await step.ChooseFiles([new ChosenFileInfo("Alex.zip", 6), new ChosenFileInfo("Hike.txt", 6)]);
        await step.Import;
        await Task.WhenAll(requests);

        // Assert
        taken.Should().BeTrue();
        names.Should().Equal("Alex.zip", "Hike.txt");
        contents.Should().Equal("Alex.zip=chat 0", "Hike.txt=chat 1");
        input.Sent.Select(sent => sent.Index).Should().Equal(0, 1);
        input.Sent.Select(sent => sent.Address).Should().OnlyHaveUniqueItems().And.AllSatisfy(address => address.Should().StartWith(UploadPrefix));
        step.Busy.Should().BeFalse();
        step.ShownError.Should().BeNull();
    }

    [Fact]
    public async Task AChosenFileOfAnotherKind_IsTurnedDownWhenAskedFor_WithoutBeingSent()
    {
        // Arrange
        var broker = new FileUploadBroker();
        FileImportRejectedException? rejection = null;
        var step = new TestStep(broker, async provider =>
        {
            var files = ((FileImportAuthProvider)provider).Files!;
            try
            {
                await files.SendAsync(1, CancellationToken.None);
            }
            catch (FileImportRejectedException ex)
            {
                rejection = ex;
            }
        }, guide: WhatsAppGuide);
        await step.AfterFirstRender();

        // Act
        await step.ChooseFiles([new ChosenFileInfo("Alex.zip", 6), new ChosenFileInfo("photo.jpg", 6)]);
        await step.Import;

        // Assert
        rejection!.Reason.Should().Be(FileImportRejection.WrongFileType);
        step.Js.FileUploadInputs.Single().Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task ChosenFilesNoneOfWhichIsOfTheKind_AreTurnedDownBeforeAnythingIsSent()
    {
        // Arrange
        var broker = new FileUploadBroker();
        var proceeded = false;
        var step = new TestStep(broker, _ =>
        {
            proceeded = true;
            return Task.CompletedTask;
        }, guide: WhatsAppGuide);

        // Act
        var taken = await step.ChooseFiles([new ChosenFileInfo("photo.jpg", 6), new ChosenFileInfo("notes.pdf", 6)]);

        // Assert
        taken.Should().BeFalse();
        proceeded.Should().BeFalse();
        step.ShownError.Should().Be(WhatsAppGuide.WrongFileType);
        step.Busy.Should().BeFalse();
    }

    [Fact]
    public async Task Cancel_WhileChosenFilesAreRead_StopsTheReading_SendsNoMore_AndLeavesTheSignIn()
    {
        // Arrange
        var broker = new FileUploadBroker();
        var reading = new TaskCompletionSource();
        var canceled = new TaskCompletionSource();
        var readWasCanceled = false;
        var nextWasCanceled = false;
        var step = new TestStep(broker, async provider =>
        {
            var files = ((FileImportAuthProvider)provider).Files!;
            using (var file = await files.SendAsync(0, CancellationToken.None))
            {
                reading.SetResult();
                await canceled.Task;
                try
                {
                    await file.Content.ReadExactlyAsync(new byte[4]);
                }
                catch (OperationCanceledException)
                {
                    readWasCanceled = true;
                }
            }

            try
            {
                await files.SendAsync(1, CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
                nextWasCanceled = true;
            }
        }, guide: WhatsAppGuide);
        await step.AfterFirstRender();
        var input = step.Js.FileUploadInputs.Single();
        var requests = new List<Task>();
        input.OnSend = (_, address) =>
        {
            requests.Add(Post(broker, address, "chat"));
            return true;
        };
        await step.ChooseFiles([new ChosenFileInfo("Alex.zip", 6), new ChosenFileInfo("Hike.zip", 6)]);
        await reading.Task;

        // Act
        await step.CancelImport();
        canceled.SetResult();
        await step.Import;
        await Task.WhenAll(requests);

        // Assert
        readWasCanceled.Should().BeTrue();
        nextWasCanceled.Should().BeTrue();
        input.Sent.Should().ContainSingle();
        input.Aborts.Should().Be(1);
        step.BackCalls.Should().Be(1);
        step.Busy.Should().BeFalse();
    }

    [Fact]
    public async Task AChosenFileWhoseRequestEndsBeforeItArrives_IsShownAsAFailure_AndTheStepTakesAFileAgain()
    {
        // Arrange
        var step = new TestStep(new FileUploadBroker(), SendFirstFile);
        await step.AfterFirstRender();
        var address = step.AwaitSend();
        await step.ChooseFiles([Export]);

        // Act
        await step.ChosenFileEnded(await address, delivered: false);
        await step.Import;

        // Assert
        step.ShownError.Should().Be(SignInErrorText.FileNotDelivered);
        step.Busy.Should().BeFalse();
        step.BackCalls.Should().Be(0);
        (await step.ChooseFiles([Export])).Should().BeTrue();
    }

    [Fact]
    public async Task AChosenFileWhoseRequestBreaksOffWhileItIsRead_IsShownAsAFailure()
    {
        // Arrange
        var broker = new FileUploadBroker();
        using var aborted = new CancellationTokenSource();
        var step = new TestStep(broker, async provider =>
        {
            try
            {
                using var file = await ((FileImportAuthProvider)provider).Files!.SendAsync(0, CancellationToken.None);
                await file.Content.ReadExactlyAsync(new byte[1]);
                await aborted.CancelAsync();
                await file.Content.ReadExactlyAsync(new byte[1]);
            }
            catch (OperationCanceledException)
            {
                // As the sign-in page takes a step that was called off.
            }
        });
        await step.AfterFirstRender();
        Task? request = null;
        step.Input.OnSend = (_, address) =>
        {
            broker.TryTake(address[UploadPrefix.Length..], out var ticket).Should().BeTrue();
            request = ticket!.Accept(new MemoryStream(new byte[8]), 8, aborted.Token);
            return true;
        };

        // Act
        await step.ChooseFiles([Export]);
        await step.Import;
        await request!;

        // Assert
        step.ShownError.Should().Be(SignInErrorText.FileNotDelivered);
        step.Busy.Should().BeFalse();
        step.BackCalls.Should().Be(0);
    }

    /// <summary>Asks for the first file and lets it go, as a sign-in page takes a step that was called off.</summary>
    private static async Task SendFirstFile(IAuthProvider provider)
    {
        try
        {
            using var file = await ((FileImportAuthProvider)provider).Files!.SendAsync(0, CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static Task Received(IAuthProvider provider, out FileImportAuthProvider received)
    {
        received = (FileImportAuthProvider)provider;
        return Task.CompletedTask;
    }

    private static Task Post(FileUploadBroker broker, string? address, string body)
    {
        broker.TryTake(address![UploadPrefix.Length..], out var ticket).Should().BeTrue();
        var bytes = Encoding.UTF8.GetBytes(body);
        return ticket!.Accept(new MemoryStream(bytes), bytes.Length, CancellationToken.None);
    }

    private sealed class TestStep : ChooseExportFileComponent
    {
        private readonly SignInPage _page = new();

        public TestStep(
            FileUploadBroker broker, Func<IAuthProvider, Task> proceed, string? browserTimeZoneId = null, TimeZoneInfo? sessionTimeZone = null,
            FileImportGuide? guide = null)
        {
            Js = new RecordingJsInvoker { TimeZoneId = browserTimeZoneId };
            TimeZone = sessionTimeZone;
            UploadBroker = broker;
            Guide = guide ?? new TelegramExportConversationProviderInfo().ImportGuide;
            JsInvoker = Js;
            Proceed = EventCallback.Factory.Create(_page, proceed);
            ErrorChanged = EventCallback.Factory.Create<string?>(_page, _page.Show);
            OnBack = EventCallback.Factory.Create(_page, _page.GoBack);
        }

        public RecordingJsInvoker Js { get; }

        public string? ShownError => _page.Error;

        public int BackCalls => _page.BackCalls;

        public bool Busy => IsBusy;

        public Task Import => ImportTask;

        public string State => StateLine;

        public string? Label => FileLabel;

        public RecordingJsInvoker.RecordingFileUploadInput Input => Js.FileUploadInputs.Single();

        public bool ShowsPercent => HasPercent;

        public Task AfterFirstRender() => OnAfterRenderAsync(firstRender: true);

        public Task CancelImport() => Cancel();

        /// <summary>The browser posts the same body for every file it is asked to send.</summary>
        /// <returns>The requests, each open until its file is let go.</returns>
        public List<Task> AnswerWith(FileUploadBroker broker, string body)
        {
            var requests = new List<Task>();
            Input.OnSend = (_, address) =>
            {
                requests.Add(Post(broker, address, body));
                return true;
            };
            return requests;
        }

        /// <summary>The address of the first file the browser is asked to send, whose request never comes.</summary>
        public Task<string> AwaitSend()
        {
            var sent = new TaskCompletionSource<string>();
            Input.OnSend = (_, address) => sent.TrySetResult(address);
            return sent.Task;
        }
    }

    // Stands in for the sign-in page: a callback whose target is the step itself would re-render it, and nothing
    // renders here.
    private sealed class SignInPage
    {
        public string? Error { get; private set; }

        public int BackCalls { get; private set; }

        public void Show(string? error) => Error = error;

        public void GoBack() => BackCalls++;
    }
}
