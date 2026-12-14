using System.ComponentModel.DataAnnotations;

namespace ResidentPortal.Models;

public class NotificationListItem
{
    public int Uid { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime PublishedAtUtc { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public string? CreatedBy { get; set; }
}

public class NotificationListViewModel
{
    public IReadOnlyList<NotificationListItem> Items { get; set; } = [];
}

public class CreateNotificationViewModel
{
    [Required]
    [StringLength(200)]
    [Display(Name = "Title")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the notification message.")]
    [StringLength(4000)]
    [Display(Name = "Message")]
    public string Body { get; set; } = string.Empty;

    [Display(Name = "Publish immediately")]
    public bool PublishNow { get; set; } = true;

    [Display(Name = "Expires on (optional)")]
    public DateOnly? ExpiresOn { get; set; }
}

public class GatePassListItem
{
    public int Uid { get; set; }
    public int ResidentId { get; set; }
    public string ResidentName { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string? ResidentNo { get; set; }
    public string? UnitNo { get; set; }
    public string Purpose { get; set; } = string.Empty;
    public string? VehicleRegistrationNo { get; set; }
    public DateOnly ValidFromDate { get; set; }
    public DateOnly ValidToDate { get; set; }
    public int NumberOfPersons { get; set; }
    public string Status { get; set; } = GatePassStatuses.Pending;
    public string? PassCode { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class GatePassListViewModel
{
    public IReadOnlyList<GatePassListItem> Items { get; set; } = [];
    public string? StatusFilter { get; set; }
    public string? SearchQuery { get; set; }
    public int PendingCount { get; set; }
    public int ApprovedCount { get; set; }
}

public class ApplyGatePassViewModel
{
    [Required(ErrorMessage = "Describe the purpose of the gate pass.")]
    [StringLength(500)]
    [Display(Name = "Purpose")]
    public string Purpose { get; set; } = string.Empty;

    [StringLength(50)]
    [Display(Name = "Vehicle registration (optional)")]
    public string? VehicleRegistrationNo { get; set; }

    [Required]
    [Display(Name = "Valid from")]
    public DateOnly? ValidFromDate { get; set; }

    [Required]
    [Display(Name = "Valid to")]
    public DateOnly? ValidToDate { get; set; }

    [Required]
    [Range(1, 50)]
    [Display(Name = "Number of persons")]
    public int? NumberOfPersons { get; set; } = 1;

    [StringLength(1000)]
    [Display(Name = "Notes (optional)")]
    public string? ResidentNotes { get; set; }
}

public class StaffCreateGatePassViewModel : ApplyGatePassViewModel
{
    [Required(ErrorMessage = "Select a resident.")]
    [Display(Name = "Resident")]
    public int? ResidentId { get; set; }

    [StringLength(1000)]
    [Display(Name = "Staff notes (optional)")]
    public string? StaffNotes { get; set; }

    public IReadOnlyList<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> Residents { get; set; } = [];
}

public class DeclineGatePassViewModel
{
    public int GatePassId { get; set; }

    [Required(ErrorMessage = "Decline reason is required.")]
    [StringLength(500)]
    [Display(Name = "Reason")]
    public string Reason { get; set; } = string.Empty;
}

public class GatePassDetailsViewModel
{
    public int Uid { get; set; }
    public string ResidentName { get; set; } = string.Empty;
    public string CustomerId { get; set; } = string.Empty;
    public string? ResidentNo { get; set; }
    public string? UnitNo { get; set; }
    public string? Tower { get; set; }
    public string Purpose { get; set; } = string.Empty;
    public string? VehicleRegistrationNo { get; set; }
    public DateOnly ValidFromDate { get; set; }
    public DateOnly ValidToDate { get; set; }
    public int NumberOfPersons { get; set; }
    public string Status { get; set; } = GatePassStatuses.Pending;
    public string? PassCode { get; set; }
    public string? ResidentNotes { get; set; }
    public string? StaffNotes { get; set; }
    public string? DeclineReason { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ReviewedBy { get; set; }
    public bool CanApprove { get; set; }
    public bool CanDecline { get; set; }
    public bool CanCancel { get; set; }
}
