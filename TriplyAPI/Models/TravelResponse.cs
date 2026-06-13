namespace TriplyApi.Models;



public class TravelResponse
{
    public string Advice { get; set; } = "";
    public List<DayPlan> Itinerary { get; set; } = new();
}

