# dotnet-decision-sample

Small public sample repo that classifies Turkish support tickets with the experimental `IDecisionClient` (Microsoft.Extensions.AI 11.1.0).

## Files

- `decision.cs`: file-based app; a fake `FakeDecisionClient` that runs without a model (it looks at keywords) plus the threshold logic.
- `decision-azure.cs`: the same flow with an Azure OpenAI decision model. Not tested.
- `README.md`: English description, sample output, thresholds, source.
- `README.tr.md`: Turkish version of the README.

## Language

- Code, comments, output and docs are in English; `README.tr.md` is the Turkish README.
- The ticket texts and keyword lists stay in Turkish on purpose (they must match Turkish text, lowercased with tr-TR). Each ticket has an English gloss.

## Running

`dotnet run decision.cs` with the .NET 10 SDK. There is no project file.

## Rules

- `decision-azure.cs` is not tested; building or running it downloads extra packages (Microsoft.Extensions.AI.OpenAI, Azure.Identity). Do not run it without Birol's approval.
- Adding a new package or changing a package version requires Birol's approval.
- Keep stating clearly in the code, the output and both READMEs that the fake client is not a real model.
- If `decision.cs` changes, refresh the sample output in both `README.md` and `README.tr.md` from a real run.
- No AI signature or Co-Authored-By line in commit messages or any other output.
- License: MIT (Birol, 2026-12-16).
