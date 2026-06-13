namespace TriplyApi.Models;

public class PlaceInfo
{
    public string Name { get; set; } = "";
    public string? CanonicalName { get; set; }
    public PlaceType? PlaceType { get; set; }
    public string? Area { get; set; }
    public string? Address { get; set; }
    public double? Lat { get; set; }
    public double? Lng { get; set; }
    public string? MapQuery { get; set; }
}
