using MiniPlm.Api.Domain.Enums;

namespace MiniPlm.Api.Domain.Patterns;

/// <summary>
/// Resolves the active IPartLifecycleState and enforces transition guards.
/// </summary>
public static class PartLifecycleContext
{
    private static readonly Dictionary<LifecycleStatus, IPartLifecycleState> States = new()
    {
        [LifecycleStatus.InDesign] = new InDesignState(),
        [LifecycleStatus.InReview] = new InReviewState(),
        [LifecycleStatus.Released] = new ReleasedState(),
        [LifecycleStatus.Obsolete] = new ObsoleteState()
    };

    public static IPartLifecycleState GetState(LifecycleStatus status) =>
        States.TryGetValue(status, out var state)
            ? state
            : throw new ValidationDomainException($"Unknown lifecycle status: {status}");

    public static void ValidateTransition(IPartLifecycleState current, LifecycleStatus target)
    {
        if (current.Status == target)
        {
            throw new ConflictException($"Part is already in '{target}' state.");
        }

        if (!current.AllowedTransitions.Contains(target))
        {
            var allowed = current.AllowedTransitions.Count == 0
                ? "none (terminal state)"
                : string.Join(", ", current.AllowedTransitions);

            throw new ConflictException(
                $"Illegal lifecycle transition: '{current.Status}' → '{target}'. Allowed next states: {allowed}.");
        }
    }

    /// <summary>
    /// Increments a revision string such as "v1.0" → "v1.1" (or "v1.9" → "v1.10").
    /// </summary>
    public static string BumpRevision(string currentRevision)
    {
        if (string.IsNullOrWhiteSpace(currentRevision))
        {
            return "v1.1";
        }

        var trimmed = currentRevision.TrimStart('v', 'V');
        var parts = trimmed.Split('.');
        if (parts.Length == 2 &&
            int.TryParse(parts[0], out var major) &&
            int.TryParse(parts[1], out var minor))
        {
            return $"v{major}.{minor + 1}";
        }

        return $"{currentRevision}.1";
    }
}
