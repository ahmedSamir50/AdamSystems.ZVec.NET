using FluentAssertions;
using ZVec.NET.Exceptions;
using ZVec.NET.Mapping;

namespace ZVec.NET.Tests.Unit.Mapping;

public class ZVecExpressionFilterTests
{
    [Fact]
    public void Translate_EqualityAndRelational()
    {
        const string category = "fiction";
        var filter = ZVecExpressionFilter.Translate<Product>(p => p.Category == category && p.Year > 2020);
        filter.Should().Be("Category = \"fiction\" AND Year > 2020");
    }

    [Fact]
    public void Translate_OrAndNotNull()
    {
        var filter = ZVecExpressionFilter.Translate<Product>(p => p.Title != null || p.Year >= 2000);
        filter.Should().Contain("IS NOT NULL").And.Contain("Year >= 2000").And.Contain(" OR ");
    }

    [Fact]
    public void Translate_UsesStorageNameOverride()
    {
        var filter = ZVecExpressionFilter.Translate<NamedProduct>(p => p.Category == "ai");
        filter.Should().Be("cat = \"ai\"");
    }

    [Fact]
    public void Translate_Not_AndNested()
    {
        var filter = ZVecExpressionFilter.Translate<Product>(p => !(p.Year < 2000) && (p.Category == "a" || p.Category == "b"));
        filter.Should().Contain("Year >=").And.Contain(" OR ").And.Contain("Category = \"a\"");
    }

    [Fact]
    public void Translate_InvertedRelational_ConstantOnLeft()
    {
        var filter = ZVecExpressionFilter.Translate<Product>(p => 5 < p.Year);
        filter.Should().Be("Year > 5");
    }

    [Fact]
    public void Translate_Unsupported_Throws()
    {
        var act = () => ZVecExpressionFilter.Translate<Product>(p => p.Category.StartsWith("x"));
        act.Should().Throw<ZVecException>().WithMessage("*Unsupported filter expression*");
    }

    [Fact]
    public void Translate_CapturedLocalVariable_IsEvaluatedWithoutDynamicCode()
    {
        var year = 2021;
        var filter = ZVecExpressionFilter.Translate<Product>(p => p.Year > year);
        filter.Should().Be("Year > 2021");
    }

    [Fact]
    public void Translate_StaticMemberAndConvertedValue_AreEvaluatedWithoutDynamicCode()
    {
        Threshold.Value = 42;
        var longValue = 7L;

        var filter = ZVecExpressionFilter.Translate<Product>(
            p => p.Year > Threshold.Value && p.Year < longValue);

        filter.Should().Be("Year > 42 AND Year < 7");
    }

    [Fact]
    public void Translate_CapturedObjectProperty_IsEvaluatedWithoutDynamicCode()
    {
        var config = new FilterConfig { Year = 2022 };

        var filter = ZVecExpressionFilter.Translate<Product>(p => p.Year < config.Year);

        filter.Should().Be("Year < 2022");
    }

    [Fact]
    public void Translate_ConvertedNumericConstant_TruncatesLikeCSharpCast()
    {
        var threshold = 1.9;

        var filter = ZVecExpressionFilter.Translate<Product>(p => p.Year > (int)threshold);

        filter.Should().Be("Year > 1");
    }

    [Fact]
    public void Translate_NonConstantValueExpression_Throws()
    {
        var act = () => ZVecExpressionFilter.Translate<Product>(p => p.Year > p.Year);
        act.Should().Throw<ZVecException>().WithMessage("*Unsupported filter expression*");
    }

    private static class Threshold
    {
        public static int Value { get; set; }
    }

    private sealed class FilterConfig
    {
        public int Year { get; set; }
    }

    private sealed class Product
    {
        public string Id { get; set; } = "";
        public string? Title { get; set; }
        public string Category { get; set; } = "";
        public int Year { get; set; }
        [ZVecVector(4)]
        public ReadOnlyMemory<float> Embedding { get; set; }
    }

    private sealed class NamedProduct
    {
        public string Id { get; set; } = "";
        [ZVecField("cat")]
        public string Category { get; set; } = "";
        [ZVecVector(4)]
        public ReadOnlyMemory<float> Embedding { get; set; }
    }
}
