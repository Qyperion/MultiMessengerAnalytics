namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>What a test picks in the first-run dialog. The zone and the format are picked even where the suggested ones
/// would do: those follow the machine, and figures would then read differently on another one.</summary>
/// <param name="TimeZone">Typed into the zone picker's search; the first zone it finds is taken.</param>
/// <param name="RegionalFormat">The format's whole name in the picker.</param>
public sealed record FirstRunChoices(string TimeZone, string RegionalFormat, bool SimpleView)
{
    public static FirstRunChoices Default { get; } = new("Kyiv", "English (United States)", SimpleView: false);
}
