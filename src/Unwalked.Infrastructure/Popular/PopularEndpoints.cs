using Unwalked.Infrastructure.Areas;

namespace Unwalked.Infrastructure.Popular;

public sealed record PopularEndpoints(OverpassEndpoints Overpass, Uri Wikidata)
{
    public const string DefaultWikidata = "https://query.wikidata.org/sparql";
}
