using System.Text.Json;

namespace Unwalked.Infrastructure.Areas;

public sealed record OsmElement(string Type, long Id, string Name, double Latitude, double Longitude, IReadOnlyDictionary<string, string> Tags)
{
    public static IEnumerable<OsmElement> ReadNamed(JsonDocument answer)
    {
        foreach (var element in answer.RootElement.GetProperty("elements").EnumerateArray())
        {
            if (!element.TryGetProperty("tags", out var tagsElement))
            {
                continue;
            }

            var tags = tagsElement.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.GetString() ?? string.Empty);
            var position = element.TryGetProperty("center", out var center) ? center : element;
            if (tags.TryGetValue("name", out var name) && !string.IsNullOrWhiteSpace(name)
                && position.TryGetProperty("lat", out var lat) && position.TryGetProperty("lon", out var lon))
            {
                yield return new OsmElement(
                    element.GetProperty("type").GetString()!,
                    element.GetProperty("id").GetInt64(),
                    name.Trim(),
                    lat.GetDouble(),
                    lon.GetDouble(),
                    tags);
            }
        }
    }
}
