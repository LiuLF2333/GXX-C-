# Wave 35 / 036 — User shop view cross-review

Independently reviewed `M2Engine/Forms/uFrmUserShopView.pas` and its DFM against `staged/M2Engine/Forms/uFrmUserShopView.cs` after task 019.

I found no additional source-backed production mismatch. The review checked initial form state, list order and row columns, current-culture date formatting and Delphi `SameText`/`Trim` helpers, first-match search behavior, selection/deselection state, duplicate-name and forbidden-name check order, confirmation text, rename callback arguments, and the successful row/cache update. WinForms subitem index 2 correctly corresponds to Delphi `SubItems[1]` because WinForms includes the main item at index 0.

The focused user-shop check, Wave 8/065 text-policy check, and Wave 13/052 source/manifest check passed. I also exercised selecting a second row in a temporary WinForms probe. The selected shop ID followed the second row and the single-selection list contained only that row.

This was a read-only production review. The checks use a fake host and do not connect to a database or show that the Delphi form's full application entrypoint has been integrated.
