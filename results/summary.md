# Results

64 runs, 349 model calls, 0.9164 USD at list prices.

## Simple task: label 60 support messages

| Model | Agents | Wall time (s) | Cost (USD) | All labels right | Category | Amount | Urgent |
|---|---:|---:|---:|---:|---:|---:|---:|
| claude-haiku-5-5 | 3 | 5.5 (4.6-6.7) | 0.0018 | 98.3 % | 98.3 % | 100.0 % | 100.0 % |
| claude-haiku-5-5 | 5 | 4.1 (3.4-5.0) | 0.0022 | 98.3 % | 98.3 % | 100.0 % | 100.0 % |
| claude-haiku-5-5 | 10 | 3.6 (3.3-4.0) | 0.0026 | 97.0 % | 97.0 % | 100.0 % | 100.0 % |
| claude-haiku-5-5 | 1 | 9.9 (9.2-10.4) | 0.0015 | 98.0 % | 98.0 % | 100.0 % | 100.0 % |

## Complex task: review a 13-file payment module with 10 local and 10 cross-file bugs

| Model | Variant | Agents | Wall time (s) | Cost (USD) | Local found /10 | Cross-file found /10 | Other findings |
|---|---|---:|---:|---:|---:|---:|---:|
| claude-haiku-5-5 | contracts | 3 | 20.2 (17.5-24.3) | 0.0064 | 10.0 | 9.6 | 1.4 |
| claude-haiku-5-5 | contracts | 5 | 18.0 (17.0-18.5) | 0.0077 | 10.0 | 9.2 | 2.6 |
| claude-haiku-5-5 | contracts | 10 | 20.1 (18.8-23.9) | 0.0113 | 10.0 | 10.0 | 6.2 |
| claude-haiku-5-5 | naive | 3 | 17.1 (13.7-18.7) | 0.0045 | 9.6 | 5.0 | 1.8 |
| claude-haiku-5-5 | naive | 5 | 15.7 (12.6-17.7) | 0.0052 | 9.2 | 4.8 | 4.0 |
| claude-haiku-5-5 | naive | 10 | 15.9 (13.9-17.5) | 0.0068 | 10.0 | 4.8 | 8.2 |
| claude-haiku-5-5 | single | 1 | 17.5 (15.4-18.6) | 0.0028 | 9.8 | 8.4 | 0.4 |
| claude-sonnet-5-5 | contracts | 5 | 19.3 (17.4-21.3) | 0.1074 | 10.0 | 9.0 | 3.3 |
| claude-sonnet-5-5 | naive | 5 | 18.9 (14.9-21.6) | 0.0734 | 10.0 | 7.0 | 6.0 |
| claude-sonnet-5-5 | single | 1 | 12.0 (10.9-13.1) | 0.0366 | 10.0 | 9.7 | 3.0 |

## Cross-file bugs that one worker can see whole, by split

- 1 agent(s): 10/10 (X1, X2, X3, X4, X5, X6, X7, X8, X9, X10)
- 3 agent(s): 1/10 (X10)
- 5 agent(s): 0/10 ()
- 10 agent(s): 0/10 ()

Every answer, merge and token count is in `runs.jsonl`. `nearMiss` in `results.json` lists findings at a bug's line that the keyword check did not credit, for review by hand.
