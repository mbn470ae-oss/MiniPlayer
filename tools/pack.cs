// Repacks a voice model zip with Brotli at its strongest level.  Usage: dotnet run pack.cs -- in.zip out.br
using System.IO.Compression;

using var zip = ZipFile.OpenRead(args[0]);
if (!zip.Entries.Any(e => e.FullName.EndsWith("graph/Gr.fst")))
    Console.WriteLine("WARNING: this model cannot be limited to your command words.");

var part = args[1] + ".part";
using (var writer = new BinaryWriter(new BrotliStream(File.Create(part), CompressionLevel.SmallestSize)))
{
    foreach (var entry in zip.Entries.Where(e => e.Name.Length > 0))
    {
        writer.Write(entry.FullName.Substring(entry.FullName.IndexOf('/') + 1)); // drop the top folder
        writer.Write((int)entry.Length);
        using var source = entry.Open();
        source.CopyTo(writer.BaseStream);
    }
    writer.Write(""); // end marker
}
File.Move(part, args[1], true);
Console.WriteLine($"Model size: {new FileInfo(args[0]).Length / 1048576.0:0.0} MB as downloaded, {new FileInfo(args[1]).Length / 1048576.0:0.0} MB packed.");
