**English** | [Türkçe](README.tr.md)

# agent-fanout-lab

One agent, or a coordinator with 3, 5 or 10 parallel workers? This repo measures wall time, cost and accuracy for both, on a simple task and on a complex one.

- **Simple task:** label 60 Turkish customer support messages (category, amount, urgent). Every message is independent of the others.
- **Complex task:** review a 13-file C# payment module with 20 planted bugs. 10 can be seen inside a single file. The other 10 only show up when two files are read together, for example one file sends lira and the other expects kuruş.

The coordinator splits the work, workers run in parallel, the coordinator merges. For the review there is a second split: each worker also gets a **contract digest** of the whole module (public declarations, constants and doc comments, no bodies).

Results are in [`results/`](results/). The writeup will be linked here.

## How it works

| Part | File | Notes |
|---|---|---|
| Code under review | `data/codebase/*.cs` | Bugs are marked with `// #BUG:id` and `// #SEE:id`. Markers are stripped before a model sees the code and become the answer key. |
| Answer key | `data/bugs.json` | Title, local or cross-file, keywords a finding must mention |
| Support messages | `data/tickets.json` | 60 messages with the expected labels |
| Orchestration | `src/AgentFanout/Tasks.cs` | Split, parallel fan-out, merge. The ticket merge is plain code, the review merge is a model call. |
| Grading | `src/AgentFanout/Grading.cs` | A finding counts when it is within 3 lines of a marked site and names the cause |
| Budget | `src/AgentFanout/Llm.cs` | Hard USD cap, checked before every call from every thread |

## Run it

Requires the .NET 10 SDK and an Anthropic API key.

```sh
dotnet test AgentFanout.slnx
dotnet run --project src/AgentFanout -- check            # validates data and answer key, no API calls
export ANTHROPIC_API_KEY=...
dotnet run --project src/AgentFanout -- run --task simple --models claude-haiku-5-5 --agents 1,3,5,10 --reps 3
dotnet run --project src/AgentFanout -- run --task review --models claude-haiku-5-5 --agents 1,3,5,10 --variants naive,contracts --reps 3
dotnet run --project src/AgentFanout -- report
```

Runs are appended to `results/runs.jsonl`; an interrupted run resumes.

## License

MIT
