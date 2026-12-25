namespace MiniPlm.Api.Domain.Enums;

/// <summary>
/// Engineering lifecycle states of a part in PLM.
/// Transitions are strictly enforced via the State Pattern.
/// </summary>
public enum LifecycleStatus
{
    InDesign = 0,
    InReview = 1,
    Released = 2,
    Obsolete = 3
}

/// <summary>
/// Classification of a part in the Bill of Materials.
/// </summary>
public enum PartType
{
    Assembly = 0,
    Component = 1,
    RawMaterial = 2
}

/// <summary>
/// Workflow states for an Engineering Change Request (ECR).
/// </summary>
public enum ChangeRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}

/// <summary>
/// Engineering urgency level for change management.
/// </summary>
public enum ChangePriority
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}
