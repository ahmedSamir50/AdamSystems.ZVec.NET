using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using FluentAssertions;
using ZVec.NET.Interop;

namespace ZVec.NET.Tests.Unit.Interop;

/// <summary>
/// Static parity check between every <c>[LibraryImport]</c> and the vendored zvec v0.9.0
/// <c>c_api.h</c>. Complements <c>NativeExportExistsTests</c> (runtime DLL exports): this test
/// catches renamed/mis-declared imports even when the DLL happens to export a stub.
/// </summary>
public class NativeMethodsHeaderParityTests
{
    private static readonly string[] G3Imports =
    [
        "zvec_get_io_backend_type",
        "zvec_get_io_backend_type_name",
        "zvec_get_io_backend_description",
        "zvec_collection_schema_set_max_doc_count_per_segment",
        "zvec_collection_group_by_query",
        "zvec_multi_query_set_include_vector",
        "zvec_multi_query_set_output_fields",
        "zvec_group_results_free",
        "zvec_collection_flush",
        "zvec_vector_query_set_output_fields",
        "zvec_group_by_vector_query_set_output_fields",
        "zvec_index_params_set_quantizer_pq",
        "zvec_index_params_get_quantizer_pq"
    ];

    private static string? FindHeader()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 10 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(
                dir.FullName,
                "src", "Native", "ZVec.Native", "external", "zvec", "src", "include", "zvec", "c_api.h");
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private static Dictionary<string, int> ParseHeaderArity(string headerPath)
    {
        var text = File.ReadAllText(headerPath);
        var declarations = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (Match statement in Regex.Matches(text, @"ZVEC_EXPORT\b[^;]*;", RegexOptions.Singleline))
        {
            var nameMatch = Regex.Match(statement.Value, @"\b(zvec_[A-Za-z0-9_]+)\s*\(");
            if (!nameMatch.Success)
                continue;

            var open = statement.Value.IndexOf('(', nameMatch.Index);
            var depth = 0;
            var close = -1;
            for (var i = open; i < statement.Value.Length; i++)
            {
                if (statement.Value[i] == '(') depth++;
                else if (statement.Value[i] == ')')
                {
                    depth--;
                    if (depth == 0)
                    {
                        close = i;
                        break;
                    }
                }
            }

            if (close < 0)
                continue;

            var parameters = statement.Value[(open + 1)..close];
            declarations[nameMatch.Groups[1].Value] = CountParameters(parameters);
        }

        return declarations;
    }

    private static int CountParameters(string parameters)
    {
        parameters = Regex.Replace(parameters, @"//.*", string.Empty);
        parameters = Regex.Replace(parameters, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline).Trim();
        if (parameters.Length == 0 || parameters == "void")
            return 0;

        var depth = 0;
        var count = 1;
        foreach (var ch in parameters)
        {
            if (ch is '(' or '<' or '[') depth++;
            else if (ch is ')' or '>' or ']') depth--;
            else if (ch == ',' && depth == 0) count++;
        }

        return count;
    }

    [Fact]
    public void EveryLibraryImport_ExistsInCApiHeader_WithMatchingArity()
    {
        var headerPath = FindHeader();
        headerPath.Should().NotBeNull(
            "the vendored zvec v0.9.0 c_api.h must be present for interop parity checks");

        var header = ParseHeaderArity(headerPath!);
        var methods = typeof(NativeMethods)
            .GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(m => m.Name.StartsWith("zvec_", StringComparison.Ordinal))
            .ToArray();

        methods.Should().NotBeEmpty();

        var missing = methods
            .Where(m => !header.ContainsKey(m.Name))
            .Select(m => m.Name)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();
        missing.Should().BeEmpty("every [LibraryImport] must name a function declared in c_api.h");

        var arityMismatch = methods
            .Where(m => header[m.Name] != m.GetParameters().Length)
            .Select(m => $"{m.Name}: C#={m.GetParameters().Length}, c_api.h={header[m.Name]}")
            .ToList();
        arityMismatch.Should().BeEmpty("C# parameter lists must match the C declarations");
    }

    [Fact]
    public void G3Imports_AreDeclaredInCApiHeader()
    {
        var headerPath = FindHeader();
        headerPath.Should().NotBeNull(
            "the vendored zvec v0.9.0 c_api.h must be present for interop parity checks");

        var header = ParseHeaderArity(headerPath!);
        foreach (var name in G3Imports)
            header.Should().ContainKey(name);
    }

    [Fact]
    public void InteropStructs_MatchNativeFieldOffsets()
    {
        // zvec_group_result_t { char*; zvec_doc_t**; size_t; }
        var pointerSize = IntPtr.Size;
        Marshal.SizeOf<NativeGroupResult>().Should().Be(3 * pointerSize);
        Marshal.OffsetOf<NativeGroupResult>(nameof(NativeGroupResult.GroupByValue)).ToInt64().Should().Be(0);
        Marshal.OffsetOf<NativeGroupResult>(nameof(NativeGroupResult.Docs)).ToInt64().Should().Be(pointerSize);
        Marshal.OffsetOf<NativeGroupResult>(nameof(NativeGroupResult.DocCount)).ToInt64().Should().Be(2 * pointerSize);

        // zvec_pq_quantizer_params_t { int; int; bool; bool; uint32_t; uint32_t; }
        Marshal.SizeOf<NativePqQuantizerParams>().Should().Be(20);
        Marshal.OffsetOf<NativePqQuantizerParams>(nameof(NativePqQuantizerParams.NumChunk)).ToInt64().Should().Be(0);
        Marshal.OffsetOf<NativePqQuantizerParams>(nameof(NativePqQuantizerParams.NumBits)).ToInt64().Should().Be(4);
        Marshal.OffsetOf<NativePqQuantizerParams>(nameof(NativePqQuantizerParams.EnableRotate)).ToInt64().Should().Be(8);
        Marshal.OffsetOf<NativePqQuantizerParams>(nameof(NativePqQuantizerParams.FastScan)).ToInt64().Should().Be(9);
        Marshal.OffsetOf<NativePqQuantizerParams>(nameof(NativePqQuantizerParams.OpqIter)).ToInt64().Should().Be(12);
        Marshal.OffsetOf<NativePqQuantizerParams>(nameof(NativePqQuantizerParams.OpqPqIter)).ToInt64().Should().Be(16);
    }
}
