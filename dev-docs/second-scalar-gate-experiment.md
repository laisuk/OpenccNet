# STPhrases second-scalar prefix filter

V1 was accepted for OpenccNetLib after correctness and performance validation. It ports the 128 KiB bitmap and hash mixing from Rust `opencc-fmmseg` commit `00d89aa678acdee261d260209d818796c2ecb063`. The C# version keeps UTF-16 FMM and the existing dictionaries. It checks eligible `STPhrases` probes at most once per input cursor and shares the immutable filter between punctuation variants in each conversion cache snapshot.

## Method

Compared baseline `010af50bd98f3b0d58476c292fb746686e89188a` with V1 in isolated Release builds on one Windows host. .NET 8.0.34 selected the library's `netstandard2.0` string lookup. .NET 10.0.16 selected its `net9.0` span lookup. The paired driver used the first one million UTF-16 code units from each local Hans and Hant literary sample. The runtime exposed one logical processor for serial conversion and four for parallel conversion.

Warm measurements used eight pairs per case, alternating baseline-first and V1-first order, with tiered compilation disabled for both builds. Short measurements batched 25,000 calls per sample. Cold measurements used eight pairs of fresh processes with default JIT settings. The first call included dictionary and plan initialization. The next call enabled punctuation in the same process. Managed allocation was measured process-wide per call. Throughput uses UTF-8 input bytes.

## Results

Each cell gives baseline → V1 median latency and throughput. Percentages are median paired latency changes.

| Mode | Config | .NET 8 · ms / MiB/s | .NET 10 · ms / MiB/s |
|---|---|---|---|
| Serial | S2T | 113.6 → 88.8 / 23.5 → 30.0 (−20.2%) | 117.7 → 95.5 / 22.6 → 27.9 (−18.8%) |
| Serial | S2TW | 127.1 → 98.4 / 21.0 → 27.1 (−22.2%) | 130.1 → 103.1 / 20.5 → 25.9 (−19.9%) |
| Serial | S2TWP | 148.8 → 124.5 / 17.9 → 21.4 (−16.3%) | 150.4 → 125.6 / 17.7 → 21.2 (−15.2%) |
| Serial | T2S control | 28.1 → 28.5 / 94.8 → 93.5 (+1.0%) | 25.8 → 26.0 / 103.5 → 102.6 (+3.0%) |
| Parallel | S2T | 34.2 → 28.3 / 77.9 → 94.1 (−16.8%) | 34.9 → 27.4 / 76.3 → 97.2 (−21.3%) |
| Parallel | S2TW | 45.8 → 35.3 / 58.2 → 75.4 (−19.8%) | 42.7 → 32.9 / 62.5 → 81.0 (−22.4%) |
| Parallel | S2TWP | 46.6 → 40.4 / 57.3 → 66.0 (−13.0%) | 47.3 → 40.0 / 56.3 → 66.6 (−14.6%) |
| Parallel | T2S control | 11.2 → 11.6 / 239.0 → 229.3 (+4.9%) | 9.9 → 9.7 / 270.0 → 273.4 (−1.0%) |

The .NET 8 S2T-family runs saved approximately 21 MiB per literary conversion in both modes. Warm allocation on .NET 10 was effectively unchanged.

| Short S2T input | .NET 8 · ns | .NET 10 · ns | Allocation change · .NET 8 / .NET 10 |
|---|---|---|---|
| Chinese | 1,023 → 876 (−17.3%) | 1,264 → 894 (−28.9%) | −480 / 0 B |
| Mixed | 507 → 436 (−14.7%) | 594 → 470 (−20.9%) | −128 / 0 B |
| ASCII | 206 → 208 (+1.2%) | 237 → 219 (−5.3%) | 0 / 0 B |
| Supplementary | 843 → 779 (−10.6%) | 991 → 847 (−13.5%) | −176 / 0 B |

First-use median latency went from 145.8 to 146.6 ms on .NET 8 and from 155.5 to 159.1 ms on .NET 10. The paired latency interquartile ranges crossed zero. First use added about 134 KiB and 128 KiB of managed allocation, respectively. The subsequent punctuation call went from 1.76 to 1.74 ms on .NET 8 and from 2.07 to 2.09 ms on .NET 10, with effectively flat allocations.

## Correctness and scope

All 32 baseline/V1 UTF-8 output comparisons matched byte for byte before timing. Outputs also matched across processor settings and runtimes, and the cold-call outputs matched in every pair. The full Release suite passed on .NET 8 and .NET 10 with 279 tests each. Focused regressions covered surrogate pairs, malformed UTF-16 and split-pair candidates, custom comparers, longest-match and dictionary priority, concurrent initialization, cache invalidation, and global and instance dictionary replacement.

The measurements cover one host, one literary sample per direction, and four short inputs. The 56-books corpus was omitted. T2S control drift reached about 5%, which limits interpretation of small latency differences. Cold first-call timing includes dictionary loading and JIT work, so it does not isolate bitmap construction time.
