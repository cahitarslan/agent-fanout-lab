# Results

5 runs, 24 model calls, 0.0201 USD at list prices.

## Simple task: label 60 support messages

| Model | Agents | Wall time (s) | Cost (USD) | All labels right | Category | Amount | Urgent |
|---|---:|---:|---:|---:|---:|---:|---:|
| claude-haiku-5-5 | 10 | 4.0 (4.0-4.0) | 0.0027 | 98.3 % | 98.3 % | 100.0 % | 100.0 % |
| claude-haiku-5-5 | 1 | 9.7 (9.7-9.7) | 0.0015 | 98.3 % | 98.3 % | 100.0 % | 100.0 % |

## Complex task: review a 13-file payment module with 10 local and 10 cross-file bugs

| Model | Variant | Agents | Wall time (s) | Cost (USD) | Local found /10 | Cross-file found /10 | Other findings |
|---|---|---:|---:|---:|---:|---:|---:|
| claude-haiku-5-5 | contracts | 5 | 18.2 (18.2-18.2) | 0.0079 | 10.0 | 8.0 | 4.0 |
| claude-haiku-5-5 | naive | 5 | 17.7 (17.7-17.7) | 0.0055 | 9.0 | 4.0 | 4.0 |
| claude-haiku-5-5 | single | 1 | 18.2 (18.2-18.2) | 0.0027 | 10.0 | 8.0 | 1.0 |

## Cross-file bugs that one worker can see whole, by split

- 1 agent(s): 10/10 (X1, X2, X3, X4, X5, X6, X7, X8, X9, X10)
- 5 agent(s): 0/10 ()

Every answer, merge and token count is in `runs.jsonl`. `nearMiss` in `results.json` lists findings at a bug's line that the keyword check did not credit, for review by hand.
