# 03. The harness: agent loop and tools

> Last reviewed: 2026-12-21 · Status: Draft

**In one sentence:** the harness is the code around the model that runs its tools, feeds the results back and decides when to stop.

Module 01 showed that the model remembers nothing. Module 02 was about choosing what it sees. This module is about letting it act, which is what turns a model into an agent.

## Diagram

```mermaid
flowchart TD
    U[Task] --> M[Model]
    M -->|asks for a tool| C{Harness:<br/>valid call?}
    C -->|yes| T[Run the tool]
    C -->|no| E[Error as the result]
    T --> L{Harness:<br/>turns left?}
    E --> L
    L -->|yes, send everything again| M
    L -->|no| S[Stop, no answer]
    M -->|no more tools| A[Answer]
```

## The idea

### What a harness is

I use *harness* for everything in an agent that is not the model. That is the loop, the tools, the limits, the permissions and the way the history is kept. Anthropic uses the same word for the Claude Agent SDK, which it calls a general-purpose agent harness.[^harness]

### Workflow or agent

Anthropic separates two kinds of system.[^agents] In a **workflow**, your code decides the steps and calls the model inside them. In an **agent**, the model decides which step comes next and which tool to use.

The same article says to start with the simplest solution and add complexity only when you need it.[^agents] If you can write the steps down before you start, you probably want a workflow.

### The model asks, your code runs

A tool is a function you describe to the model with a name, a description and an input schema. The model never runs your function. It returns a `tool_use` block with the name and the input, and the response has `stop_reason: "tool_use"`.[^loop]

Your code runs the function and sends the output back in a `tool_result` block.[^loop] The model reads it and either asks for another tool or answers.

This is true for the tools you write. Some tools, like web search, run on Anthropic's servers.[^loop]

### The loop

The agent loop fits in a few lines:

1. Send the task and the tool definitions.
2. If the model asks for tools, run them and add the results to the history.
3. Send everything again.
4. Stop when the model stops asking for tools, or when a limit is reached.

Step 4 needs both parts. The model can keep asking for tools, so Anthropic suggests a stopping condition such as a maximum number of iterations.[^agents]

Two rules are easy to miss:

- The model can ask for several tools in one turn.[^parallel] Each call needs its own result, all together in the next message.[^parallel]
- A tool that fails still needs a result, marked with `is_error`.[^results] The model reads the error and can try something else.

### Tools cost tokens on every turn

The API is stateless ([module 01](../01-fundamentals/README.md)), so every turn of the loop carries the whole history. With tools, each request has more in it:

- The tool definitions, meaning names, descriptions and schemas.[^tools]
- Every tool call and every tool result so far.[^tools]
- A system prompt that the API adds to enable tools. It is 286 tokens on Claude Haiku 5.5 with the default tool choice.[^tools]

One tool that returns a large file makes every later turn more expensive. The techniques from module 02 apply here too.

### The description is part of the prompt

The model picks a tool by reading its description. The docs call the description by far the most important factor in tool performance.[^define] They suggest at least three or four sentences that say what the tool does, when to use it and what it does not do.[^define]

They also suggest fewer tools, with related operations grouped into one.[^define]

### The other pieces

The rest of the vocabulary is about where these pieces live. The last three are described here as Claude Code uses them.

| Piece | What it is | When I would use it |
|---|---|---|
| Tool | A function the model can ask for | The model needs data or an action |
| MCP | An open standard to connect AI applications to external systems[^mcp] | More than one application needs the same tools |
| Skill | A file with instructions. Its body loads only when it is used[^skills] | Instructions that matter for some tasks, not all |
| Hook | Your code, run at fixed points of the loop. It can block a tool call before it runs[^hooks] | A rule that cannot depend on the model remembering it |
| Subagent | Another agent with its own context window. Only its summary comes back[^subagents] | A side task that would fill the main context |

You do not need any of them to build an agent. The lab has only a loop and three tools.

## Lab

- **Goal:** see each turn of an agent loop, and what it costs.
- **Time:** 20 minutes.
- **Code:** [`labs/03-harness`](../../labs/03-harness)
- **Cost:** about $0.0005 per run on Claude Haiku 5.5.[^lab] Prices are $0.10 input and $0.50 output per million tokens.[^price]

```powershell
ant auth login   # or set ANTHROPIC_API_KEY
cd labs/03-harness
dotnet run
```

The agent gets a bug report about a small shop. An order of exactly 200.00 with the coupon SAVE10 did not get its discount. The files are in [`sample`](../../labs/03-harness/sample).

What it does:

1. It gives the model three read-only tools: `list_files`, `read_file` and `search_text`.
2. It runs the loop by hand, with a limit of 10 turns.
3. It prints the tokens of each turn, each tool call and the size of its result.
4. It prints the answer and the total cost.

The model never touches the disk. `read_file` only accepts a name that `list_files` returned, so a path like `../secrets.txt` comes back as an error.

My run (2026-12-21, Claude Haiku 5.5).[^lab] Yours can take a different path.

| Turn | What the model did | Input tokens | Output tokens |
|---|---|---|---|
| 1 | `list_files`, `search_text("SAVE10")` | 748 | 74 |
| 2 | `read_file` on `CouponService.cs` and `Checkout.cs` | 941 | 103 |
| 3 | Answered | 1,460 | 138 |
| Total | 4 tool calls | 3,149 | 315 |

It found the bug. Line 9 of `CouponService.cs` uses `>` where it should use `>=`.

What I took from it:

- The input almost doubled from turn 1 to turn 3, with only four small results added to the history.
- The model asked for two tools at a time, so four calls took two turns.
- It never opened `README.md`, which says that an order of exactly the minimum gets the discount. That is probably why it ended by asking me to confirm that rule. The answer was in a file it had listed and did not read.

That last point is the one I would look at first in a real agent. The answer was right, but the log of tool calls shows what it did not check.

Questions to think about:

- Set `MaxTurns` to 2. What does the user get, and what should they get?
- Cut each tool description to three words. Does the agent take a different path?
- What would have to change in the harness before you add a `write_file` tool?

## What a Staff engineer does with it (my view)

- **Decides** if the problem needs an agent at all. A fixed sequence of steps is easier to test and to debug.
- **Puts rules in code.** "Never delete files" in a prompt is a request. A tool that cannot delete is a guarantee.
- **Sets a standard** for every loop: a turn limit, a cost limit and a log of every tool call with its input.
- **Reviews tools like a public API.** Names, descriptions and error messages are what the model works with.
- **Measures** turns per task, tool errors and how often the limit is reached.

## Common mistakes

- **A loop with no limit.** The model can keep asking for tools, and you pay for every turn.
- **Throwing an exception when a tool fails.** The run dies, when the model could have read the error and tried again.
- **Trusting the tool input.** The model wrote it, so validate it like any input from outside.
- **Returning everything.** A tool that dumps a whole table is paid for again on every turn after it.

## Sources

Sources checked on 2026-12-21. If that date is old, the pages may have changed.

[^harness]: [Effective harnesses for long-running agents, Anthropic Engineering](https://www.anthropic.com/engineering/effective-harnesses-for-long-running-agents) (2025-11-26): the Claude Agent SDK as a general-purpose agent harness. The page does not define the word. The definition in the text is mine.

[^agents]: [Building effective agents, Anthropic Engineering](https://www.anthropic.com/engineering/building-effective-agents) (2024-12-19): workflows and agents, starting simple, stopping conditions. The page itself notes that much of the tooling has changed since then.

[^loop]: [How tool use works, Claude docs](https://platform.claude.com/docs/en/agents-and-tools/tool-use/how-tool-use-works): client and server tools, `tool_use` and `tool_result`, the loop.

[^parallel]: [Parallel tool use, Claude docs](https://platform.claude.com/docs/en/agents-and-tools/tool-use/parallel-tool-use): several calls in one turn, all results together in the next user message.

[^results]: [Handle tool calls, Claude docs](https://platform.claude.com/docs/en/agents-and-tools/tool-use/handle-tool-calls): one result per call even if the tool failed, `is_error`.

[^tools]: [Tool use overview, Claude docs](https://platform.claude.com/docs/en/agents-and-tools/tool-use/overview): what adds input tokens, and the size of the tool use system prompt per model.

[^define]: [Define tools, Claude docs](https://platform.claude.com/docs/en/agents-and-tools/tool-use/define-tools): how to write descriptions, grouping related operations.

[^mcp]: [What is MCP, modelcontextprotocol.io](https://modelcontextprotocol.io/docs/getting-started/intro): definition.

[^skills]: [Skills, Claude Code docs](https://code.claude.com/docs/en/skills): instructions in a `SKILL.md`, body loaded when used.

[^hooks]: [Hooks, Claude Code docs](https://code.claude.com/docs/en/hooks): run at specific points of the lifecycle, `PreToolUse` can block a call.

[^subagents]: [Subagents, Claude Code docs](https://code.claude.com/docs/en/sub-agents): own context window, returns only the summary.

[^price]: [Pricing, Claude docs](https://platform.claude.com/docs/en/about-claude/pricing): Claude Haiku 5.5 at $0.10 input and $0.50 output per million tokens (prompts up to 100,000 tokens).

[^lab]: Measured with the lab in this module on Claude Haiku 5.5, 2026-12-21. Total cost of the run was $0.000472.
