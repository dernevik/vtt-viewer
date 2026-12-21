# VTT Viewer regression tests

This area is for publicly shareable, entirely synthetic VTT inputs and their expected behavior. See `../documentation/TEST_DATA_POLICY.md`.

The initial reboot does **not** predeclare a test framework or assert unverified output. Codex should first validate an existing public demo, select an appropriate test mechanism for the chosen implementation, and grow the suite from actual behavior.

Recommended coverage when supported: fixture hierarchy, test-case sequence, WAIT, SET, signal/variable values, diagnostics, unsupported-node visibility, malformed input, and HTML escaping. Add cases incrementally with descriptive names and a short comment describing what they prove.

Do not put real-world VTT data here.
