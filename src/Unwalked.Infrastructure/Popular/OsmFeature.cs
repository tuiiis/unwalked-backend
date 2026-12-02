namespace Unwalked.Infrastructure.Popular;

public sealed record OsmFeature(string Wikidata, string Name, string Category, double Latitude, double Longitude, string OsmUrl, string? City);
