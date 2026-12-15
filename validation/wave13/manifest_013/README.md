# Wave13 manifest task 013

The validator checks the exact Wave11 task 013 source-to-candidate mapping and compiles all four staged candidates with Release warnings treated as errors. It also binds core behavior to active Pascal source: the 176 paging/caption rules, 185 state-page setup, MirNewUI205 first-match token replacement, and sequel 1024-pixel/image-index behavior.

No direct-source behavior mismatch was confirmed, so the staged candidates and Pascal sources were left unchanged.

Existing focused validators also pass for all candidates:

- `validation/wave2_092/Mir176WindowsDlg.Check.csproj`
- `validation/wave9/012/Mir185Windows.Check.csproj`
- `validation/wave9/092/Wave9_092.Check.csproj`
- `validation/port_090/MirSequel.Check.csproj`

The Wave12 and Wave13 validator sources contain no additional references to these four candidate units; Wave13 manifest tasks cover other units. This directory supplies the task-specific manifest mapping and strict compile gate.
