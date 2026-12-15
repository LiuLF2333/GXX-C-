# SerialWindows identity slice review

`Wave3_035.Check.csproj` adds a separate regression suite for the shared phone-code entry point and its account-dialog visibility/focus behavior. It complements `wave3_013`, which covers login-mode branching, registration payload values, account recovery navigation, password/phone change request mapping, phone login, and real-name submission.

Source comparison against `Client-HGE/GUI/Mir/SerialWindowsDlg.pas` found these account-identity handlers represented by `TSerialWindowsIdentity`:

- `OpenDLoginDlg` / `CloseDLoginDlg`, `OpenDRealNameDlg`, `OpenDGetPwdBackDlg`, `OpenDRegAccount`, `OpenDBindPhone`, and their implemented close helpers.
- `DMGetCheckCodeClick`, `DChgBindGetCheckCodeClick`, `DGetPwdBackGetCodeClick`, `DBindPhoneGetCodeClick` share the host-injected `RequestPhoneVerification(controlName)` operation.
- `DMLoginOKClick`, `DChgPwdOKClick`, `DChgBindOKClick`, `DGetPwdBackOKClick`, `DGetPwdBack1OKClick`, `DGetPwdBackExitClick`, `DLoginRegClick`, `DLoginBackPwdClick`, `DRealNameOKClick`, `DRegOKClick`, `DRegExitClick`, and `DBindPhoneOKClick` map to methods in the staged identity controller.

The broader dialog unit still contains behaviors outside this slice. `DLoginPageControlActivePageChange` (focus rules for page indices 0–3), legacy login password key handlers, validation for the fuller VCL registration form, and the main client login submit/network lifecycle are not represented in this identity controller. They remain host/runtime work and are not claimed by these tests.

Review finding: current `SerialWindowsIdentity.RegisterSubmitClick` trims `DEdRegA1.Text`, while Delphi `DRegOKClick` assigns the answer field verbatim. That changes leading/trailing whitespace in the registration payload. The current `wave3_013` test codifies the trimmed value, so the port owner should correct that expectation and implementation to preserve source behavior.

Run with:

```powershell
dotnet run --project GameOfGeeM2\CSharpPort\validation\wave3_035\Wave3_035.Check.csproj -warnaserror
```
