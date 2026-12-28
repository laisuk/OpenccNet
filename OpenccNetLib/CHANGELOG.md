# Changelog

All notable changes to this project will be documented in this file.

This project adheres to [Semantic Versioning](https://semver.org/).

---

## [1.8.1] - Unreleased

### Performance

- Reduce unnecessary `STPhrases` lookups with a lazy 128 KiB second-scalar prefix filter shared by the punctuation
  variants of the Simplified-to-Traditional conversion round. See
  the [experiment report](../dev-docs/second-scalar-gate-experiment.md).

### Changed

- Updated dictionary data.
- Updated curated Unicode Compatibility mapping table.
- Enforce the single-scalar key and replacement contract for custom dictionary append and override operations in all 14
  character,
  punctuation, and character-variant slots, including Small Seal Script slots.
- Accept supplementary-plane scalars and identity mappings, preserve first-candidate selection, phrase-slot behavior,
  and dictionary precedence.
- Reject invalid custom keys or replacements with `ArgumentException` before applying the update batch or rebuilding
  metadata.
  Validation runs during dictionary ingestion, with zero additional work during conversion.

### Tests

- Added regression coverage for append and override operations, supplementary-plane keys and replacements, invalid
  scalar pairs,
  all designated slots, and dictionary and metadata preservation after rejected updates.
- Passed all 286 tests on both .NET 8 and .NET 10.

---

## [1.8.0] - 2026-12-11

### Added

- Added Small Seal Script conversion support with four new configurations:

    - `s2seal` — Simplified Chinese → Small Seal Script.
    - `t2seal` — Traditional Chinese → Small Seal Script.
    - `seal2s` — Small Seal Script → Simplified Chinese.
    - `seal2t` — Small Seal Script → Traditional Chinese.
- Added `SealCharacters`, `SealCharactersRev`, `SealVariants`, and `SealVariantsRev` dictionary slots, including support
  for custom dictionary append/override workflows.
- Added direct `S2Seal()`, `T2Seal()`, `Seal2S()`, and `Seal2T()` conversion APIs.

### Changed

- Added Unicode Compatibility mapping table entries.
- Updated conversion dictionary data.

### Fixed

- Preserve `DictionaryLib.FromDicts` compatibility with pre-1.8 text dictionary directories. A directory with
  none of the four Small Seal Script files starts with those slots empty. A partial set still fails validation.
- Correct the IntelliSense documentation for Small Seal Script dictionary directions and conversion diagnostics.
- Fixed exception masking in Office/EPUB conversion when ZIP
  finalization or resource cleanup fails after an earlier write
  failure, preserving the original exception and stack trace.
- Clarified stream ownership and made temporary-file cleanup
  best-effort to prevent cleanup failures from masking the
  original conversion error.
- Added fault-injection regression tests covering entry write
  failures, ZIP finalization, resource cleanup, and destination
  file protection.

### Security

- Updated `System.Formats.Cbor` from `8.0.0` to `8.0.2` to address the moderate-severity security
  vulnerability [GHSA-vmv3-wvjp-wqpj](https://github.com/advisories/GHSA-vmv3-wvjp-wqpj) (`NU1902`).
- Applied the patched dependency across both `netstandard2.0` and `net9.0` targets without changing the CBOR
  serialization format or public APIs.

### Dictionary storage

- Omit derived starter maps from JSON, Zstd JSON, and CBOR for eligible slots with `LengthMask` 1..3 and no
  `LongLengths`; restore them once during loading without changing the runtime API or conversion paths.
- Preserve longer phrase metadata and existing legacy null/empty repair semantics. New readers accept
  old artifacts; older readers are not guaranteed to accept slim artifacts.
- Regenerated the built-in dictionary artifacts; see [persistence validation](data/PERSISTENCE_VALIDATION.md)
  for sizes, UTF-16 policy caveats, and validation results.
- Write each dictionary slot's existing `Count` before `Dict` in JSON and Zstd JSON. During streaming reads,
  the source-generated serializer uses a bounded early count to pre-size the dictionary. Legacy files with
  a late or missing count still load with normal growth. Regenerated the bundled JSON and Zstd dictionaries
  with the new order while preserving the JSON schema, Zstd level 19, and frame content size.

### Performance

- On .NET 9 x64, pre-sizing eliminated all 13 `st_phrases` resizes during the embedded dictionary load,
  reducing managed allocations from 16.28 MiB to 11.75 MiB and retained managed memory from 11.36 MiB
  to 10.22 MiB. Median cold initialization increased from 145.86 ms to 150.42 ms in the same benchmark.
- Optimized font placeholder restoration during Office and EPUB document conversion.
- Replaced repeated whole-document string replacements with a single-pass restoration algorithm, avoiding quadratic
  performance degradation when processing documents containing numerous font declarations.
- Reduced unnecessary string allocations and repeated scans of XML/XHTML content.
- Preserved existing font declarations, placeholder formats, conversion behavior, and public APIs.
- Improved performance for font-heavy documents, particularly large EPUB files with thousands of font declarations.

### Tests

- Added regression coverage for font placeholder restoration, including known and unknown placeholders and non-recursive
  replacement behavior.

---

## [1.7.0] - 2026-09-18

### Removed

- Removed the retired `DictSlot.JPVariants` and `DictSlot.JPVariantsRev` enum members. Numeric values 16 and 17 remain
  intentionally unused; all surviving `DictSlot` numeric values are unchanged.
- Removed the `PeterO.Cbor` dependency and its transitive object-mapping/reflection requirements from dictionary CBOR
  serialization.

### Added

- Add the public `TextConverter(string text)` delegate and delegate-based overloads for `ConvertOfficeBytes`,
  `ConvertOfficeBytesAsync`, `ConvertOfficeFile`, and `ConvertOfficeFileAsync`, with both `OfficeFormat` and legacy
  string formats. Callers can compose normalization, `OpenCC` conversion, DeTofu, and custom text transformations;
  delegates must return a non-null string.
- Embed `dictionary_maxlength.zstd` in the OpenccNetLib assembly as the canonical lazy built-in dictionary, removing the
  default provider's dependency on `AppContext.BaseDirectory` and enabling ordinary conversion in filesystem-free hosts
  such as Blazor WebAssembly.
- Make `DictionaryLib.FromZstd(string)` public for loading an independent dictionary from an explicitly supplied
  external Zstd file.
- Add optional per-instance `DictionaryMaxlength` bases and custom dictionary specifications to both `Opencc`
  constructors, with an isolated conversion-plan cache that is not published process-wide.
- Add constructor-time frozen `Opencc` instances through the optional trailing `isFrozen` parameter and the read-only
  `IsFrozen` property. Frozen instances reject later configuration and IDS-preservation changes and use a private
  conversion-plan cache based on `DictionaryLib.Provider`; frozen custom-spec instances retain isolated custom
  dictionary state over that same stable base.
- Add per-instance custom dictionary support. Specifications are applied after an explicitly supplied base or an
  automatically selected base and use an isolated per-instance conversion-plan cache without modifying global dictionary
  state.
- Add `Opencc.WithCustomDictionary()` as a convenient way to create a new isolated converter using custom dictionary
  specifications while preserving the source converter's configuration and IDS-preservation setting.
- Support configuration switching on custom `Opencc` instances while retaining the same isolated custom dictionary
  snapshot and conversion-plan cache.
- Allow multiple `Opencc` instances with different custom dictionary specifications to operate independently, including
  alongside converters using the process-wide dictionary provider.

### Changed

- Refactor Office/EPUB package processing around a conversion-policy-independent `TextConverter` core. Existing
  `Opencc` overloads remain supported as convenience adapters for `text => converter.Convert(text, punctuation)`.
  Package entry selection, XLSX handling, font preservation, EPUB rules, validation, and the distinct in-memory byte and
  streaming file paths remain owned by `OfficeDocConverter`. Async overloads continue to wrap synchronous work in
  `Task.Run(...)`.
- Optimize and harden `OfficeDocConverter` package processing with precise, case-insensitive PPTX part selection for
  slides, notes, slide masters, slide layouts, comments, and comment authors; narrow XLSX worksheet conversion to
  `inlineStr` text nodes while leaving formulas and unrelated XML untouched; validate ZIP entry names before rebuilding
  archive entries; preserve EPUB `mimetype` ordering and storage requirements; and validate completed packages before
  publishing filesystem output.
- Collapse the unreleased `Opencc` constructor overloads into exactly two public forms—one accepting `string` and one
  accepting `OpenccConfig`—with shared parameter order `config, customBase = null, customDictSpecs = null,
  isPreserveIds = false, isFrozen = false`.
- Define constructor composition as `customBase ?? automaticBase`, followed by `customDictSpecs` when supplied. The
  ordinary mutable `(null, null)` case uses the shared process-wide cache without allocating a private cache; frozen
  instances retain their stable built-in base and private-cache behavior.
- Calls that passed `isPreserveIds` positionally, such as `new Opencc("s2t", true)`, must use the named form
  `new Opencc("s2t", isPreserveIds: true)` because the second parameter is now `customBase`.
- Load `DictionaryLib.Provider` and `DictionaryLib.New()` from the embedded Zstandard resource while preserving lazy,
  thread-safe singleton initialization and the established global provider-reset behavior of `New()`.
- Load the built-in CJK compatibility, curated Unicode compatibility, and DeTofu tables from assembly resources. Normal
  conversion, normalization, and display fallback no longer depend on deployed `dicts` files, including in
  filesystem-free hosts such as Blazor WebAssembly.
- Stop copying the four embedded built-in resources as package content while continuing to package the raw `OpenCC` text
  dictionaries required by explicit `DictionaryLib.FromDicts()` and dictionary-generation workflows.
- Share Zstandard stream decompression, JSON deserialization, and derived-metadata normalization across embedded,
  filesystem, and byte-array loading paths.
- Internalize the compatibility-ideograph and curated Unicode normalization implementation types. The supported public
  surface is now `Opencc.NormalizeCompat(...)`, `Opencc.NormalizeUnicodeCompat(...)`, and
  `Opencc.NormalizeCompatExtended(...)`.
- Remove the unreleased `NormalizeCompat(string, bool)` overload in favor of the named basic and extended methods.
- Update DeTofu table data and compact `CharactersTofu.txt` to the supported three-column format.
- Keep segmented conversion on the sequential path when the runtime reports one available processor, avoiding parallel
  chunk construction and `Parallel.For` overhead while preserving the existing multicore thresholds and output.
- Internalize `ConversionPlanCache`, `DictRefs`, and `StarterUnion`; these conversion-planning and acceleration types
  are implementation details and are no longer part of the public API surface.
- Centralize active dictionary provider and conversion-plan cache ownership in `ConversionPlanCache`.
- Keep `DictionaryLib.Provider` as the public built-in/default dictionary provider, independent of the currently active
  conversion dictionary.
- Simplify `Opencc.UseCustomDictionary()` and `Opencc.UseDefaultDictionary()` to switch the active provider directly
  through the internal conversion-plan cache.
- Consolidate internal conversion-plan lookup so `Opencc` uses a single `ConversionPlanCache.GetPlan()` path.
- Remove redundant `DictionaryLib` forwarding APIs for active-provider and plan-cache management.
- Route conversion-plan lookup through the converter instance: ordinary `Opencc` instances continue to use the shared
  process-wide cache, while instances constructed with custom dictionary specifications use their own isolated cache.
- Build per-instance custom dictionaries from a snapshot of the currently active provider, allowing application-level
  dictionary selection through `Opencc.UseCustomDictionary()` to remain the base for additional instance-local
  customizations.
- Preserve the shared-cache fast path for ordinary mutable `Opencc` instances. A private conversion-plan cache is
  created only when `customBase`, `customDictSpecs`, or `isFrozen` requires instance-local state.
- Migrate dictionary JSON and Zstd-JSON serialization to source-generated `System.Text.Json` metadata, improving
  trimming and NativeAOT compatibility while preserving existing dictionary formats and runtime metadata rebuilding.
- Migrate dictionary CBOR serialization from `PeterO.Cbor` object mapping to an explicit `System.Formats.Cbor`
  reader/writer implementation. The new codec avoids reflection-based CLR object mapping and is trimming- and
  NativeAOT-friendly.
- Preserve the established CBOR wire format when writing dictionaries, including the legacy `dict`, `maxLength`,
  `minLength`, `lengthMask`, `longLengths`, and `starterLenMask` field names. Precomputed lookup metadata remains
  serialized for longer phrase tables; eligible short-key slots omit starter maps and reconstruct them during loading.
- Make the new CBOR reader tolerant of both the established camelCase metadata field names and corresponding PascalCase
  variants, while continuing to ignore unknown additive fields for forward-compatible dictionary loading.
- Continue rebuilding missing CBOR-derived metadata when loading older, incomplete, or externally generated dictionary
  payloads, while reusing persisted `StarterLenMask` and length metadata when available.
- Update conversion dictionary data.

### Fixed

- Fixed built-in Zstd dictionary loading and conversion failing in NativeAOT applications when reflection-based JSON
  serialization is disabled.
- Removed CBOR trimming and NativeAOT analysis warnings caused by the reflection-capable `PeterO.Cbor` object-mapping
  implementation. CBOR dictionary loading and generation now use explicit `System.Formats.Cbor` encoding and decoding.

### Compatibility

- Code that directly referenced `CompatIdeographs` or the unreleased `NormalizeCompat(string, bool)` overload must
  migrate to the three named `Opencc.Normalize*` methods. These changes are source- and potentially binary-breaking for
  consumers of the prerelease API surface, but no released 1.7.0 package exposed the removed overload.
- Existing high-level dictionary and conversion APIs remain available through `DictionaryLib` and `Opencc`.
- `DictionaryLib.Provider` continues to expose the built-in default dictionary.
- `DictionaryLib.FromZstd(string)` loads an explicitly supplied external Zstd file and returns an independent dictionary
  without changing the active global dictionary provider or conversion-plan cache.
- Existing CBOR dictionary files generated by the previous `PeterO.Cbor` implementation remain readable by the new
  `System.Formats.Cbor` loader.
- Newly generated CBOR dictionaries retain the established legacy wire schema and remain readable by older
  PeterO.Cbor-based OpenccNetLib versions, preserving dictionary portability when users switch dictionary files between
  newer and older installations.
- `Opencc.UseCustomDictionary()` and `Opencc.UseDefaultDictionary()` retain their process-wide behavior; the new
  per-instance custom dictionary APIs do not modify that global state.
- Ordinary `Opencc` instances continue to share the process-wide conversion-plan cache and require no migration.
- Existing high-level `Opencc` and `DictionaryLib` APIs remain available, except that positional constructor use of
  `isPreserveIds` must migrate to the named argument `isPreserveIds:`.
- Code directly referencing the previously public `ConversionPlanCache`, `DictRefs`, or `StarterUnion` types must
  migrate to the supported high-level APIs.
- Remove the redundant `DictionaryLib.LoadJsonCompressed(string)` API; use `DictionaryLib.FromZstd(string)` to load
  external Zstandard-compressed dictionaries.

---

## [1.6.2] - 2026-08-15

### Added

- Added canonical custom-dictionary token parsing using `<slot>:<append|override>:<path>`. The public
  `CustomDictSpec.Parse(...)` API and CLI now share strict `DictSlot` validation, canonical naming, and active-slot
  enumeration. Numeric and unknown slots are rejected, while Windows and other colon-containing paths remain supported.
- Added a `net9.0` target asset for modern runtime optimizations while retaining `netstandard2.0` as the primary
  compatibility target and fallback. No existing target or public API was removed.
- Added differential and randomized splitter tests covering delimiters, inclusive and exclusive modes, IDS preservation,
  supplementary characters, and malformed UTF-16.
- Added tests verifying that built-in DeTofu maps return independent mutable clones and cannot modify the cached
  built-in mapping data used by static conversion.
- Added an optional punctuation argument to the direct conversion APIs for Traditional → Traditional regional
  configurations.
- Added `Opencc.NormalizeUnicodeCompat(...)` for curated Chinese Unicode compatibility normalization using the extended
  `Unicode_Compatibility.txt` mapping table. It normalizes Kangxi radicals, CJK radical variants, legacy Chinese glyph
  forms, compatibility punctuation, and known text-extraction artifacts while preserving unmapped text unchanged. The
  extended table uses a strict one-Unicode-scalar → one-Unicode-scalar mapping contract, rejects malformed or
  length-changing entries at load time, and is suitable for extracted text, including PDF text normalization, without
  implicitly applying the separate CJK Compatibility Ideograph mappings handled by `NormalizeCompat(...)`.

### Changed

- Refactored active conversion-state ownership into `ConversionPlanCache`. Provider changes now publish a complete
  provider-bound cache snapshot with one atomic reference exchange, and `Opencc` resolves plans directly from the active
  snapshot. Conversions already in progress may finish with the previous coherent state; subsequent calls, including
  calls through existing `Opencc` instances, use the replacement provider.
- Preserved the existing public v1.x `ConversionPlanCache` members and `DictionaryLib.PlanCache` property while moving
  global lifecycle coordination behind internal entry points. Tightened the README to describe observable provider and
  state-refresh behavior without promoting conversion-planning implementation types as application extension points.
- Extended `Opencc.NormalizeCompat(...)` with an optional `extended` argument. The default behavior remains unchanged;
  when enabled, CJK Compatibility Ideograph normalization and the curated scalar-preserving mappings used by
  `Opencc.NormalizeUnicodeCompat(...)` are applied together in a single normalization pass.
- Centralized extended Unicode compatibility normalization in `OpenccNetLib`, allowing CLI and PDF extraction paths to
  share the same built-in mapping implementation instead of maintaining separate normalization logic.
- Refactored extended Unicode compatibility mappings to use Unicode scalar-to-scalar storage and validation. Both source
  and target must contain exactly one valid Unicode scalar, malformed mapping rows now fail fast with line diagnostics,
  and length-changing rewrites are intentionally excluded from the normalization contract.
- Optimized `ConvertByUnionInto()` on .NET 9 and later with allocation-free alternate dictionary lookup directly from
  `ReadOnlySpan<char>`, substantially reducing temporary candidate-key allocations and improving conversion throughput.
- Optimized compatibility-ideograph normalization on .NET 9 and later with range-based candidate searches and lazy
  `StringBuilder` allocation. Inputs requiring no normalization now return the original string without allocation.
- Optimized non-IDS text splitting on .NET 9 and later with an adaptive delimiter search. Sparse text uses
  `SearchValues<char>`, while punctuation-heavy text retains the established bitset path to avoid regressions.
- Optimized IDS-preserving conversion on .NET 9 and later by detecting whether the input contains a recognized IDS
  operator. IDS-free input now uses the optimized non-IDS paths, while input containing IDS operators retains the
  established IDS-aware implementation.
- Reduced speculative splitter allocations by capping the initial range capacity on the sparse modern path.
- Refactored DeTofu lookup to use Unicode scalar keys and direct UTF-16 scanning, eliminating per-scalar substring and
  iterator allocations. Result construction is now deferred until the first replacement, and unchanged input returns the
  original string without allocation.
- Cached built-in DeTofu mapping data for static conversion while preserving independently mutable maps returned by
  `DeTofuMap.Builtin()`.
- Preserved malformed and unpaired-surrogate handling in DeTofu conversion.
- Preserved the established `netstandard2.0` conversion, normalization, splitter, and IDS-aware paths.
- Updated conversion dictionary data.
- Updated Unicode compatibility mapping data with additional curated punctuation and text-extraction artifact mappings,
  while preserving the scalar-to-scalar normalization contract.
- Refactored Office and EPUB conversion into two entry-by-entry ZIP processing paths. `ConvertOfficeBytes(...)` is a
  pure in-memory `byte[] → byte[]` API that uses `MemoryStream` and does not create temporary files or extraction
  directories. `ConvertOfficeFile(...)` now uses a separate streaming filesystem path and does not intentionally load
  the complete input or output package into a managed `byte[]`. Both paths materialize only selected XML/XHTML entries
  for conversion and stream non-target entry payloads into the rebuilt package. File output is written to a sibling
  temporary package, validated, and then published to the requested path. EPUB output preserves the required first,
  uncompressed `mimetype` entry.

---

## [1.6.1] - 2026-07-15

### Added

- Added direct Hong Kong phrase conversions: `t2hkp` / `OpenccConfig.T2Hkp` / `Opencc.T2Hkp(...)` and
  `hk2tp` / `OpenccConfig.Hk2Tp` / `Opencc.Hk2Tp(...)`.
- Added one-round `HkTriple` and `HkRevTriple` conversion plans shared with `s2hkp` and `hk2sp`.

- Added CJK Compatibility Ideograph normalization support.
    - New `CompatIdeographs` helper for built-in and custom compatibility ideograph normalization.
    - New `Opencc.NormalizeCompat(...)` convenience API for normalizing compatibility ideographs before `OpenCC`
      conversion.
    - New built-in mapping data loaded from `dicts/CJK_Compatibility_Ideographs.txt`.
    - Compatibility ideograph normalization is an optional pre-processing pass; DeTofu remains the optional
      post-processing display fallback.
- Added optional IDS preservation for `Opencc`.
    - New `IsPreserveIds` property.
    - New `GetPreserveIds()` and `SetPreserveIds(bool)` helper methods.
    - When enabled, complete Unicode IDS expressions such as `⿰氵漢` are preserved during conversion while surrounding
      text is still converted.
    - IDS preservation is disabled by default.

### Changed

- Update dictionary data.
- Hardened Office/EPUB conversion against corrupted ZIP/package output by validating rebuilt packages before success.
- Added explicit null/empty input validation for package bytes, paths, formats, and converter instances.
- Preserved underlying ZIP/package exceptions as inner exceptions on conversion failures.
- Made file output writes atomic to avoid partial files on failure.

---

## [1.6.0] - 2026-06-18

### Added

- Added forward regional phrase dictionary slots:
    - `DictSlot.TWVariantsPhrases` / `tw_variants_phrases` / `TWVariantsPhrases.txt`
    - `DictSlot.HKVariantsPhrases` / `hk_variants_phrases` / `HKVariantsPhrases.txt`
- Added direct Hong Kong phrase conversion configs and APIs:
    - `s2hkp` / `OpenccConfig.S2Hkp` / `Opencc.S2Hkp(...)`
    - `hk2sp` / `OpenccConfig.Hk2Sp` / `Opencc.Hk2Sp(...)`
- Added direct Hong Kong phrase dictionary slots:
    - `DictSlot.HKPhrases` / `hk_phrases` / `HKPhrases.txt`
    - `DictSlot.HKPhrasesRev` / `hk_phrases_rev` / `HKPhrasesRev.txt`
- Added `DictSlot.JPSCharactersRev` / `jps_characters_rev` / `JPShinjitaiCharactersRev.txt` for Traditional
  Kyujitai-to-Japanese Shinjitai character conversion.
- Added full loading, metadata normalization, JSON/CBOR/Zstd serialization, and custom dictionary append/override
  support for the new Taiwan, Hong Kong, and Japanese Shinjitai dictionary slots.
- Added DeTofu display-compatibility support for rare non-BMP CJK extension characters that may render as tofu boxes or
  missing glyphs on systems with incomplete font coverage.
- Added public DeTofu APIs:
    - `DeTofuLevel`
    - `DeTofu.ParseLevel(...)`
    - `DeTofu.Convert(...)`
    - `DeTofuMap.Builtin(...)`
    - `DeTofuMap.WithCustomPairs(...)`
    - `DeTofuMap.WithCustomFile(...)`
    - `DeTofuMap.Convert(...)`
    - `Opencc.DeTofu(...)`
    - `Opencc.DeTofuWithCustomFile(...)`
    - `Opencc.DeTofuWithCustomPairs(...)`
- Added support for built-in DeTofu mappings loaded from `dicts/TSCharactersTofu.txt`, with custom fallback files and
  custom pairs applied afterward so later mappings override earlier mappings for the same tofu-risk character.
- Added threshold-based DeTofu extension levels where `ExtB` means Extension B and above, `ExtC` means Extension C and
  above, and `ExtI` means Extension I only.
- Added tests covering strict loading, enum availability, Zstd provider hydration, JSON/CBOR field preservation, custom
  dictionary append/override behavior, direct `s2hkp` / `hk2sp` conversion, JP Shinjitai conversion topology, DeTofu
  fallback behavior, and phrase-before-character conversion ordering.

### Changed

- Updated Taiwan and Hong Kong forward regional variant conversion plans so phrase variant dictionaries are applied
  before character-level variant dictionaries:
    - `tw_variants_phrases` before `tw_variants`
    - `hk_variants_phrases` before `hk_variants`
- Refactored the `s2twp` conversion plan to match upstream `OpenCC`'s two-round chain:
    - round 1: Simplified Chinese to Traditional Chinese, including punctuation when enabled
    - round 2: Taiwan phrase and variant normalization using `tw_phrases`, `tw_variants_phrases`, and `tw_variants`
- Added direct Hong Kong phrase conversion plans:
    - `s2hkp`: round 1 Simplified-to-Traditional, round 2 `hk_phrases`, `hk_variants_phrases`, `hk_variants`
    - `hk2sp`: round 1 `hk_phrases_rev`, `hk_variants_rev_phrases`, `hk_variants_rev`, round 2 Traditional-to-Simplified
- Aligned the Japanese Shinjitai dictionary topology with upstream `OpenCC` commit `93ee7f7`.
- `JPShinjitaiCharacters.txt` is now the authoritative Japanese Shinjitai character mapping source, and
  `JPShinjitaiCharactersRev.txt` is the generated reverse dictionary used by `t2jp`.
- Updated Japanese conversion plans:
    - `t2jp` now uses only `jps_characters_rev`
    - `jp2t` now uses only `jps_phrases` + `jps_characters`
- Renamed internal conversion-plan union keys:
    - `TwVariantsOnly` → `TwVariantsPair`
    - `HkVariantsOnly` → `HkVariantsPair`
    - JP Shinjitai reverse conversion now uses `JpsCharactersRev`
    - JP Shinjitai phrase/character conversion now uses `JpsPair`
- Regenerated bundled `dictionary_maxlength.zstd`, JSON, and CBOR dictionary artifacts with the new Taiwan, Hong Kong,
  and Japanese Shinjitai slots included.

### Fixed

- Ensured missing `TWVariantsPhrases.txt`, `HKVariantsPhrases.txt`, `HKPhrases.txt`, `HKPhrasesRev.txt`, or
  `JPShinjitaiCharactersRev.txt` fails clearly during strict text dictionary loading.
- Preserved compatibility with older serialized dictionary payloads by normalizing missing new Taiwan and Hong Kong
  phrase-slot fields to empty dictionary slots during JSON/CBOR/Zstd deserialization.

### Removed

- Removed the superseded Japanese variant dictionaries from the active dictionary schema, bundled text dictionaries, and
  Japanese conversion plans.

### Breaking Changes

- Custom dictionary bundles, JSON packs, CBOR packs, and Zstd packs must include non-empty `jps_characters_rev` data.
- Custom dictionary users must regenerate JSON, CBOR, Zstd, and bundled dictionary artifacts using OpenccNet v1.6.0 (or
  later) DictGen to produce the new dictionary-slot schema.
- Existing custom bundles generated by older DictGen versions do not contain the new v1.6.0 slots (`TWVariantsPhrases`,
  `HKVariantsPhrases`, `HKPhrases`, `HKPhrasesRev`, `JpsCharactersRev`) and should be regenerated before use with
  OpenccNetLib v1.6.0 or later.

### Documentation

- Updated README custom dictionary guidance and slot tables to document the new Taiwan, Hong Kong, and Japanese
  Shinjitai slots.
- Documented that regional phrase slots are applied before character/regional variant slots.
- Added README and XML documentation for DeTofu usage, fallback file format
  (`tofu_char<TAB>fallback_char<TAB>extension`), custom override behavior, and the non-destructive preservation contract
  for unmapped characters.
- Added upgrade guidance for custom dictionary and serialized-bundle users affected by the v1.6.0 JP dictionary schema
  change.

---

## [1.5.1] - 2026-05-25

### Added

- Added flexible custom dictionary loading support for `DictionaryLib.FromDicts()` and related APIs.
- Added public `DictSlot` enum for strongly typed custom dictionary slot selection.
- Added append mode (`appends`) for loading custom user/company dictionaries on top of existing `OpenCC` dictionary
  slots.
- Added override mode (`overrides`) for fully replacing individual `OpenCC` dictionary slots with custom dictionary
  files.
- Added post-load custom dictionary customization through `DictionaryLib.WithCustomDicts()`.
- Added public `CustomDictSpec` and `CustomDictMode` APIs for strongly typed post-load dictionary customization.
- Added support for applying custom dictionary files (`Paths`) and in-memory dictionary pairs (`Pairs`) to existing
  dictionary instances.
- Added support for sequential custom dictionary layering:
    - files applied in array order
    - in-memory pairs applied after files
    - later entries overwrite earlier duplicate keys
- Added support for post-load append and override customization on dictionaries loaded from:
    - default built-in dictionaries
    - Zstd dictionaries
    - CBOR dictionaries
    - JSON dictionaries
    - pure file-based dictionaries created through `FromDicts()`
- Added strict dictionary slot validation to preserve the `OpenCC` lexicon contract and prevent unsupported custom
  slots.
- Added custom dictionary tests covering:
    - append mode
    - override mode
    - file + in-memory pair precedence
    - conversion behavior
    - metadata rebuilding
    - invalid slot rejection
    - empty specification rejection
- Added optional `DictionaryMaxlength dictionary = null` parameters to dictionary serialization helpers:
  `SerializeToJson()`, `SerializeToJsonUnescaped()`, `SaveCbor()`, `ToCborBytes()`, and `SaveJsonCompressed()`.

### Changed

- Refactored `DictionaryLib.FromJson()` to preserve original exception types instead of wrapping all failures in
  `InvalidOperationException`.
- Refactored dictionary serialization helpers so callers can serialize an already loaded or customized
  `DictionaryMaxlength` instance without reloading from the default text dictionaries.
- Refactored custom dictionary `overrides` and `appends` keys from string slot names to strongly typed `DictSlot`
  values before `v1.5.1-beta1` publication, so no published API compatibility is broken.
- Refactored custom dictionary infrastructure to reuse the same normalization and metadata rebuilding pipeline across
  both file-level (`FromDicts`) and post-load (`WithCustomDicts`) customization workflows.
- Refactored post-load customization so custom dictionary layering remains fully compatible with future
  `StarterUnion` / `UnionCache` acceleration structures.
- `FromJson()` now behaves consistently with `FromCbor()` for file loading and error handling.
- `FromJson()` and the internal Zstd loader now support both absolute paths and paths relative to
  `AppContext.BaseDirectory`.
- Missing external JSON/CBOR dictionary files can now be cleanly detected via `FileNotFoundException`, allowing
  applications to safely fall back to the embedded default Zstd dictionaries.
- Corrupted or invalid JSON/CBOR payloads now surface their real exceptions directly instead of being silently wrapped,
  making custom dictionary validation and debugging clearer for advanced users.
- Improved XML documentation across `DictionaryLib`, including dictionary metadata, custom dictionary loading, post-load
  customization, serialization overloads, path handling, exception contracts, and normalization behavior.
- Custom dictionary loading now fully complies with the existing `OpenCC` dictionary slot structure instead of
  introducing
  generic dynamic dictionary slots, keeping `DictionaryMaxlength`, `DictRefs`, and future acceleration structures
  stable.
- Reused the existing centralized dictionary normalization and metadata rebuilding pipeline to keep appended and
  overridden dictionaries fully compatible with the current `StarterUnion` / `UnionCache` acceleration system.
- Update and optimize dictionary data.

---

## [1.5.0] - 2026-05-07

### Changed

* Update dictionary data.
* `.zsd` is now the **single source of truth** for dictionary data in this version.
* Prebuilt `.cbor` / `.json` dictionary files are no longer included in the NuGet package.
* `.cbor` / `.json` formats are now intended for **advanced and custom dictionary workflows**.
* Users can generate `.cbor` / `.json` via the `openccnet dictgen` CLI, or download them from the `/data/` directory in
  the repository.
* Public APIs for CBOR/JSON dictionary loading remain **unchanged and fully backward compatible**.
* All existing GUI applications continue to work **without any changes or impact**.

### Fixed

* Made `OfficeDocConverter.SupportedFormats` read-only so downstream code cannot mutate the global supported-format list
  at runtime. `IsSupportedFormat()` still performs case-insensitive validation.
* Changed `DictionaryLib.PlanCache` from a mutable public field to a get-only public property backed by an internal
  cache field, preserving read access while preventing external replacement with a null or inconsistent cache.
* Updated async Office/EPUB conversion documentation to accurately describe cancellation behavior. Cancellation is
  honored before the background conversion task starts; once the synchronous conversion is running, it continues to
  completion.
* Added explicit pre-start cancellation checks to `ConvertOfficeBytesAsync()` and `ConvertOfficeFileAsync()` overloads.

### Documentation

* Added missing XML `<param>` and `<returns>` documentation for public conversion helpers such as `S2Tw()`,
  `S2Twp()`, `S2Hk()`, `T2Hk()`, `Jp2T()`, `St()`, and `Ts()`.
* Added XML documentation for `DictionaryMaxlength` and all existing snake_case dictionary properties.
* Clarified that `DictionaryMaxlength` is a mutable DTO for built-in/custom dictionary data, and that its snake_case
  property names are intentional public API for compatibility with the OpenccNet ecosystem.

---

## [1.4.2] - 2026-04-08

### Changed

- Micro-optimization of `DictionaryLib` and `OpenCC::ConvertByUnion` for improved throughput.
- Updated bundled dictionary data.
- No behavior changes; core conversion results remain identical.

* This is the **last version that includes prebuilt dictionary data** (`dictionary_maxlength.cbor` / `.json`) in the
  NuGet package.
* Starting from the next major version, `.zsd` will become the **single source of truth** for dictionary data.
* The `.cbor` / `.json` formats are primarily intended for **advanced and custom dictionary workflows**.
* Users can generate these formats using the `openccnet dictgen` CLI, or download them from the `/data/` directory in
  the repository if needed.
* Public APIs for loading CBOR/JSON dictionaries remain **unchanged and fully backward compatible**.

### Fixed

- Fixed `XLSX` conversion to process worksheet inline strings (`t="inlineStr"`), ensuring correct handling of hybrid
  workbooks containing both `shared strings` and `inline strings`.

### Notes

- This change prepares for a cleaner and more maintainable dictionary pipeline.
- The next major version (planned **1.5.0**) may fully transition to CLI-generated dictionary assets and remove bundled
  data.

---

## [1.4.1] - 2026-01-25

### Changed

- `OpenccConfig` is now the single source of truth for internal `Opencc` configuration
- Added `ToCanonicalName()` for the `OpenccConfig` enum
- Improved and aligned XML documentation with the current dictionary provider and plan cache architecture
- Update `OpenCC` dictionary to version v1.2.0

## [1.4.0] - 2025-12-16

### 🆕 What's New in v1.4.0

- Added OfficeHelper for Office/Epub document conversion.

- **Added `OfficeFormat` enum**  
  Strongly typed format selection for safer, cleaner API usage.

- **Added enum-based overloads**
    - `ConvertOfficeBytes(byte[], OfficeFormat, …)`
    - `ConvertOfficeBytesAsync(byte[], OfficeFormat, …)`
    - `ConvertOfficeFile(string, string, OfficeFormat, …)`
    - `ConvertOfficeFileAsync(string, string, OfficeFormat, …)`

- **String format overloads retained for compatibility**  
  (`"docx"`, `"xlsx"`, `"epub"`, etc.)  
  No breaking changes.

- **Internal refactor**
    - Core engine now switches on `OfficeFormat`
    - Cleaner logic
    - Better performance
    - Safer against typo bugs
    - Easier to maintain

### Added

- **SerializeToJsonUnescaped ()**:  
  New method in `DictionaryLib` that writes JSON with unescaped Unicode characters, producing fully human-readable
  output.  
  Supplementary-plane CJK characters (e.g. Extension B–H) are now properly restored via automatic surrogate-pair
  decoding.  
  The resulting file is emitted as **UTF-8 without BOM** for maximum cross-platform compatibility.

- **DecodeJsonSurrogatePairs ()** (internal helper):  
  Detects and converts escaped UTF-16 surrogate pairs (e.g. `\uD841\uDDE3`) back into their real UTF-8 code points.  
  Used internally by `SerializeToJsonUnescaped()`.

- **`--unescape` flag for `dictgen` CLI**:  
  Allows generating JSON dictionaries in unescaped form  
  (`openccnet dictgen -f json --unescape`), improving readability of multilingual lexicons.

### Changed

- **Removed `maxWordLength` parameters across the conversion pipeline**:  
  All dictionary-length logic has been consolidated into `StarterUnion.GlobalCap`,  
  eliminating redundant length parameters from `ConvertByUnion`, `DictRefs.Round`, and `ApplySegmentReplace`.  
  This simplifies the API surface, improves maintainability, and unifies all key-length constraints under the
  `StarterUnion` metadata model.

- **Moved `OpenccConfig` enum to the `OpenccNetLib` namespace (top-level)**:  
  The enum was previously nested inside the `Opencc` class.  
  Moving it to the namespace root makes it a first-class public API type, improving discoverability, IntelliSense
  usability, and alignment with .NET library design guidelines.  
  This change is fully backward compatible because all string-based configuration APIs remain unchanged.

- **Refactored `ApplySegmentReplace` delegate**:  
  The primary overload now uses  
  `Func<string, DictWithMaxLength[], StarterUnion, string>`  
  (no `maxLen` parameter).  
  A legacy overload is retained for compatibility and internally forwards `union.GlobalCap`.

- **Internal documentation and XML comments improved**, especially around:
    - surrogate-pair restoration and UTF-8 encoding rules
    - `StarterUnion` metadata behavior
    - key-length gating, mask ranges (1–64), and handling of long keys (≥64)

- **Optimized FromDicts ()** in handling missing or optional dictionary files.

### Notes

- This refactor does **not** change external behavior.  
  All existing conversions produce identical results, with reduced internal complexity and improved performance.
- Custom dictionaries containing long keys (≥64 UTF-16 units), such as poems or 長句文言文, are still fully supported.
- Default behavior (`SerializeToJson`) remains unchanged and continues producing fully escaped JSON for strict parsers.
- `SerializeToJsonUnescaped()` output can still be deserialized safely by `System.Text.Json` and other compliant JSON
  libraries.

### Migration Note (for `SetConfig(OpenccConfig)` users)

The `OpenccConfig` enum has been moved out of the `Opencc` class into the top-level `OpenccNetLib` namespace.

This affects only code calling:

```csharp
opencc.SetConfig(Opencc.OpenccConfig.S2T);   // Old style
```

The method signature is unchanged, but the enum must now be referenced without the `Opencc.` prefix:

```csharp
opencc.SetConfig(OpenccConfig.S2T);          // New, recommended
```

No other public APIs are affected.  
The new constructor `Opencc(OpenccConfig)` did not exist in previous versions, so this relocation does **not** break any
existing constructor usage.

---

## [1.3.1] - 2025-10-28

### Summary

Maintenance release identical to **v1.3.0**, focused on improving developer experience.

### Added

- **XML Documentation**:  
  The NuGet package now includes `OpenccNetLib.xml`, enabling full IntelliSense support in Visual Studio, Rider, and VS
  Code.  
  Users can now view `summary`, `param`, and `returns` information when hovering over APIs such as `Opencc.Convert()`.

### Changed

- Updated `.csproj` with `<GenerateDocumentationFile>true</GenerateDocumentationFile>` and cleaned up redundant manual
  packing rules.
- Retained all symbols and source link support for debugging consistency.

### Notes

- Functionality and performance remain unchanged from **v1.3.0**.
- `.snupkg` symbol package still provided for source-level debugging.

---

## [1.3.0] – 2025-10-20

### Added

- **Global static `PlanCache` architecture**
    - Introduced `DictionaryLib.PlanCache`, a global, thread-safe cache of precomputed `DictRefs` and `ConversionPlan`
      instances.
    - Uses a lazy provider delegate `(() => DefaultLib.Value)` to avoid redundant initialization and enable instant
      reuse across all `Opencc` instances.
    - Fully compatible with **.NET Standard 2.0**; avoids modern language features for broad runtime support.

- **Custom dictionary override APIs**
    - Added `DictionaryLib.UseCustomDictionary(DictionaryMaxlength)` — allows applications to preload a custom
      dictionary at startup without altering the default lazy loader.
    - Added `DictionaryLib.UseDictionaryFromPath(string)` and `UseDictionaryFromJsonString(string)` helpers to load user
      dictionaries from CBOR/JSON sources.
    - Added `DictionaryLib.SetDictionaryProvider(Func<DictionaryMaxlength>)` and its non-delegate overload
      `SetDictionaryProvider(DictionaryMaxlength)` for flexible runtime switching.
    - All methods automatically rebuild the `PlanCache` and clear cached plans to ensure consistency.

- **Warmup control for long-running apps**
    - `Opencc.Warmup()` now supports optional pre-execution JIT and plan preloading.
    - GUI and service applications can call it once at startup to reduce first-use latency;  
      console tools (single-shot conversions) remain fast without it.

### Changed

- Replaced per-round `RoundKey` caching with a simplified `UnionKey`-based slot cache for `StarterUnion`.
- `ConversionPlanCache` now uses predefined semantic slots (`UnionKey`) shared across all configurations, improving
  readability, maintainability, and alignment with the OpenccJava architecture.
- Simplified `GetOrAddUnionFor()` and removed lambda captures for **.NET Standard 2.0** compatibility.
- Converted all dictionary collections from `List<DictWithMaxLength>` to fixed `DictWithMaxLength[]` arrays for improved
  cache locality, zero heap resizing, and reduced GC pressure.
- `DictRefs` now stores dictionaries in array form and caches per-round `MaxLength` values for faster filtering.
- **Astral-safe starter gating:** implemented `StarterUnion.GetAt(c0, c1, hasSecond, …)` which
    - Detects surrogate pairs and reports `starterUnits` (1 for BMP, 2 for valid pairs).
    - Clears `len == 1` bits in the length mask for non-BMP starters.
    - Exposes `hasStarter`, `cap`, `mask`, and `minLen` in one inlined call.
- **Dense-table union from pre-computed masks:**
    - Added `BuildFromStarterMasks()` to construct `StarterUnion` directly from each dictionary’s `StarterLenMask`
      instead of rescanning all keys, cutting dictionary-build time by **~10 ms** for large lexicons.
    - Each starter bucket uses the first UTF-16 unit (`c0`) as index; surrogate pairs share their high-surrogate bucket
      (safe for current `OpenCC` data where astral keys are single scalars).
- Hot loop tightened:
    - Switched from `Get(char, …)` to `GetAt(…)` and clamped the search lower bound to  
      `max(minLen, starterUnits)` so astral starters never probe `len == 1`.
    - Added pre-computed `IsHs[]` / `IsLs[]` lookup tables (U+D800–DBFF / U+DC00–DFFF) to remove per-iteration range
      checks.
- Introduced **per-dictionary length-mask gating** (`SupportsLength`) for `DictWithMaxLength`, enabling fast O (1)
  filtering of irrelevant key lengths and reducing allocations.
- Added automatic `RebuildAllLengthMetadata()` after CBOR deserialization (`FromCbor`) to restore  
  `MinLength`, `MaxLength`, and `LengthMask`.
- Rewrote `ConvertBy()` for clarity and C# 7.3 safety:
    - Removed C# 8 syntax (`??=`, static locals).
    - Simplified logic used by `zhoCheck()` to handle only fixed-length (1 or 2) lookups.
- Retained original bit-level `IsDelimiter()` logic for optimal .NET Standard 2.0 performance.
- Simplified bit-scan helpers: replaced `BitOperations` dependency with compact inlined loops  
  (`LowestLen()` / `HighestLen()`) — faster for small masks and fully portable to older runtimes.
- Simplified initialization logic: `Opencc` now references the global `DictionaryLib.PlanCache` instead of per-instance
  caches, eliminating redundant plan construction.
- `InitializeLazyLoaders()` retained for internal use; now invoked only by `Warmup()` or explicit custom dictionary
  setup.
- Updated `Warmup()` XML documentation to clarify that CLI tools do **not** need it.
- Minor tuning to XML docs throughout for clarity, cross-references, and C# 7.3 compliance.

### Fixed

- Corrected an issue in `ConvertByUnion()` where longer phrase matches were truncated (`len` incorrectly taken from
  `step`), restoring full conversions such as “切换 → 切換” and “转换 → 轉換”.
- Verified astral / non-BMP starter behavior and confirmed parity with the Rust `opencc-fmmseg` implementation.
- Fixed a packaging issue in v1.2.0 where the third-party `dicts\LICENSE` file was copied as a **folder** instead of a
  file, causing MSBuild copy errors (`MSB3024`) in some user builds.
    - Starting with **v1.2.1**, the file is now named **`LICENSE.txt`**, ensuring a clean and unambiguous layout.
    - The change is fully backward compatible:  
      existing `dicts\LICENSE\` folders from older builds can safely coexist with the new `dicts\LICENSE.txt` file.  
      Users may delete the old folder manually or simply run `dotnet clean` / `dotnet restore` to refresh their outputs.
    - The new layout guarantees correct packaging and publishing for all future builds.
- Ensured that plan cache reuse persists across batch conversions in `OpenccNetLibGui`;  
  subsequent conversions in the same session now execute at full speed with zero re-initialization cost.
- Corrected edge cases where custom dictionary reloads did not clear plan unions.

### Performance

- **🏁 Major Speedup (>50%) on S2T Conversions**
    - Pre-chunked `SplitRanges` drastically reduced thread scheduling and work-stealing overhead.
    - Large inputs are now split into balanced `Chunk` batches (128–512 ranges) for highly efficient parallel execution.
    - `Parallel.For` workers now process contiguous slices with near-perfect load balancing and hot cache locality.
- **💾 Slightly higher memory footprint (+3 MB, ~3–4%)**
    - Per-chunk `StringBuilder` buffers are short-lived (Gen 0) and safely amortized.
    - The trade-off yields significantly higher throughput and no Gen 2 GC pressure.
- **🚀 Benchmark Results (S2T):**
    - 1M characters: **21 ms** (≈ **47 M chars/s**, ~95 MB/s) on Intel i5-13400.
    - Throughput improvement over v1.1.x: **+52%** faster end-to-end conversion.
- **⚙️ Additional optimizations**
    - Smarter parallel thresholds (`textLength > 100k` or `splitRanges.Count > 1000`).
    - Global `StringBuilder` reuse (+6.8% capacity headroom) for .NET Standard 2.0 efficiency.
    - Per-thread builders pre-sized via `ch.EstChars`, reducing dynamic growth and GC activity.
- **Persistent global cache**: once loaded, dictionary and plan data remain hot-resident across all conversions.
- **Instant reuse** in GUI and service scenarios — no rebuilds between text-box conversions or batch runs.
- **Consistent sub-40 ms conversions** for 3 M-character texts on Intel i5-13400 (after first warmup).
- **Zero GC churn** in steady state; all per-round objects are reused.

### Deprecated

- `StarterUnion.Get(char, out cap, out mask)` and  
  `Get(char, out cap, out mask, out minLen)` are marked **[Obsolete\]**.  
  They remain thin shims for compatibility; conversion loops now use `GetAt()`.
- Per-instance `_planCache` fields inside `Opencc` are now obsolete.  
  Use the global `DictionaryLib.PlanCache` for all conversions.

### Docs

- Updated XML documentation across `ConversionPlanCache`, `DictRefs`, `DictWithMaxLength`, and `StarterUnion` to
  describe:
    - The new array-based caching model.
    - Astral-safe `GetAt()` behavior and surrogate-pair gating.
    - `BuildFromStarterMasks()` usage and performance advantages.
    - The loop-based `LowestLen()` / `HighestLen()` bit-scan helpers.
    - Per-dictionary length-mask (`SupportsLength`) behavior.
    - Simplified, C# 7.3-compatible `ConvertBy()` implementation.
- Added full XML documentation for:
    - `Chunk` struct and `BuildChunks()` helper, describing its load-balancing strategy.
    - `SegmentReplace()` method, explaining pre-chunked parallel processing and `.NET Standard 2.0` `StringBuilder`
      reuse.
- Added/updated XML documentation for:
    - `DictionaryLib.PlanCache`
    - `SetDictionaryProvider()` overloads
    - `UseCustomDictionary()` and related helpers
    - `Opencc.Warmup()` behavior and GUI vs. CLI recommendations
- All public API comments standardized for **.NET Standard 2.0** syntax (no `init`, pattern matching, or modern nullable
  references).

---

This version marks **the completion of the caching redesign** — a stable, high-performance foundation where `PlanCache`,
dictionary providers, and warmup behavior are unified, thread-safe, and runtime-configurable.

---

## [1.2.0] - 2025-09-30

### Added

- `StarterUnion` now precomputes per-starter **minLen**, in addition to cap and mask, enabling faster clamping of
  candidate lengths.
- Plan/union caching (`ConversionPlanCache`) for reduced allocations across repeated conversions.

### Changed

- Optimized `zhoCheck()` with max char scan length.
- Updated bundled dictionaries.
- Corrected longest-match logic: single-grapheme fast path is only taken when no longer candidate exists.
- Conversion is now surrogate-aware and astral-safe in `.NET Standard 2.0`.
- **Delimiter handling**: replaced `HashSet<char>` with a precomputed bitset table, yielding constant-time O (1) lookups
  and faster segmentation in hot loops.

### Removed

- Legacy `StarterCapTextElem` and `BuildStarterIndex()` path (redundant since union-based lookup).
- Redundant dictionary hydration steps during load, lowering initialization overhead.
- `DelimiterMode.Minimal` and `DelimiterMode.Normal`, leaving only the `Full` mode used in practice.

### Performance

- Significant allocation and throughput improvements:
    - Up to ~4.3× faster on short inputs compared to v1.0.3.
    - ~70% less allocation across all input sizes.
    - Large-text segmentation (e.g. 3M chars) now ~76–120 ms vs 120–150 ms in prior versions.
- Avalonia GUI memory footprint reduced (~250 MB vs ~400 MB in prior versions).

---

## [1.1.0] — 2025-08-18

### 🚀 Performance

- Massive throughput & allocation reductions in `ConvertBy()` compared to 1.0.3:
    - 100 chars: **10.79 µs → 2.51 µs** (**4.30× faster**), **21.20 KB → 5.08 KB** (**−76.0%**)
    - 1,000 chars: **169.58 µs → 44.25 µs** (**3.83× faster**), **229.43 KB → 68.32 KB** (**−70.2%**)
    - 10,000 chars: **472.20 µs → 282.25 µs** (**1.67× faster**), **1.99 MB → 659.89 KB** (**−67.6%**)
    - 100,000 chars: **8.57 ms → 6.19 ms** (**1.38× faster**), **21.72 MB → ~6.80 MB** (**−68.7%**)
    - 1,000,000 chars: **88.61 ms → 56.29 ms** (**1.57× faster**), **225.30 MB → ~68.4 MB** (**−69.7%**)

### ✨ Highlights

- **Non-BMP aware**: indexing & lookup now handle astral characters (surrogate pairs, emoji) correctly.
- **Starter caps**: O (1) per-starter **UTF-16 cap array** + **64-bit length bitmap** to skip impossible probe lengths.
- **Single-grapheme fast path**: probes 1- or 2-unit keys first (covers `st_characters` / `ts_characters`) with at most
  one tiny allocation.
- **.NET Standard 2.0 safe**: surrogate-aware emit path (no `Append(ReadOnlySpan<char>)`).

### 🛠 Changed

- Upgraded dependency: **OpenccNetLib** → `v1.0.4-preview`.
- Dictionary index now persists a sparse **`StarterCapTextElem`** (`Dictionary<string, byte>`, key = first text element)
  and hydrates runtime arrays on load.

### 🧰 Fixed

- `zhoCheck()` correctly handles **non-BMP** characters.
- `OfficeDocConvert()` adds **Zip Slip** protection for safe extraction of Office/EPUB archives.

### 🔄 Compatibility

- **No breaking API changes.**
- Existing serialized dictionaries still work; if `StarterCapTextElem` is missing it is derived from `Dict` at build
  time.
- `MaxLength` remains in **UTF-16 units**.

### 📈 Benchmark Notes

- BenchmarkDotNet 0.15.2, .NET 9.0.8, Windows 11, X64 RyuJIT AVX2.
- IterationCount=10, WarmupCount=1.

### 🧪 Technical Notes — Why the Speed Jump Was So Big

This release’s performance leap comes from **multi-layered optimizations**, not just allocation trimming:

1. **Lookup Layer**

    - Added **StarterCaps** array and **64-bit probe masks** per starter char to skip impossible lengths instantly.
    - Astral-aware indexing means surrogate pairs and emoji are matched in a single logical lookup.
    - Shared `StarterUnion` objects across plans with identical round layouts.

2. **Matching Loop**

    - **Fast path** for the most common keys (1–2 UTF-16 units) removes almost all redundant probing for
      `st_characters` /
      `ts_characters`.
    - Eliminated substring allocations during probes; everything operates directly on char spans.

3. **Dictionary Plan Caching**

    - `ConversionPlanCache` + `RoundKey` hashing ensures a `(config, punctuation)` plan is built once and reused,
      instead of rebuilding `DictRefs` and unions on every call.

4. **Runtime Memory Behavior**

    - Buffer reuse and fewer intermediate collections keep memory stable.
    - GUI idle footprint dropped from ~400 MB to ~250 MB due to fewer temp allocations in repeated conversions.

5. **Compatibility & Safety**

    - Kept `.NET Standard 2.0` surrogate-safe emit path for broad compatibility.
    - Strengthened archive handling with **Zip Slip** prevention without hurting throughput.

---

## [1.0.3] - 2025-07-29

### Changed

#### OpenccNetLib v1.0.3

A major performance-focused and developer-experience update for the OpenCC-based Chinese text conversion library.

✅ **Highlights**:

- 🧵 New parallel segment processing engine for large-scale text conversion
- ⚡ Optimized `StringBuilder` usage with smart preallocation (up to 20% faster in benchmarks)
- ➗ Inclusive splitting improves dictionary lookup performance with fewer overhead calls
- 🧠 Memory allocation and GC pressure now scale linearly and predictably
- 🔁 Unified string joining logic — no more `string.Concat` bottlenecks
- 🔥 Consistently fast warm and cold starts in both CLI and GUI environments

🔧 **API Enhancements**:

- Added `SetConfig(OpenccConfig)` enum-based overload for safer, IntelliSense-friendly config switching
- Added `TryParseConfig(string, out OpenccConfig)` for converting from string to typed enum
- Existing public `Config` property preserved for backward compatibility (validated with fallback and `GetLastError()`)
- Improved internal `GetDictRefs()` logic with structured round grouping

📦 Compatible with **.NET Standard 2.0+**

🧪 Benchmark Results:

- 1M character input processed in ~88 ms with 225 MB allocated — ~3% faster than v1.0.2

🔗 Project: https://github.com/laisuk/OpenccNet

---

## [1.0.2] - 2025-07-08

### OpenccNetLib v1.0.2

High-performance .NET Standard library for OpenCC-style Chinese conversion, featuring dictionary-based segment
replacement and optimized for both CLI and GUI use.

### What's New in 1.0.2:

- Improved performance with thread-local `StringBuilder` caching
- Reduced memory usage via `ArrayPool<char>` for dictionary keys
- Adaptive parallelization for large text inputs
- Preloaded dictionary round-lists for faster first-time conversion
- Enhanced UTF-8 range heuristics for Chinese code detection
- Internal refactoring for GC and allocation efficiency

📦 Compatible with .NET Standard 2.0+

---

## [1.0.1] - 2025-06-18

### Changed

- Added functions to get, set, and validate conversion `Config`

---

## [1.0.0] - 2025-05-25

### Added

- First official release of `OpenccNetLib` to NuGet
