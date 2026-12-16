# Wave 38 / 007 - M2Engine DES mask and chaining parity

Compared `M2Engine/DesUtils.pas` with `staged/M2Engine/DesUtils.cs`.
Production code now preserves both permutation masks used by the Delphi
routine:

- `$33333333` initializes the 8-byte value derived from the 20-byte `$8F` chain.
- `$33333331` transforms every full 20-byte data block and every partial tail
  block.

The block check verifies standard `$33333333` behavior against the FIPS
known-answer vector and 256 deterministic `.NET DES` ECB samples. It verifies
`$33333331` block encryption and decryption against the independent
table-based DES port used by `RunGate-NewIOCP2`, and pins the Delphi raw-key
vectors:

```text
key DBF2D6280F0184D6, plaintext 0123456789ABCDEF
mask 33333333 -> A5D1927A221771B9
mask 33333331 -> 4D981C497F824695
```

The full-format fixtures pin the deterministic intended `KeyA || KeyB` input
to `DoInit`, together with the Delphi block mask. The 48-byte `KnownAnswerKey`
ciphertext is
`DF7405CDB877025187868584838281809F9E9D9CFD0DECAF8E0CE6BA9B9B9B9BA3A3A3A3BBBBBBBB7DD2E4A95018054F`;
the 20-byte zero fixture encrypts to
`17F8DF940719FC7E8F8F8F8F8F8F8F8F8F8F8F8F`. Decryption restores both
payloads, including a 7-byte tail that exercises the partial-block path.

The original Delphi source fills `Key64` as `KeyA || KeyB` but passes the
address of the four-byte `KeyB` local to `DoInit`, which reads eight bytes.
That out-of-bounds stack read has no portable deterministic equivalent. This
port retains the intended `KeyA || KeyB` byte layout and documents that
boundary rather than depending on a compiler stack layout.

The convenience `string key` overloads encode with Latin-1 to remain
deterministic, while Delphi `AnsiString` uses the machine ANSI code page. Use
the byte-key overloads when non-ASCII keys must match a specific ACP byte
sequence. The standard-mask portion of this check uses the .NET DES
implementation as an oracle and therefore assumes the host crypto provider
allows DES; the table-driven independent oracle covers the Delphi mask.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave38/007/DesBlockWave38_007.Check.csproj --configuration Release -p:NuGetAudit=false
```
