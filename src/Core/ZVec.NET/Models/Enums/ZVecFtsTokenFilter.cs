namespace ZVec.NET;

/// <summary>
/// FTS token filter name. Maps to native string literals
/// (<c>"lowercase"</c>, <c>"ascii_folding"</c>, <c>"stemmer"</c>, <c>"code"</c>).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Code"/> (zvec <c>0.9.0</c>) splits code identifiers: <c>camelCase</c>, acronyms, and
/// <c>snake_case</c> (<c>getHTTP_response</c> → <c>gethttpresponse</c>, <c>get</c>, <c>http</c>,
/// <c>response</c>).
/// </para>
/// <para>
/// <b>Ordering:</b> <see cref="Code"/> must precede <see cref="Lowercase"/> in the filter list.
/// </para>
/// <para>
/// <b>Phrase queries:</b> a quoted phrase in <c>QueryString</c> against a <see cref="Code"/>-filtered
/// field is rejected by native with <c>InvalidArgument</c> (<see cref="ZVec.NET.Exceptions.ZVecException"/>).
/// </para>
/// </remarks>
public enum ZVecFtsTokenFilter
{
    Lowercase = 0,
    AsciiFolding = 1,
    Stemmer = 2,

    /// <summary>
    /// Code-identifier splitting (native literal <c>"code"</c>). Place before
    /// <see cref="Lowercase"/>; phrase queries are rejected by native.
    /// </summary>
    Code = 3
}
