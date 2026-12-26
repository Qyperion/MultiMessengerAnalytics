using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

public class ChooseExportOwnerComponent : SignInStepComponent
{
    // Framework-set: the step is rendered only for a file that asks for its owner.
    [Parameter, EditorRequired]
    public FileImportOwnerAuthProvider Step { get; set; } = default!;

    protected OwnerChoice? Choice { get; private set; }

    protected static string CountOf(FileImportAuthor author) => author.ChatsCount > 1
        ? $"{NumberFormat.Quantity(author.MessagesCount, "message")} in {NumberFormat.Quantity(author.ChatsCount, "group")}"
        : NumberFormat.Quantity(author.MessagesCount, "message");

    protected bool IsChosen(FileImportAuthor author) => Choice is { OwnerUserId: { } id } && id == author.UserId;

    protected bool IsNoneChosen => Choice is { OwnerUserId: null };

    protected void Choose(FileImportAuthor author) => Choice = new OwnerChoice(author.UserId);

    protected void ChooseNone() => Choice = new OwnerChoice(null);

    protected Task Continue() => Choice is { } choice
        ? ProceedWith(Step with { OwnerUserId = choice.OwnerUserId })
        : Task.CompletedTask;

    /// <param name="OwnerUserId">Null: the user is none of the authors.</param>
    protected sealed record OwnerChoice(string? OwnerUserId);
}
