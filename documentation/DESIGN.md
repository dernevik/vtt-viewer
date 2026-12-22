# Structural viewer

The .NET console project in `viewer/` runs independently of the older PowerShell and XSLT experiments. It accepts a Vector TestTable 1.0 `tt` document or a `ttroot` wrapper containing a table and library.

- `Table.cs` reads local XML with DTDs prohibited, no resolver, a 100 million character limit and a depth check of 128 before recursive processing. It builds ordered items with their source elements, labels and activation status. Missing activation inherits the enclosing state. A false or zero flag disables descendants. Unrecognized or duplicate flags get an uncertainty label. This is a display convention pending verification against Vector tooling.
- `Report.cs` emits script-free HTML with expandable sections. The XML under an operation is an escaped serialization, so whitespace and namespace declarations can differ from the input. Sections show explicit Break on Fail flags. Trace links and other metadata are omitted. Unsupported operations and unresolved calls retain their source. Steps inside an opaque operation may be visible only in its XML.
- `Validation.cs` builds an expected traversal directly from source XML, then reads the generated markup and compares entry boundaries, tags, section titles and activation status. It shares the section and metadata vocabulary with the reader. Synthetic assertions provide independent expectations for that vocabulary. Passing validates structure only. It cannot prove values, reference targets, condition semantics or execution behavior.
- `Program.cs` checks the report before replacing the output. Batch mode processes one file at a time without saving reports or following directory reparse points. It holds a full document and its report in memory. Large files can be expensive.

Keep the direct transforms available for operation-level comparisons. Extend the item model and synthetic tests as individual operations become interpretable. Keep unresolved operands visible and preserve their source when adding summaries.

## Navigation and selection

The report assigns numeric anchors in traversal order. Warning links group incomplete entries, unsupported elements and unknown flags and command settings for review by element name. The CSS warning filter retains their ancestor paths. The CLI applies title selection after parsing, so inherited status and declaration lookup use the entire input. The output includes selected subtrees and their ancestors. Validation checks the same selection against source order. The batch command always checks full documents.

## Values and assignments

`Values.cs` constructs ordered value rows for the report. Constants keep their literal spelling. Variable references use exact names in the nearest enclosing container with matching variable or parameter declarations. Local declarations become visible after their definition. Duplicate visible names at that level are ambiguous. This is a lexical lookup and does not simulate assignments, control flow, activation or external data. A document-local name index explains out-of-scope and case-only misses without binding them. Encoded `$SymbolRef` paths use the same lexical lookup for symbol parameters and structured loop members. Known scalar parameter, variant property, environment variable, system variable and database signal token layouts receive compact labels. These labels are for display only and may omit qualifiers. Unrecognized paths remain visible. Missing operands, unsupported expressions and malformed units keep the operation marked incomplete.

Validation checks the number of rendered value rows for each recognized operation. The batch summary also compares assignments displayed with all assignment elements in successful source files. A row can contain a warning. A full count alone cannot establish operand correctness.

## Comparisons and calls

`Library.cs` indexes names, types and relative locations of explicitly exported definitions only when a library directory or single VTT is supplied. The index skips reparse points and refuses to use a partial scan after an error. It does not retain other files' XML. Local overloads are matched by parameter types first. A local mismatch, explicit external reference or ambiguity blocks fallback. Ambiguous exports show a bounded, ordinally sorted preview of relative paths. Path proximity never decides a match. Cross-file matches are candidates only, with no automatic path traversal, recursive expansion or project-level binding claim.

Table cases, sequences and functions use separate definition containers. A case invocation ID may differ from the definition ID. An exact ID can disambiguate equal names, but an ID pointing to a different name prevents a match. Explicit external references remain unresolved. Candidate links use report-generated anchors and appear only when the matching definition is present. Lists show parameters and combination settings without expanding calls. Counts distinguish invocation elements, external cases, and inline cases.

`States.cs` preserves state inputs, nested waits, expectations, reset timing and await options in document order. Comparisons support equality, inequality, the four relational operators, explicit bounds, base values with asymmetric tolerances, and lists of equality alternatives. Bounds retain their source order. Ranges include their endpoints. Relative tolerances remain fractions. Single-constant expressions are displayed as unevaluated text. Unsupported expression layouts, operands and operators retain warnings and XML.

`Calls.cs` lists function arguments and return fields in source order. A unique local definition with the same name and ordered parameter types must also pass the activation check. The viewer never loads referenced assemblies or calls CAPL. External calls require a name, a class for .NET, and readable typed operands for any arguments or returns. Assembly information is optional. A typed string with an explicit empty constant is shown as an empty string. An empty value wrapper has no explicit operand and stays incomplete. Batch validation separates table calls without a unique candidate from incomplete calls with a candidate. Batch output counts external calls separately and includes incomplete ones in the warning totals.

## Diagnostics and text

`Diagnostics.cs` reads diagnostic service settings, request and response fields in source order. It retains byte literals, physical comparison operators, time units and variable copy direction. A recognized encoded path is shortened for display. Identifiers remain available in the expandable XML. No diagnostic database is consulted, and an empty response element only means no fields were specified. Missing sections and unfamiliar parameter layouts remain incomplete.

Comments use the title field. Report messages retain their placeholders and list referenced objects separately. Inline CAPL uses whitespace-preserving, HTML-encoded text. The viewer never interpolates report strings or executes source code.

## Control flow and monitoring

Loop declarations, bounds, increments and lists are rendered at their source positions. References inside a loop can identify its iteration variable. A dotted field requires a visible structured-list loop. The viewer identifies its source list without claiming that the field exists. An inner scalar loop with the same name blocks fallback. For loops label the stop bound as inclusive. The viewer does not calculate iteration counts. Compound conditions retain the operator and ordered comparisons. Break and return are displayed without executing a branch.

`Automotive.cs` renders monitor settings and payload comparisons. Empty check IDs display as unspecified. The viewer does not infer a deactivation target from a nearby check or matching title. Fault memory summaries retain the raw DTC literal, occurrence setting and UDS status flags. They do not decode a manufacturer-specific fault dictionary or infer a test result.
