# VTT Viewer regression tests

This area is for publicly shareable, entirely synthetic VTT inputs and their expected behavior. See `../documentation/TEST_DATA_POLICY.md`.

From the repository root, run `dotnet build viewer -c Release` followed by `.\tests\structure.ps1` in PowerShell 7.7. This checks ordering, activation, unresolved calls, control flow, metadata, source escaping, repeatability, empty documents, invalid input and batch exit status.

The same suite checks assignment order, object labels, lexical scope, precision and missing units in `values.vtt`. It checks comparison operators, await options and function signatures in `operations.vtt`, then verifies the synthetic automotive demo's first transition and warning count.

`calls.vtt` covers definition matching, ambiguous names, conflicting IDs, external cases, parameter lists and filtered links. `diagnostics.vtt` checks request and response order, byte literals, physical values, comments, report objects and markup embedded in CAPL.

`library/` exercises opt-in recursive discovery, local overloads, shadowing, ambiguous and private exports. `monitoring.vtt` checks nested loop scope, compound conditions, node and signal monitors, payloads, check IDs and raw DTCs. The suite also generates a large temporary input to check that folded cases preserve source XML and warning indicators.

Run `.\tests\render.ps1` to check the legacy XSLT paths. It renders a temporary copy of a synthetic fixture through both HTML paths and direct Markdown, checks output and DTD rejection, and removes its temporary directory. No test framework is required.

Recommended coverage when supported: fixture hierarchy, test-case sequence, WAIT, SET, signal/variable values, diagnostics, unsupported-node visibility, malformed input, and HTML escaping. Add cases incrementally with descriptive names and a short comment describing what they prove.

Do not put real-world VTT data here.
