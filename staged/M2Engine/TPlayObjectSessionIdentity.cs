namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Session and client-version state declared on Delphi <c>TPlayObject</c>.
/// These are data members rather than service stubs: socket/gate ownership is
/// assigned by the login/gateway host, and the dummy-object constructor applies
/// its own legacy defaults.
/// </summary>
public partial class TPlayObject
{
    /// <summary>Client socket slot (<c>ObjPlayer.pas</c>: <c>m_nSocket: Integer</c>).</summary>
    public int m_nSocket;

    /// <summary>Game-gateway socket index (<c>m_nGSocketIdx: Integer</c>).</summary>
    public int m_nGSocketIdx;

    /// <summary>Owning gateway index (<c>m_nGateIdx: Integer</c>).</summary>
    public int m_nGateIdx;

    /// <summary>Negotiated software-version date (<c>m_nSoftVersionDate: Integer</c>).</summary>
    public int m_nSoftVersionDate;

    /// <summary>Whether the login-notice exchange has completed.</summary>
    public bool m_boLoginNoticeOK;
}
