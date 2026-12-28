using System.IO.Compression;
using OpenccNetLib;

namespace OpenccNetTests;

[TestClass]
public class OfficeCleanupTests
{
    private sealed class FaultStream : MemoryStream
    {
        // Non-seekable ZIP output writes a data descriptor on entry disposal.
        public override bool CanSeek => false;
        public bool FailPayload;
        public bool FailDescriptor;
        public bool FailDirectory;
        public int DirectoryAttempts;
        public int DescriptorAttempts;
        public readonly IOException PayloadError = new("payload");

        public override void Write(byte[] buffer, int offset, int count)
            => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (buffer.StartsWith(new byte[] { 80, 75, 7, 8 }))
            {
                DescriptorAttempts++;
                if (FailDescriptor) throw new IOException("descriptor");
            }
            if (buffer.StartsWith(new byte[] { 80, 75, 1, 2 }))
            {
                DirectoryAttempts++;
                if (FailDirectory) throw new IOException("directory");
            }
            if (FailPayload && buffer.Length >= 1024)
                throw PayloadError;

            // Avoid MemoryStream's span fallback to the virtual array overload.
            var bytes = buffer.ToArray();
            base.Write(bytes, 0, bytes.Length);
        }
    }

    private static byte[] Package()
    {
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, true))
        {
            using (var mime = zip.CreateEntry("mimetype", CompressionLevel.NoCompression).Open())
                // Force a distinct payload write before disposal.
                mime.Write(new byte[4096]);
            using var writer = new StreamWriter(zip.CreateEntry("page.xhtml").Open());
            writer.Write("<p>hello</p>");
        }
        return bytes.ToArray();
    }

    [TestMethod]
    [DataRow(true, false, false, "payload")]
    [DataRow(false, true, false, "descriptor")]
    [DataRow(false, false, true, "directory")]
    [DataRow(true, true, false, "payload")]
    [DataRow(true, true, true, "payload")]
    [DataRow(false, true, true, "descriptor")]
    public void FirstFailureWins(bool payload, bool descriptor, bool directory, string expected)
    {
        using var input = new ZipArchive(new MemoryStream(Package()));
        using var output = new FaultStream
        {
            FailPayload = payload, FailDescriptor = descriptor, FailDirectory = directory
        };
        var error = Assert.ThrowsExactly<IOException>(() =>
            OfficeDocConverter.WriteArchive(input, output, OfficeFormat.Epub, text => text, false));
        Assert.AreEqual(expected, error.Message);
        if (payload)
        {
            Assert.AreSame(output.PayloadError, error);
            StringAssert.Contains(error.StackTrace!, "FaultStream.Write");
        }
        Assert.AreEqual(1, output.DirectoryAttempts);
        if (descriptor) Assert.IsTrue(output.DescriptorAttempts > 0);
        Assert.IsTrue(output.CanWrite);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void FailedConversionDoesNotPublish(bool existing, bool preventDeletion)
    {
        if (preventDeletion && !OperatingSystem.IsWindows())
            Assert.Inconclusive("Uses Windows read-only file deletion semantics.");

        var folder = Directory.CreateTempSubdirectory();
        var source = Path.Combine(folder.FullName, "input.epub");
        var destination = Path.Combine(folder.FullName, "output.epub");
        try
        {
            File.WriteAllBytes(source, Package());
            if (existing) File.WriteAllText(destination, "original");
            var failure = new InvalidOperationException("conversion");
            var error = Assert.ThrowsExactly<InvalidOperationException>(() =>
                OfficeDocConverter.ConvertOfficeFile(source, destination, OfficeFormat.Epub, text =>
                {
                    if (preventDeletion)
                        folder.GetFiles("*.tmp").Single().IsReadOnly = true;
                    throw failure;
                }));
            Assert.AreSame(failure, error);
            Assert.AreEqual(existing, File.Exists(destination));
            if (existing) Assert.AreEqual("original", File.ReadAllText(destination));
            Assert.AreEqual(preventDeletion ? 1 : 0, folder.GetFiles("*.tmp").Length);
        }
        finally
        {
            foreach (var file in folder.GetFiles("*.tmp")) file.IsReadOnly = false;
            folder.Delete(true);
        }
    }
}
