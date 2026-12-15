using System.Reflection;
using System.Runtime.CompilerServices;
using GameOfGeeM2.CSharp.M2Engine;

var dummy = (TDummyObject)RuntimeHelpers.GetUninitializedObject(typeof(TDummyObject));
MethodInfo isProperTarget = typeof(TDummyObject).GetMethod(nameof(TDummyObject.IsProperTarget))
    ?? throw new InvalidOperationException("TDummyObject.IsProperTarget is missing.");
object? result = isProperTarget.Invoke(dummy, [null]);
if (result is not false)
    throw new InvalidOperationException("A missing target must be rejected without dereferencing it.");

PropertyInfo requiredMap = typeof(TDummyObject).GetProperty("RequiredMapEnvironment", BindingFlags.Instance | BindingFlags.NonPublic)
    ?? throw new InvalidOperationException("The explicit dummy map guard is missing.");
try
{
    _ = requiredMap.GetValue(dummy);
    throw new InvalidOperationException("A dummy without a map must fail at its explicit map boundary.");
}
catch (TargetInvocationException ex) when (ex.InnerException is InvalidOperationException)
{
}

Console.WriteLine("ObjDummy nullable boundary checks passed.");
