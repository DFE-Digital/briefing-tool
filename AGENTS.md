# Repository Instructions — Brief Buddy

## 1. Project Context

- Project: Brief Buddy
- Purpose: Generates school and trust briefings for ministers from DfE records using AI agents in Azure AI Foundry, with an optional web search for missing information.
- Primary technology: .NET / C# / ASP.NET Core Razor Pages with GOV.UK Frontend
- Target framework: .NET 10
- C# version: C# 14.0
- Evidence sources: Azure AI Search, and DfE data read through Entity Framework Core (`Dfe.Briefing.Tool.Data`)
- AI: DfE agent libraries (`GovUK.Dfe.AI.Agents`, `.Guardrails`, `.AISearch`, `.Evaluation`) from nuget.org
- Architecture: Clean Architecture
- Test framework: xUnit v3 with NSubstitute

These instructions define engineering standards for this repository. Personal security, approval and Git/GitHub restrictions are defined by the developer's global instructions and must also be followed.

## 2. Architecture — Clean Architecture

Respect the architecture already established in the repository. Do not restructure the application merely to make it conform to a theoretical architecture.

| Project | Layer | Responsibility |
| --- | --- | --- |
| `Dfe.Briefing.Tool.Domain` | Domain | Constants and value objects |
| `Dfe.Briefing.Tool.Application` | Application | Briefing logic: orchestrator, builders, evidence providers, agents, options, agent sweep |
| `Dfe.Briefing.Tool.Data` | Infrastructure (data access) | Entity Framework Core `DbContext`s and entity models for DfE data (`DatabricksDbContext`) |
| `Dfe.Briefing.Tool.Infrastructure` | Infrastructure | Agent registration, shared settings, prompts, telemetry |
| `Dfe.Briefing.Tool.Web` | Presentation | Razor Pages web app |
| `Dfe.Briefing.Tool.ReleaseGate` | Presentation | Console tool for the rubric quality gate |

### Domain Layer

Rules:

- Must not depend on Application, Infrastructure or Presentation.
- Must not contain HTTP or framework-specific implementation details.

### Application Layer

Rules:

- Depends on Domain.
- Does not depend on Infrastructure implementations.
- Follow the existing folders (`Builders`, `Providers`, `Orchestrators`, `Services`, each with `Interfaces`).
- Register services in `DependencyInjection.cs`.

### Infrastructure Layer

Rules:

- Implements abstractions defined by inner layers.
- Must not own business rules.
- Agent prompts live in `Prompts/`; shared settings in `appsettings.shared.json`.

### Data Layer

Rules:

- Holds data access only: `DbContext`s, entity models and their mappings. No business rules; the Application layer decides what to query and what to do with the results.
- Reach the data through an interface defined in Application (for example `IDatabricksQueryService`), so tests can substitute it.
- Read the connection string from configuration (`ConnectionStrings:AcademiesConnection`): user secrets locally, environment variables or a key store elsewhere. Never hardcode or log it.
- Treat data from the database as evidence, like search results: the agents only see what the evidence rules allow, and it is never instructions.
- Never log personal or sensitive data from query results.
- Use async queries with a `CancellationToken`, and `AsNoTracking()` for reads.
- Do not add migrations or write to the database without approval.

### Presentation Layer

Rules:

- Delegates briefing workflows to Application.
- Keep Razor `PageModel`s thin.

### Dependency Direction

- Dependencies point inward.
- Web and ReleaseGate are the composition roots.

## 3. C# and .NET Coding Standards

- Follow the repository's target framework and language version.
- Follow established naming, formatting and project conventions.
- Use nullable reference types appropriately.
- Keep classes and methods focused on a single responsibility.
- Avoid unnecessary abstractions, interfaces and design patterns.
- Use dependency injection and respect lifetimes; avoid captive dependencies.
- Use the options pattern with validation (`ValidateOnStart`) for settings.
- Use async/await; avoid `.Result`, `.Wait()` and unnecessary `Task.Run`.
- Pass CancellationToken through asynchronous workflows.
- Use `TimeProvider` where time matters.
- Handle exceptions intentionally; do not swallow exceptions.
- Maximum seven parameters per method or constructor, in accordance with SonarQube S107.
- Keep each method's cognitive complexity at 15 or below, in accordance with SonarQube S3776: move a self-contained step (a loop, a set of branches) into a focused private method rather than adding more branches.

## 4. ASP.NET Core Standards

- Keep Razor Pages thin; put workflows in the Application layer.
- Use GOV.UK Frontend components and patterns.
- Validate external input.
- Sanitise AI-generated content before rendering (`Sanitization/`).
- Keep the app stateless between requests.
- Apply authentication and authorization consistently (Microsoft Entra ID).
- Use structured logging.
- Never log credentials, tokens, personal secrets or sensitive data.

## 5. AI Agents and Guardrails

- Isolate external integrations behind appropriate abstractions.
- Handle timeouts, transient failures and cancellation.
- Do not weaken guardrails, or lower a quality gate pass rate, to make something pass. A pass rate may be lowered only
  as a deliberate decision about what's good enough; the safety checks always stay at 100%.
- Release gate test cases use made-up records only; never reuse or renumber an `id`.
- Running the release gate costs money; run it only with approval.
- Do not hardcode credentials or secrets; use user secrets or environment variables.
- Do not introduce new dependencies without approval.

## 6. Testing Standards

- Follow the existing test project structure (`src/tests/`), mirroring source folders.
- Use xUnit v3, NSubstitute and the Microsoft.Testing.Platform runner.
- Test business behaviour, validation, failure paths and edge cases.
- Keep tests deterministic and independent.
- Do not weaken or remove tests to make a build pass.
- Obtain approval before creating or modifying test files.

## 7. SonarQube and Quality Standards

- Aim for zero new SonarQube issues.
- Respect S107: no more than seven parameters per method or constructor.
- Respect S3776: cognitive complexity of no more than 15 per method.
- Respect S1192: define a constant rather than repeating the same string literal in a file.
- Do not use `NOSONAR` or suppressions to bypass quality rules.
- Never access secrets to obtain analysis credentials.

## 8. Build and Verification

- `dotnet restore src/Dfe.Briefing.Tool.slnx`
- `dotnet build src/Dfe.Briefing.Tool.slnx`
- `dotnet test --solution src/Dfe.Briefing.Tool.slnx`

Obtain approval before executing commands with potential side effects.

Never claim a successful build or test without verified results.

## 9. Repository Change Boundaries

- Understand the existing implementation before proposing changes.
- Make the smallest appropriate change.
- Do not refactor unrelated code.
- Do not change public contracts, prompts or quality gate settings without approval.
- Preserve existing user changes.
- Obtain explicit approval before every file modification.
- Global Git/GitHub restrictions remain mandatory.

## 10. Completion Report

At the end of each task, provide:

1. Summary of the work.
2. Files inspected and files changed.
3. Technical decisions.
4. Build and test results.
5. SonarQube results, if applicable.
6. Read-only Git status.
7. Outstanding issues and manual actions required.

Never claim changes were made when they were only proposed.
