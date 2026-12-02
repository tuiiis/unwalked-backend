namespace Unwalked.Infrastructure.Popular;

public static class WikidataTypes
{
    public static readonly IReadOnlyDictionary<string, string> Sights = new Dictionary<string, string>
    {
        ["Q33506"] = "museum",
        ["Q207694"] = "art_museum",
        ["Q1007870"] = "art_gallery",
        ["Q23413"] = "castle",
        ["Q16560"] = "palace",
        ["Q16970"] = "church",
        ["Q2977"] = "cathedral",
        ["Q1088552"] = "catholic_church",
        ["Q163687"] = "basilica",
        ["Q34627"] = "synagogue",
        ["Q32815"] = "mosque",
        ["Q44539"] = "temple",
        ["Q22698"] = "park",
        ["Q1107656"] = "garden",
        ["Q167346"] = "botanical_garden",
        ["Q174782"] = "plaza",
        ["Q4989906"] = "monument",
        ["Q5003624"] = "memorial",
        ["Q179700"] = "sculpture_statue",
        ["Q570116"] = "tourist_attraction",
        ["Q24354"] = "theatre_venue",
        ["Q153562"] = "opera_house",
        ["Q1060829"] = "concert_hall",
        ["Q12518"] = "tower",
        ["Q12280"] = "bridge",
        ["Q43501"] = "zoo",
        ["Q57821"] = "fortification",
        ["Q7075"] = "library",
        ["Q875157"] = "historic_house",
        ["Q2087181"] = "historic_house",
        ["Q483453"] = "fountain",
        ["Q41176"] = "landmark_and_historical_building",
        ["Q811979"] = "landmark_and_historical_building",
        ["Q839954"] = "archaeological_site",
        ["Q82117"] = "city_gate",
        ["Q39614"] = "cemetery",
    };

    public static readonly IReadOnlyList<string> Cities = ["Q515", "Q1549591", "Q5119", "Q1637706", "Q200250", "Q3957"];
}
