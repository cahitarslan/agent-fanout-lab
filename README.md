**English** | [Türkçe](README.tr.md)

![agent-fanout-lab](docs/banner.png)

[![ci](https://github.com/cahitarslan/agent-fanout-lab/actions/workflows/ci.yml/badge.svg)](https://github.com/cahitarslan/agent-fanout-lab/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![runs](https://img.shields.io/badge/runs-64-2a9d8f)
![cost](https://img.shields.io/badge/total%20cost-%240.92-e4572e)
[![license](https://img.shields.io/badge/license-MIT-1b2a4a)](LICENSE)

# agent-fanout-lab

One agent, or a coordinator with 3, 5 or 10 parallel workers? This repo measures wall time, cost and accuracy for both, on a simple task and on a complex one.

- **Simple task:** label 60 Turkish customer support messages (category, amount, urgent). Every message is independent of the others.
- **Complex task:** review a 13-file C# payment module with 20 planted bugs. 10 can be seen inside a single file. The other 10 only show up when two files are read together, for example one file sends lira and the other expects kuruş.

The coordinator splits the work, workers run in parallel, the coordinator merges. For the review there is a second split: each worker also gets a **contract digest** of the whole module (public declarations, constants and doc comments, no bodies).

![Coordinator and parallel workers](docs/arch.png)

Writeup: [One agent or ten?](https://cahitarslan.com/en/blog/one-agent-or-ten/) ([Türkçe](https://cahitarslan.com/blog/tek-ajan-mi-on-ajan-mi/)), with an interactive view of how each split cuts the links between files.

## Results

Claude Haiku 5.5 ran every setting 5 times, Claude Sonnet 5.5 3 times, effort medium. 64 runs, 349 model calls, 0.92 USD at list prices. Raw answers, merges and token counts: [`results/runs.jsonl`](results/runs.jsonl). Aggregates: [`results/results.json`](results/results.json), [`results/summary.md`](results/summary.md).

**Independent work parallelises well.** 10 workers label 60 messages 2.7 times faster with the same accuracy, at 1.7 times the cost.

![Simple task](docs/simple.png)

**Dependent work loses context when split.** Cross-file bugs found drop from 8.4 to 4.8 out of 10. Sharing a contract digest with every worker brings them back to 9.2-10.

![Cross-file bugs found](docs/cross.png)

**The coordinator's merge is the bottleneck.** Workers finish in about 7 seconds, the model-based merge takes another 6 to 13.

![Review time](docs/time.png)

| Setting | Time | Cost per run | Single-file bugs | Cross-file bugs | Extra findings |
|---|---:|---:|---:|---:|---:|
| Haiku, one agent | 17.5 s | $0.0028 | 9.8/10 | 8.4/10 | 0.4 |
| Haiku, 10 workers | 15.9 s | $0.0068 | 10/10 | 4.8/10 | 8.2 |
| Haiku, 10 workers + contract | 20.1 s | $0.0113 | 10/10 | 10/10 | 6.2 |
| Sonnet, one agent | 12.0 s | $0.0366 | 10/10 | 9.7/10 | 3.0 |
| Sonnet, 5 workers | 18.9 s | $0.0734 | 10/10 | 7.0/10 | 6.0 |
| Sonnet, 5 workers + contract | 19.3 s | $0.1074 | 10/10 | 9.0/10 | 3.3 |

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

## Limits

One 476-line codebase with planted bugs, small run counts, times depend on API load. Grading is by line and keyword; findings near a bug that were not credited were read by hand, and three answer-key sites were added after that (the models' input did not change). See the writeup for details.

## License

MIT
