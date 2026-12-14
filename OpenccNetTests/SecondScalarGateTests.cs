using OpenccNetLib;

namespace OpenccNetTests;

[TestClass]
public class SecondScalarGateTests
{
    [TestMethod]
    public void GatedRoundMatchesBaselineInShortAndSegmentedConversion()
    {
        var longKey = "𠀀𠀁" + new string('甲', 65);
        var source = new DictionaryMaxlength
        {
            st_phrases = Slot(new()
            {
                ["甲"] = "a", ["𠀀"] = "b", ["甲乙"] = "c", ["甲𠀀"] = "d",
                ["𠀀乙"] = "e", ["𠀀𠀁"] = "f", [longKey] = "g"
            }),
            st_characters = Slot(new() { ["甲乙"] = "wrong", ["甲丙"] = "h", ["甲乙丁"] = "i" }),
            st_punctuations = Slot(new() { ["甲戊"] = "j" })
        };
        var cache = new ConversionPlanCache(() => source);
        var input = $"{longKey}。甲乙丁。甲乙。甲𠀀。𠀀乙。𠀀𠀁。甲丙。甲戊。甲。𠀀。𠀀𠀂。甲\uD800。甲\uDC00";
        const string expected = "g。i。c。d。e。f。h。j。a。b。b𠀂。a\uD800。a\uDC00";
        var plan = cache.GetPlan(OpenccConfig.S2T, punctuation: true);
        var gate = GetGate(cache, punctuation: true)!;
        Assert.IsNotNull(gate);
        Assert.IsFalse(gate.Allows("甲丙".AsSpan(), 0, '甲', '丙', 1));

        foreach (var count in new[] { 1, 2_001 })
        foreach (var processors in new[] { 1, 2 })
        {
            var text = string.Join("。", Enumerable.Repeat(input, count));
            var actual = plan.ApplySegmentReplace(text, (value, dictionaries, union, ids) =>
            {
                var baseline = Opencc.SegmentReplaceForProcessorCount(
                    value, dictionaries, StarterUnion.Build(dictionaries), ids, processors);
                var filtered = Opencc.SegmentReplaceForProcessorCount(value, dictionaries, union, ids, processors);
                Assert.AreEqual(baseline, filtered);
                return filtered;
            }, false);
            Assert.AreEqual(string.Join("。", Enumerable.Repeat(expected, count)), actual);
        }
    }

    [TestMethod]
    public void MalformedPrefixCanMatchSliceEndingInsidePair()
    {
        var source = new DictionaryMaxlength
        {
            st_phrases = Slot(new() { ["甲乙"] = "valid", ["甲\uD840"] = "split" })
        };
        Assert.IsNull(GetGate(new ConversionPlanCache(() => source)));
        Assert.AreEqual("split\uDC00", new Opencc(OpenccConfig.S2T, customBase: source).Convert("甲𠀀"));
    }

    [TestMethod]
    public void NonOrdinalComparerRetainsItsLookupSemantics()
    {
        var source = new DictionaryMaxlength
        {
            st_phrases = Slot(new(StringComparer.OrdinalIgnoreCase) { ["甲A"] = "match" })
        };
        Assert.IsNull(GetGate(new ConversionPlanCache(() => source)));
        Assert.AreEqual("match", new Opencc(OpenccConfig.S2T, customBase: source).Convert("甲a"));
    }

    [TestMethod]
    public void FilterDoesNotApplyToADifferentFirstDictionary()
    {
        var phrases = Slot(new() { ["甲乙"] = "phrase" });
        var other = Slot(new() { ["甲丙"] = "other" });
        var dictionaries = new[] { other, phrases };
        var gate = SecondScalarGate.Build(phrases.Dict)!;
        Assert.IsFalse(gate.Allows("甲丙".AsSpan(), 0, '甲', '丙', 1));
        var union = StarterUnion.Build(dictionaries, gate);
        Assert.AreEqual("other", Opencc.SegmentReplaceForProcessorCount(
            "甲丙", dictionaries, union, preserveIds: false, processorCount: 1));
    }

    [TestMethod]
    public void ConcurrentPunctuationPlansShareFilterAndClearRebuildsIt()
    {
        var source = new DictionaryMaxlength { st_phrases = Slot(new() { ["甲乙"] = "old" }) };
        var cache = new ConversionPlanCache(() => source);
        var gates = new SecondScalarGate?[16];
        Parallel.For(0, gates.Length, i => gates[i] = GetGate(cache, punctuation: i % 2 == 0));
        Assert.IsNotNull(gates[0]);
        foreach (var gate in gates)
            Assert.AreSame(gates[0], gate);

        source.st_phrases = Slot(new() { ["甲丙"] = "new" });
        cache.Clear();
        Assert.AreNotSame(gates[0], GetGate(cache));
        Assert.AreSame(GetGate(cache), GetGate(cache, punctuation: true));
        Assert.IsTrue(GetGate(cache)!.Allows("甲丙".AsSpan(), 0, '甲', '丙', 1));
        Assert.IsNull(GetGate(cache, config: OpenccConfig.T2S));
    }

    [TestMethod]
    [DoNotParallelize]
    public void GlobalReplacementAndInstanceOverridesUseTheirOwnPhraseMaps()
    {
        var source = new DictionaryMaxlength
        {
            st_phrases = Slot(new() { ["甲乙"] = "old" }),
            jps_characters_rev = Slot(new() { ["旧"] = "舊" })
        };
        var appended = new Opencc(OpenccConfig.S2T, customBase: source,
            customDictSpecs: new[] { Spec(CustomDictMode.Append, new() { ["甲丙"] = "append" }) });
        var replaced = new Opencc(OpenccConfig.S2T, customBase: source,
            customDictSpecs: new[] { Spec(CustomDictMode.Override, new() { ["甲丁"] = "replace" }) });
        var global = new Opencc(OpenccConfig.S2T);
        var emptyFile = Path.GetTempFileName();

        try
        {
            var emptied = new Opencc(OpenccConfig.S2T, customBase: source,
                customDictSpecs: new[] { new CustomDictSpec
                {
                    Slot = DictSlot.STPhrases, Mode = CustomDictMode.Override, Paths = new[] { emptyFile }
                } });
            Opencc.UseCustomDictionary(source);
            var oldGate = GetGate(ConversionPlanCache.Current);
            Assert.IsNotNull(oldGate);
            Assert.AreEqual("old", global.Convert("甲乙"));

            Opencc.UseCustomDictionary(
                new DictionaryMaxlength { st_phrases = Slot(new() { ["甲丙"] = "global" }) });
            Assert.AreNotSame(oldGate, GetGate(ConversionPlanCache.Current));
            Assert.AreEqual("global", global.Convert("甲丙"));

            Opencc.UseDefaultDictionary();
            Assert.AreNotSame(oldGate, GetGate(ConversionPlanCache.Current));
            Assert.AreEqual("old。append", appended.Convert("甲乙。甲丙"));
            Assert.AreEqual("甲乙。replace", replaced.Convert("甲乙。甲丁"));
            Assert.AreEqual("甲乙", emptied.Convert("甲乙"));
        }
        finally
        {
            Opencc.UseDefaultDictionary();
            File.Delete(emptyFile);
        }
    }

    private static SecondScalarGate? GetGate(ConversionPlanCache cache, bool punctuation = false,
        OpenccConfig config = OpenccConfig.S2T)
    {
        SecondScalarGate? gate = null;
        cache.GetPlan(config, punctuation).ApplySegmentReplace("", (text, _, union, _) =>
        {
            gate = union.StPhraseGate;
            return text;
        }, false);
        return gate;
    }

    private static CustomDictSpec Spec(CustomDictMode mode, Dictionary<string, string> pairs) =>
        new() { Slot = DictSlot.STPhrases, Mode = mode, Pairs = pairs };

    private static DictWithMaxLength Slot(Dictionary<string, string> entries)
    {
        var lengths = entries.Keys.Select(key => key.Length).ToArray();
        return new DictWithMaxLength
        {
            Dict = entries,
            MinLength = lengths.Min(),
            MaxLength = lengths.Max(),
            LengthMask = lengths.Where(length => length <= 64).Aggregate(0UL, (mask, length) => mask | (1UL << (length - 1))),
            LongLengths = lengths.Where(length => length > 64).ToHashSet()
        };
    }
}
