# 01. Fundamentals: tokens, context window, statelessness

> Last reviewed: 2026-12-15 · Status: Draft

**In one sentence:** a model reads and writes tokens, sees only what fits in one request and remembers nothing between requests.

Everything else in this guide builds on these three facts. Context engineering, agents, evals and cost control are all ways of living with them.

## Diagram

```mermaid
sequenceDiagram
    participant App as Your app
    participant API as Model API
    App->>API: Request 1: [system, user 1]
    API-->>App: Answer 1 + usage (input, output tokens)
    Note over App: The app keeps the history.<br/>The model keeps nothing.
    App->>API: Request 2: [system, user 1, answer 1, user 2]
    API-->>App: Answer 2 + usage
    Note over App,API: Request 2 pays again for everything in request 1.
```

## The idea

### Tokens

A model does not read words or characters. It reads tokens, which are pieces of text. A short common word can be one token. A long or rare word can be several.

The same text gives a different number of tokens depending on the language, the type of content and the model. In the lab, Portuguese and JSON used more tokens per character than English. C# was close to English.[^lab] That is one short sample of each, so take it as a hint, not a rule. Newer Claude models (4.7 and later) use a tokenizer that produces about 30% more tokens for the same text than earlier ones.[^tokens]

Tokens matter because they are the unit for three things you care about:

- **Cost:** you pay per token, input and output, at different prices.
- **Limits:** the context window and `max_tokens` are measured in tokens.
- **Speed:** more output tokens means a longer wait.

### The context window

The context window is everything the model can see when it writes an answer. That includes the system prompt, every message you send, tool definitions, tool results, documents and images. It also includes the answer being written, thinking included.[^ctx]

Current Claude models have a 1M token window.[^ctx] That is large, but bigger is not automatically better. As the window fills up, accuracy and recall get worse. Anthropic calls this *context rot*.[^ctx] What you put in the window matters more than how much fits. That is the subject of module 02.

### Statelessness

The API does not remember your previous request. Each request must carry the whole conversation: the system prompt, every earlier message and every earlier answer.[^ctx]

Chat apps feel like they remember you because the app stores the history and sends it again every time. That has two effects:

- Every turn costs more than the one before it, because the input keeps growing.
- "Memory" is a design decision in your app. You choose what to send back, what to summarize and what to drop.

### Thinking is output you pay for

Current models can think before they answer. Thinking tokens are billed as output tokens, even when the API does not show you the thinking text.[^ctx] On Claude Haiku 5.5, the model the lab uses, output costs five times as much as input.[^price] That is $0.50 vs $0.10 per million tokens, for prompts up to 100,000 tokens.

The model decides how much to think. At low effort it can skip thinking on a simple question.[^effort] In the lab, output tokens stayed close to the size of the visible answer, so it probably did not think much. On a harder task, or at higher effort, the output count can be much larger than the text you see.

## Lab

- **Goal:** see tokens, statelessness and cost with your own numbers.
- **Time:** 15 minutes.
- **Code:** [`labs/01-fundamentals`](../../labs/01-fundamentals)
- **Cost:** about $0.000035 per run on Claude Haiku 5.5.[^lab]
- Token counting is free.[^tokens]

```powershell
ant auth login   # or set ANTHROPIC_API_KEY
cd labs/01-fundamentals
dotnet run
```

What it does:

1. **Part 1** counts tokens for the same kind of sentence in English and Portuguese, plus a line of C# and a small JSON. Compare the chars per token.
2. **Part 2** sends three requests.
   - A tells the model a fact.
   - B asks about the fact in a new request. The model does not know it.
   - C asks again, this time sending A and its answer along. Now it knows.
3. Each request prints input tokens, output tokens and cost.

My run (2026-12-08, Claude Haiku 5.5).[^lab]

| Text | Chars | Tokens | Chars per token |
|---|---|---|---|
| English | 44 | 18 | 2.4 |
| Portuguese | 51 | 25 | 2.0 |
| C# | 64 | 28 | 2.3 |
| JSON | 60 | 37 | 1.6 |

| Request | Answer | Input tokens | Output tokens |
|---|---|---|---|
| A, tells the fact | OK | 25 | 4 |
| B, new request | "I don't know your favourite colour..." | 27 | 32 |
| C, history sent again | "Your favourite colour is teal." | 50 | 13 |

Questions to think about:

- C's input is close to A's input plus A's answer plus B's input, minus a small fixed overhead per request. Why?
- Output tokens here stay close to the size of the visible answer. Run it with `Effort.High` and a harder question. What changes?
- If a support chat has 40 turns, what happens to the cost of turn 40?

## What a Staff engineer does with it

This section is my view, based on the sources below. It is not a rule.

- **Decides** which model and effort level a feature uses, based on cost per completed task, not cost per request.
- **Sets a standard** that every AI feature logs `usage` (input, output and cache tokens) per request, so cost is visible from day one.
- **Designs memory on purpose.** History is not free, so the team agrees on what is kept, summarized or dropped.
- **Measures** tokens per task and cost per task over time, and treats a jump as a bug.

## Common mistakes

- **Estimating tokens from word count.** Count them with the token counting endpoint and the model you will use.
- **Reusing counts from an older model.** Tokenizers change between model generations.
- **Thinking a bigger window solves context problems.** It moves the limit but does not stop context rot.
- **Ignoring output cost.** Thinking makes output larger than the visible text.

## Sources

I checked each source on the date shown. If the date is old, the page may have changed.

[^ctx]: [Context windows, Claude docs](https://platform.claude.com/docs/en/build-with-claude/context-windows): what counts toward the window, 1M window on current models, each turn resends history, thinking billed as output, context rot. Claude Haiku 5.5 is in the 1M list. Checked 2026-12-15.

[^tokens]: [Token counting, Claude docs](https://platform.claude.com/docs/en/build-with-claude/token-counting): the count is an estimate, Claude 4.7 and later models use a newer tokenizer that gives about 30% more tokens, counting is free. Checked 2026-12-15.

[^price]: [Pricing, Claude docs](https://platform.claude.com/docs/en/about-claude/pricing): Claude Haiku 5.5 at $0.10 input and $0.50 output per million tokens (prompts up to 100,000 tokens). Checked 2026-12-15.

[^effort]: [Effort, Claude docs](https://platform.claude.com/docs/en/build-with-claude/effort): at lower effort the model can skip thinking on simpler problems. Checked 2026-12-15.

[^lab]: Measured with the lab in this module on Claude Haiku 5.5, 2026-12-08. The overhead per request is estimated by counting a one-character message. Your numbers will differ a little.
