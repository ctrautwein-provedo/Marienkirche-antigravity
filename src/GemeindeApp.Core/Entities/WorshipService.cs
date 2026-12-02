namespace GemeindeApp.Core.Entities;

public enum ServiceRoleType
{
    Pfarrperson = 0,
    Kirchner = 1,
    Lektor = 2,
    Musik = 3,
    Technik = 4,
    Kirchenkaffee = 5,
    Kindergottesdienst = 6,
    Sonstiges = 7
}

public enum AssignmentStatus
{
    Open = 0,
    Assigned = 1,
    Confirmed = 2,
    Declined = 3
}

public class WorshipService
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? LiturgicalDay { get; set; }
    public DateTime StartLocal { get; set; }
    public DateTime EndLocal { get; set; }
    public string Location { get; set; } = "Marienkirche Leipzig-Stötteritz (Lochmannstr. 1)";
    public bool HasCommunion { get; set; }
    public bool HasBaptism { get; set; }
    public bool IsFamilyService { get; set; }
    public bool HasChurchCoffee { get; set; }
    public string? SpecialFeatures { get; set; }
    public string? OfferingPurpose { get; set; }
    public string? InternalNotes { get; set; }

    public ICollection<ServiceAssignment> Assignments { get; set; } = new List<ServiceAssignment>();
}

public class ServiceAssignment
{
    public int Id { get; set; }
    public int WorshipServiceId { get; set; }
    public WorshipService WorshipService { get; set; } = null!;
    public ServiceRoleType RoleType { get; set; }
    public string? CustomRoleTitle { get; set; }
    public string? AssignedUserId { get; set; }
    public ApplicationUser? AssignedUser { get; set; }
    public int? AssignedGroupId { get; set; }
    public ParishGroup? AssignedGroup { get; set; }
    public bool AllowSelfSignup { get; set; } = true;
    public AssignmentStatus Status { get; set; } = AssignmentStatus.Open;
    public string? Notes { get; set; }

    public string DisplayRoleName =>
        RoleType == ServiceRoleType.Sonstiges && !string.IsNullOrWhiteSpace(CustomRoleTitle)
            ? CustomRoleTitle!
            : RoleType switch
            {
                ServiceRoleType.Pfarrperson => "Pfarrperson",
                ServiceRoleType.Kirchner => "Kirchner / Küster",
                ServiceRoleType.Lektor => "Lektor / Lektorin",
                ServiceRoleType.Musik => "Musik",
                ServiceRoleType.Technik => "Technik & Ton",
                ServiceRoleType.Kirchenkaffee => "Kirchenkaffee",
                ServiceRoleType.Kindergottesdienst => "Kindergottesdienst",
                _ => "Weiterer Dienst"
            };
}
