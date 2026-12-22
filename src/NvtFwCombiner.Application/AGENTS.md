# Application instructions

- Own use-case policy through ports; request file/process work through those
  ports, without directly performing adapter I/O or rendering UI.
- Consume canonical Domain/profile resolution rather than copy firmware facts.
- Evaluate each rule once per unchanged input and compiled binding within a
  run. Share the result across consumers.
- Expose the typed data current callers need. Reuse existing results and
  snapshots.
- Keep Merge and Replace on the same composition planner/executor.
- Temporary compatibility adapters require a named replacement and deletion
  criterion.
