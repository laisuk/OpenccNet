using System.Text;
using OpenccNetLib;
using ZstdSharp;

namespace OpenccNetTests;

[TestClass]
public class DictionaryJsonSourceGenerationTests
{
    [TestMethod]
    [DataRow("\"Count\":20,{dict}", 23)]
    [DataRow("{dict},\"Count\":20", 37)]
    [DataRow("{dict}", 37)]
    [DataRow("\"Count\":2,{dict}", 37)]
    [DataRow("\"Count\":3000,{dict}", 23)]
    [DataRow("\"Count\":5000,{dict}", 37)]
    [DataRow("\"Count\":9999999999999,{dict}", 37)]
    [DataRow("\"Count\":-20,{dict}", 37)]
    [DataRow("\"Count\":null,{dict}", 37)]
    [DataRow("\"Count\":{\"ignored\":[20]},{dict}", 37)]
    [DataRow("\"Count\":20,\"Dict\":{\"discard\":\"discard\"},{dict}", 37)]
    public void JsonAndZstdReaders_TreatCountAsAnAdvisoryHint(string slot, int expectedCapacity)
    {
        var entries = string.Join(",", Enumerable.Range(0, 20).Select(i => $"\"a{i:D2}\":\"b{i:D2}\""));
        slot = slot.Replace("{dict}", "\"Dict\":{" + entries + "}");
        var json = "{\"st_phrases\":{" + slot + "},\"jps_characters_rev\":{\"Dict\":{\"a\":\"b\"}}}";

        using var compressor = new Compressor(19);
        using var compressed = new MemoryStream(compressor.Wrap(Encoding.UTF8.GetBytes(json)).ToArray());
        foreach (var result in new[] { DictionaryLib.DeserializeJson(json), DictionaryLib.DeserializeZstd(compressed) })
        {
            var phrases = result.st_phrases;
            Assert.AreEqual(20, phrases.Count);
            Assert.AreEqual(expectedCapacity, phrases.Dict.EnsureCapacity(0));
            Assert.AreEqual(3, phrases.MaxLength);
            Assert.IsTrue(phrases.StarterLenMask is { Count: > 0 });
            for (var i = 0; i < phrases.Count; i++)
                Assert.AreEqual($"b{i:D2}", phrases.Dict[$"a{i:D2}"]);
        }
    }

    [TestMethod]
    public void SaveAndLoadJsonCompressed_RoundTripsDictionary()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "OpenccNetTests_" + Guid.NewGuid().ToString("N") + ".zstd");

        try
        {
            DictionaryLib.SaveJsonCompressed(path, DictionaryLib.Provider);
            var loaded = DictionaryLib.FromZstd(path);

            Assert.HasCount(
                DictionaryLib.Provider.st_characters.Dict.Count,
                loaded.st_characters.Dict);
            Assert.IsTrue(loaded.st_characters.StarterLenMask is { Count: > 0 });
            Assert.AreEqual("漢字", new Opencc(OpenccConfig.S2T, loaded).Convert("汉字"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    [DoNotParallelize]
    public void UseDictionaryFromJsonString_LoadsAndNormalizesDictionary()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "OpenccNetTests_" + Guid.NewGuid().ToString("N") + ".json");

        try
        {
            DictionaryLib.SerializeToJson(path, DictionaryLib.Provider);
            Opencc.UseDictionaryFromJsonString(File.ReadAllText(path));

            Assert.AreEqual("漢字", new Opencc(OpenccConfig.S2T).Convert("汉字"));
        }
        finally
        {
            Opencc.UseDefaultDictionary();
            File.Delete(path);
        }
    }
}