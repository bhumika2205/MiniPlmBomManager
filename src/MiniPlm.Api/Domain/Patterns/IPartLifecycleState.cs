using MiniPlm.Api.Domain.Enums;

namespace MiniPlm.Api.Domain.Patterns;

/// <summary>
/// State Pattern contract governing legal PLM lifecycle transitions and editability.
/// </summary>
public interface IPartLifecycleState
{
    LifecycleStatus Status { get; }
    bool CanEditDirectly { get; }
    bool CanModifyBom { get; }
    bool CanDelete { get; }
    IReadOnlyCollection<LifecycleStatus> AllowedTransitions { get; }

    void EnsureCanTransitionTo(LifecycleStatus target);
}

public sealed class InDesignState : IPartLifecycleState
{
    public LifecycleStatus Status => LifecycleStatus.InDesign;
    public bool CanEditDirectly => true;
    public bool CanModifyBom => true;
    public bool CanDelete => true;
    public IReadOnlyCollection<LifecycleStatus> AllowedTransitions { get; } =
        new[] { LifecycleStatus.InReview, LifecycleStatus.Obsolete };

    public void EnsureCanTransitionTo(LifecycleStatus target) =>
        PartLifecycleContext.ValidateTransition(this, target);
}

public sealed class InReviewState : IPartLifecycleState
{
    public LifecycleStatus Status => LifecycleStatus.InReview;
    public bool CanEditDirectly => false;
    public bool CanModifyBom => false;
    public bool CanDelete => false;
    public IReadOnlyCollection<LifecycleStatus> AllowedTransitions { get; } =
        new[] { LifecycleStatus.InDesign, LifecycleStatus.Released };

    public void EnsureCanTransitionTo(LifecycleStatus target) =>
        PartLifecycleContext.ValidateTransition(this, target);
}

public sealed class ReleasedState : IPartLifecycleState
{
    public LifecycleStatus Status => LifecycleStatus.Released;
    public bool CanEditDirectly => false; // Must go through an ECR to create a new revision
    public bool CanModifyBom => false;
    public bool CanDelete => false;
    public IReadOnlyCollection<LifecycleStatus> AllowedTransitions { get; } =
        new[] { LifecycleStatus.Obsolete };

    public void EnsureCanTransitionTo(LifecycleStatus target) =>
        PartLifecycleContext.ValidateTransition(this, target);
}

public sealed class ObsoleteState : IPartLifecycleState
{
    public LifecycleStatus Status => LifecycleStatus.Obsolete;
    public bool CanEditDirectly => false;
    public bool CanModifyBom => false;
    public bool CanDelete => false;
    public IReadOnlyCollection<LifecycleStatus> AllowedTransitions { get; } =
        Array.Empty<LifecycleStatus>();

    public void EnsureCanTransitionTo(LifecycleStatus target) =>
        PartLifecycleContext.ValidateTransition(this, target);
}
