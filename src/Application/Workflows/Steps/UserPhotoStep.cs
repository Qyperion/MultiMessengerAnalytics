using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public class UserPhotoStep : ProviderStep, ICacheableStepBody
{
    public DtoUser? User { get; set; }

    protected override async Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
    {
        // Without photos the avatar GenerateUserAvatarStep drew stays.
        if (User is not { } user || !AppState.Services.Has(ProviderCapabilities.Photos))
            return ExecutionResult.Next();

        // Asked once: the messages wait for this step, and no statistics wait on a picture. No bytes is an answer too: a
        // user without a photo.
        byte[]? photoBytes = null;
        if (await WorkflowRetryHelper.OptionalAsync(
                async token => { photoBytes = await provider.GetPhoto(user, token).ConfigureAwait(false); },
                $"{nameof(UserPhotoStep)}:{user.Id}",
                "the generated avatar stays",
                context.CancellationToken,
                maxAttempts: 1).ConfigureAwait(false))
        {
            _answer = new DtoUserPhoto { UserId = user.Id, PhotoSrc = photoBytes.ToImageDataUri() };
            SetStepResult(_answer);
        }

        return ExecutionResult.Next();
    }

    // Null after a failure: kept as the photo, it would never be asked for again.
    private DtoUserPhoto? _answer;

    // Without this guard the middleware hits GetStepName() for a group, which has no user.
    public bool ShouldBeCached() => User is not null && AppState.Caches(UserSettings.CachePhotos);
    public string GetStoreName() => MessageCacheStores.Photos(ConversationKind.Private);
    public string GetStepName() => CachedUser.Id;
    // Not what the user shows: without a photo that is an avatar drawn from the name, which may change.
    public object? GetStepResult() => _answer;

    public void SetStepResult(object result)
    {
        if (result is DtoUserPhoto userPhoto)
            CachedUser.SetPhoto(userPhoto.PhotoSrc, overwriteIfExists: true);
    }

    // The caching middleware reaches the members above only after ShouldBeCached, which requires a User.
    private DtoUser CachedUser => User ?? throw new InvalidOperationException($"{nameof(UserPhotoStep)} has no user to cache.");
}
