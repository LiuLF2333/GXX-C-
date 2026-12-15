namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Source-faithful member rename loop from TNationManage.RenameNationName.
/// Delphi dereferences every stored list entry without checking for nil.
/// </summary>
public static class NationRenameMemberPolicy
{
    public static void Apply(IReadOnlyList<INationMember?> members, string newName)
    {
        ArgumentNullException.ThrowIfNull(members);

        // Delphi evaluates Count - 1 once when entering its for-loop.
        int lastIndex = members.Count - 1;
        for (int index = 0; index <= lastIndex; index++)
        {
            // The null-forgiving annotation only suppresses a compile warning;
            // the emitted dereference still throws naturally for a nil entry.
            members[index]!.NationName = newName;
        }
    }
}
