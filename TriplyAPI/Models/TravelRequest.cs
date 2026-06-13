using System.ComponentModel.DataAnnotations;

namespace TriplyApi.Models;

public class TravelRequest : IValidatableObject
{
    [Required]
    public string Destination { get; set; } = string.Empty;
    public DateTime DepartTime { get; set; }
    public DateTime ReturnTime { get; set; }
    public Preference Preference { get; set; }
    public Theme Theme { get; set; }
    public LocalTravel LocalTravel { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Destination))
        {
            yield return new ValidationResult(
                "Destination is required",
                [nameof(Destination)]
            );
        }

        if (DepartTime == default)
        {
            yield return new ValidationResult(
                "Depart date is required",
                [nameof(DepartTime)]
            );
        }

        if (ReturnTime == default)
        {
            yield return new ValidationResult(
                "Return date is required",
                [nameof(ReturnTime)]
            );
        }

        var today = DateTime.Today;
        var departDate = DepartTime.Date;
        var returnDate = ReturnTime.Date;

        if (DepartTime != default && departDate < today)
        {
            yield return new ValidationResult(
                "Depart date cannot be earlier than today",
                [nameof(DepartTime)]
            );
        }

        if (ReturnTime != default && returnDate < today)
        {
            yield return new ValidationResult(
                "Return date cannot be earlier than today",
                [nameof(ReturnTime)]
            );
        }

        if (DepartTime != default && ReturnTime != default && returnDate < departDate)
        {
            yield return new ValidationResult(
                "Return date must be on or after depart date",
                [nameof(ReturnTime)]
            );
        }
    }
}
