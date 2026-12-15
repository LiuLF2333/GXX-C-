namespace GameOfGeeM2.CSharp.SelGate;

public interface ISelGateLog
{
    event Action<string>? MessageWritten;
    bool CheckLevel(int level);
    void Write(string message);
}
