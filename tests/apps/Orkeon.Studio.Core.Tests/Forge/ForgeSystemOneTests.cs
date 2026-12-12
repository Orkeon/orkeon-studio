using System.Text.RegularExpressions;
using Orkeon.Constants.Protocol;
using Orkeon.Studio.Core.Events;
using Orkeon.Studio.Core.Forge;

namespace Orkeon.Studio.Core.Tests.Forge;

/// <summary>
/// System One in the forge: the decision mode a new session designs its crew for
/// (<c>--crew-decision</c>), the assistant's own switch (<c>--no-decision</c>), and what the session's
/// stream says of both: the mode, the assistant's circuit, its System One calls, and the passes of a
/// trial that runs with the decision models then without.
/// </summary>
public sealed partial class ForgeSystemOneTests
{
    private static OrkeonEvent Parse(string line)
    {
        Assert.True(OrkeonEventParser.TryParse(line, out var orkeonEvent), line);
        return orkeonEvent!;
    }

    [Fact]
    public void The_crews_mode_is_passed_to_a_new_session_only()
    {
        Assert.Equal(
            ["forge", "--events", "jsonl", "--crew-decision", "optional", "--", "une veille"],
            ForgeArgumentsBuilder.Build(new ForgeStartRequest { Need = "une veille", CrewDecision = "Optional" }));

        // A resume keeps the mode the session was created with: the engine refuses another.
        Assert.Equal(
            ["forge", "resume", "veille", "--events", "jsonl"],
            ForgeArgumentsBuilder.Build(new ForgeStartRequest { ResumeSlug = "veille", CrewDecision = "required" }));

        // A reopen shapes no cycle, and a mode the engine does not know is not passed.
        Assert.Equal(
            ["forge", "reopen", "/teams/veille", "--events", "jsonl"],
            ForgeArgumentsBuilder.Build(new ForgeStartRequest { ReopenDirectory = "/teams/veille", CrewDecision = "required", NoDecision = true }));
        Assert.Equal(
            ["forge", "--events", "jsonl", "--", "une veille"],
            ForgeArgumentsBuilder.Build(new ForgeStartRequest { Need = "une veille", CrewDecision = "sometimes" }));
    }

    [Fact]
    public void The_assistants_switch_goes_with_every_run_but_an_adoption()
    {
        Assert.Equal(
            ["forge", "--events", "jsonl", "--dry", "--no-decision", "--", "une veille"],
            ForgeArgumentsBuilder.Build(new ForgeStartRequest { Need = "une veille", Dry = true, NoDecision = true }));
        Assert.Equal(
            ["forge", "resume", "veille", "--events", "jsonl", "--no-decision"],
            ForgeArgumentsBuilder.Build(new ForgeStartRequest { ResumeSlug = "veille", NoDecision = true }));

        // An adoption asks System One nothing, and the engine refuses the switch beside it.
        Assert.Equal(
            ["forge", "resume", "veille", "--events", "jsonl", "--adopt"],
            ForgeArgumentsBuilder.Build(new ForgeStartRequest { ResumeSlug = "veille", Adopt = true, NoDecision = true }));
    }

    [Fact]
    public void Nothing_is_passed_when_nothing_is_asked()
    {
        // The command line of an engine that predates both options.
        Assert.Equal(
            ["forge", "--events", "jsonl", "--", "une veille"],
            ForgeArgumentsBuilder.Build(new ForgeStartRequest { Need = "une veille" }));
        // « No » is the engine's own default: it is never spelt on the command line.
        Assert.Equal(
            ["forge", "--events", "jsonl", "--", "une veille"],
            ForgeArgumentsBuilder.Build(new ForgeStartRequest { Need = "une veille", CrewDecision = ForgeCrewDecisions.None }));
        Assert.Equal(["none", "optional", "required"], ForgeCrewDecisions.All);
    }

    [Fact]
    public void The_session_states_the_crews_mode_and_the_assistants_circuit()
    {
        var model = new ForgeSessionModel();
        Assert.Null(model.CrewDecision);

        model.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"session.started","slug":"veille","dir":"/s/veille","format":"yaml","crewDecision":"optional","forgeCircuit":"off","forgeCircuitCause":"switch"}"""));

        Assert.Equal(ForgeCrewDecisions.Optional, model.CrewDecision);
        Assert.Equal("off", model.ForgeCircuit);
        Assert.Equal("switch", model.ForgeCircuitCause);
        Assert.Null(model.ForgeCircuitDetail);

        // An engine that predates the modes says none of it.
        var older = new ForgeSessionModel();
        older.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"session.started","slug":"veille","dir":"/s/veille","format":"yaml"}"""));
        Assert.Null(older.CrewDecision);
        Assert.Null(older.ForgeCircuit);
    }

    [Fact]
    public void The_assistants_System_One_calls_are_counted_with_their_tokens()
    {
        var model = new ForgeSessionModel();
        model.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"session.started","slug":"veille","dir":"/s/veille","forgeCircuit":"on"}"""));
        model.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"systemone.answered","stage":"compose","use":"process","circuit":"on","questions":1,"answers":1,"model":"d1","inputTokens":120,"outputTokens":4,"durationMs":80}"""));
        model.Feed(Parse("""{"v":2,"seq":3,"ts":"t","kind":"systemone.answered","stage":"compose","use":"coverage","circuit":"on","questions":3,"answers":3}"""));
        model.Feed(Parse("""{"v":2,"seq":4,"ts":"t","kind":"cost.updated","tokens":5000,"systemOneTokens":248}"""));

        Assert.Equal(2, model.SystemOneAnswers);
        Assert.Equal(248, model.SystemOneTokens);
        Assert.Equal(5000, model.TokensSpent);

        // A later reading that names no System One figure keeps the last one.
        model.Feed(Parse("""{"v":2,"seq":5,"ts":"t","kind":"cost.updated","tokens":6000}"""));
        Assert.Equal(248, model.SystemOneTokens);
    }

    [Fact]
    public void A_trial_of_a_crew_that_runs_either_way_names_its_passes_and_judges_each()
    {
        var model = new ForgeSessionModel();
        model.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"run.started","run":1,"passes":2,"pass":1,"circuit":"on"}"""));
        Assert.Equal((1, 2, "on"), (model.TrialPass, model.TrialPasses, model.TrialCircuit));

        model.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"run.started","run":1,"passes":2,"pass":2,"circuit":"off","cause":"trial"}"""));
        Assert.Equal((2, 2, "off"), (model.TrialPass, model.TrialPasses, model.TrialCircuit));

        model.Feed(Parse("""{"v":2,"seq":3,"ts":"t","kind":"verdict.ready","score":0.7,"passing":false,"judge":"llm","findings":[],"suggestions":[],"passes":[{"circuit":"on","passing":true,"score":0.9,"tokens":1200},{"circuit":"off","passing":false,"score":0.5}]}"""));

        Assert.NotNull(model.Verdict);
        Assert.Equal(
            [new ForgeVerdictPassView("on", true, 0.9), new ForgeVerdictPassView("off", false, 0.5)],
            model.Verdict.Passes);

        // A single-pass trial of an older engine carries no pass.
        var older = new ForgeSessionModel();
        older.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"run.started","run":1}"""));
        older.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"verdict.ready","score":1,"passing":true,"judge":"llm","findings":[],"suggestions":[]}"""));
        Assert.Null(older.TrialPass);
        Assert.Empty(older.Verdict!.Passes);
    }

    /// <summary>
    /// A crew that runs either way is judged once per pass. A criterion is as good as its worst finding,
    /// whichever pass it comes from, and an <c>info</c> finding (a pass that was not run) fails nothing.
    /// </summary>
    [Fact]
    public void A_two_pass_verdict_shows_each_criterion_by_its_worst_finding_and_an_info_finding_as_a_remark()
    {
        var model = new ForgeSessionModel();
        model.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"brief.ready","brief":{"goal":"g","acceptance":[{"id":"A1","statement":"The summary names its sources","kind":"must"}]}}"""));
        model.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"verdict.ready","score":0.4,"passing":false,"judge":"llm","suggestions":[],"findings":[{"id":"F1","severity":"minor","acceptance":"A1","statement":"one source is vague","circuit":"on"},{"id":"F2","severity":"major","acceptance":"A1","statement":"no source at all","circuit":"off"},{"id":"F-PASS-ON-SKIPPED","severity":"info","statement":"The trial ran without System One only","evidence":"no-provider","circuit":"off"}]}"""));

        Assert.Equal(["on", "off", "off"], model.Verdict!.Findings.Select(finding => finding.Circuit));
        var checklist = model.BuildChecklist();

        var skipped = Assert.Single(checklist, line => line.Statement.StartsWith("The trial ran without", StringComparison.Ordinal));
        Assert.True(skipped.IsRemark);
        var criterion = Assert.Single(checklist, line => line.Statement == "The summary names its sources");
        Assert.False(criterion.IsRemark);
        Assert.Equal(false, criterion.Passed);
        Assert.Contains("no source at all", criterion.Detail, StringComparison.Ordinal);
        // The verdict names no pass of its own (an off-only trial): no line names one.
        Assert.All(checklist, line => Assert.Null(line.Circuit));

        // The worst finding first, the remark last: the order the findings come in decides nothing.
        var reversed = new ForgeSessionModel();
        reversed.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"brief.ready","brief":{"goal":"g","acceptance":[{"id":"A1","statement":"The summary names its sources","kind":"must"}]}}"""));
        reversed.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"verdict.ready","score":0.4,"passing":false,"judge":"llm","suggestions":[],"findings":[{"id":"F2","severity":"major","acceptance":"A1","statement":"no source at all","circuit":"on"},{"id":"F1","severity":"minor","acceptance":"A1","statement":"one source is vague","circuit":"off"}]}"""));

        var worstFirst = Assert.Single(reversed.BuildChecklist());
        Assert.False(worstFirst.IsRemark);
        Assert.Equal(false, worstFirst.Passed);
        Assert.Contains("no source at all", worstFirst.Detail, StringComparison.Ordinal);
    }

    private const string TwoCriteria =
        """{"v":2,"seq":1,"ts":"t","kind":"brief.ready","brief":{"goal":"g","acceptance":[{"id":"A1","statement":"The summary names its sources","kind":"must"},{"id":"A2","statement":"The summary fits one page","kind":"must"}]}}""";

    /// <summary>
    /// Both passes of a trial can leave the same mechanical finding, word for word: each line of a
    /// two-pass verdict carries the pass of its finding, a criterion the pass of its worst one.
    /// </summary>
    [Fact]
    public void A_two_pass_verdict_says_which_pass_each_finding_comes_from()
    {
        var model = new ForgeSessionModel();
        model.Feed(Parse(TwoCriteria));
        model.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"verdict.ready","score":0,"passing":false,"judge":"deterministic","suggestions":[],"findings":[{"id":"F-RUN","severity":"blocking","statement":"The crew did not complete its run.","evidence":"timeout","circuit":"on"},{"id":"F-RUN","severity":"blocking","statement":"The crew did not complete its run.","circuit":"off"},{"id":"F1","severity":"major","acceptance":"A1","statement":"no source at all","circuit":"off"}],"passes":[{"circuit":"on","passing":false,"score":0},{"circuit":"off","passing":false,"score":0}]}"""));

        var checklist = model.BuildChecklist();

        Assert.Equal(
            [("The crew did not complete its run.", "on"), ("The crew did not complete its run.", "off"), ("The summary names its sources", "off"), ("The summary fits one page", null)],
            checklist.Select(line => (line.Statement, line.Circuit)));
    }

    /// <summary>
    /// The verdict names one judge, the first pass's. A pass that failed without a finding on any
    /// criterion may have had the mechanical checks alone: a criterion nobody found fault with is then
    /// « judge for yourself », never a ✔ for a pass no judge looked at.
    /// </summary>
    [Fact]
    public void A_criterion_is_not_met_for_a_pass_no_judge_looked_at()
    {
        var unjudged = new ForgeSessionModel();
        unjudged.Feed(Parse(TwoCriteria));
        unjudged.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"verdict.ready","score":0,"passing":false,"judge":"llm","suggestions":[],"findings":[{"id":"F-RUN","severity":"blocking","statement":"The crew did not complete its run.","circuit":"off"}],"passes":[{"circuit":"on","passing":true,"score":0.9},{"circuit":"off","passing":false,"score":0}]}"""));
        Assert.All(unjudged.BuildChecklist().Skip(1), line => Assert.Null(line.Passed));

        // A pass that failed on a criterion was judged: the criterion it found no fault with is met.
        var judged = new ForgeSessionModel();
        judged.Feed(Parse(TwoCriteria));
        judged.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"verdict.ready","score":0.4,"passing":false,"judge":"llm","suggestions":[],"findings":[{"id":"F1","severity":"major","acceptance":"A1","statement":"no source at all","circuit":"off"}],"passes":[{"circuit":"on","passing":true,"score":0.9},{"circuit":"off","passing":false,"score":0.4}]}"""));
        Assert.Equal([false, true], judged.BuildChecklist().Select(line => line.Passed));

        // Two passes that pass, and a single-pass verdict, read as they always did.
        var passing = new ForgeSessionModel();
        passing.Feed(Parse(TwoCriteria));
        passing.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"verdict.ready","score":0.9,"passing":true,"judge":"llm","suggestions":[],"findings":[],"passes":[{"circuit":"on","passing":true,"score":0.9},{"circuit":"off","passing":true,"score":0.9}]}"""));
        Assert.Equal([true, true], passing.BuildChecklist().Select(line => line.Passed));
        var single = new ForgeSessionModel();
        single.Feed(Parse(TwoCriteria));
        single.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"verdict.ready","score":0.4,"passing":false,"judge":"llm","suggestions":[],"findings":[{"id":"F-RUN","severity":"blocking","statement":"The crew did not complete its run."}],"passes":[{"circuit":"off","passing":false,"score":0.4}]}"""));
        Assert.Equal([false, true, true], single.BuildChecklist().Select(line => line.Passed));
    }

    /// <summary>
    /// A trial ends with the run of the engine that started it. The bench that crashes on the first
    /// pass of two writes that pass's <c>run.finished</c>, then fails: no second pass ever ends it.
    /// </summary>
    [Fact]
    public void A_two_pass_trial_that_ends_at_its_first_pass_is_over()
    {
        const string FirstPass = """{"v":2,"seq":1,"ts":"t","kind":"run.started","run":1,"passes":2,"pass":1,"circuit":"on"}""";
        const string FirstPassEnds = """{"v":2,"seq":2,"ts":"t","kind":"run.finished","run":1,"success":false,"circuit":"on"}""";

        var crashed = new ForgeSessionModel();
        crashed.Feed(Parse(FirstPass));
        crashed.Feed(Parse(FirstPassEnds));
        Assert.True(crashed.RunInProgress);
        crashed.Feed(Parse("""{"v":2,"seq":3,"ts":"t","kind":"error","code":"FORGE-STAGE-FAILED","message":"The test bench crashed: boom","recoverable":false}"""));
        Assert.False(crashed.RunInProgress);
        Assert.Equal((null, null, null), (crashed.TrialPass, crashed.TrialPasses, crashed.TrialCircuit));

        // A budget spent between the passes ends the session with no error at all.
        var spent = new ForgeSessionModel();
        spent.Feed(Parse(FirstPass));
        spent.Feed(Parse(FirstPassEnds));
        spent.Feed(Parse("""{"v":2,"seq":3,"ts":"t","kind":"session.finished","status":"budget","exitCode":0}"""));
        Assert.False(spent.RunInProgress);
        Assert.Null(spent.TrialPass);

        // A process stopped or dead writes nothing more: the client says it is gone.
        var stopped = new ForgeSessionModel();
        stopped.Feed(Parse(FirstPass));
        Assert.True(stopped.RunInProgress);
        stopped.AcknowledgeEngineExit();
        Assert.False(stopped.RunInProgress);
        Assert.Equal((null, null, null), (stopped.TrialPass, stopped.TrialPasses, stopped.TrialCircuit));

        // And a model nobody told starts its next run of the engine composing, not trying.
        var next = new ForgeSessionModel();
        next.Feed(Parse(FirstPass));
        next.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"session.started","slug":"veille","dir":"/s/veille","format":"yaml","resumed":true}"""));
        Assert.False(next.RunInProgress);
        Assert.Null(next.TrialPasses);
    }

    /// <summary>
    /// A resume after a budget stop between the passes keeps the pass that ran: the engine starts the
    /// second one alone, and the trial ends with it.
    /// </summary>
    [Fact]
    public void A_resume_that_keeps_the_first_pass_runs_the_second_alone()
    {
        var model = new ForgeSessionModel();
        model.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"session.started","slug":"veille","dir":"/s/veille","format":"yaml","resumed":true,"crewDecision":"optional"}"""));
        model.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"run.started","run":1,"passes":2,"pass":2,"circuit":"off","cause":"trial"}"""));
        Assert.True(model.RunInProgress);
        Assert.Equal((2, 2, "off"), (model.TrialPass, model.TrialPasses, model.TrialCircuit));

        model.Feed(Parse("""{"v":2,"seq":3,"ts":"t","kind":"run.finished","run":1,"success":true,"circuit":"off","mailActions":[{"kind":"send","to":"a@example.org","subject":"second"}]}"""));
        Assert.False(model.RunInProgress);
        // Each simulated mail action knows the pass it was simulated in.
        Assert.Equal("off", Assert.Single(model.MailActions).Circuit);
    }

    /// <summary>
    /// The options and the severity above are the forge's own spelling, which Studio cannot reference:
    /// each is read off the engine's source, where a rename would otherwise pass unseen. The
    /// <c>systemone.answered</c> kind is the engine's constant, which Studio aliases: its row checks that
    /// System One still emits it, where the session reads its calls.
    /// </summary>
    [Theory]
    [InlineData("ForgeCommand.cs", "\"--crew-decision\"")]
    [InlineData("ForgeCommand.cs", "\"--no-decision\"")]
    [InlineData("ForgeSystemOne.cs", "Emit(ForgeEventKinds.SystemOneAnswered,")]
    [InlineData("ForgeRunStages.cs", "Severity = \"info\"")]
    public void What_Studio_reads_of_the_forge_is_spelt_as_the_forge_writes_it(string file, string spelling) =>
        Assert.Contains(spelling, ForgeSource(file), StringComparison.Ordinal);

    /// <summary>
    /// The fields Studio reads off the forge's events, each looked for in the payload of the event it
    /// is read from, comments stripped: a member the engine writes in full (<c>circuit = …</c>) or by
    /// its name alone (<c>pass,</c>), never a lambda or a local of the same name elsewhere in the file.
    /// A nested row looks in the objects of the payload's <c>passes</c> list.
    /// </summary>
    [Theory]
    [InlineData("ForgeEventWriter.cs", "session.started", "crewDecision", false)]
    [InlineData("ForgeEventWriter.cs", "session.started", "forgeCircuit", false)]
    [InlineData("ForgeEventWriter.cs", "session.started", "forgeCircuitCause", false)]
    [InlineData("ForgeEventWriter.cs", "session.started", "forgeCircuitDetail", false)]
    [InlineData("ForgeEventWriter.cs", "error", "terminal", false)]
    [InlineData("ForgeCost.cs", "cost.updated", "systemOneTokens", false)]
    [InlineData("ForgeRunStages.cs", "run.started", "passes", false)]
    [InlineData("ForgeRunStages.cs", "run.started", "pass", false)]
    [InlineData("ForgeRunStages.cs", "run.started", "circuit", false)]
    [InlineData("ForgeRunStages.cs", "run.finished", "circuit", false)]
    [InlineData("ForgeRunStages.cs", "run.finished", "mailActions", false)]
    [InlineData("ForgeRunStages.cs", "task.completed", "circuit", false)]
    [InlineData("ForgeRunStages.cs", "verdict.ready", "findings", false)]
    [InlineData("ForgeRunStages.cs", "verdict.ready", "judge", false)]
    [InlineData("ForgeRunStages.cs", "verdict.ready", "passes", false)]
    [InlineData("ForgeRunStages.cs", "verdict.ready", "circuit", true)]
    [InlineData("ForgeRunStages.cs", "verdict.ready", "passing", true)]
    [InlineData("ForgeRunStages.cs", "verdict.ready", "score", true)]
    public void A_field_Studio_reads_is_in_the_event_the_forge_writes(string file, string kind, string field, bool inPasses)
    {
        var payloads = PayloadsOf(ForgeSource(file), kind);
        Assert.True(payloads.Count > 0, $"{file} no longer emits \"{kind}\" with an anonymous payload: find where the forge now writes it.");

        var member = new Regex(@"[{,]\s*" + Regex.Escape(field) + @"\s*(?:=(?![=>])|,|\})", RegexOptions.CultureInvariant);
        Assert.All(payloads, payload =>
        {
            var scope = payload;
            if (inPasses)
            {
                var list = PassesMemberPattern().Match(payload);
                Assert.True(list.Success, $"{file} writes \"{kind}\" without 'passes'.");
                scope = Assert.Single(BlockFrom(payload, list.Index + list.Length));
            }

            Assert.True(member.IsMatch(scope), $"{file} writes \"{kind}\" without '{field}'{(inPasses ? " in its passes" : "")}: make ForgeSessionModel read what the forge now writes.");
        });
    }

    /// <summary>
    /// The forge writes three <c>error</c> payloads, and only the one with a cause carries the circuit's
    /// sentence (Orkeon #467): Studio reads <c>cause</c> and <c>detail</c> off that one.
    /// </summary>
    [Fact]
    public void The_forge_error_with_a_cause_carries_its_detail()
    {
        var member = static (string field) =>
            new Regex(@"[{,]\s*" + Regex.Escape(field) + @"\s*(?:=(?![=>])|,|\})", RegexOptions.CultureInvariant);
        var withCause = PayloadsOf(ForgeSource("ForgeEventWriter.cs"), "error").Where(payload => member("cause").IsMatch(payload)).ToList();

        Assert.True(withCause.Count > 0, "ForgeEventWriter.cs no longer writes an \"error\" with 'cause': make ForgeSessionModel read what the forge now writes.");
        Assert.All(withCause, payload => Assert.Matches(member("detail"), payload));
    }

    /// <summary>A finding travels as the record is serialized: the pass it comes from is the record's <c>circuit</c>.</summary>
    [Fact]
    public void A_finding_is_written_with_the_circuit_of_its_pass()
    {
        var source = ForgeSource("ForgeVerdict.cs");
        var from = source.IndexOf("sealed record ForgeFinding", StringComparison.Ordinal);
        Assert.True(from >= 0, "ForgeVerdict.cs no longer declares ForgeFinding.");
        var record = Assert.Single(BlockFrom(source, from, anonymous: false));

        Assert.Matches(@"\[JsonPropertyName\(""circuit""\)\]\s*public string\? Circuit", record);
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex BlockCommentPattern();

    [GeneratedRegex(@"//[^\r\n]*")]
    private static partial Regex LineCommentPattern();

    [GeneratedRegex(@"[{,]\s*passes\s*=", RegexOptions.CultureInvariant)]
    private static partial Regex PassesMemberPattern();

    /// <summary>A file of the forge (Orkeon.Forge, else the tool's forge verb), off the Orkeon checkout, comments stripped.</summary>
    private static string ForgeSource(string file)
    {
        var scripting = Path.Combine(Orkeon.Studio.Tests.Shared.OrkeonSources.Root(), "src", "scripting");
        var library = Path.Combine(scripting, "Orkeon.Forge", file);
        var verb = Path.Combine(scripting, "Orkeon.Scripting.Cli", "Commands", "Forge", file);
        // A name in both would make the pick silent: the test must say which one it reads.
        Assert.False(File.Exists(library) && File.Exists(verb), $"{file} is in both Orkeon.Forge and the CLI's forge verb.");
        var path = File.Exists(library) ? library : verb;
        Assert.True(File.Exists(path), $"{file} is no longer in the Orkeon checkout.");
        return LineCommentPattern().Replace(BlockCommentPattern().Replace(File.ReadAllText(path), ""), "");
    }

    /// <summary>
    /// The anonymous payload of every <c>Emit(kind, new { … })</c> of <paramref name="source"/>, the kind
    /// written as its literal or as the engine's constant (<c>ForgeEventKinds.TaskCompleted</c>, Orkeon #530).
    /// </summary>
    private static List<string> PayloadsOf(string source, string kind)
    {
        var constant = typeof(Orkeon.Constants.Protocol.ForgeEventKinds)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Single(field => field.IsLiteral && Equals(field.GetRawConstantValue(), kind))
            .Name;
        var spelling = @"(?:""" + Regex.Escape(kind) + @"""|ForgeEventKinds\." + constant + @"\b)";
        var payloads = new List<string>();
        foreach (Match call in Regex.Matches(source, @"\bEmit\(\s*" + spelling + @"\s*,", RegexOptions.CultureInvariant))
        {
            var end = source.IndexOf(';', call.Index);
            payloads.AddRange(BlockFrom(end < 0 ? source[call.Index..] : source[call.Index..end], call.Length));
        }

        return payloads;
    }

    /// <summary>
    /// The first braced block of <paramref name="source"/> from <paramref name="from"/>, braces included:
    /// an anonymous object (<c>new { … }</c>), or any block when <paramref name="anonymous"/> is false.
    /// None when there is no such block.
    /// </summary>
    private static List<string> BlockFrom(string source, int from, bool anonymous = true)
    {
        var opening = Regex.Match(source[from..], anonymous ? @"\bnew\s*\{" : @"\{", RegexOptions.CultureInvariant);
        if (!opening.Success)
            return [];

        var open = from + opening.Index + opening.Length - 1;
        var depth = 0;
        for (var index = open; index < source.Length; index++)
        {
            if (source[index] == '{')
                depth++;
            else if (source[index] == '}' && --depth == 0)
                return [source[open..(index + 1)]];
        }

        return [];
    }

    /// <summary>
    /// An <c>error</c> the engine calls recoverable says nothing of its run: after an edit it refuses at
    /// the arbitration the engine asks again, and a trial is under way until the stream, or the end of
    /// the process, says the run ended. A fatal one is the last thing the engine says of its work.
    /// </summary>
    [Fact]
    public void A_recoverable_error_does_not_end_the_trial_and_a_fatal_one_does()
    {
        const string FirstPass = """{"v":2,"seq":1,"ts":"t","kind":"run.started","run":1,"passes":2,"pass":1,"circuit":"on"}""";

        var recoverable = new ForgeSessionModel();
        recoverable.Feed(Parse(FirstPass));
        recoverable.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"error","code":"FORGE-BLUEPRINT-INVALID","message":"the plan names no agent","recoverable":true}"""));
        Assert.True(recoverable.LastError!.Recoverable);
        Assert.True(recoverable.RunInProgress);
        Assert.Equal((1, 2, "on"), (recoverable.TrialPass, recoverable.TrialPasses, recoverable.TrialCircuit));

        // A recoverable error the engine stops on (a spent budget) is followed by session.finished.
        recoverable.Feed(Parse("""{"v":2,"seq":3,"ts":"t","kind":"error","code":"FORGE-BUDGET-EXHAUSTED","message":"The session's tokens budget is exhausted.","recoverable":true}"""));
        Assert.True(recoverable.RunInProgress);
        recoverable.Feed(Parse("""{"v":2,"seq":4,"ts":"t","kind":"session.finished","status":"abandoned","exitCode":0}"""));
        Assert.False(recoverable.RunInProgress);
        Assert.Null(recoverable.TrialPasses);

        var fatal = new ForgeSessionModel();
        fatal.Feed(Parse(FirstPass));
        fatal.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"error","code":"FORGE-STAGE-FAILED","message":"boom","recoverable":false}"""));
        Assert.False(fatal.RunInProgress);
        Assert.Equal((null, null, null), (fatal.TrialPass, fatal.TrialPasses, fatal.TrialCircuit));

        // An error that does not say is taken as fatal, as it was read before the field.
        var silent = new ForgeSessionModel();
        silent.Feed(Parse(FirstPass));
        silent.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"error","code":"X","message":"m"}"""));
        Assert.False(silent.RunInProgress);
    }

    /// <summary>
    /// Whether the process goes on is the engine's <c>terminal</c> (Orkeon #453), not <c>recoverable</c>,
    /// which says the session can be resumed later: an unrecoverable error it carries on after leaves
    /// the trial running, and a resumable one it stops on ends it. Without the field, as before.
    /// </summary>
    [Theory]
    [InlineData("\"recoverable\":false,\"terminal\":false", false, false, true)]
    [InlineData("\"recoverable\":true,\"terminal\":true", true, true, false)]
    [InlineData("\"recoverable\":false,\"terminal\":true", false, true, false)]
    [InlineData("\"recoverable\":true,\"terminal\":false", true, false, true)]
    [InlineData("\"recoverable\":false", false, null, false)]
    [InlineData("\"recoverable\":true", true, null, true)]
    public void The_terminal_flag_says_whether_the_trial_goes_on(string flags, bool recoverable, bool? terminal, bool goesOn)
    {
        var model = new ForgeSessionModel();
        model.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"run.started","run":1,"passes":2,"pass":1,"circuit":"on"}"""));

        model.Feed(Parse("{\"v\":2,\"seq\":2,\"ts\":\"t\",\"kind\":\"error\",\"code\":\"FORGE-BRIEF-INVALID\",\"message\":\"m\"," + flags + "}"));

        Assert.Equal(recoverable, model.LastError!.Recoverable);
        Assert.Equal(terminal, model.LastError.Terminal);
        Assert.Equal(!goesOn, model.LastError.GoesNoFurther);
        Assert.Equal(goesOn, model.RunInProgress);
    }

    /// <summary>The cause of a circuit off rides on the refusal of a trial that needs it, <c>no-key</c> among them (Orkeon #451).</summary>
    [Fact]
    public void A_decision_unavailable_error_keeps_its_cause()
    {
        var model = new ForgeSessionModel();

        model.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"error","code":"FORGE-DECISION-UNAVAILABLE","message":"the decision circuit is off: no TypeSafe API key: set the environment variable TYPESAFE_API_KEY, or Orkeon:TypeSafe:ApiKey","recoverable":false,"terminal":true,"cause":"no-key"}"""));

        Assert.Equal(DecisionCircuitCauses.NoKey, model.LastError!.Cause);
        Assert.True(model.LastError.GoesNoFurther);
        Assert.Contains("TYPESAFE_API_KEY", model.LastError.Message, StringComparison.Ordinal);
        Assert.Null(model.LastError.Detail);
    }

    /// <summary>The off circuit's sentence of a Liquid provider without its key, as the engine writes it (<c>DecisionApiKey.Missing</c>).</summary>
    private const string NoKeyDetail = "no Liquid API key: set the environment variable LIQUID_API_KEY, or Orkeon:Liquid:ApiKey";

    /// <summary>
    /// The engine's <c>FORGE-DECISION-UNAVAILABLE</c> message for a <c>required</c> crew with the circuit off
    /// for <c>no-key</c> (<c>ForgeWorkshop.UnavailableDecisionMessage</c> over <c>DecisionCircuit.OffReason</c>):
    /// the off reason already ends with the detail. The method is internal to Orkeon.Forge, which Studio
    /// does not reference: <see cref="The_engines_unavailable_message_ends_its_off_reason_with_the_detail"/> pins its parts.
    /// </summary>
    private const string NoKeyUnavailableMessage =
        "The crew's decision mode is 'required' and the decision circuit is off: " + NoKeyDetail
        + ": give the decision provider its key before its trial.";

    /// <summary>
    /// The refusal carries the off circuit's own sentence beside its cause (Orkeon #467): it is kept as
    /// written, and the headline says it once. The engine's message already ends its off reason with it,
    /// so the headline is the code and the message; a message that lacks it (an engine that words it
    /// otherwise) is followed by it; a blank detail is no detail.
    /// </summary>
    [Fact]
    public void A_decision_unavailable_error_says_the_engines_detail_once()
    {
        var model = new ForgeSessionModel();

        model.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"error","code":"FORGE-DECISION-UNAVAILABLE","message":""" + Json(NoKeyUnavailableMessage) + ""","recoverable":false,"terminal":true,"cause":"no-key","detail":""" + Json(NoKeyDetail) + "}"));

        Assert.Equal(NoKeyDetail, model.LastError!.Detail);
        Assert.Equal("FORGE-DECISION-UNAVAILABLE: " + NoKeyUnavailableMessage, model.LastError.Headline);
        Assert.Single(Regex.Matches(model.LastError.Headline, Regex.Escape(NoKeyDetail)));

        // A message that does not say the detail is followed by it, its closing full stop giving way.
        var other = new ForgeSessionModel();
        other.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"error","code":"FORGE-DECISION-UNAVAILABLE","message":"The decision models are off.","recoverable":false,"terminal":true,"cause":"no-key","detail":""" + Json(NoKeyDetail) + "}"));
        Assert.Equal("FORGE-DECISION-UNAVAILABLE: The decision models are off: " + NoKeyDetail, other.LastError!.Headline);

        // Without a detail, or with a blank one, the headline is the code and the message, as before.
        var older = new ForgeSessionModel();
        older.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"error","code":"FORGE-DECISION-UNAVAILABLE","message":"Off.","recoverable":false,"terminal":true,"cause":"settings"}"""));
        Assert.Equal("FORGE-DECISION-UNAVAILABLE: Off.", older.LastError!.Headline);
        var blank = new ForgeSessionModel();
        blank.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"error","code":"FORGE-DECISION-UNAVAILABLE","message":"Off.","recoverable":false,"terminal":true,"cause":"no-key","detail":"  "}"""));
        Assert.Null(blank.LastError!.Detail);
        Assert.Equal("FORGE-DECISION-UNAVAILABLE: Off.", blank.LastError.Headline);
        Assert.Equal("FORGE-DECISION-UNAVAILABLE: Off.", new ForgeErrorInfo("FORGE-DECISION-UNAVAILABLE", "Off.", false) { Detail = " " }.Headline);
    }

    /// <summary>
    /// The sentence the tests above feed is the engine's: the refusal joins the off reason and its remedy
    /// (<c>ForgeWorkshop.UnavailableDecisionMessage</c>), the off reason of <c>no-key</c> ends with the
    /// detail (<c>DecisionCircuit.OffReason</c>), and the error carries that same detail.
    /// </summary>
    [Fact]
    public void The_engines_unavailable_message_ends_its_off_reason_with_the_detail()
    {
        var command = ForgeSource("ForgeWorkshop.Compose.cs");
        Assert.Contains("$\"The crew's decision mode is 'required' and {hostCircuit.OffReason}: \"", command, StringComparison.Ordinal);
        Assert.Contains("\"give the decision provider its key before its trial.\"", command, StringComparison.Ordinal);
        Assert.Matches(@"ErrorWithCause\([^;]*hostCircuit\.Detail\)", command);

        var circuitPath = Path.Combine(
            Orkeon.Studio.Tests.Shared.OrkeonSources.Root(), "src", "core", "Orkeon.Application", "Crew", "Execution", "DecisionCircuit.cs");
        Assert.True(File.Exists(circuitPath), "DecisionCircuit.cs is no longer in the Orkeon checkout.");
        Assert.Contains(
            "DecisionCircuitCause.NoKey => \"the decision circuit is off: \" + (Detail ?? ",
            File.ReadAllText(circuitPath),
            StringComparison.Ordinal);
    }

    /// <summary>
    /// The settings refusal's code (Orkeon #473, #475) is the engine's constant, and both the cycle and the
    /// rephrase write it: the wizard sends that refusal to the settings, recoverable or not.
    /// </summary>
    [Fact]
    public void The_settings_refusal_code_is_the_engines()
    {
        Assert.Equal("FORGE-SETTINGS-REFUSED", Orkeon.Studio.Core.Forge.ForgeErrorCodes.SettingsRefused);
        Assert.Matches(@"events\.Error\(ForgeErrorCodes\.SettingsRefused,[^;]*recoverable: resumed", ForgeSource("ForgeWorkshop.Compose.cs"));
        Assert.Contains("SettingsRefusedCode = ForgeErrorCodes.SettingsRefused;", ForgeSource("ForgeRephrase.cs"), StringComparison.Ordinal);
    }

    private static string Json(string text) => System.Text.Json.JsonSerializer.Serialize(text);

    /// <summary>The session states the off circuit's own sentence beside its cause (<c>forgeCircuitDetail</c>, Orkeon #467).</summary>
    [Fact]
    public void The_session_keeps_the_engines_detail_of_the_assistants_circuit()
    {
        var model = new ForgeSessionModel();

        model.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"session.started","slug":"veille","dir":"/s/veille","format":"yaml","forgeCircuit":"off","forgeCircuitCause":"no-key","forgeCircuitDetail":"no Liquid API key: set the environment variable LIQUID_API_KEY, or Orkeon:Liquid:ApiKey"}"""));
        Assert.Equal("no Liquid API key: set the environment variable LIQUID_API_KEY, or Orkeon:Liquid:ApiKey", model.ForgeCircuitDetail);

        // A new run of the engine that gives none forgets the previous one's.
        model.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"session.started","slug":"veille","dir":"/s/veille","format":"yaml","forgeCircuit":"on"}"""));
        Assert.Null(model.ForgeCircuitDetail);
    }

    /// <summary>
    /// A line keeps what was known of its trial when it was read: the pass count under way is forgotten
    /// with the run of the engine, and a trial that died during its first pass still says its lines
    /// come from a trial in two passes.
    /// </summary>
    [Fact]
    public void A_line_remembers_that_its_trial_took_two_passes_once_the_engine_is_gone()
    {
        var model = new ForgeSessionModel();
        model.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"run.started","run":1,"passes":2,"pass":1,"circuit":"on"}"""));
        model.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"task.completed","taskId":"read","agentRole":"Analyst","success":true,"circuit":"on"}"""));
        model.Feed(Parse("""{"v":2,"seq":3,"ts":"t","kind":"run.finished","run":1,"circuit":"on","mailActions":[{"kind":"send","to":"a@example.org","subject":"first"}]}"""));
        model.AcknowledgeEngineExit();

        Assert.Null(model.TrialPasses);
        Assert.True(Assert.Single(model.Activity).InTwoPassTrial);
        Assert.True(Assert.Single(model.MailActions).InTwoPassTrial);

        // A single-pass trial marks nothing.
        var single = new ForgeSessionModel();
        single.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"run.started","run":1,"passes":1,"pass":1,"circuit":"off"}"""));
        single.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"task.completed","taskId":"read","agentRole":"Analyst","success":true,"circuit":"off"}"""));
        single.Feed(Parse("""{"v":2,"seq":3,"ts":"t","kind":"run.finished","run":1,"circuit":"off","mailActions":[{"kind":"send","to":"a@example.org","subject":"only"}]}"""));
        Assert.False(Assert.Single(single.Activity).InTwoPassTrial);
        Assert.False(Assert.Single(single.MailActions).InTwoPassTrial);
    }

    /// <summary>
    /// The second pass of a trial continues it: what the first did stays, each line knows its pass, the
    /// trial is under way until the last pass ends, and the mail actions of the passes add up.
    /// </summary>
    [Fact]
    public void The_second_pass_of_a_trial_keeps_what_the_first_one_did()
    {
        var model = new ForgeSessionModel();
        model.Feed(Parse("""{"v":2,"seq":1,"ts":"t","kind":"run.started","run":1,"passes":2,"pass":1,"circuit":"on"}"""));
        model.Feed(Parse("""{"v":2,"seq":2,"ts":"t","kind":"task.completed","taskId":"read","agentRole":"Analyst","success":false,"circuit":"on"}"""));
        model.Feed(Parse("""{"v":2,"seq":3,"ts":"t","kind":"run.finished","run":1,"circuit":"on","mailActions":[{"kind":"send","to":"a@example.org","subject":"first"}]}"""));
        Assert.True(model.RunInProgress);

        model.Feed(Parse("""{"v":2,"seq":4,"ts":"t","kind":"run.started","run":1,"passes":2,"pass":2,"circuit":"off","cause":"trial"}"""));
        model.Feed(Parse("""{"v":2,"seq":5,"ts":"t","kind":"task.completed","taskId":"read","agentRole":"Analyst","success":true,"circuit":"off"}"""));
        model.Feed(Parse("""{"v":2,"seq":6,"ts":"t","kind":"run.finished","run":1,"circuit":"off","mailActions":[{"kind":"send","to":"a@example.org","subject":"second"}]}"""));

        Assert.False(model.RunInProgress);
        Assert.Equal([("on", false), ("off", true)], model.Activity.Select(task => (task.Circuit!, task.Success)));
        Assert.Equal(2, model.MailActions.Count);

        // Another trial starts from nothing.
        model.Feed(Parse("""{"v":2,"seq":7,"ts":"t","kind":"run.started","run":2,"passes":2,"pass":1,"circuit":"on"}"""));
        Assert.Empty(model.Activity);
        Assert.Empty(model.MailActions);
    }
}
