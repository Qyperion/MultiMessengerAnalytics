using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Styling;

/// <summary>Text wears the whole-conversation slate: it is the plain message, not a kind of media.</summary>
public static class MediaTypeColors
{
    public static string Of(MediaType type) => type switch
    {
        MediaType.None => SeriesColorsPalette.WholeConversation,
        MediaType.WebLink => AntPresetColors.Purple5,
        MediaType.Photo => AntPresetColors.Blue6,
        MediaType.Video => AntPresetColors.Purple6,
        MediaType.Audio => AntPresetColors.Cyan6,
        MediaType.File => AntPresetColors.Gold6,
        MediaType.Sticker => AntPresetColors.Orange6,
        MediaType.Gif => AntPresetColors.Magenta6,
        MediaType.Poll => AntPresetColors.GeekBlue6,
        MediaType.Dice => AntPresetColors.Lime6,
        MediaType.Contact => AntPresetColors.Volcano6,
        MediaType.Geo => AntPresetColors.Red6,
        MediaType.VoiceMsg => AntPresetColors.Cyan7,
        MediaType.VideoMsg => AntPresetColors.Purple7,
        MediaType.SharedReel => AntPresetColors.Magenta7,
        MediaType.SharedPost => AntPresetColors.Volcano7,
        MediaType.SharedStory => AntPresetColors.Green6,
        _ => UserColorsPalette.Others,
    };
}
