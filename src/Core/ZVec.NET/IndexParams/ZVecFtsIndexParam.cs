namespace ZVec.NET;

/// <summary>Full-text search index parameters.</summary>
public sealed class ZVecFtsIndexParam : ZVecIndexParam
{
    /// <summary>Tokenizer type (e.g. Standard, Jieba). Default is Standard.</summary>
    public ZVecFtsTokenizer Tokenizer { get; init; } = ZVecDefaults.Fts.Tokenizer;

    /// <summary>Token filters to apply (e.g. Lowercase). Default includes Lowercase.</summary>
    /// <remarks>
    /// Order matters: <see cref="ZVecFtsTokenFilter.Code"/> must precede
    /// <see cref="ZVecFtsTokenFilter.Lowercase"/>. Phrase queries on a <c>code</c>-filtered field are
    /// rejected by native with <c>InvalidArgument</c>.
    /// </remarks>
    public IReadOnlyList<ZVecFtsTokenFilter> Filters { get; init; } = ZVecDefaults.Fts.Filters;

    /// <summary>Optional extra parameters (like custom directories or dictionary configurations).</summary>
    public ZVecFtsExtraParams? ExtraParams { get; init; }
}
