namespace ZVec.NET;

/// <summary>Maps to <c>zvec::DataType</c> / <c>ZVEC_DATA_TYPE_*</c>.</summary>
public enum ZVecDataType
{
    Undefined = 0,
    Binary = 1,
    String = 2,
    Bool = 3,
    Int32 = 4,
    Int64 = 5,
    UInt32 = 6,
    UInt64 = 7,
    Float = 8,
    Double = 9,
    VectorBinary32 = 20,
    VectorBinary64 = 21,
    VectorFp16 = 22,
    VectorFp32 = 23,
    VectorFp64 = 24,
    VectorInt4 = 25,
    VectorInt8 = 26,
    VectorInt16 = 27,

    /// <summary>
    /// Unsigned 8-bit dense vector (<c>ZVEC_DATA_TYPE_VECTOR_UINT8 = 28</c>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Scope in 0.9.0 — schema/metadata parity only.</b> The native <c>v0.9.0</c> C API has no
    /// <c>flat_data_type</c>/<c>storage_data_type</c> setter, and managed document insertion and
    /// vector queries are <c>float</c>-only.
    /// </para>
    /// <para>
    /// Creating a field with <see cref="ZVecDataType.VectorUint8"/> (without a vector index param)
    /// and reading the type back from native schema metadata are supported. Native's dense-vector
    /// range is <c>VECTOR_BINARY32..VECTOR_INT16</c>, so a <c>VECTOR_UINT8</c> field with a vector
    /// index param is rejected by native schema validation. Inserting documents into, or querying,
    /// a <c>VECTOR_UINT8</c> column is <b>not supported</b> and surfaces as
    /// <see cref="NotSupportedException"/> when vectors are requested; scalar-only projections on a
    /// collection that also contains a <c>VECTOR_UINT8</c> field return normally
    /// (<c>includeVector: false</c>).
    /// </para>
    /// </remarks>
    VectorUint8 = 28,

    SparseVectorFp16 = 30,
    SparseVectorFp32 = 31,
    ArrayBinary = 40,
    ArrayString = 41,
    ArrayBool = 42,
    ArrayInt32 = 43,
    ArrayInt64 = 44,
    ArrayUInt32 = 45,
    ArrayUInt64 = 46,
    ArrayFloat = 47,
    ArrayDouble = 48
}
