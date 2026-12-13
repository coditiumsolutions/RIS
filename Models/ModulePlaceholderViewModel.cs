namespace ResidentPortal.Models;

public class ModulePlaceholderViewModel
{
    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string IconClass { get; set; } = "bi-app";

    public string? BackText { get; set; }

    public string? BackArea { get; set; }

    public string BackController { get; set; } = "Home";

    public string BackAction { get; set; } = "Index";
}
