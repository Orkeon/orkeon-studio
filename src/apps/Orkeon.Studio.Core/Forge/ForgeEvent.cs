namespace Orkeon.Studio.Core.Forge;

/// <summary>
/// Wire spellings of the forge event protocol (SPEC-ORKEON-FORGE §6): each the engine's own
/// constant of <c>Orkeon.Constants.Protocol.ForgeEventKinds</c> (Orkeon #526), so a kind the
/// engine renames fails to compile here instead of being skipped on the wire. Studio keeps
/// its own names for what each kind carries, as it reads them; the payloads stay pinned
/// against the CLI's golden lines by <c>ForgeEventParserTests</c>.
/// </summary>
public static class ForgeEventKinds
{
    /// <summary>
    /// Opening event of an engine run: <c>slug</c>, <c>id</c> — the session's stable id, which
    /// its team's <c>forge.json</c> carries once promoted (STUDIO-25) — <c>dir</c>,
    /// <c>format</c>, <c>resumed</c>, <c>engine</c> and <c>budget</c>.
    /// </summary>
    public const string SessionStarted = Orkeon.Constants.Protocol.ForgeEventKinds.SessionStarted;

    /// <summary>The cycle entered a stage.</summary>
    public const string StageEntered = Orkeon.Constants.Protocol.ForgeEventKinds.StageEntered;

    /// <summary>One turn of the assistant — the conversation itself.</summary>
    public const string AssistantMessage = Orkeon.Constants.Protocol.ForgeEventKinds.AssistantMessage;

    /// <summary>
    /// A closed question from the engine. Not in the engine's vocabulary
    /// (<c>Orkeon.Constants.Protocol.ForgeEventKinds.All</c>): only the CLI's golden test of the
    /// event writer spells it. Studio shows such a line as an assistant turn.
    /// </summary>
    public const string QuestionAsked = "question.asked";

    /// <summary>
    /// The folders step (STUDIO-46): <c>folders</c>, the list the engine proposes between the
    /// brief and the plan — each <c>{path, role, purpose}</c>, the folders the request named or
    /// the defaults (<c>/workspace</c> to read when the team reads files, <c>/output</c> to
    /// write), said by <c>defaults</c> (STUDIO-57). The engine then waits for
    /// <see cref="FoldersConfirmed"/>.
    /// </summary>
    public const string FoldersProposed = Orkeon.Constants.Protocol.ForgeEventKinds.FoldersProposed;

    /// <summary>
    /// The structured brief is available — its <c>folders</c> are the confirmed list
    /// (STUDIO-46), without the directories bound behind them; <c>heldFolders</c> are the
    /// folders kept inside the team, each <c>{path, role, dir}</c> with the session directory
    /// the engine created for it (STUDIO-57).
    /// </summary>
    public const string BriefReady = Orkeon.Constants.Protocol.ForgeEventKinds.BriefReady;

    /// <summary>A team plan was proposed.</summary>
    public const string BlueprintReady = Orkeon.Constants.Protocol.ForgeEventKinds.BlueprintReady;

    /// <summary>
    /// <c>forge rephrase</c> answered (STUDIO-57): <c>text</c>, the request rewritten as a clear
    /// brief by the assistant's LLM, and <c>original</c>, what was typed. The verb opens no session.
    /// </summary>
    public const string NeedRephrased = Orkeon.Constants.Protocol.ForgeEventKinds.NeedRephrased;

    /// <summary>One crew file was written.</summary>
    public const string FileWritten = Orkeon.Constants.Protocol.ForgeEventKinds.FileWritten;

    /// <summary>Validation verdict of the rendered crew.</summary>
    public const string ValidationResult = Orkeon.Constants.Protocol.ForgeEventKinds.ValidationResult;

    /// <summary>A repair loop started.</summary>
    public const string RepairStarted = Orkeon.Constants.Protocol.ForgeEventKinds.RepairStarted;

    /// <summary>The sandboxed run started.</summary>
    public const string RunStarted = Orkeon.Constants.Protocol.ForgeEventKinds.RunStarted;

    /// <summary>One task of the run completed.</summary>
    public const string TaskCompleted = Orkeon.Constants.Protocol.ForgeEventKinds.TaskCompleted;

    /// <summary>The token meter moved.</summary>
    public const string CostUpdated = Orkeon.Constants.Protocol.ForgeEventKinds.CostUpdated;

    /// <summary>The sandboxed run finished.</summary>
    public const string RunFinished = Orkeon.Constants.Protocol.ForgeEventKinds.RunFinished;

    /// <summary>The diagnosis produced its verdict.</summary>
    public const string VerdictReady = Orkeon.Constants.Protocol.ForgeEventKinds.VerdictReady;

    /// <summary>
    /// The assistant asked System One a question for its own work (which process, how well a need is
    /// covered, an estimate, the criteria): <c>stage</c>, <c>use</c>, <c>circuit</c>, <c>questions</c>,
    /// <c>answers</c>, <c>model</c> and its tokens. Absent from an engine that predates it, and from a
    /// run started with <c>--no-decision</c>.
    /// </summary>
    public const string SystemOneAnswered = Orkeon.Constants.Protocol.ForgeEventKinds.SystemOneAnswered;

    /// <summary>The engine waits for a human arbitration.</summary>
    public const string DecisionNeeded = Orkeon.Constants.Protocol.ForgeEventKinds.DecisionNeeded;

    /// <summary>The session was promoted to an ordinary folder.</summary>
    public const string Promoted = Orkeon.Constants.Protocol.ForgeEventKinds.Promoted;

    /// <summary>
    /// Once a promotion is written, the session folder took the team folder's name (STUDIO-26):
    /// <c>from</c> and <c>to</c> are the session's slugs, <c>dir</c> its new folder, and
    /// <c>suffixed</c> says the team's own name was already another session's, so a <c>-2</c>…
    /// was added. The session's id does not change: rule R still links it to its team.
    /// </summary>
    public const string SessionRenamed = Orkeon.Constants.Protocol.ForgeEventKinds.SessionRenamed;

    /// <summary>
    /// Something the command could not do, or did on its own account, while everything it was asked
    /// for stands: <c>code</c> (<c>FORGE-…</c>) and <c>message</c>. A session folder the disk would
    /// not rename after a written promotion (STUDIO-26, D-05), a <c>run.cmd</c> too long to launch
    /// anything, a schedule a re-adoption left installed, a mount named twice, a decision mode the
    /// engine derived from the crew, a System One question the assistant went without (budget
    /// spent, or the call failed). Never an error: the run's outcome is its exit code.
    /// </summary>
    public const string Warning = Orkeon.Constants.Protocol.ForgeEventKinds.Warning;

    /// <summary>
    /// Closing event of a cycle, a resume, a promotion and a reopen; mirrors the process exit code.
    /// Schedule, rename and rephrase open no session and emit none.
    /// </summary>
    public const string SessionFinished = Orkeon.Constants.Protocol.ForgeEventKinds.SessionFinished;

    /// <summary>
    /// Where a team folder's schedule stands after <c>forge schedule</c>, <c>--check</c> or
    /// <c>forge unschedule</c> (STUDIO-27): <c>path</c>, <c>state</c> (<c>installed</c> |
    /// <c>absent</c> | <c>stale</c>), <c>reason</c>, <c>expression</c>, <c>family</c>,
    /// <c>names</c> and, for a removal, <c>removed</c>. A refusal is an <c>error</c> instead, whose
    /// <c>command</c> is what a person can run by hand.
    /// </summary>
    public const string ScheduleState = Orkeon.Constants.Protocol.ForgeEventKinds.ScheduleState;

    /// <summary>
    /// <c>forge reopen</c> found or rebuilt the session of a promoted team folder (FORGE-09):
    /// <c>slug</c>, <c>dir</c>, <c>path</c>, the wire <c>state</c> of the session,
    /// <c>rebuilt</c>, and for a rebuild whether the brief was <c>recorded</c> or <c>derived</c>.
    /// </summary>
    public const string TeamReopened = Orkeon.Constants.Protocol.ForgeEventKinds.TeamReopened;

    /// <summary>
    /// <c>forge rename</c> renamed a team (STUDIO-28): <c>from</c> is the folder it had,
    /// <c>path</c> the folder it has now, <c>name</c> the name every title carries. A
    /// <c>session.renamed</c> precedes it when the linked session's folder followed, a
    /// <c>schedule.state</c> when the schedule was reinstalled under the new name. A refusal is an
    /// <c>error</c> instead — and then nothing changed.
    /// </summary>
    public const string TeamRenamed = Orkeon.Constants.Protocol.ForgeEventKinds.TeamRenamed;

    /// <summary>
    /// An anomaly: <c>code</c>, <c>message</c>, <c>recoverable</c> and, for a schedule verb the
    /// operating system refused, the <c>command</c> a person can run instead. A fatal one is the last
    /// thing the engine says before <c>session.finished</c>, or the last of all for a verb that opens no
    /// session. A recoverable one says the session can go
    /// on, not that this run of the engine does: after an invalid edit the engine asks again, after a
    /// spent budget it stops, and only <c>session.finished</c> tells the two apart.
    /// </summary>
    public const string Error = Orkeon.Constants.Protocol.ForgeEventKinds.Error;

    /// <summary>Inbound: the user's next conversation turn (stdin).</summary>
    public const string UserMessage = Orkeon.Constants.Protocol.ForgeEventKinds.UserMessage;

    /// <summary>Inbound: the user's arbitration (stdin).</summary>
    public const string DecisionMade = Orkeon.Constants.Protocol.ForgeEventKinds.DecisionMade;

    /// <summary>Inbound: the amended blueprint that follows a <c>decision.made {edit}</c> (stdin).</summary>
    public const string BlueprintEdited = Orkeon.Constants.Protocol.ForgeEventKinds.BlueprintEdited;

    /// <summary>
    /// Inbound: the answer to <see cref="FoldersProposed"/> (stdin, STUDIO-46) — <c>folders</c>,
    /// the proposal as it is or amended, each <c>{path, role, purpose, dir}</c> where <c>dir</c>
    /// is the real directory the user bound behind the folder (absent: inside the team).
    /// </summary>
    public const string FoldersConfirmed = Orkeon.Constants.Protocol.ForgeEventKinds.FoldersConfirmed;

    /// <summary>
    /// The fill step settled (STUDIO-57): a stdin line Studio sends on « No » or « Continue »,
    /// and the event the engine emits once it read what the folders hold (<c>folders</c>:
    /// <c>path</c>, <c>entries</c>).
    /// </summary>
    public const string FoldersFilled = Orkeon.Constants.Protocol.ForgeEventKinds.FoldersFilled;
}
