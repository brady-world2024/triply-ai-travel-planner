using TriplyApi.Models;

public class DayPlan
{
    public int Day { get; set; }
    public string Date { get; set; } = ""; // yyyy-MM-dd
    public string? Summary { get; set; }
    public List<ScheduleItem> Schedule { get; set; } = new();
}

public class ScheduleItem
{
    public string Time { get; set; } = "";              // HH:mm
    public string Title { get; set; } = "";
    public EventCategory Category { get; set; } = EventCategory.Other;

    public TransportMode TransportMode { get; set; } = TransportMode.None;
    public string Transfer { get; set; } = "";
    public int DurationMinutes { get; set; }            // int minutes

    public PlaceInfo Place { get; set; } = new();
    public string? Parking { get; set; }                // null unless self-driving
    public string? Notes { get; set; }
}