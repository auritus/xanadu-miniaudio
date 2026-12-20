// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Xanadu.Audio.Miniaudio.Bindings.Tests;

public class NamingTests
{
    /// <summary>
    /// The generator renames struct fields by qualified name (<c>ma_device.sampleRate</c>). A rename that ClangSharp
    /// does not apply leaves a C name behind; this test finds it.
    /// </summary>
    [Fact]
    public void StructMembersArePascalCase()
    {
        const BindingFlags InstanceMembers = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        string[] camelCase = typeof(Ma).Assembly.GetTypes()
            .Where(type => type.IsValueType && !type.IsEnum && (type.IsPublic || type.IsNestedPublic))
            // ClangSharp's buffers for C arrays (_name_e__FixedBuffer) have the element field e0.
            .Where(type => !type.Name.EndsWith("_e__FixedBuffer", StringComparison.Ordinal))
            .SelectMany(type => type.GetFields(InstanceMembers).Cast<MemberInfo>()
                .Concat(type.GetProperties(InstanceMembers).Where(IsNotIndexer)))
            .Where(member => !char.IsUpper(member.Name[0]))
            .Select(member => $"{member.DeclaringType!.FullName}.{member.Name}")
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.True(
            camelCase.Length == 0,
            "Not PascalCase:" + Environment.NewLine + string.Join(Environment.NewLine, camelCase));
    }

    private static bool IsNotIndexer(PropertyInfo property) => property.GetIndexParameters().Length == 0;
}
