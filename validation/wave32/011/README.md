# Wave 32 / 011 — cross-validation pass

This pass independently re-ran the Envir map decoder, Guild rank update, and M2Threads CPU-usage checks after their Wave 32 edits. All three Release validators passed, and `git diff --check` reported no whitespace errors at the time of review.

The Guild error-result order was compared against the complete `TGuild.UpdateRank` routine in `M2Engine/Guild.pas`. Delphi checks filtered names, then the first rank's chief count and online-chief rule, and then old/new membership. This agrees with the order implemented in the C# update path. The potential loop-boundary issue raised during the initial review did not warrant a production change.

The focused validators are documented in [003](../003/README.md), [009](../009/README.md), and [010](../010/README.md).
