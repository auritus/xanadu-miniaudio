// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xanadu.Audio.Miniaudio.Generator.Model;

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
/// <item>Struct fields and macro constants keep their C names.</item>
/// </list>
/// ClangSharp applies the renames (<c>--remap</c>), so every reference in the generated code uses the new name, calls
/// inside translated inline functions included. Renamed P/Invoke methods keep the C name as <c>EntryPoint</c>, which
/// the function table uses as the export name.
/// </remarks>
internal sealed class NamingService : INamingService
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NamingService"/> class from the declarations of the primary target.
    /// </summary>
    /// <param name="types">The types, generated without renames. Nested types are ignored.</param>
    /// <param name="methods">The C names of the methods of the method class.</param>
    /// <param name="extraTypes">
    /// Types without a C# declaration, because they are typedefs on some targets, e.g. <c>ma_mutex</c>.
    /// </param>
    /// <exception cref="GeneratorException">Two C names would get the same C# name.</exception>
    public NamingService(IEnumerable<TypeDecl> types, IEnumerable<CName> methods, IEnumerable<CName> extraTypes)
    {
        var topLevelTypes = types.Where(type => !type.IsNested).ToArray();
        var errors = new List<string>();

        AddTypes(topLevelTypes.Select(type => type.Name).Concat(extraTypes), errors);
        AddFunctions(methods, errors);
        AddEnumMembers(topLevelTypes.Where(type => type.Kind == TypeDeclKind.Enum), errors);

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

    #region Implementation
    /// <summary>
    /// The prefix that functions drop and types keep.
    /// </summary>
    private const string FunctionPrefix = "Ma";

    private readonly Dictionary<CName, CSharpName> _cToCSharp = [];
    private readonly Dictionary<CSharpName, CName> _csharpToC = [];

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
