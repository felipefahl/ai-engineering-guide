# 02. Context engineering: managing the history

> Last reviewed: 2026-12-16 · Status: Draft

**In one sentence:** context engineering is choosing what goes into the window on every request, starting with the conversation history.

Module 01 showed that the model remembers nothing and that every turn resends the whole history. This module is about what to do with that history when it grows.

## Diagram

```mermaid
flowchart LR
    H[Full history<br/>turns 1 to 20] --> F[Full<br/>send everything]
    H --> W[Window<br/>send the last 3 turns]
    H --> S[Summary<br/>summary of old turns<br/>+ the last 3 turns]
    F --> R1[Input grows every turn<br/>Remembers turn 1]
    W --> R2[Input stays flat<br/>Forgets turn 1]
    S --> R3[Input stays low, plus summary calls<br/>Remembers what the summary kept]
```

## The idea

### From prompt to context

Prompt engineering is about writing good instructions. Context engineering is the next step. It decides which tokens the model sees on each request.[^article] That includes the system prompt, the history, tool results and documents.

Anthropic describes context as a finite resource with diminishing returns.[^article] Every token you add draws on the model's attention. The goal is the smallest set of tokens that gives the model what it needs.[^article]

### Why a big window does not solve it

Current Claude models, Haiku 5.5 included, have a 1M token window.[^ctx] As it fills up, accuracy and recall get worse. This is *context rot*.[^ctx] So "it still fits" is not the same as "it still works".

The history also costs money. In module 01, every turn paid again for all the turns before it. The lab shows how fast that adds up over 20 turns.

### Three ways to handle the history

**Full.** Send everything, every turn. Simple and nothing is lost. The input grows with each turn.

**Window.** Send only the last few turns, plus the new question. The input stays flat. Anything older than the window is gone, including facts the user gave at the start.

**Summary.** Replace old turns with a short summary and keep the last few turns as they are. The input stays low, and the model remembers only what the summary kept.

Writing the summary is one more model call. Its result is output, which costs more than input.[^price]

Anthropic calls the summary approach *compaction*. When a conversation nears the limit, you summarize it and continue from the summary.[^article] Clearing old tool results is a lighter version of the same idea.[^article]

### The API can do this for you

You do not have to write the summary step yourself.

- **Server-side compaction** replaces older turns with a summary that Claude writes on the server.[^compaction] It is in beta and works on Claude Haiku 5.5.[^compaction] It can run on demand or when input reaches a token threshold.[^compaction]
- **Context editing** clears old tool results or thinking blocks before the request reaches the model.[^editing] It is also in beta. Your app keeps the full history.[^editing]

The docs recommend server-side compaction as the main strategy for long conversations.[^ctx] The lab does the summary by hand so you can see each step and its cost.

### A side effect on caching

Prompt caching reuses a prefix of the request: tools, then system, then messages.[^caching] A change at one level invalidates that level and everything after it.[^caching] Cutting or summarizing the history changes the prefix. My reading is that the cache for the history starts over each time you do it. Prompt caching gets its own section in a later module.

## Lab

- **Goal:** see the cost and the memory of each strategy with your own numbers.
- **Time:** 15 minutes.
- **Code:** [`labs/02-context-engineering`](../../labs/02-context-engineering)
- **Cost:** about $0.009 per run on Claude Haiku 5.5, all three strategies together.[^lab] Prices are $0.10 input and $0.50 output per million tokens.[^price]

```powershell
ant auth login   # or set ANTHROPIC_API_KEY
cd labs/02-context-engineering
dotnet run
```

What it does:

1. Turn 1 gives a fact: the project name and a ship date.
2. Turns 2 to 19 are short .NET questions.
3. Turn 20 asks for the fact again.
4. It runs the same 20 turns three times: Full, Window (the last 3 turns) and Summary (a summary of older turns plus the last 3 turns). The new question always goes along.
5. In Summary, the summary is rewritten on every turn from turn 5, with one extra call each time.
6. It prints the input tokens of each turn, the totals and the last answer of each run.

My run (2026-12-16, Claude Haiku 5.5).[^lab] Yours will differ a little.

| Strategy | Calls | Input tokens | Output tokens | Cost | Input at turn 20 | Remembers turn 1? |
|---|---|---|---|---|---|---|
| Full | 20 | 20,980 | 1,836 | $0.0030 | 2,175 | Yes |
| Window | 20 | 8,187 | 2,334 | $0.0020 | 435 | No |
| Summary | 36 | 17,012 | 5,359 | $0.0044 | 680 | Yes |

What I took from it:

- Full grew on every turn, from 59 input tokens at turn 1 to 2,175 at turn 20.
- Window stayed around 430 to 650 from turn 10 on. At turn 20 it said it had no information about the project.
- Summary stayed between about 600 and 760 input tokens from turn 8 on, and still knew the name (Aurora) and the date (3 March). It was also the most expensive run. It wrote almost three times the output of Full, because every summary is output. Output costs five times as much as input.[^price]

I think Summary pays off in longer conversations, or when the summary is rewritten less often. Here, 20 short turns were not enough. The input it saved did not cover the summary calls.

Questions to think about:

- Change the lab to rewrite the summary every 5 turns. What happens to the cost and to the answer at turn 20?
- At what turn would the total cost of Full pass Summary if the conversation kept going?
- What would the summary have to keep for a support chat? An order number? The customer's name?

## What a Staff engineer does with it

This section is my view, based on the sources below. It is not a rule.

- **Decides** the history strategy per feature. A short Q&A can send everything. A long chat or agent needs a window, a summary or compaction.
- **Sets a standard** for what a summary must keep: names, numbers, dates and decisions. Then tests it with a question about turn 1, like the lab does.
- **Measures** input tokens per turn in production. A line that keeps growing is a design decision nobody made.
- **Prefers the platform feature** (compaction, context editing) over custom code when it fits, and keeps custom code for cases the platform does not cover.

## Common mistakes

- **Treating the window size as the budget.** Accuracy drops as the window fills, not only when it is full.[^ctx]
- **A sliding window with no summary.** The model forgets what the user said at the start, and nobody notices until a user complains.
- **A summary prompt that does not say what to keep.** Generic summaries drop the details that matter.
- **Forgetting the cost of the summary call.** In the lab it made Summary the most expensive run. Count it in the cost per task.

## Sources

I checked each source on the date shown. If the date is old, the page may have changed.

[^article]: [Effective context engineering for AI agents, Anthropic Engineering](https://www.anthropic.com/engineering/effective-context-engineering-for-ai-agents) (2025-09-29): context engineering as the next step after prompt engineering, context as a finite resource with diminishing returns, attention budget, smallest possible set of high-signal tokens, compaction, tool result clearing. Checked 2026-12-15.

[^ctx]: [Context windows, Claude docs](https://platform.claude.com/docs/en/build-with-claude/context-windows): 1M window, context rot, server-side compaction as the main strategy for context management. Checked 2026-12-15.

[^compaction]: [Compaction, Claude docs](https://platform.claude.com/docs/en/build-with-claude/compaction): summary written on the server, beta, on-demand and threshold modes, Claude Haiku 5.5 supported. Checked 2026-12-15.

[^editing]: [Context editing, Claude docs](https://platform.claude.com/docs/en/build-with-claude/context-editing): clears tool results and thinking blocks server-side, beta, client keeps the full history. Checked 2026-12-15.

[^price]: [Pricing, Claude docs](https://platform.claude.com/docs/en/about-claude/pricing): Claude Haiku 5.5 at $0.10 input and $0.50 output per million tokens (prompts up to 100,000 tokens). Checked 2026-12-15.

[^caching]: [Prompt caching, Claude docs](https://platform.claude.com/docs/en/build-with-claude/prompt-caching): prefix order tools, system, messages, and a change at one level invalidates that level and the ones after it. Checked 2026-12-15.

[^lab]: Measured with the lab in this module on Claude Haiku 5.5, 2026-12-16. Total cost of the run was $0.009383 for the three strategies.
