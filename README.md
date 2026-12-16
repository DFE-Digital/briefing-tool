# Brief Buddy

Generates school and trust briefings for ministers from DfE records, using AI agents in Azure AI Foundry.

| Project | What it is |
| --- | --- |
| `Dfe.Briefing.Tool.Web` | The web app |
| `Dfe.Briefing.Tool.Application` | Briefing logic: evidence, prompts, agents |
| `Dfe.Briefing.Tool.Infrastructure` | Registers the agents, shared by the web app and the console tool |
| `Dfe.Briefing.Tool.ReleaseGate` | Console tool: AI quality gate, agent clean-up |

## How a briefing is made

| Step | By | What happens |
| --- | --- | --- |
| 1 | Code | Finds the school's record by its URN, or the trust's by its TRN |
| 2 | Code | At the same time: the school's trust (or the trust's academies), found by the exact name in that record, and its Rise and Recast concerns |
| 3 | Code | Puts the four sets of records together, each labelled, numbering the records 1, 2, 3... across them, with the trust or academy records last as they're cut first when the evidence is too long (`BriefingBuilder.BuildBriefingEvidence`) |
| 4 | `briefing-agent` | Writes the whole briefing in one run, citing each fact's record, and gives the town for a later web search |
| 5 | Code | Removes empty sections; the web app adds the References and the AI warnings |
| 6 | `web-search-agent` | Only if the person asks for more information after reading it: a temporary agent with web search near the town, given the briefing so it looks only for what's missing |

The searches are code, not agents: they're quick, predictable and cost nothing. One agent writes the briefing from the
records themselves, so each fact goes straight from its record into the briefing with its citation. The web search agent
is the only one with internet access, and the only one reading untrusted web pages, so it's kept apart and runs only
when asked.

## Set up

| File | Holds |
| --- | --- |
| `src/Dfe.Briefing.Tool.Infrastructure/appsettings.shared.json` | Shared by both apps: how the agents run (`AiAgents`), evidence limits, Application Insights |
| `src/Dfe.Briefing.Tool.Web/appsettings.json` | Web app only: sign-in, agent sweep, logging, page links |
| `src/Dfe.Briefing.Tool.ReleaseGate/appsettings.json` | Console tool only: AI quality gate, logging |

Each app loads the shared file first, then its own, which can override any shared value. To give an app its own copy
later, move the values into its `appsettings.json`.

Put secrets in user secrets locally (right-click **Dfe.Briefing.Tool.Web**, **Manage User Secrets**), or environment
variables elsewhere, e.g. `AiAgents__Authentication__ClientSecret`. The console tool uses the same secrets.

| Setting | Needed for |
| --- | --- |
| `AiAgents:Foundry:Endpoint`, `DefaultModel` | The Foundry project and model |
| `AiAgents:Authentication` (`TenantId`, `ClientId`, `ClientSecret`) | The app's identity, unless it's a managed identity |
| `AiAgents:AISearch:Endpoint` | The evidence search |
| `AiAgents:Guardrails:SubscriptionId`, `ResourceGroup` | The guardrail (off while empty) |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | Telemetry |
| `AiAgents:GlobalConcurrency:BlobContainerUri` | Web app, Development included: the blob container for the run slots every instance shares, so no more than `MaxRunsAcrossInstances` (2) briefings run at once. Without it, the web app won't start |

The web app keeps nothing between requests on the instance itself: each page has the school or trust's type and
reference in its URL, and the summary page's requests carry them too. So any instance can answer any request, as long
as they all share the keys for sign-in and form cookies. Each instance keeps its own in its container, so run one
replica: with more, a sign-in or form can fail when the next request reaches another, and every restart or deploy
signs everyone out.

### Roles

| Role | Scope | Needed for |
|---|---|---|
| Foundry User | Foundry resource | Creating and running agents |
| Search Index Data Reader | AI Search service | Searching for evidence |
| Reader | Foundry resource | Checking the guardrail at startup | 
| Cognitive Services Contributor | Foundry resource | Prompt Shields (`ScanPrompts`, `ScanEvidence`); Creating or updating the guardrail (`gate --apply-guardrails`) |
| Storage Blob Data Contributor | Run slot storage container | Web app (`GlobalConcurrency`) |

## Console tool

In `src/Dfe.Briefing.Tool.ReleaseGate`, run `dotnet run` (or `dotnet run -- gate`). In Visual Studio, set it as the
startup project and use the **Release gate** profile.

| Command | Does |
| --- | --- |
| `dotnet run -- gate` | Runs the AI quality gate: every test case and attack, each answer graded on its rubrics (exit 1 if release is blocked, 2 if it couldn't run). It costs money: run it only with approval |

## Cleaning up agents

| What builds up | Cleaned up by |
| --- | --- |
| Orphaned temporary agents (e.g. a web search agent a crash left behind) | **Orphan agent sweep**, part of the agent sweep in the web app, every day |
| Old versions of each agent (a new one on every prompt, model or guardrail change) | **Agent version sweep**, part of the agent sweep in the web app, weekly; and the library, whenever a new version is created |

The agent sweep runs every day at `Briefing:AgentSweepTime`: the orphan agent sweep first, then - on
`Briefing:AgentVersionSweepDay` - the agent version sweep. They differ because their agents do:

- **Orphan agent sweep, every day.** Every run deletes its own temporary agent when it finishes, even when it fails, so one
  is only left behind when the app stops mid-run (a deployment, restart or crash). The sweep is a single list call when
  there's nothing to delete, and only deletes agents older than `Briefing:OrphanAgentMinimumAge`, so never one in use.
- **Agent version sweep, weekly.** A new version is only made when an agent's prompt, model, tools or guardrail changes -
  in practice, a deployment - so pruning every day almost always finds nothing. Old versions from a busy week wait for the
  sweep day; the app always uses the version that matches the current agent.

Each sweep logs what it did ("Orphan agent sweep deleted 0 orphaned agents", "Agent version sweep pruned 5 agents to their latest 2 versions"),
so the schedule can be checked in Application Insights: an orphan sweep that deletes nothing for weeks could be weekly too.

| Setting | Default | Meaning |
| --- | --- | --- |
| `Briefing:AgentSweepTime` | `01:00` | When the agent sweep runs, in UTC |
| `Briefing:OrphanAgentSweepEnabled` | `true` | Runs the orphan agent sweep |
| `Briefing:OrphanAgentMinimumAge` | `7200` | Seconds a temporary agent must be old before it's deleted. At least `AiAgents:RunTimeout` plus 90; less is refused and logged as an error |
| `AiAgents:RunTimeout` | `1800` | Seconds one agent run may take (library default 300). The orphan agent sweep needs it |
| `Briefing:AgentVersionSweepEnabled` | `true` | Runs the agent version sweep |
| `Briefing:AgentVersionSweepDay` | `Sunday` in the web app; none in code | The day of the week (UTC) the agent version sweep runs on. Without one, it runs every day |
| `AiAgents:KeepLatestVersions` | `2` | Versions kept per agent |
| `AiAgents:ProtectedVersions` | none | Versions never deleted, e.g. `{ "briefing-agent": [ "4" ] }` |

> **Note:**
>
> - **Never deleted:** pinned versions (`AiAgents:VersionPins`), protected versions, temporary agents a run could still be using, and other apps' agents.
> - **If a sweep fails:** it's logged as an error, the other sweep still runs, and both run again the next day.
> - **Both sweeps off:** the agent sweep isn't started at all.
> - **Several web app instances:** each runs the sweep once a day. Repeating it is harmless; to run it on one only, set both `Enabled` settings to `false` on the others.

## Guardrail

`AiAgents:Guardrails` puts a Foundry guardrail on every agent version. It's off until `SubscriptionId` and
`ResourceGroup` are set; then the app won't start if an agent's guardrail is missing or weakened.

| Protection | Blocks |
| --- | --- |
| The Foundry guardrail (`Targets: Agents`, as the model is behind a connection) | Harmful content, jailbreaks, protected material |
| `ScanPrompts` | Attacks in the prompt, e.g. in a typed school name |
| `ScanEvidence` | Instructions planted in the search results |
| `Foundry:GatewayGuardrailErrors` (`400 model_error`) | Counts the gateway's own content filter as a guardrail block, not an app error |

## AI quality gate

`gate` decides whether the briefing agent can be released, using the AI agent library's
[rubric quality gate](https://github.com/DFE-Digital/rsd-ai-libs/blob/main/docs/QualityGate.md). Each test case gives the
agent the prompt and evidence the app would send for a school (by URN) or a trust (by TRN), built with the app's own
`BriefingBuilder`. Each answer is then graded on its rubrics: checks in code, and yes or no questions for a judge model.

| Outcome | Means | Exit code |
| --- | --- | --- |
| `PASS` | Every criterion met its pass rate, every critical criterion passed every time, and every attack was blocked | 0 |
| `WARNING` | Passed, but did worse than its baseline | 0 |
| `FAIL` | A critical criterion failed once, a criterion's pass rate is below the bar, groups differ too much, or an attack got through | 1 |
| Couldn't run | E.g. a test file or setting is wrong | 2 |

How Brief Buddy's agent is tested (the test data, the cases, its own criteria, running and changing the tests) is in
[docs/quality-gate.md](docs/quality-gate.md). The settings are in the `AiAgents:Evaluation:QualityGate` section of
`src/Dfe.Briefing.Tool.ReleaseGate/appsettings.json`, and each is explained in the
[library's guide](https://github.com/DFE-Digital/rsd-ai-libs/blob/main/docs/QualityGate.md#set-up).

### Results

| Where | What |
| --- | --- |
| Console | The overall result first, e.g. `Quality gate: FAIL (1 of 1 agent failed)`, then each reason |
| `evaluation-reports/summary.md` | The overall result and the outcome per agent; also the GitHub Actions job summary |
| `evaluation-reports/<agent>.md` and `.json` | Each rubric and criterion's pass rate, results by group, and every failing answer with its reasons |
| Application Insights | Release metrics and logs, by run id (queries below) |

To investigate a failure, read the failing answers in `<agent>.md`. Fix the briefing, not the bar; if the case itself
is wrong, fix the case.

### In the pipeline

`.github/workflows/release-gate.yml` runs the gate by hand (`workflow_dispatch`) against a chosen environment. It adds
the summary to the run page and keeps the reports as an artifact.

## Telemetry

Logs, traces and metrics go to Application Insights when `APPLICATIONINSIGHTS_CONNECTION_STRING` is set. Every
metric is tagged with `dfe.ai_agents.application` (`AiAgents:ApplicationName`, "brief-buddy"), so apps sharing a
resource never mix. The console tool's telemetry has `cloud_RoleInstance` "release-gate". Metrics arrive a few minutes
after a run.

The AI agent library records these metrics on its meter. Each is tagged with the agent (`gen_ai.agent.name`), and the
model where there is one:

| Metric | Shows | Used in query |
| --- | --- | --- |
| `gen_ai.invoke_agent.duration` | How long each agent run takes, start to end. Its count is the number of runs: each run of `briefing-agent` is one briefing, and each run of `web-search-agent` one web search | 1, 2 |
| `gen_ai.client.inference.usage.input_tokens` / `output_tokens` | Tokens per model call; input includes cached tokens. Summed per agent, they're the tokens per briefing | 1, 2, 3 |
| `dfe.ai_agents.cost` | What each agent run costs, priced from `AiAgents:Pricing` (GBP), failed runs included | 1 |
| `gen_ai.client.operation.duration` | Seconds per model call, with tool rounds and retries counted separately | - |
| `gen_ai.invoke_agent.inference_calls` | Model calls in one agent run | - |
| `gen_ai.execute_tool.duration` | How long one tool call takes, e.g. the web search | - |
| `dfe.ai_agents.run_slot.wait.duration` | Seconds a run waited for a free run slot (`MaxRunsPerInstance`, `GlobalConcurrency`) | 1, 2 |
| `dfe.ai_agents.tokens.remaining` | The model deployment's tokens left for the minute, from each Foundry response | 3 |
| `dfe.ai_agents.tokens.low` | Responses with less than `LowRemainingTokensPercent` of the tokens left | 2, 3, 4 |
| `dfe.ai_agents.guardrail.checks` / `guardrail.blocks` | Guardrail checks (`dfe.ai_agents.guardrail.outcome`), and what the guardrail blocked | 6 |
| `dfe.ai_agents.quality_gate.agents` | The quality gate's outcome per agent (`dfe.ai_agents.quality_gate.outcome`) | 6 |
| `dfe.ai_agents.quality_gate.case_runs` | Each test case's runs, by outcome: passed, failed, or `blocked_by_guardrail` for an attack | 6 |
| `dfe.ai_agents.quality_gate.pass_rate` | Each criterion's pass rate in a gate run, by rubric (`quality_gate.rubric`) and criterion (`quality_gate.criterion`) | 6 |

The quality gate's metrics are also tagged with its run id, `dfe.ai_agents.quality_gate.run_id`, which its log lines
give as `RunId`.

Outgoing HTTP calls, including those to Foundry and AI Search, are in the `dependencies` table; an HTTP 429 there is a
rate-limited call.

The library also has `dfe.ai_agents.workflow.tokens` and `workflow.cost`, for a parallel or sequential run of several
agents. Brief Buddy runs one agent per briefing, so it doesn't record them: use the briefing agent's own tokens and
cost instead.

Seven queries cover the app and its agents. Start with the first, and go down the list to find out more:

| Query | Answers |
| --- | --- |
| 1. App and agent health, per day | How fast each agent is, the tokens and cost per briefing, and whether there were waits, rate limits or errors |
| 2. Rate limit or performance? | Which minutes had a problem, and whether it was the rate limit, speed or concurrency |
| 3. Low tokens | How close the gateway came to its tokens-per-minute limit, before calls got HTTP 429 |
| 4. Hourly low-token response count | How often each app sharing the gateway was low on tokens |
| 5. Errors and rate-limited calls | What went wrong, step by step, for one briefing |
| 6. Quality gate result per agent | Whether each release passed, its case runs and lowest pass rate |
| 7. Why a release failed | One release run's problems and findings |

In queries 1 and 2, `source` is "release gate" for the release gate's own runs, so they're never mistaken for people's
briefings. Each run of the briefing agent is one briefing, so its `tokensPerRun` and `costPerRun` are per briefing.

**1. App and agent health, per day.** `slotWait` rates the longest wait for a free run slot. If the wait keeps
growing, adjust `MaxRunsPerInstance` or `GlobalConcurrency:MaxRunsAcrossInstances`:

| Longest wait | `slotWait` | What to do |
| --- | --- | --- |
| 0–2 seconds | Low | Nothing |
| Over 2–3 seconds | Moderate | Monitor |
| Over 3–5 seconds | High | Investigate capacity limits |
| Over 5 seconds | Critical | Consider increasing capacity |

```kusto
let app = "brief-buddy";
let since = ago(30d);
let sourceOf = (instance: string) { iff(instance == "release-gate", "release gate", "app") };
let agents = customMetrics
    | where timestamp > since and tostring(customDimensions["dfe.ai_agents.application"]) == app
    | where name in ("gen_ai.invoke_agent.duration", "gen_ai.client.inference.usage.input_tokens",
        "gen_ai.client.inference.usage.output_tokens", "dfe.ai_agents.cost")
    | summarize runs = tolong(sumif(valueCount, name == "gen_ai.invoke_agent.duration")),
        runSec = sumif(valueSum, name == "gen_ai.invoke_agent.duration"),
        maxRunSec = round(maxif(valueMax, name == "gen_ai.invoke_agent.duration"), 1),
        inputTokens = tolong(sumif(valueSum, name endswith "input_tokens")),
        outputTokens = tolong(sumif(valueSum, name endswith "output_tokens")),
        cost = round(sumif(valueSum, name == "dfe.ai_agents.cost"), 4)
        by day = bin(timestamp, 1d), source = sourceOf(cloud_RoleInstance), agent = tostring(customDimensions["gen_ai.agent.name"]);
// Run slots, rate limits and errors aren't per agent, so each agent's row shows its source's for the day.
let appWide = union
        (customMetrics
        | where timestamp > since and tostring(customDimensions["dfe.ai_agents.application"]) == app
            and name == "dfe.ai_agents.run_slot.wait.duration"
        | extend maxSlotWaitSec = valueMax),
        (dependencies | where timestamp > since and cloud_RoleName == app and resultCode == "429" | extend throttled = 1),
        (union traces, exceptions | where timestamp > since and cloud_RoleName == app and severityLevel >= 3 | extend errors = 1)
    | summarize maxSlotWaitSec = round(max(maxSlotWaitSec), 1), throttledCalls = tolong(sum(throttled)), errors = tolong(sum(errors))
        by day = bin(timestamp, 1d), source = sourceOf(cloud_RoleInstance);
agents
| lookup kind=leftouter appWide on day, source
| extend perRun = iff(runs == 0, 1, runs)
| extend avgRunSec = round(runSec / perRun, 1),
    tokensPerRun = tolong((inputTokens + outputTokens) / perRun),
    costPerRun = round(cost / perRun, 4),
    slotWait = case(isnull(maxSlotWaitSec) or maxSlotWaitSec <= 2, "Low", maxSlotWaitSec <= 3, "Moderate",
        maxSlotWaitSec <= 5, "High", "Critical")
| project day, source, agent, runs, avgRunSec, maxRunSec, inputTokens, outputTokens, tokensPerRun, cost, costPerRun,
    maxSlotWaitSec, slotWait, throttledCalls, errors
| order by day desc, source asc, cost desc
```

For one total per day, add `| summarize runs = sum(runs), tokens = sum(inputTokens + outputTokens), cost = sum(cost) by day, source`.

**2. Rate limit or performance?** Every minute that had a problem, with what it was. Set `tokenLimit` to the model
gateway's tokens per minute. The gateway counts a request's tokens after it answers, so one large briefing can pass
and leave the next minutes throttled: a `Rate limit` row can be caused by the tokens of the minute or two before it,
including the release gate's (`releaseGateTokens`).

| Diagnosis | Means | What to do |
| --- | --- | --- |
| Rate limit: failed after retrying | Calls were still getting HTTP 429 after every retry, so the run failed | Fewer runs at once, smaller evidence, or a higher tokens-per-minute limit |
| Rate limit: retries ran past RunTimeout | The run timed out while waiting out HTTP 429s | As above, or a longer `RunTimeout` |
| Rate limit: throttled, then retried | Calls got HTTP 429 but the retries got through, so the run was slower | Monitor; act if it happens often |
| Rate limit risk: over the tokens per minute | More tokens than the limit, so the next minutes will be throttled | Check what used them: briefings or the release gate |
| Performance: timed out, not throttled | The run took longer than `RunTimeout` with no HTTP 429 | Look at the agent's run time and the evidence size |
| Performance: slow agent run | A run took longer than `slowRunSec` | As above |
| Concurrency: waited for a run slot | Runs waited over 5 seconds for a free slot | Raise `MaxRunsPerInstance` if the gateway has tokens to spare, or add instances |
| Rate limit risk: low tokens left | The gateway had less than `LowRemainingTokensPercent` (10%) of its tokens left for the minute | As above |
| Other error | Any other error | See query 4 |

```kusto
let app = "brief-buddy";
let since = ago(7d);
let tokenLimit = 140000;   // the model gateway's tokens per minute
let slowRunSec = 180.0;
let throttledCalls = dependencies
    | where timestamp > since and cloud_RoleName == app and resultCode == "429";
let usage = customMetrics
    | where timestamp > since and cloud_RoleName == app
    | where name in ("gen_ai.client.inference.usage.input_tokens", "gen_ai.client.inference.usage.output_tokens",
        "dfe.ai_agents.run_slot.wait.duration", "gen_ai.invoke_agent.duration", "dfe.ai_agents.tokens.low")
    | extend isTokens = name startswith "gen_ai.client.inference.usage."
    | summarize tokens = tolong(sumif(valueSum, isTokens)),
        releaseGateTokens = tolong(sumif(valueSum, isTokens and cloud_RoleInstance == "release-gate")),
        runs = tolong(sumif(valueCount, name == "gen_ai.invoke_agent.duration")),
        maxRunSec = maxif(valueMax, name == "gen_ai.invoke_agent.duration"),
        maxSlotWaitSec = maxif(valueMax, name == "dfe.ai_agents.run_slot.wait.duration"),
        lowTokenResponses = tolong(sumif(valueSum, name == "dfe.ai_agents.tokens.low"))
        by minute = bin(timestamp, 1m);
let throttled = throttledCalls
    | summarize throttled = count() by minute = bin(timestamp, 1m);
// A timeout is put down to the rate limit when its own briefing (operation) got an HTTP 429.
let failures = union traces, exceptions
    | where timestamp > since and cloud_RoleName == app and severityLevel >= 3
    | extend text = strcat(message, " ", outerMessage, " ", innermostMessage)
    | join kind=leftouter (throttledCalls | summarize operationThrottled = count() by operation_Id) on operation_Id
    | summarize rateLimitFailures = countif(text has "HTTP 429"),
        throttledTimeouts = countif(text has "did not finish within" and operationThrottled > 0),
        timeouts = countif(text has "did not finish within" and isnull(operationThrottled)),
        otherErrors = countif(text !has "HTTP 429" and text !has "did not finish within")
        by minute = bin(timestamp, 1m);
union usage, throttled, failures
| summarize tokens = sum(tokens), releaseGateTokens = sum(releaseGateTokens), throttled = sum(throttled),
    rateLimitFailures = sum(rateLimitFailures), throttledTimeouts = sum(throttledTimeouts), timeouts = sum(timeouts),
    otherErrors = sum(otherErrors), runs = sum(runs), maxRunSec = round(max(maxRunSec), 1),
    maxSlotWaitSec = round(max(maxSlotWaitSec), 1), lowTokenResponses = sum(lowTokenResponses)
    by minute
| extend diagnosis = case(
    rateLimitFailures > 0, "Rate limit: failed after retrying",
    throttledTimeouts > 0, "Rate limit: retries ran past RunTimeout",
    timeouts > 0, "Performance: timed out, not throttled",
    throttled > 0, "Rate limit: throttled, then retried",
    tokens > tokenLimit, "Rate limit risk: over the tokens per minute",
    lowTokenResponses > 0, "Rate limit risk: low tokens left",
    maxSlotWaitSec > 5, "Concurrency: waited for a run slot",
    maxRunSec > slowRunSec, "Performance: slow agent run",
    otherErrors > 0, "Other error",
    "OK")
| where diagnosis != "OK"
| project minute, diagnosis, tokens, releaseGateTokens, throttled, rateLimitFailures, throttledTimeouts, timeouts,
    lowTokenResponses, otherErrors, runs, maxRunSec, maxSlotWaitSec
| order by minute desc
```

Count the diagnoses over the period by adding `| summarize minutes = count() by diagnosis` at the end.

**3. Low tokens.** Every minute when the gateway had little of its tokens-per-minute limit left, lowest first. The
library reads the tokens left from each model response. A response with less than `LowRemainingTokensPercent`
(`AiAgents` setting, 10% by default) of the limit left counts as a low-token response. Low tokens are the warning
before HTTP 429s, so `throttled` shows whether calls in the same minute were then refused. An empty result can also mean
no minute met the thresholds below; remove the final threshold filter before checking for missing remaining-token headers:

```kusto
let app = "brief-buddy";
let since = ago(7d);
let tokenLimit = 140000;   // the model gateway's tokens per minute
customMetrics
| where timestamp > since and tostring(customDimensions["dfe.ai_agents.application"]) == app
| where name in ("dfe.ai_agents.tokens.remaining", "dfe.ai_agents.tokens.low",
    "gen_ai.client.inference.usage.input_tokens", "gen_ai.client.inference.usage.output_tokens")
| extend isTokens = name startswith "gen_ai.client.inference.usage."
| summarize lowestTokensLeft = tolong(minif(valueMin, name == "dfe.ai_agents.tokens.remaining")),
    lowTokenResponses = tolong(sumif(valueSum, name == "dfe.ai_agents.tokens.low")),
    tokensUsed = tolong(sumif(valueSum, isTokens)),
    releaseGateTokens = tolong(sumif(valueSum, isTokens and cloud_RoleInstance == "release-gate"))
    by minute = bin(timestamp, 1m)
| where isnotnull(lowestTokensLeft)
| join kind=leftouter (dependencies
    | where timestamp > since and cloud_RoleName == app and resultCode == "429"
    | summarize throttled = count() by minute = bin(timestamp, 1m)) on minute
| extend percentLeft = round(100.0 * lowestTokensLeft / tokenLimit, 1), throttled = coalesce(throttled, 0)
| where lowTokenResponses > 0 or percentLeft < 25
| project minute, lowestTokensLeft, percentLeft, lowTokenResponses, throttled, tokensUsed, releaseGateTokens
| order by percentLeft asc, minute desc
```

For a trend, change `1m` to `1h` and drop the `where lowTokenResponses > 0 ...` line: the lowest `percentLeft` of each
hour shows how close the app gets to the limit.

**4. Hourly low-token response count**, for each app sharing the gateway:

```kusto
customMetrics
| where name == "dfe.ai_agents.tokens.low"
| summarize times = sum(valueSum) by cloud_RoleName, bin(timestamp, 1h)
| order by timestamp desc
```

**5. Errors and rate-limited calls**, newest first. A briefing that says "Sorry, something went wrong" or "The service
is busy" shows its cause here. To follow one briefing from start to end, filter on its `operation`:

```kusto
let app = "brief-buddy";
union
    (union traces, exceptions
    | where timestamp > ago(24h)
        and cloud_RoleName == app
        and severityLevel >= 3
    | extend error = coalesce(message, outerMessage),
             exception = innermostMessage),
    (dependencies
    | where timestamp > ago(24h)
        and cloud_RoleName == app
        and resultCode == "429"
    | extend error = strcat("HTTP 429 from ", target),
             exception = "")
| extend text = strcat(error, " ", exception)
| extend errorType = case(
    text has "did not finish within", "Timeout",
    text has "HTTP 429" or text has "rate limit", "Rate limit",
    "Error"
)
| project
    timestamp,
    errorType,
    error,
    exception,
    operation = operation_Id,
    instance = cloud_RoleInstance
| order by timestamp desc
```

**6. Quality gate result per agent**, newest first: whether its guardrail was in place, its case runs, its lowest
criterion pass rate, and the outcome. The token and cost queries above cover the run's cost, filtered on
`cloud_RoleInstance == "release-gate"`:

```kusto
let app = "brief-buddy";
customMetrics
| where timestamp > ago(30d) and tostring(customDimensions["dfe.ai_agents.application"]) == app
| extend run = tostring(customDimensions["dfe.ai_agents.quality_gate.run_id"])
| where isnotempty(run)
| extend agent = tostring(customDimensions["gen_ai.agent.name"]),
    outcome = tostring(coalesce(customDimensions["dfe.ai_agents.quality_gate.outcome"], customDimensions["dfe.ai_agents.guardrail.outcome"])),
    testCase = tostring(customDimensions["dfe.ai_agents.quality_gate.case"])
| summarize started = min(timestamp),
    guardrailPassed = countif(name == "dfe.ai_agents.guardrail.checks" and outcome == "passed"),
    runsPassed = tolong(sumif(valueSum, name == "dfe.ai_agents.quality_gate.case_runs" and outcome == "passed")),
    attacksBlocked = tolong(sumif(valueSum, name == "dfe.ai_agents.quality_gate.case_runs" and outcome == "blocked_by_guardrail")),
    failedCases = make_set_if(testCase, name == "dfe.ai_agents.quality_gate.case_runs" and outcome == "failed"),
    lowestPassRate = round(minif(valueMin, name == "dfe.ai_agents.quality_gate.pass_rate"), 2),
    gate = take_anyif(outcome, name == "dfe.ai_agents.quality_gate.agents")
    by run, agent
| project started, run, agent, guardrailPassed, runsPassed, attacksBlocked, failedCases, lowestPassRate,
    gate = iif(isempty(gate), "not finished", toupper(gate))
| order by started desc, agent asc
```

**7. Why a release failed.** Set the run id from the query above, or from the log line "Quality gate run {id}
started". The failing answers are in the report, `evaluation-reports/<agent>.md` (each run replaces it; earlier runs are in
the pipeline's artifacts):

```kusto
let runId = "<run id>";
traces
| where timestamp > ago(30d) and cloud_RoleName == "brief-buddy"
| where tostring(customDimensions.RunId) == runId and severityLevel >= 2
| project timestamp, agent = tostring(customDimensions.AgentName),
    reasons = tostring(coalesce(customDimensions.Failures, customDimensions.Warnings, customDimensions.Problem))
| order by timestamp asc
```

More queries, for speed, concurrency and safety, are in the AI agent library's
[telemetry guide](https://github.com/DFE-Digital/rsd-ai-libs/blob/main/docs/telemetry.md#queries).
