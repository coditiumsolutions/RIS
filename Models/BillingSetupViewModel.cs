using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace ResidentPortal.Models;

public class BillingSetupViewModel : IValidatableObject
{
    [Required(ErrorMessage = "Billing month is required.")]
    [Range(1, 12, ErrorMessage = "Choose a month from January to December.")]
    [Display(Name = "Billing Month")]
    public int BillingMonth { get; set; }

    [Required(ErrorMessage = "Billing year is required.")]
    [Range(2000, 2100, ErrorMessage = "Enter a valid billing year.")]
    [Display(Name = "Billing Year")]
    public int BillingYear { get; set; }

    [Required(ErrorMessage = "Due date is required.")]
    [Display(Name = "Due Date")]
    [DataType(DataType.Date)]
    public DateOnly? DueDate { get; set; }

    [Required(ErrorMessage = "Generation date is required.")]
    [Display(Name = "Generation Date")]
    [DataType(DataType.Date)]
    public DateOnly? GenerationDate { get; set; }

    [Range(0, 100, ErrorMessage = "Late charge must be between 0 and 100.")]
    [Display(Name = "Late Charge %")]
    public decimal LateChargePercent { get; set; } = 10m;

    public string? UpdatedBy { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public static BillingSetupViewModel FromProfile(OperatorBillingProfile profile) => new()
    {
        BillingMonth = profile.BillingMonth.Month,
        BillingYear = profile.BillingMonth.Year,
        DueDate = profile.DueDate,
        GenerationDate = profile.IssueDate,
        LateChargePercent = profile.LateChargePercent,
        UpdatedBy = profile.UpdatedBy,
        UpdatedAt = profile.UpdatedAt
    };

    public DateOnly ToBillingMonthDate() =>
        new(BillingYear, BillingMonth, 1);

    public string BillingPeriodLabel =>
        ToBillingMonthDate().ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (GenerationDate.HasValue && DueDate.HasValue && DueDate.Value < GenerationDate.Value)
            yield return new ValidationResult("Due date cannot be before the generation date.", [nameof(DueDate)]);
    }
}
