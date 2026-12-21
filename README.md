# AI Engineering Guide

I'm a .NET engineer working toward Staff level. This repo is where I write down what I learn about building software with AI, one topic at a time.

Each module explains one idea in plain words, shows it in a diagram and ends with a small lab in C#. A lot of what I found on this subject is in Python. This one is for .NET developers.

This is a learning log, not a course from an expert. If something is wrong or out of date, please open an issue.

## Modules

| # | Module | Status | Last reviewed |
|---|---|---|---|
| 01 | [Fundamentals: tokens, context window, statelessness](modules/01-fundamentals/README.md) | Draft | 2026-12-15 |
| 02 | [Context engineering: managing the history](modules/02-context-engineering/README.md) | Draft | 2026-12-16 |
| 03 | [The harness: agent loop and tools](modules/03-harness/README.md) | Draft | 2026-12-21 |
| 04 | Evals: golden sets, LLM-as-judge, regression | Planned | |
| 05 | Observability, cost and latency | Planned | |
| 06 | Retrieval (RAG) | Planned | |
| 07 | Security: prompt injection and permissions | Planned | |
| 08 | AI in the development cycle: specs, review, testing | Planned | |
| 09 | Adoption in a team: standards, governance, measuring impact | Planned | |

The order matters. Each module uses ideas from the ones before it.

## How each module works

1. **In one sentence:** what it is and why it matters.
2. **Diagram:** in Mermaid, so GitHub renders it.
3. **The idea:** short explanation, no jargon without a definition.
4. **Lab:** 15 to 30 minutes, in `labs/`.
5. **What a Staff engineer does with it (my view):** how to decide, standardize and measure it in a team.
6. **Sources:** every claim links to where it came from.

## Staying current

AI tools change every week. Two things keep this repo honest:

- [RADAR.md](RADAR.md) lists what is new and where I place it: adopt, try, watch or skip.
- Every module has a "Last reviewed" date. If it is old, treat it with care.

## Running the labs

You need the .NET 11 SDK or later and access to the Claude API.

```powershell
ant auth login   # or set ANTHROPIC_API_KEY
cd labs/01-fundamentals
dotnet run
```

Each lab prints what it costs. They use Claude Haiku 5.5, a low-cost model. Lab 01 cost about $0.000035 per run when I measured it on 2026-12-08.

## License

- Code in `labs/`: [MIT](LICENSE).
- Written content (modules, README, RADAR, diagrams): [CC BY 4.0](LICENSE-CONTENT).
