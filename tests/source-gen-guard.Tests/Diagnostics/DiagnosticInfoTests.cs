using Microsoft.CodeAnalysis;
using SourceGenGuard.Diagnostics;

namespace SourceGenGuard.Tests.Diagnostics;

/// <summary>
/// Verifies that <see cref="DiagnosticInfo"/> is a safe incremental cache key: equality covers the
/// message arguments and the arguments cannot be changed through the array the caller passed in.
/// </summary>
public class DiagnosticInfoTests
{
    [Fact]
    public void Equals_DifferentMessageArgs_NotEqual()
    {
        var abc = new DiagnosticInfo(GuardDiagnostics.GuardWithoutGuardedMethod, Location.None, "abc");
        var xyz = new DiagnosticInfo(GuardDiagnostics.GuardWithoutGuardedMethod, Location.None, "xyz");

        Assert.False(abc.Equals(xyz));
        Assert.NotEqual(abc, xyz);
    }

    [Fact]
    public void Equals_SameArgs_EqualWithSameHash()
    {
        var first = new DiagnosticInfo(GuardDiagnostics.GuardWithoutGuardedMethod, Location.None, "abc");
        var second = new DiagnosticInfo(GuardDiagnostics.GuardWithoutGuardedMethod, Location.None, "abc");

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void MutatingSourceArray_DoesNotChangeInfo()
    {
        var args = new[] { "abc" };
        var info = new DiagnosticInfo(GuardDiagnostics.GuardWithoutGuardedMethod, Location.None, args);
        var hashBefore = info.GetHashCode();

        args[0] = "xyz";

        Assert.Equal("abc", Assert.Single(info.MessageArgs));
        Assert.Equal(
            new DiagnosticInfo(GuardDiagnostics.GuardWithoutGuardedMethod, Location.None, "abc"),
            info);
        Assert.Equal(hashBefore, info.GetHashCode());
    }
}
