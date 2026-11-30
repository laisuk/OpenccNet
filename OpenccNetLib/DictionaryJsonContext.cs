using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace OpenccNetLib
{
    [JsonSourceGenerationOptions(
        GenerationMode = JsonSourceGenerationMode.Metadata)]
    [JsonSerializable(typeof(DictionaryMaxlength))]
    [JsonSerializable(typeof(DictWithMaxLength))]
    internal partial class DictionaryJsonContext : JsonSerializerContext
    {
        internal static JsonTypeInfo<DictionaryMaxlength> StorageReadTypeInfo => StorageReadContract.TypeInfo;
        internal static JsonTypeInfo<DictionaryMaxlength> BuiltInReadTypeInfo => BuiltInReadContract.TypeInfo;

        private static class StorageReadContract
        {
            // A small external document can claim a large count for every slot.
            internal static readonly JsonTypeInfo<DictionaryMaxlength> TypeInfo = CreateStorageReadTypeInfo(4_096);
        }

        private static class BuiltInReadContract
        {
            internal static readonly JsonTypeInfo<DictionaryMaxlength> TypeInfo = CreateStorageReadTypeInfo(65_536);
        }

        private static JsonTypeInfo<DictionaryMaxlength> CreateStorageReadTypeInfo(int maximumHint)
        {
            var countConverter = new CapacityHintConverter(maximumHint);
            var options = new JsonSerializerOptions
            {
                TypeInfoResolver = Default.WithAddedModifier(typeInfo =>
                {
                    if (typeInfo.Type != typeof(DictWithMaxLength)) return;

                    foreach (var property in typeInfo.Properties)
                    {
                        switch (property.Name)
                        {
                            case nameof(OpenccNetLib.DictWithMaxLength.Count):
                                property.CustomConverter = countConverter;
                                property.Set = (value, count) =>
                                {
                                    var slot = (DictWithMaxLength)value;
                                    if (slot.JsonDictionaryCapacityHint >= 0)
                                        slot.JsonDictionaryCapacityHint = (int)count;
                                };
                                break;
                            case nameof(OpenccNetLib.DictWithMaxLength.Dict):
                                property.ObjectCreationHandling = JsonObjectCreationHandling.Populate;
                                // Supply an existing dictionary only for a usable Count-first hint.
                                // A null getter result lets the built-in converter replace Dict as usual.
                                property.Get = value =>
                                {
                                    var slot = (DictWithMaxLength)value;
                                    var hint = slot.JsonDictionaryCapacityHint;
                                    if (hint <= 0) return null;

                                    var dict = new Dictionary<string, string>(hint, StringComparer.Ordinal);
                                    slot.Dict = dict;
                                    slot.JsonDictionaryCapacityHint = -hint;
                                    return dict;
                                };
                                property.Set = (value, dict) =>
                                {
                                    var slot = (DictWithMaxLength)value;
                                    slot.Dict = (Dictionary<string, string>)dict;
                                    slot.JsonDictionaryCapacityHint = -1;
                                };
                                break;
                        }
                    }

                    typeInfo.OnDeserialized = value =>
                    {
                        var slot = (DictWithMaxLength)value;
                        // Release a disproportionate reservation after reading an overstated count.
                        if (slot.JsonDictionaryCapacityHint < -1 &&
                            slot.Dict.Count < -slot.JsonDictionaryCapacityHint / 2)
                            slot.Dict = new Dictionary<string, string>(slot.Dict, StringComparer.Ordinal);
                        slot.JsonDictionaryCapacityHint = 0;
                    };
                })
            };
            options.MakeReadOnly();
            return (JsonTypeInfo<DictionaryMaxlength>)options.GetTypeInfo(typeof(DictionaryMaxlength));
        }

        private sealed class CapacityHintConverter : JsonConverter<int>
        {
            private readonly int _maximumHint;

            internal CapacityHintConverter(int maximumHint) => _maximumHint = maximumHint;

            public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.Number &&
                    reader.TryGetInt32(out var hint) && hint > 0 && hint <= _maximumHint)
                    return hint;

                if ((reader.TokenType == JsonTokenType.StartArray || reader.TokenType == JsonTokenType.StartObject) &&
                    !reader.TrySkip())
                    throw new JsonException("Incomplete dictionary count.");
                return 0;
            }

            public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options) =>
                writer.WriteNumberValue(value);
        }
    }
}