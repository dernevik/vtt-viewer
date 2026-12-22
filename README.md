# VTT Viewer

Generate a local review of a Vector vTESTstudio test table. The viewer does not execute tests. Coverage is partial.

## Structural viewer

Use the .NET 9 SDK from the repository root. The viewer has no external package dependencies.

```powershell
dotnet build viewer -c Release
dotnet viewer/bin/Release/net9.0/Viewer.dll render examples/demo_generic_automotive.vtt local-output/demo.html
dotnet viewer/bin/Release/net9.0/Viewer.dll render tests/fixtures/structure.vtt local-output/structure.html
```

Open the generated HTML locally. The automotive demo models a hardware-in-the-loop (HIL) bench testing an ECU, the device under test (DUT). The shared fixture establishes supply voltage, ignition and communication. Each case restores the stimulus it changes. Fixture completion returns the bench to idle.

| Test | HIL stimulus | Expected DUT response |
|---|---|---|
| Brake lighting | Digital brake switch input | Stop lamp output rises above 10 V within 200 ms |
| Cabin lighting | Door status in a periodic CAN PDU | Cabin lamp voltage rises and later falls after fade-out |
| Undervoltage | Supply reduced from 13.5 V to 9 V | DUT reports undervoltage on CAN and clears it after recovery |
| Communication | Periodic status request bit | An updated CAN signal reports valid status |

These are synthetic channels, signal mappings and limits. The demo assumes an idle bench and known initial inputs. Import and execution in vTESTstudio have not been verified.

Vector system variables (SysVars) depend on the HIL configuration. Bus signals can come from an AUTOSAR ECU Extract. In this example, `BodyCAN::AccessInputs::DriverDoorOpen` identifies the bus, PDU and signal. `Bench::DigitalOut` drives inputs to the DUT and `Bench::AnalogIn` measures its outputs. Other benches can use different conventions.

Read **Set**, **State change** and **Await value match** as Vector test commands. In the demo, State change sets the supply and waits 350 ms before checking the readback. The brake test uses Await value match with a 200 ms timeout, so the expected voltage can be reached sooner.

The communication case uses [Await Signals Available](https://help.vector.com/vTESTstudio/11/en/Help/Content/Topics/TestCommands/Commands/TCAwaitSignalsAvailable.htm) during preparation. A signal received earlier in the measurement can already satisfy this check. After setting the request bit, the case uses [Await Value Match](https://help.vector.com/vTESTstudio/11/en/Help/Content/Topics/TestCommands/Commands/TCAwaitValueMatch.htm) with signal updates enabled on a direct CAN signal. This option has no effect on SysVars, even when they mirror bus traffic.

The second example demonstrates nested fixtures, branches, loops, inactive cases and standalone definitions. Expand a warning to inspect the XML. Reports are self-contained and include source content. The output directory is created if needed and a successful render replaces the named HTML file.

The viewer preserves source order. It treats an explicit false or zero activation flag as disabling the subtree, including children marked active. Missing flags inherit the parent state. Conditions, loop iterations and calls are not evaluated.

SET operations and state change inputs list assignments in order. The arrow points to the destination. Variable declarations show initial values. A reference such as `$delay` identifies the nearest matching declaration without substituting a runtime value. A structured loop member such as `$row.Demand` shows the source list. **Field unverified** means the viewer can identify the loop but has no external schema to verify the field. Expand an operation to inspect its full object path in XML.

State changes show inputs, delays and expected comparisons in source order. State checks and value matches include ranges, tolerances and alternative values. Expressions appear as unevaluated text. Function calls list typed arguments. Table functions can match a definition in the same file. The **External** badge identifies unverified CAPL and .NET calls. A separate **Incomplete** warning indicates missing or unsupported information. See [design and limits](documentation/DESIGN.md).

The viewer labels documented defaults and shows explicit Break on Fail settings. **Review** flags command settings such as a minimum occurrence count without a timeout. These are separate from incomplete interpretations and execution verdicts. See [command rules and Vector references](documentation/COMMAND_SEMANTICS.md).

For examples of command settings, incomplete operands, variable scope and function lookup, render the synthetic cases with the same build.

```powershell
dotnet viewer/bin/Release/net9.0/Viewer.dll render tests/fixtures/semantics.vtt local-output/semantics.html
dotnet viewer/bin/Release/net9.0/Viewer.dll render tests/fixtures/references.vtt local-output/references.html
dotnet viewer/bin/Release/net9.0/Viewer.dll render tests/fixtures/values.vtt local-output/values.html
dotnet viewer/bin/Release/net9.0/Viewer.dll render tests/fixtures/operations.vtt local-output/operations.html
dotnet viewer/bin/Release/net9.0/Viewer.dll render tests/fixtures/calls.vtt local-output/calls.html
dotnet viewer/bin/Release/net9.0/Viewer.dll render tests/fixtures/diagnostics.vtt local-output/diagnostics.html
dotnet viewer/bin/Release/net9.0/Viewer.dll render tests/fixtures/monitoring.vtt local-output/monitoring.html
```

Case references show the invocation ID and typed arguments. Expand a call to follow a matching definition in the report. Case lists retain the source value order, range settings and structured list references. No combinations are generated or executed. External cases have the same **External** badge as external functions.

Diagnostic summaries distinguish request parameters, response checks, copy destinations and timing settings. They describe what the test specifies. Comments and inline CAPL appear as text. Reports show the original message and its ordered objects without substituting values.

The monitoring example covers loop bounds, nested iteration, compound conditions, signal availability, node activity, PDU counting, check deactivation and fault memory. Check IDs and raw trouble codes are preserved as written. A deactivation without a usable ID stays incomplete. Expand an entry to inspect the source before relying on a shortened object label.

### Optional cross-file lookup

By default the viewer searches only the input document. Append `--library PATH` to index one local VTT or a directory of VTTs recursively. Prefer the actual project's library. A collection containing multiple versions may have several exports with identical signatures. The report shows the number of matches and up to three relative filenames. If you know which file supplies the export, select that file explicitly. This limits **all** cross-file lookups in that invocation. Each indexed file must parse successfully. Keep reports local when using private files.

```powershell
dotnet viewer/bin/Release/net9.0/Viewer.dll render tests/fixtures/library/caller.vtt local-output/library.html --library tests/fixtures/library
dotnet viewer/bin/Release/net9.0/Viewer.dll render tests/fixtures/library/caller.vtt local-output/selected-library.html --library tests/fixtures/library/second.vtt
dotnet viewer/bin/Release/net9.0/Viewer.dll validate tests/fixtures/library --library tests/fixtures/library
```

Only a unique active export matching the name and ordered parameter types is shown as a candidate. A local name takes priority. The viewer never opens paths supplied by the XML. It does not infer a project dependency or execute linked code.

### Navigate or narrow a report

Reports with at least 1,000 entries initially fold inline cases and definitions. A **Warnings inside** badge marks folded headings with warnings below them. Folding affects the initial view only. Use a title filter to reduce the size of the file itself.

Use the expandable index to jump to a fixture, case, sequence or definition. Each warning count links to the first occurrence of that element. **Show only warnings and their parents** hides unaffected entries until unchecked. Reports use local anchors and CSS, with no JavaScript.

To generate a smaller report, append one filter to the render command.

```powershell
dotnet viewer/bin/Release/net9.0/Viewer.dll render examples/demo_generic_automotive.vtt local-output/cabin.html --fixture "Cabin lighting"
dotnet viewer/bin/Release/net9.0/Viewer.dll render examples/demo_generic_automotive.vtt local-output/brakes.html --case "Brake switch drives the stop lamp output"
```

Filters match the full displayed title ignoring case and surrounding whitespace. The case filter includes inline cases, references and external cases or lists. All matches appear once in source order. A miss returns an error and leaves existing output intact. Parent headings and activation status remain visible, but parent setup, cleanup and definitions may be omitted. Use the full report to review context. Filtering does not redact sensitive data.

### Check a directory

```powershell
dotnet viewer/bin/Release/net9.0/Viewer.dll validate tests/fixtures
# Optional, when a private collection is available
dotnet viewer/bin/Release/net9.0/Viewer.dll validate local-samples
```

Validation recursively renders each VTT in memory and checks the resulting markup against the XML. It prints aggregate counts and unsupported tags. Failed files are identified by relative path. Keep this output local. A failed check or an empty directory returns a nonzero exit code. Unsupported operations are counted separately from failures.

## Legacy XSLT comparison

From the repository root on Windows, use Windows PowerShell 5.1 or PowerShell 7 with permission to run local scripts. The runner uses .NET XSLT and the checked-in stylesheets. No profile edits, junctions or Vector installation are needed.

```powershell
.\powershell\Show-Vtt.ps1 .\examples\demo_generic_automotive.vtt -Direct -NoOpen
```

Open `examples/demo_generic_automotive.html` to review the legacy rendering. Omit `-NoOpen` to launch the default HTML viewer. Direct XSLT can omit structures, reorder cases and hide activation flags.

```powershell
.\powershell\Show-Vtt.ps1 .\examples\demo_generic_automotive.vtt -Direct -Fixture "Exterior lighting" -NoOpen
.\powershell\Show-Vtt.ps1 .\examples\demo_generic_automotive.vtt -Format md -Fixture "Cabin lighting"
```

Markdown uses the direct stylesheet. It includes raw object paths and may contain unescaped Markdown or HTML from the input. Review it as text or use a preview that disables raw HTML. Direct filters are case-sensitive after whitespace normalization. A miss can produce an empty listing.

## Compare the experimental VTTX pipeline

For compatibility, HTML without `-Direct` still extracts `*_intermediate.xml` and renders it. This path can skip fixture preparation and leave operations unhandled. Its fixture filter ignores ASCII case. Use `-EmitVttx` alone to stop after extraction.

```powershell
.\powershell\Show-Vtt.ps1 .\examples\demo_generic_automotive.vtt -EmitVttx
.\powershell\Show-Vtt.ps1 .\examples\demo_generic_automotive.vtt -NoOpen
```

Reports are written beside the input as `<stem>[_<sanitized-fixture>].html` or `.md`. **Matching files are overwritten.** Both HTML paths use the same name. Use separate input copies to retain both. Keep private inputs and reports in the ignored directories described in [the test data policy](documentation/TEST_DATA_POLICY.md).

## Optional session aliases

Dot-source the helper from its checkout location. Listing fixtures also writes the intermediate file.

```powershell
. .\powershell\snippet-for-profile.ps1
vttf .\examples\demo_generic_automotive.vtt
vtt .\examples\demo_generic_automotive.vtt -Direct -NoOpen
```

## Regression checks

After the Release build, run both suites in PowerShell 7.7.

```powershell
.\tests\structure.ps1
.\tests\render.ps1
```

See the [initial audit](documentation/REBOOT_AUDIT.md) for limitations and the proposed next experiment.

## Disclaimer
This project is an independent utility provided “as is”, without warranty of any kind.

It is not affiliated with, endorsed by, or supported by Vector Informatik GmbH.

“Vector”, “vTESTstudio”, “CANoe”, and related names are trademarks of their respective owners.

Use at your own risk and ensure compliance with your organization’s policies and licenses.

## License
MIT

See LICENSE in the repository.
