using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace download_order_gui
{
    internal class ZlibHelper
    {
        public static byte[] Compress(
            byte[] data,
            CompressionLevel level = CompressionLevel.Optimal
        )
        {
            using var output = new MemoryStream();
            // leaveOpen: true ensures output isn't disposed before ToArray() is called
            using (var zlib = new ZLibStream(output, level, leaveOpen: true))
            {
                zlib.Write(data, 0, data.Length);
            }
            return output.ToArray();
        }

        public static byte[] Decompress(byte[] compressedData)
        {
            using var input = new MemoryStream(compressedData);
            using var output = new MemoryStream();
            using (var zlib = new ZLibStream(input, CompressionMode.Decompress))
            {
                zlib.CopyTo(output);
            }
            return output.ToArray();
        }
    }
}
