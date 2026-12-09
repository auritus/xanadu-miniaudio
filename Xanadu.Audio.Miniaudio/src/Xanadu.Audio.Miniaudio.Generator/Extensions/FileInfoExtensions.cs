// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.IO;

namespace Xanadu.Audio.Miniaudio.Generator.Extensions;

internal static class FileInfoExtensions
{
    extension (FileInfo self)
    {
        public static FileInfo Create(
            DirectoryInfo directoryInfo,
            string filename)
        {
            return new FileInfo(
                Path.Join(directoryInfo.FullName, filename));
        }
    }
}
