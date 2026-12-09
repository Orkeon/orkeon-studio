namespace Orkeon.Studio.Core.Forge;

/// <summary>
/// The <c>code</c>s of the engine's <c>warning</c> events (<see cref="ForgeEventKinds.Warning"/>) a
/// screen gives a sentence of its own: each is the engine's own constant of
/// <c>Orkeon.Constants.Protocol.ForgeErrorCodes</c> (Orkeon #532), which holds the warning codes too. A
/// code not listed here is said as the engine wrote it.
/// </summary>
public static class ForgeWarningCodes
{
    /// <summary>The promotion is written, but the session folder could not take the team folder's name (STUDIO-26, D-05).</summary>
    public const string SessionNotRenamed = Orkeon.Constants.Protocol.ForgeErrorCodes.SessionNotRenamed;

    /// <summary>
    /// The team's <c>run.cmd</c> launches nothing: its <c>orkeon</c> command is longer than a
    /// <c>cmd</c> command holds (STUDIO-51). Studio writes the launchers again at adoption, and says
    /// what its own say.
    /// </summary>
    public const string LauncherTooLong = Orkeon.Constants.Protocol.ForgeErrorCodes.LauncherTooLong;
}
