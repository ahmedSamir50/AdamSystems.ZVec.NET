using System.Reflection;
using FluentAssertions;

namespace ZVec.NET.Tests.Unit.Models;

/// <summary>
/// G4-07: stale error constants that had no production/test consumer were removed in 0.9.0.
/// Live constants must still exist and be usable through the public API surface.
/// </summary>
public class ZVecDefaultsErrorConstantsTests
{
    private static readonly string[] RemovedConstants =
    [
        "WriteLockReentrancyNotSupported",
        "CollectionAlreadyDestroyed",
        "NameRequired",
        "UnsupportedCompareOp",
        "FilterLikePatternRequired"
    ];

    private static readonly string[] LiveConstants =
    [
        "FactoryNotInitialized",
        "DestroyAfterDispose",
        "VectorUint8NotSupported",
        "PqOnlyOnIvf",
        "MaxDocCountPerSegmentOutOfRange",
        "OutputFieldsEmptyOnQuery",
        "OutputFieldsEmptyOnGroupBy",
        "OutputFieldsEmptyOnFetch",
        "RabitqUnsupportedPlatform",
        "DiskAnnRequires64BitPlatform",
        "InterfaceMemberRequiresImplementation"
    ];

    [Fact]
    public void RemovedStaleConstants_AreAbsent()
    {
        var fields = typeof(ZVecDefaults.Errors)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => f.Name)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var removed in RemovedConstants)
        {
            fields.Should().NotContain(removed,
                $"'{removed}' had no consumer and was removed in 0.9.0 (G4-07)");
            typeof(ZVecDefaults.Errors).GetField(removed, BindingFlags.Public | BindingFlags.Static)
                .Should().BeNull();
        }
    }

    [Fact]
    public void LiveConstants_Remain_And_AreUsable()
    {
        foreach (var live in LiveConstants)
        {
            var field = typeof(ZVecDefaults.Errors)
                .GetField(live, BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
            field.Should().NotBeNull($"'{live}' is part of the 0.9.0 public error surface");
            field!.IsLiteral.Should().BeTrue();
            field.GetRawConstantValue().Should().BeOfType<string>()
                .Which.Should().NotBeNullOrWhiteSpace();
        }

        // Removed identifiers must not linger in their old message shapes either.
        ZVecDefaults.Errors.FilterFieldNameRequired.Should().NotContain("LIKE");
        ZVecDefaults.Errors.UnsupportedWhereCompareOp.Should().Contain("Where()");
    }

    [Fact]
    public void InterfaceUpgradeMessage_Formats_MemberName()
    {
        var message = string.Format(
            ZVecDefaults.Errors.InterfaceMemberRequiresImplementation, "Flush");

        message.Should().Contain("Flush");
        message.Should().Contain("0.9.0");
        message.Should().NotContain("{0}");
    }
}
