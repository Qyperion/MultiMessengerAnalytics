namespace MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning.Models;

public class DtoMetadataContainer
{
    public int Version { get; set; }
    public required Type Type { get; set; }
    public required byte[] Bytes { get; set; }
}
