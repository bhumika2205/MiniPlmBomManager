using MiniPlm.Api.Domain;
using MiniPlm.Api.Domain.Enums;
using MiniPlm.Api.Domain.Patterns;
using Xunit;

namespace MiniPlm.Tests;

public class LifecycleStateTests
{
    [Fact]
    public void InDesignState_AllowsDirectEditsAndDelete_AndTransitionToInReview()
    {
        var state = PartLifecycleContext.GetState(LifecycleStatus.InDesign);

        Assert.True(state.CanEditDirectly);
        Assert.True(state.CanDelete);
        state.EnsureCanTransitionTo(LifecycleStatus.InReview);
    }

    [Fact]
    public void InDesignState_CannotJumpDirectlyToReleased()
    {
        var state = PartLifecycleContext.GetState(LifecycleStatus.InDesign);

        Assert.Throws<ConflictException>(() => state.EnsureCanTransitionTo(LifecycleStatus.Released));
    }

    [Fact]
    public void ReleasedState_BlocksDirectEditAndDelete_AllowsObsolete()
    {
        var state = PartLifecycleContext.GetState(LifecycleStatus.Released);

        Assert.False(state.CanEditDirectly);
        Assert.False(state.CanDelete);
        state.EnsureCanTransitionTo(LifecycleStatus.Obsolete);
        Assert.Throws<ConflictException>(() => state.EnsureCanTransitionTo(LifecycleStatus.InDesign));
    }

    [Fact]
    public void ObsoleteState_IsTerminal()
    {
        var state = PartLifecycleContext.GetState(LifecycleStatus.Obsolete);

        Assert.Empty(state.AllowedTransitions);
        Assert.Throws<ConflictException>(() => state.EnsureCanTransitionTo(LifecycleStatus.InDesign));
    }

    [Theory]
    [InlineData("v1.0", "v1.1")]
    [InlineData("v1.9", "v1.10")]
    [InlineData("v2.3", "v2.4")]
    public void BumpRevision_IncrementsMinorVersion(string current, string expected)
    {
        Assert.Equal(expected, PartLifecycleContext.BumpRevision(current));
    }
}
