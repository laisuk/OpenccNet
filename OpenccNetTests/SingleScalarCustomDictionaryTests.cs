using OpenccNetLib;

namespace OpenccNetTests;

[TestClass]
public class SingleScalarCustomDictionaryTests
{
    [TestMethod]
    [DataRow(CustomDictMode.Append)]
    [DataRow(CustomDictMode.Override)]
    public void SupplementaryKeysAndLongReplacementsAreSupported(CustomDictMode mode)
    {
        var dict = CreateDictionary();
        DictionaryLib.WithCustomDicts(dict, new[] { Spec(DictSlot.STCharacters, "汉", "漢") });
        DictionaryLib.WithCustomDicts(dict, new[] { Spec(DictSlot.STCharacters, "𠀀", "多字", mode) });

        Assert.AreEqual(mode == CustomDictMode.Append, dict.st_characters.Dict.ContainsKey("汉"));
        Assert.AreEqual(2, dict.st_characters.MaxLength);
        Assert.AreEqual("多字", new Opencc(OpenccConfig.S2T, dict).Convert("𠀀"));
    }

    [TestMethod]
    [DataRow(CustomDictMode.Append)]
    [DataRow(CustomDictMode.Override)]
    public void InvalidKeysRejectEntireBatchWithoutChangingState(CustomDictMode mode)
    {
        var dict = CreateDictionary();
        DictionaryLib.WithCustomDicts(dict, new[] { Spec(DictSlot.STCharacters, "汉", "漢") });
        var slot = dict.st_characters;
        var entries = slot.Dict;
        var starters = slot.StarterLenMask;
        foreach (var invalidKey in new[] { "", "甲乙", "𠀀甲", "\uD800", "\uDC00", "\uDC00\uD800" })
        {
            var invalid = Spec(DictSlot.STCharacters, invalidKey, "錯", mode);
            invalid.Pairs!.Add("字", "例");
            Assert.Throws<ArgumentException>(() => DictionaryLib.WithCustomDicts(dict, new[]
            {
                Spec(DictSlot.STCharacters, "汉", "改"), invalid
            }));
            Assert.AreSame(slot, dict.st_characters);
            Assert.AreSame(entries, slot.Dict);
            Assert.AreSame(starters, slot.StarterLenMask);
            Assert.AreEqual(1, slot.MaxLength);
            Assert.AreEqual(1, entries.Count);
            Assert.AreEqual("漢", entries["汉"]);
        }
    }

    [TestMethod]
    public void EveryCharacterAndPunctuationSlotEnforcesContract()
    {
        foreach (var slot in DictSlotExtensions.ActiveSlots)
        {
            var dict = CreateDictionary();
            var spec = Spec(slot, "甲乙", "丙");
            if (slot.ToString().Contains("Phrases"))
                DictionaryLib.WithCustomDicts(dict, new[] { spec });
            else
                Assert.Throws<ArgumentException>(() => DictionaryLib.WithCustomDicts(dict, new[] { spec }), slot.ToString());
        }
    }

    [TestMethod]
    [DataRow(CustomDictMode.Append)]
    [DataRow(CustomDictMode.Override)]
    public void CustomFilesValidateBothPublicLoadPaths(CustomDictMode mode)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "𠀀\t多字\n");
            var files = new Dictionary<DictSlot, string> { [DictSlot.STCharacters] = path };
            DictionaryMaxlength Load() => mode == CustomDictMode.Append
                ? DictionaryLib.FromDicts(appends: files)
                : DictionaryLib.FromDicts(overrides: files);
            Assert.AreEqual("多字", Load().st_characters.Dict["𠀀"]);

            var dict = CreateDictionary();
            var spec = CustomDictSpec.FromFile(DictSlot.STCharacters, path, mode);
            DictionaryLib.WithCustomDicts(dict, new[] { spec });
            var slot = dict.st_characters;
            var starters = slot.StarterLenMask;
            File.WriteAllText(path, "甲\t乙\n甲乙\t丙\n");
            Assert.Throws<ArgumentException>(() => Load());
            Assert.Throws<ArgumentException>(() => DictionaryLib.WithCustomDicts(dict, new[] { spec }));
            Assert.AreSame(slot, dict.st_characters);
            Assert.AreSame(starters, slot.StarterLenMask);
            Assert.AreEqual(1, slot.Dict.Count);
            Assert.AreEqual("多字", slot.Dict["𠀀"]);
            Assert.Throws<ArgumentException>(() => new Opencc(OpenccConfig.S2T, dict, new[] { spec }));
            Assert.Throws<ArgumentException>(() => new Opencc(OpenccConfig.S2T, dict).WithCustomDictionary(new[] { spec }));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static DictionaryMaxlength CreateDictionary()
    {
        var dict = new DictionaryMaxlength();
        dict.jps_characters_rev.Dict["惡"] = "悪";
        return dict;
    }

    private static CustomDictSpec Spec(DictSlot slot, string key, string value,
        CustomDictMode mode = CustomDictMode.Append) => new()
    {
        Slot = slot,
        Mode = mode,
        Pairs = new Dictionary<string, string> { [key] = value }
    };
}
