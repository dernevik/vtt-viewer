# VTT Viewer baseline and next experiment

This historical audit describes the original demo. The current example uses synthetic lighting scenarios. See the [README](../README.md) for current commands and expected behavior.

The checkout at `43fc06f` contained the same runner, stylesheets and demo as the local `origin/main` reference at `b75c810`. The workspace commit added guidance, ignore rules and test scaffolding. No remote refresh or private samples were needed.

## What ran

The original PowerShell 7 runner stopped at the missing `C:\Scripts\VttTools\vtest-extract.xsl`. Before changing it, I compiled all four repository stylesheets with .NET XslCompiledTransform and ran the public demo through each path with XmlReader. I inspected the generated text, markup and intermediate XML.

| Original path | Observed on two fixtures with one case each |
|---|---|
| Direct HTML | Displayed fixture setup, case phases, state changes, counts, diagnostics and CAPL. All three comparisons showed the signal terminator as the name. The state change lost its title and repeated WAIT. |
| Direct Markdown | Included the state title and raw object identifiers. Indentation won the XPath selection over the literal, leaving all three comparison right sides blank. |
| Extractor and VTTX HTML | Kept case preparation and completion, including assignments, a wait and a variable. Skipped both fixture preparations. All 6 + 5 body operations became tag-only unknowns. The renderer showed those warnings but could no longer recover the details. |

A synthetic probe with a child fixture followed by a case rendered the case first in both HTML paths. A literal wait of 2 min became 2 ms in VTTX. A missing filter gave an empty direct listing and a VTTX notice without suggestions.

## What inspection found

- The old runner always required the extractor and a renderer, even for extraction alone. It never selected either direct transform. The referenced VTTX Markdown file is absent. The profile helper mixed an absolute script path with a relative one. Both old README profile examples embedded a newline in the namespace URI.
- Both direct stylesheets group fixture children by type. The extractor also groups cases before child fixtures. VTTX HTML displays nested fixture headings at a single level. Its two variables templates compete for the same match.
- The fixture contract specifies conflicting case rules. Direct paths use case-sensitive normalized titles, VTTX folds ASCII case. A tag-only fallback cannot satisfy the contract's claim of lossless extraction. Direct step fallbacks also cannot catch nodes excluded by parent selectors.
- DTDs, external resolution, XSLT scripts and document() are disabled in the runner. Markdown text is not generally escaped. Treat previews as untrusted. Output paths can collide across pipelines or sanitized filters.

## Changes and checks

The [README](../README.md) gives working commands. Repository-relative resolution, optional direct HTML, direct Markdown, extract-only mode and headless operation allow side-by-side testing. The runner stages output so a parse failure preserves the previous report. Direct HTML now labels fallback steps and reads simple terminal signal names. Markdown skips blank comparison text. VTTX preserves unfamiliar or missing units. Conversion from seconds still rounds to integer milliseconds.

I ran the updated public demo with PowerShell 7.7.1, including both HTML paths, Markdown, filters and the dot-sourced aliases. Direct HTML showed the expected signal names and Markdown retained 1, 0 and 0. [Synthetic checks](../tests/render.ps1) passed on Windows PowerShell 5.1 and PowerShell 7.7.1. They exercise nested extraction, filtering, step order, units, unknowns, HTML escaping, DTD rejection and retaining an existing report. No browser layout, automatic launch, Vector equivalence or real-world coverage was tested.

## Recommendation

Keep direct HTML as the comparison baseline. Prototype a small .NET console application with a restricted XmlReader, ordered in-memory fixture, case and step records, explicit unsupported nodes and an HTML encoder. Keep the prototype separate until it proves useful. There is no need to stabilize another exchange format yet.

| Option | Correctness and testing | Maintenance, effort and user experience |
|---|---|---|
| Repair direct XSLT | Broadest demo coverage. Test final reports for each format. | Lowest immediate effort and runs from checkout. Two sets of parsing rules can drift. |
| Complete VTTX | Independently test extraction and presentation. Recover discarded phases, order and operands first. | Substantial schema and template work plus a missing renderer. Intermediate files aid debugging but complicate routine use. |
| Ordered .NET model | Test interpretation separately from HTML and share it with future Markdown. Initially covers fewer operations. | Moderate prototype effort, substantial parity work. Requires build and distribution, with a possible single executable for users. |

## Next acceptance checks

1. Capture the ordering bug in a synthetic fixture. Require interleaved child fixtures and cases, preparation and completion to appear once in source order. Every unsupported operation must produce a visible warning at its position.
2. Compare the prototype with direct HTML. Require both demo fixtures, both cases, fixture setup, all 11 body positions accounted for, three correct signal comparisons, literal units and explicit unresolved references. Reject DTDs and escape markup. Keep the old paths until these checks pass.
3. Standardize filtering and output. Require duplicate matches exactly once, a clear miss with available titles, a selectable output path and identical bytes on repeat runs. Add Markdown from the same model after these HTML checks pass.
