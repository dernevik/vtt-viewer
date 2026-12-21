# VTT test-data policy

## Two separate data classes

**Local real-world samples** in `local-samples/` are for investigating authentic file structure, reproducing bugs, and evaluating renderer fidelity. They may contain proprietary or personal data. They are excluded from Git using a repository-root ignore rule. Never commit or publish their content, derived snapshots containing confidential text, or generated HTML/Markdown output. Git ignore alone is *not* an access control; an AI agent running locally may still read ignored files. Only provide samples to an AI service when you are authorized to do so under your organization's rules.

**Synthetic regression fixtures** in `tests/fixtures/` are deliberately fabricated VTT inputs suitable for a public repository. They should illustrate one behavior at a time, with entirely invented names, paths, values, messages, and identifiers. Keep expected output/assertions under `tests/expected/` or a suitable test file.

The existing `examples/demo_generic_automotive.vtt` is a public example from the repository. Review its provenance and content before adopting it as a canonical test fixture.

## Recommended learning loop

1. Observe behavior in a real local sample when authorized.
2. Describe the XML structural pattern and desired viewer behavior without revealing project-specific content.
3. Construct a minimal **new** synthetic VTT illustrating that pattern.
4. Add a regression assertion that would fail if the behavior regressed.
5. Fix or improve the renderer and run relevant tests.
6. Keep the synthetic fixture in Git; keep the real example local.

Superficial search-and-replace of a real file is not sufficient sanitization. If an issue cannot be reproduced without sensitive content, explain the limitation without publishing it.

## Git safety

Ensure the root `.gitignore` includes:

```gitignore
/local-samples/
/local-output/
```

Run `git check-ignore -v local-samples/<filename>.vtt` and `git status --short` after copying samples. Ignore rules apply only to untracked files; they do not remove something that has already been committed.

## Cloud versus local Codex

A cloud task operating only on the GitHub repository cannot access files existing solely in a local ignored directory. Use local Codex with authorized local access to inspect real samples. Use cloud Codex on public or synthetic test data unless separately authorized to provide real files.
