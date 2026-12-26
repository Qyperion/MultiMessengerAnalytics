namespace MultiMessengerAnalytics.Application.Models.Circuit;

[Flags]
public enum StateTopic
{
    None = 0,
    Session = 1 << 0,
    Settings = 1 << 1,
    DialogsList = 1 << 2,
    Scouting = 1 << 3,
    DialogLoading = 1 << 4,
    Statistics = 1 << 5,

    /// <summary>Apart from <see cref="DialogLoading"/> so a global pass never re-renders an open dialog page.</summary>
    GlobalLoading = 1 << 6,
    All = Session | Settings | DialogsList | Scouting | DialogLoading | Statistics | GlobalLoading,
}
