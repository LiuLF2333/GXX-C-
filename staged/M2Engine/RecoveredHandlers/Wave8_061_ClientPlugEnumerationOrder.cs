namespace GameOfGeeM2.CSharp.M2Engine.RecoveredHandlers;

/// <summary>
/// Preserves the FindNext callback ordering used by Delphi's client plug-in scan:
/// every hundredth successful FindNext pumps messages before hashing/adding that
/// result. FindFirst results must be handled separately and do not increment the
/// counter.
/// </summary>
public static class Wave8_061_ClientPlugEnumerationOrder
{
    public static int ProcessNextResult(
        int findNextCount,
        Action processMessages,
        Action processFile)
    {
        ArgumentNullException.ThrowIfNull(processMessages);
        ArgumentNullException.ThrowIfNull(processFile);

        int nextCount = unchecked(findNextCount + 1);
        if (nextCount % 100 == 0)
            processMessages();

        processFile();
        return nextCount;
    }
}
