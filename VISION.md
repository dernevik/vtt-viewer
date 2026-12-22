# VTT Viewer — Product Vision

## Why this exists

Vector vTESTstudio `.vtt` files contain test-table information that can be difficult to review without opening the original authoring tool. VTT Viewer should translate these files into readable, trustworthy artifacts that colleagues can inspect in ordinary engineering workflows: a browser, editor, GitHub, or a code-review system.

VTT Viewer is a **viewer and translator**, not a test executor, a VTT editor, or a replacement for Vector's tooling. It is an independent utility, not affiliated with Vector Informatik.

## The experience we want

Our primary use is reviewing automated hardware-in-the-loop (HIL) tests of an ECU, the device under test (DUT). The bench simulates the surrounding vehicle. Reviewers need to trace a stimulus through the expected DUT response, its timing and the restoration of bench state.

Vector system variables (SysVars) are configured by the HIL team. They can represent bus signals integrated from an AUTOSAR ECU Extract, simulated I/O, supply settings or measured quantities. Preserve the names that connect a test to its bench and signal database. A path alone does not establish signal direction or physical meaning.

A developer points VTT Viewer at a `.vtt` file and gets useful, readable HTML with minimal setup. A reviewer should be able to follow what a test does without deciphering raw XML:

- Which fixtures and test cases exist, including nested hierarchy and meaningful titles.
- What occurs during preparation, execution, and completion, and in what order.
- Actions, expected values, conditions, timing, variables, signals, diagnostics, function calls, and other supported constructs in understandable terms.
- Which portions the viewer could not interpret fully, without giving a misleading impression of completeness.

A reviewer should be able to narrow the output to a fixture or test case when useful. Markdown is a desirable second output format, especially for textual reviews, but HTML is the first priority.

## Product principles

1. **Faithfulness comes before prettiness.** Preserve sequence, hierarchy, values, units, and meaning. Never invent test behavior. Do not silently drop unfamiliar nodes or unresolved references.
2. **Make uncertainty visible.** Show an intelligible fallback, warning, or summary when interpretation is incomplete. Distinguish unsupported behavior from deliberately omitted metadata.
3. **Make it easy to run.** Prefer a small command-line utility, practical on Windows/PowerShell, with clear input/output locations and errors. Avoid a dependency on proprietary Vector software at viewing time if feasible.
4. **Keep output useful for review.** Generate self-contained, readable, stable files. A text diff should remain informative; avoid nondeterministic noise.
5. **Use real VTTs to discover, synthetic VTTs to specify.** Investigate local real-world files without publishing them. Convert understood behaviors into minimal, artificial regression fixtures.
6. **Keep future changes affordable.** Supporting an additional VTT construct should not require fragile duplication across multiple output formats.
7. **Prefer demonstrated value over architectural purity.** Simplicity, maintainability, and verifiable behavior matter more than loyalty to a particular implementation.

## Scope and priorities

### First usable milestone

- One documented, repeatable command takes a small, public/synthetic VTT file and generates a meaningful HTML result.
- The output presents fixtures, test cases, and at least a representative subset of actual operations in the correct order.
- Unsupported input is clearly signaled instead of being silently misrepresented.
- There is at least one automated, repeatable regression test for the end-to-end path.
- Setup instructions are correct for the implementation as tested, not merely aspirational.

### Then grow with evidence

- Improve fidelity for VTT constructs found in actual samples.
- Build a regression corpus of minimal synthetic `.vtt` files and expected assertions or golden outputs.
- Improve signal/variable/value rendering and cross-references.
- Support filtering, useful diagnostics, and resilient handling of varied files.
- Add or restore Markdown output when the underlying semantic representation is reliable.
- Add cross-platform support or CI where justified by complexity and usage.

### Explicitly not required now

- Executing VTT tests or reproducing vTESTstudio's GUI.
- Supporting every possible VTT element before releasing something useful.
- A web service, hosted application, or heavy front-end framework.
- A mandated parser language, intermediate schema, or exact file layout.

## Architecture is open for reconsideration

The existing repository has historical direct XSLT-to-HTML/Markdown transforms and an incomplete experiment with a VTT → VTTX → HTML pipeline. These are **valuable prior art, not binding requirements**. Codex may keep, simplify, replace, or combine them, after evaluating actual source, observable behavior, portability, testability, and effort.

The existing direct renderer may encode useful interpretations of VTT constructs. Even if the implementation is replaced, its behavior and patterns should be examined before being discarded. Prefer a small side-by-side proof of concept over an unverified wholesale rewrite.

## How we will recognize progress

Working commands, inspected outputs, meaningful assertions, clear limitations, and a growing synthetic regression suite matter more than number of lines rewritten or features announced. Each significant improvement should leave the repository easier for another developer—or the next Codex session—to understand and validate.
