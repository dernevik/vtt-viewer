# Codex working agreement — VTT Viewer

Read `VISION.md` first. The goal is a trustworthy, low-friction VTT viewer, not preservation of any old pipeline.

## Starting point and authority

- Start from the public GitHub repository and the currently checked-out task branch. The owner has intentionally abandoned earlier **unpublished local experiments**; do not ask to recover them or infer undocumented fixes from them.
- Existing GitHub source, README, ROADMAP, and architecture documents are historical evidence, **not guaranteed descriptions of the working implementation**. Inspect and test before claiming functionality.
- The direct VTT-to-HTML and VTT-to-Markdown code may contain more complete behavior than the newer VTTX experiment. Compare the approaches before deciding what to preserve.
- You may substantially refactor or replace the architecture. There is no requirement to keep XSLT, PowerShell, VTTX, or a particular namespace if a better design is justified. Use an incremental proof of usefulness before a broad rewrite.

## Your autonomy

- Take initiative on analysis, implementation, focused refactoring, tests, and documentation in the assigned working tree.
- Make ordinary engineering choices independently. Explain major trade-offs briefly and propose a direction instead of repeatedly asking for permission on small matters.
- Prefer the smallest useful vertical slice that demonstrably works; improve incrementally.
- You may add new files or restructure code where helpful; avoid unnecessary broad renaming or deletion before establishing parity with useful old behavior.
- Don't interpret an old roadmap checkbox as a requirement to implement that feature next. Reprioritize based on observed problems and the vision.

## Tests and evidence

- Treat VTTs as automated ECU HIL tests. Preserve Vector commands, exact SysVar paths, comparison operators, units and timing. Distinguish a fixed wait from an Await value match timeout. Do not infer a channel's role from its name alone.
- For synthetic HIL examples, invent concrete bus, PDU and signal names and distinguish bench controls from DUT feedback. Show shared setup and shutdown at fixture level and restore changed inputs in case completion. Never infer or insert cleanup into a rendered report.

- First verify the existing public demo and available commands when possible. The README may contain stale instructions.
- Write repeatable tests for meaningful behavior: fixture nesting, step order, values and units, unresolved constructs, escaping, and regressions as evidence supports them.
- Prefer semantic assertions over whitespace-fragile HTML comparisons; use golden outputs selectively and normalize deliberately if needed.
- For every fixed bug revealed by a real sample, seek to add a small synthetic VTT fixture that reproduces the structure and validates the expected output.
- Never claim successful execution of tools/tests you could not run. Describe environment and test limitations.
- Treat VTT/XML as untrusted input. Avoid external entity expansion, external stylesheet fetching, script execution, or accidental file/network access unless specifically required and authorized.

## Real-world input and confidentiality

- `local-samples/` contains actual `.vtt` files **for local investigation only**; `local-output/` contains untracked outputs. Both directories must be ignored by Git.
- Do not commit, publish, paste into issues/PRs, or reproduce real samples verbatim in synthetic fixtures. Do not copy real values, paths, comments, identifiers, or proprietary naming into committed tests.
- Do not use any external upload/network operation on those samples without explicit authorization. If your environment cannot access local ignored files (for example a cloud checkout), say so and proceed using the public demo/committed synthetic fixtures.
- Read `documentation/TEST_DATA_POLICY.md` before using real test data.

### Local VTT sample collection
`local-samples/` contains a large collection of real-world VTT files, organized into nested directories.
- Preserve the original directory hierarchy and filenames.
- Discover files recursively rather than assuming a flat directory.
- Some files may refer to other files or shared definitions within the directory tree.
- Use this collection to investigate the VTT format, identify unsupported constructs, and evaluate rendering coverage.
- Start with a small representative subset rather than processing every file on each development iteration.
- As the renderer matures, develop an optional local batch-validation tool that can process the entire collection and report successes, failures, and unsupported constructs.
- Never commit, publish, or reproduce real sample data in public test fixtures. Create independent synthetic regression examples instead.

## Git and change boundaries

- Work on the current development branch or create a focused `codex/` branch from `main` for new work. Keep `main` stable.
- Codex has standing authorization to commit and push meaningful, verified checkpoints to development branches. Run relevant checks and inspect the staged changes before committing. Report what was pushed and any limitations.
- Pull requests are optional. Skip them by default and open one only when the owner asks.
- Ask the owner for explicit approval before each merge or direct update to `main`, release tag, release, or deployment. Approval to push a development branch does not cover these actions.
- Do not reset, rebase, rewrite history, force-push, delete branches, or publish real samples or their outputs.
- Before destructive replacement of a working path or a significant compatibility-breaking change, explain the impact and preserve a verifiable comparison path.
- Keep unrelated edits out of focused changes.

## Reporting and continuity

- At the end of each substantial task, summarize: what was verified, what changed, what checks ran and their results, remaining uncertainties, and the next 1–3 sensible steps.
- Keep README commands accurate. If architecture decisions materially change, update documentation accordingly.
- Use plain English. Favor concise, technically precise reasoning and actionable code changes.
