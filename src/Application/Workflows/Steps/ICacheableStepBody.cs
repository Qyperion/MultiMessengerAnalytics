namespace MultiMessengerAnalytics.Application.Workflows.Steps;

public interface ICacheableStepBody
{
    bool ShouldBeCached();
    string GetStoreName();
    string GetStepName();

    /// <summary>Null when there is nothing worth keeping.</summary>
    object? GetStepResult();

    void SetStepResult(object result);
}
