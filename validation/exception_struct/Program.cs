using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.ClientHge;

ExceptionLayoutValidation.ValidateWin32Layout();
if (Marshal.OffsetOf<ExceptionDescriptor>(nameof(ExceptionDescriptor.Count)).ToInt32() != 5 ||
    Marshal.OffsetOf<ExceptionDescriptor>(nameof(ExceptionDescriptor.FirstEntry)).ToInt32() != 9 ||
    (byte)ExceptionDisposition.CollidedUnwind != 3)
    throw new InvalidOperationException("SEH layout boundary check failed.");

Console.WriteLine("SEH Win32 layout checks passed.");
