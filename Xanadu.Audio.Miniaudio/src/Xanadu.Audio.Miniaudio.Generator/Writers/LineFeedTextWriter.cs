// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.IO;
using System.Text;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Writes LF line endings on every OS: <see cref="TextWriter.NewLine"/> is LF, and carriage returns in the written
/// text are dropped. Text from any source (templates, Roslyn nodes, <c>Environment.NewLine</c>) ends up with LF.
/// </summary>
internal sealed class LineFeedTextWriter : TextWriter
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LineFeedTextWriter"/> class.
    /// </summary>
    /// <param name="inner">The writer that receives the text; it is disposed with this writer.</param>
    public LineFeedTextWriter(TextWriter inner)
        : base(inner.FormatProvider)
    {
        _inner = inner;
        NewLine = "\n";
    }

    /// <summary>
    /// Creates a writer for a generated file: UTF-8 without BOM and LF line endings, so the file is the same on every OS.
    /// </summary>
    /// <param name="file">The file to create or overwrite; its folder is created if necessary.</param>
    /// <returns>The writer; dispose it to close the file.</returns>
    public static LineFeedTextWriter Create(FileInfo file)
    {
        file.Directory!.Create();

        return new LineFeedTextWriter(new StreamWriter(file.FullName, append: false, s_encoding));
    }

    #region Overrides
    public override Encoding Encoding => _inner.Encoding;

    public override void Write(char value)
    {
        if (value == '\r')
        {
            return;
        }

        _inner.Write(value);
    }

    public override void Write(char[] buffer, int index, int count) => Write(buffer.AsSpan(index, count));

    public override void Write(string? value) => Write(value.AsSpan());

    public override void Write(ReadOnlySpan<char> buffer)
    {
        while (!buffer.IsEmpty)
        {
            var carriageReturn = buffer.IndexOf('\r');

            if (carriageReturn < 0)
            {
                _inner.Write(buffer);
                return;
            }

            _inner.Write(buffer[..carriageReturn]);
            buffer = buffer[(carriageReturn + 1)..];
        }
    }

    public override void Flush() => _inner.Flush();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }
    #endregion

    #region Implementation
    private static readonly UTF8Encoding s_encoding = new(encoderShouldEmitUTF8Identifier: false);

    private readonly TextWriter _inner;
    #endregion
}
