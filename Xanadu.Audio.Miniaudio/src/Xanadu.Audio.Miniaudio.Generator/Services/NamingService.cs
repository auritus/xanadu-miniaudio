// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xanadu.Audio.Miniaudio.Generator.Extensions;
using Xanadu.Audio.Miniaudio.Generator.Model;
using Xanadu.Audio.Miniaudio.Generator.Writers;

namespace Xanadu.Audio.Miniaudio.Generator.Services;

/// <summary>
/// Derives PascalCase C# names from the C names of miniaudio.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Types: <c>ma_engine</c> becomes <c>MaEngine</c>.</item>
/// <item>
/// Enum members drop the prefix that all members of the enum share: <c>ma_format_f32</c> becomes <c>F32</c>, and
/// <c>MA_SUCCESS</c> becomes <c>Success</c>.
/// </item>
/// <item>
/// Functions drop the <c>Ma</c> of the types, because the class <c>Ma</c> already says it: <c>ma_version</c> becomes
/// <c>Version</c>.
/// </item>
/// <item>
/// Struct fields start with a capital letter, without leading underscores: <c>pUserData</c> becomes <c>PUserData</c>,
/// and <c>_pHeap</c> becomes <c>PHeap</c>. The fields of anonymous structs and unions are renamed, too.
/// </item>
/// <item>Macro constants keep their C names.</item>
/// </list>
/// ClangSharp applies the renames (<c>--remap</c>), so every reference in the generated code uses the new name, calls
/// inside translated inline functions included. Renamed P/Invoke methods keep the C name as <c>EntryPoint</c>, which
/// the function table uses as the export name. Fields are renamed by their qualified name
/// (<c>ma_device.sampleRate</c>), so parameters with the same name keep it.
/// </remarks>
internal sealed partial class NamingService : INamingService
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NamingService"/> class from the declarations of the primary target.
    /// </summary>
    /// <param name="types">
    /// The types, generated without renames. Nested types are reached through their outer type.
    /// </param>
    /// <param name="methods">The C names of the methods of the method class.</param>
    /// <param name="extraTypes">
    /// Types without a C# declaration, because they are typedefs on some targets, e.g. <c>ma_mutex</c>.
    /// </param>
    /// <exception cref="GeneratorException">
    /// Two C names would get the same C# name, or a field would get the name of a member of its struct.
    /// </exception>
    public NamingService(IEnumerable<TypeDecl> types, IEnumerable<CName> methods, IEnumerable<CName> extraTypes)
    {
        var topLevelTypes = types.Where(type => !type.IsNested).ToArray();
        var errors = new List<string>();

        AddTypes(topLevelTypes.Select(type => type.Name).Concat(extraTypes), errors);
        AddFunctions(methods, errors);
        AddEnumMembers(topLevelTypes.Where(type => type.Kind == TypeDeclKind.Enum), errors);
        AddStructFields(topLevelTypes.Where(type => type.Kind == TypeDeclKind.Struct), errors);

        if (errors.Count > 0)
        {
            throw new GeneratorException("Naming conflicts:" + Environment.NewLine + string.Join(Environment.NewLine, errors));
        }
    }

    /// <inheritdoc/>
    public IReadOnlyDictionary<CName, CSharpName> CNameToCSharpNameMap => _cToCSharp;

    /// <inheritdoc/>
    public CName GetCName(CSharpName name) =>
        _csharpToC.TryGetValue(name, out var cName) ? cName : new CName(name.Value);

    /// <inheritdoc/>
    public CSharpName GetCSharpName(CName name) =>
        _cToCSharp.TryGetValue(name, out var csharpName) ? csharpName : new CSharpName(name.Value);

    /// <inheritdoc/>
    public CName GetFieldCName(CName type, CSharpName field) =>
        _fieldCSharpToC.TryGetValue((type, field), out var cName) ? cName : new CName(field.Value);

    /// <inheritdoc/>
    public CSharpName GetFieldCSharpName(CName type, CName field) =>
        _cToCSharp.TryGetValue(QualifiedFieldName(type.Value, field.Value), out var csharpName)
            ? csharpName
            : new CSharpName(field.Value);

    #region Implementation
    /// <summary>
    /// The prefix that functions drop and types keep.
    /// </summary>
    private const string FunctionPrefix = "Ma";

    /// <summary>
    /// The prefix of the C type that ClangSharp records for an anonymous struct or union, e.g.
    /// <c>__AnonymousRecord_miniaudio_L4321_C5</c>. ClangSharp's remap keys use this name for the nested type.
    /// </summary>
    private const string AnonymousRecordPrefix = "__AnonymousRecord";

    private readonly Dictionary<CName, CSharpName> _cToCSharp = [];
    private readonly Dictionary<CSharpName, CName> _csharpToC = [];
    private readonly Dictionary<(CName Type, CSharpName Field), CName> _fieldCSharpToC = [];

    [GeneratedRegex(@"^(?:struct|union) \(anonymous (?:struct|union) at (?<file>.+):(?<line>\d+):(?<column>\d+)\)\[\d+\]$")]
    private static partial Regex AnonymousRecordArray();

    private void AddTypes(IEnumerable<CName> typeNames, List<string> errors)
    {
        foreach (var typeName in typeNames.Distinct())
        {
            Add(typeName, new CSharpName(ToPascalCase(typeName.Value)), errors);
        }
    }

    /// <remarks>
    /// Functions share the conflict check with types: a method named like a type would hide it inside the method class.
    /// </remarks>
    private void AddFunctions(IEnumerable<CName> functionNames, List<string> errors)
    {
        foreach (var functionName in functionNames)
        {
            var pascalCase = ToPascalCase(functionName.Value);
            var withoutPrefix = pascalCase.StartsWith(FunctionPrefix, StringComparison.Ordinal)
                ? pascalCase[FunctionPrefix.Length..]
                : pascalCase;

            Add(functionName, new CSharpName(withoutPrefix), errors);
        }
    }

    private void AddEnumMembers(IEnumerable<TypeDecl> enums, List<string> errors)
    {
        foreach (var enumDecl in enums)
        {
            var memberNames = ((EnumDeclarationSyntax)enumDecl.Syntax).Members
                .Select(member => member.Identifier.ValueText)
                .ToArray();

            var renamed = CreateEnumMemberNames(enumDecl.Name.Value, memberNames);

            if (renamed.Distinct(StringComparer.Ordinal).Count() != renamed.Length)
            {
                errors.Add($"Enum {enumDecl.Name.Value}: member names collide after renaming ({string.Join(", ", renamed)}).");
                continue;
            }

            // C enum constants share one namespace, so they are unique remap keys.
            for (var i = 0; i < memberNames.Length; i++)
            {
                _cToCSharp[new CName(memberNames[i])] = new CSharpName(renamed[i]);
            }
        }
    }

    /// <summary>
    /// Renames the fields of the structs, of their anonymous structs and unions, and checks them against the other
    /// members of the C# struct: the generated members (<see cref="StructMemoryMembers.Names"/>) and the struct name.
    /// </summary>
    private void AddStructFields(IEnumerable<TypeDecl> structs, List<string> errors)
    {
        foreach (var structDecl in structs)
        {
            var members = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [GetCSharpName(structDecl.Name).Value] = "the struct name",
            };

            foreach (var memberName in StructMemoryMembers.Names)
            {
                members[memberName] = "a generated member";
            }

            var structSyntax = (StructDeclarationSyntax)structDecl.Syntax;

            AddFields(structDecl.Name, structSyntax, structDecl.Name.Value, members, errors);
        }
    }

    /// <summary>
    /// Renames the fields of a struct and descends into its anonymous structs and unions.
    /// </summary>
    /// <param name="type">The top-level struct.</param>
    /// <param name="structSyntax">
    /// The struct whose fields are renamed: the top-level struct or one nested in it.
    /// </param>
    /// <param name="key">
    /// The remap key of <paramref name="structSyntax"/>: <c>ma_device</c>, or for an anonymous struct or union the key
    /// of the outer struct plus the anonymous record, e.g. <c>ma_device.__AnonymousRecord_miniaudio_L4321_C5</c>.
    /// </param>
    /// <param name="members">
    /// The member names of the C# struct that gets the fields, with what declares them. The fields of an unnamed
    /// anonymous member (<c>Anonymous</c>) become properties of the outer struct, so they share its members.
    /// </param>
    /// <param name="errors">Receives the conflicts.</param>
    private void AddFields(
        CName type,
        StructDeclarationSyntax structSyntax,
        string key,
        Dictionary<string, string> members,
        List<string> errors)
    {
        foreach (var field in structSyntax.EnumerateInstanceFields())
        {
            var anonymousRecord = FindAnonymousRecord(structSyntax, field);
            var recordKey = $"{key}.{anonymousRecord?.Name}";

            foreach (var variable in field.Declaration.Variables)
            {
                var cName = variable.Identifier.ValueText;

                // ClangSharp names an unnamed anonymous member Anonymous (Anonymous1, ...); its fields are promoted.
                if (anonymousRecord is { } promoted && cName.StartsWith("Anonymous", StringComparison.Ordinal))
                {
                    AddFields(type, promoted.Syntax, recordKey, members, errors);
                    continue;
                }

                var csharpName = new CSharpName(ToMemberName(cName));
                var qualifiedName = QualifiedFieldName(key, cName);

                if (!members.TryAdd(csharpName.Value, qualifiedName.Value))
                {
                    errors.Add(
                        $"{qualifiedName.Value} and {members[csharpName.Value]} both become {csharpName.Value}.");
                    continue;
                }

                _cToCSharp[qualifiedName] = csharpName;

                if (key == type.Value)
                {
                    _fieldCSharpToC[(type, csharpName)] = new CName(cName);
                }

                // A named anonymous member (playback) is a nested C# struct with members of its own.
                if (anonymousRecord is { } nested)
                {
                    AddFields(type, nested.Syntax, recordKey, [], errors);
                }
            }
        }
    }

    /// <summary>
    /// Finds the anonymous struct or union that is the type of a field, or the element type of an array field.
    /// </summary>
    /// <returns>
    /// The name of the anonymous record in ClangSharp's remap keys and its nested C# struct, or
    /// <see langword="null"/> if the field has another type.
    /// </returns>
    private static (string Name, StructDeclarationSyntax Syntax)? FindAnonymousRecord(
        StructDeclarationSyntax structSyntax,
        FieldDeclarationSyntax field)
    {
        var nativeTypeName = field.AttributeLists.GetNativeTypeName();
        var fieldType = field.Declaration.Type.ToString();

        // A single record: [NativeTypeName("__AnonymousRecord_miniaudio_L4321_C5")].
        if (nativeTypeName?.StartsWith(AnonymousRecordPrefix, StringComparison.Ordinal) == true)
        {
            return (nativeTypeName, FindNestedStruct(structSyntax, fieldType));
        }

        // An array of records: [NativeTypeName("struct (anonymous struct at .../miniaudio.h:7093:5)[64]")]. The field
        // is a buffer whose element e0 has the record type; the remap keys name the record like a single one.
        if (nativeTypeName is not null && AnonymousRecordArray().Match(nativeTypeName) is { Success: true } match)
        {
            var buffer = FindNestedStruct(structSyntax, fieldType);
            var elementType = buffer.EnumerateInstanceFields().First().Declaration.Type.ToString();
            var file = Path.GetFileNameWithoutExtension(match.Groups["file"].Value);
            var name = $"{AnonymousRecordPrefix}_{file}_L{match.Groups["line"].Value}_C{match.Groups["column"].Value}";

            return (name, FindNestedStruct(structSyntax, elementType));
        }

        return null;
    }

    private static StructDeclarationSyntax FindNestedStruct(StructDeclarationSyntax structSyntax, string name) =>
        structSyntax.Members
            .OfType<StructDeclarationSyntax>()
            .SingleOrDefault(nested => nested.Identifier.ValueText == name)
            ?? throw new GeneratorException($"{structSyntax.Identifier.ValueText} has no nested type {name}.");

    private static CName QualifiedFieldName(string key, string field) => new($"{key}.{field}");

    private void Add(CName cName, CSharpName csharpName, List<string> errors)
    {
        if (_csharpToC.TryGetValue(csharpName, out var other))
        {
            errors.Add($"{cName.Value} and {other.Value} both become {csharpName.Value}.");
            return;
        }

        _cToCSharp[cName] = csharpName;
        _csharpToC[csharpName] = cName;
    }

    /// <summary>
    /// Converts the C name of a field, which is camelCase, to PascalCase: <c>pUserData</c> becomes <c>PUserData</c>.
    /// Leading underscores, which mark internal fields in miniaudio, are dropped: <c>_pHeap</c> becomes <c>PHeap</c>.
    /// </summary>
    private static string ToMemberName(string name)
    {
        var trimmed = name.TrimStart('_');

        return trimmed.Length == 0 ? name : char.ToUpperInvariant(trimmed[0]) + trimmed[1..];
    }

    /// <summary>
    /// Converts a C name to PascalCase: <c>ma_engine_init</c> becomes <c>MaEngineInit</c>, and
    /// <c>MA_CHANNEL_FRONT_LEFT</c> becomes <c>MaChannelFrontLeft</c>. All-caps words (MA, SUCCESS) are lowered; mixed
    /// case (IMMNotificationClient) is kept.
    /// </summary>
    private static string ToPascalCase(string name)
    {
        var builder = new StringBuilder(name.Length);

        foreach (var word in SplitWords(name))
        {
            var isAllCaps = !word.Any(char.IsLower);

            builder.Append(char.ToUpperInvariant(word[0]));
            builder.Append(isAllCaps ? word[1..].ToLowerInvariant() : word[1..]);
        }

        return builder.ToString();
    }

    /// <summary>
    /// Creates the C# names of the members of an enum by stripping the words that all members share (<c>ma_format_</c>,
    /// <c>MA_</c>). A member that would start with a digit keeps the last stripped word:
    /// <c>ma_standard_sample_rate_48000</c> becomes <c>Rate48000</c>.
    /// </summary>
    private static string[] CreateEnumMemberNames(string enumName, string[] memberNames)
    {
        var memberWords = memberNames.Select(SplitWords).ToArray();
        var commonCount = memberWords.Length > 1
            ? CountCommonWords(memberWords)
            : CountWordsSharedWithEnum(memberWords[0], SplitWords(enumName));

        return memberWords
            .Select(words =>
            {
                var start = commonCount > 0 && char.IsDigit(words[commonCount][0]) ? commonCount - 1 : commonCount;
                return ToPascalCase(string.Join('_', words[start..]));
            })
            .ToArray();
    }

    /// <summary>
    /// Counts the leading words that all members share. At least one word of each member is left.
    /// </summary>
    private static int CountCommonWords(string[][] memberWords)
    {
        var count = 0;

        while (memberWords.All(words => words.Length > count + 1 && EqualsIgnoreCase(words[count], memberWords[0][count])))
        {
            count++;
        }

        return count;
    }

    /// <summary>
    /// Counts the leading words that the only member of an enum shares with the enum name. A singular word matches its
    /// plural (FLAG matches flags).
    /// </summary>
    private static int CountWordsSharedWithEnum(string[] memberWords, string[] enumWords)
    {
        var count = 0;

        while (count < enumWords.Length
            && memberWords.Length > count + 1
            && (EqualsIgnoreCase(memberWords[count], enumWords[count]) || EqualsIgnoreCase(memberWords[count] + "s", enumWords[count])))
        {
            count++;
        }

        return count;
    }

    private static bool EqualsIgnoreCase(string x, string y) => string.Equals(x, y, StringComparison.OrdinalIgnoreCase);

    private static string[] SplitWords(string name) => name.Split('_', StringSplitOptions.RemoveEmptyEntries);
    #endregion
}
