---
venue: IROS
year: 2024
repo: PNOptimizer__PNQL
url: https://github.com/PNOptimizer/PNQL
commit: fb77ffe
paper: Scheduling of Robotic Cellular Manufacturing Systems with Timed Petri Nets and Reinforcement Learning
languages: "C# (.NET 6)"
ros: none
upstream_docker: none
replication_files: CLAUDE.md, Dockerfile, .dockerignore, docker/ (Bench.cs, PnqlBench.csproj, bench.sh, run_demo.sh)
base_image: mcr.microsoft.com/dotnet/runtime:6.0 (built with dotnet/sdk:6.0)
gpu_required: "no"
data: bundled (Petri-net benchmark matrices, one training curve); older result files of the authors taken from the git history
demo: "unmodified upstream program on its default net ChenFig5_11 (10000 episodes), exact optimum, random dispatching, and 10 more independent trainings"
run_command: "docker build -t osrr/pnoptimizer__pnql:demo . && docker run --rm osrr/pnoptimizer__pnql:demo"
result: partial
result_detail: "default net: makespan 21 in 10/10 trainings, equal to the authors' committed result and to the exact optimum, and the bundled training curve is matched; with the published settings on 23 other nets, 16 always gave valid schedules (0-77 % above the optimum) and 7 gave deadlocked ones in some or all runs, so the pass criterion fails; the paper is closed access, none of its numbers were compared"
fixes: none needed in the upstream code; added a driver for the other nets because Main.cs takes no arguments
image_size: 188 MB
build_minutes: 1
work_minutes: 74
date: "2026-12-23"
---

## Summary

PNQL is tabular Q-learning on the reachability graph of a timed Petri net (no neural network, CPU only). The unmodified
program was trained for real with the authors' published settings. On its default net it reproduces what the authors
committed: makespan 21, which is also the exact optimum, in every run, and the same training curve. With the same
settings on 23 other bundled nets the result is mixed: 16 nets always gave a valid schedule (3 of them always optimal, one no
better than random dispatching), and 7 nets gave schedules that end in a deadlock in some or all runs. The pass criterion
written before the first run asked for no deadlock, so overall it **fails**. The paper is closed access and its text was not obtained: no table of
the paper was compared. Hence `partial`.

This log replaces an earlier one of the same repository, `skipped_nn`, which followed a no-training rule and ran nothing.

## Repository

HEAD fb77ffe. One .NET 6 console project without NuGet packages: `PNQL/Main.cs` (settings), `PNQL/PNQL.cs` (Petri net,
Q-table, `Train`, `FindPath_PNQL`). Published settings (`Main.cs:40-43`, `PNQL.cs:962`): 10000 episodes, learning rate 0.9,
discount 0.3, deadlock reward -10000, epsilon = 0.01^(episode/episodes), one repetition. Nets: `*_init.txt` / `*_matrix.txt` pairs in
`PNQL/bin/Debug/net6.0/`, with `training process1.csv` (mean reward and deadlock count per 100 episodes).

The first commit (0755fc8) also holds result files that were deleted later. They were used as references:

- `ql/bin/Debug/net6.0/makespan result.csv`: `1,21`.
- `ql/bin/Debug/net6.0/training process2.csv`, `4` to `9`: seven curves of 30000 episodes; the net is not named.
- `ql/bin/Debug/0result.txt`: an A* log for `ChenFig6Extended_121`, makespan 29.

## Steps

1. Looked for the paper: Semantic Scholar and OpenAlex list it as closed, with no open copy; IEEE Xplore returned no text. Only
   the abstract is known (shorter makespans than FIFO and SRPT, about as fast). FIFO and SRPT are not in the repository.
2. Wrote the pass criterion before the first build:
   1. an independent exact search gives the authors' A* value 29 on `ChenFig6Extended_121`;
   2. unmodified settings, default net: at least 9 of 10 trainings give 21;
   3. the end of the training curve (mean reward without the deadlock penalty, last 20 rows) is within 0.5 of the bundled one (-20.95);
   4. on every other net trained, every run reaches the goal, an independent replay confirms the makespan, and the mean makespan is
      below that of random dispatching (deadlock-free random runs).
3. Built the upstream project unchanged; no fix was needed. `Main.cs` takes no arguments, so `docker/Bench.cs` drives the unmodified
   `PNQL.cs` for other nets. It has its own Petri-net model for the exact search (uniform-cost), the random
   dispatcher (10000 runs) and the replay of every schedule.
4. Trained the default net, then the other nets from small to large, up to 10 trainings per net, several in parallel.
5. The deadlocks were unexpected, so extra diagnostic runs followed (below). They use other settings and do not count for the criterion.

## Result

| Criterion | Result |
|---|---|
| 1. Exact search on `ChenFig6Extended_121` = 29 | pass (29) |
| 2. Default net, makespan 21 | pass (10/10; also the unmodified program) |
| 3. End of training curve, bundled -20.95 | pass (-20.95 on average, -21.04 to -20.90) |
| 4. Other nets: no deadlock, below random | **fail**: 7 of 23 nets deadlock, `xiong98_2121` is not below random |

The default net against the authors' files:

| `ChenFig5_11` | Authors | Ours (10 trainings) |
|---|---|---|
| Makespan | 21 | 21 in all; exact optimum 21 |
| Mean reward without penalty, last 2000 episodes | -20.95 | -20.95 |
| Deadlocks in 10000 training episodes | 556 | 559 to 607 |

Default `docker run` (excerpt):

```
[demo] upstream program, unmodified (10000 episodes)
ChenFig5_11 Search result：average makespan=21, average traintime=962.5091, average searchtime=3.2377, makespan bias=-0.5882352941176471
[optimum] net=ChenFig5_11 makespan=21 expanded=99 seen=105 seconds=0.0
[random] net=ChenFig5_11 runs=10000 deadlocks=1276 mean=28.27 min=21 max=37
[train] net=ChenFig5_11 run=1 makespan=21 replay=21 train_s=0.9 search_ms=2.6 states=105 deadlocks=571 tail_reward=-20.96
...
[demo] upstream makespan 21, optimum 21, trainings with makespan 21: 10/10
[demo] RESULT: PASS
```

The demo's PASS covers the default net only, not criterion 4.

All 166 trainings with the published settings. "(M)" marks nets named in `Main.cs`; "valid" counts schedules that
reach the goal; the gap compares the mean of the valid schedules with the exact optimum; all valid makespans were confirmed by replay.

| Net | States visited (max) | Valid | Makespans | Optimum | Gap | Random mean | Random deadlocks | Training time |
|---|---|---|---|---|---|---|---|---|
| test (M) | 35 | 10/10 | 13 (x10) | 13 | 0 % | 20.6 | 29 % | 1-1 s |
| ChenFig5_11 (M) | 105 | 10/10 | 21 (x10) | 21 | 0 % | 28.3 | 13 % | 1-1 s |
| ChenFig5revised_11 | 128 | 10/10 | 21 (x10) | 21 | 0 % | 28.0 | 13 % | 2-3 s |
| ChenFig6_111 | 1366 | 10/10 | 24 (x10) | 21 | 14 % | 33.4 | 0 % | 5-17 s |
| ChenFig6Extended2_111 | 1368 | 10/10 | 24 (x10) | 21 | 14 % | 33.4 | 0 % | 11-16 s |
| ChenFig6Extended_111 | 1512 | 0/10 | - | 23 | - | 34.1 | 49 % | 10-21 s |
| ChenFig5_22 | 1853 | 10/10 | 35 (x10) | 35 | 0 % | 50.1 | 70 % | 10-23 s |
| ChenFig5revised_22 | 3272 | 10/10 | 33 (x10) | 32 | 3 % | 47.1 | 68 % | 26-47 s |
| ChenFig6Extended2_211 | 3615 | 3/3 | 26 (x2), 30 | 25 | 9 % | 40.2 | 14 % | 28-49 s |
| ChenFig6Extended_211 | 3909 | 0/3 | - | 27 | - | 41.5 | 63 % | 24-54 s |
| ChenFig6_211 (M) | 3920 | 10/10 | 24 (x10) | 23 | 4 % | 39.7 | 7 % | 25-72 s |
| new4x3_1111 | 4857 | 10/10 | 17 (x5), 19, 20, 21, 22, 23 | 16 | 19 % | 29.0 | 0 % | 57-108 s |
| xiong98_1111 (M) | 4874 | 10/10 | 17, 20 (x2), 21 (x7) | 17 | 20 % | 26.2 | 0 % | 43-108 s |
| ChenFig5_33 | 5652 | 2/10 | 58, 59 | 51 | 15 % | 73.6 | 93 % | 27-106 s |
| ChenFig6_112 | 6281 | 10/10 | 28 (x10) | 27 | 4 % | 44.1 | 10 % | 42-99 s |
| ChenFig5_44 | 8623 | 0/3 | - | 67 | - | 96.8 | 99 % | 29-40 s |
| ChenFig6_121 | 8835 | 3/3 | 23, 27 (x2) | 23 | 12 % | 41.4 | 6 % | 111-211 s |
| ChenFig6Extended_121 (M) | 10107 | 0/10 | - | 29 | - | 43.6 | 83 % | 104-317 s |
| ChenFig5revised_33 | 10749 | 0/1 | - | 44 | - | 68.5 | 93 % | 56-56 s |
| Huang2012Fig1_1111 (M) | 14082 | 3/3 | 586, 590, 665 | 427 | 44 % | 734.0 | 0 % | 370-490 s |
| new4x3_2111 (M) | 15712 | 3/3 | 31, 36, 39 | 20 | 77 % | 36.8 | 0 % | 352-515 s |
| ChenFig6_221 | 19604 | 0/1 | - | 25 | - | 47.6 | 19 % | 379-379 s |
| Huang2012Fig1Revised_1111 | 26944 | 3/3 | 576, 595, 613 | 350 | 70 % | 662.4 | 0 % | 830-982 s |
| xiong98_2121 | 40238 | 3/3 | 38, 39, 44 | 26 | 55 % | 39.0 | 0 % | 1068-1474 s |

Training times are with several trainings in parallel on a 4-core laptop-class CPU.

### Why it deadlocks

- For `ChenFig6Extended_111` the learned Q-values were printed along the greedy path. At the fifth decision the
  agent takes transition t7 (Q = -1.54) over t2 (Q = -1.83), although after t7 the goal can no longer be reached. The deadlock comes 11 firings
  later, and with discount 0.3 a penalty of -10000 shrinks to 10000 x 0.3^11 = 0.02 time units there. The agent cannot see it.
- The same discount makes the agent short-sighted about time, which may also explain the gaps on deadlock-free nets (not tested).

Diagnostic runs with other settings, three each:

| Net | Episodes, discount | Makespans | Optimum |
|---|---|---|---|
| ChenFig6Extended_111 | 30000, 0.3 | deadlock x3 | 23 |
| ChenFig6Extended_111 | 10000, 0.9 | deadlock, 31, 32 | 23 |
| ChenFig5_33 | 30000, 0.3 | 54, 59, 58 | 51 |
| ChenFig5_33 | 10000, 0.9 | 75, 76, 67 | 51 |

`ChenFig5_33` with 30000 episodes resembles the authors' seven older curves: 14407 to 15847 training deadlocks against 14444
to 15211, and 6.5 to 7.2 deadlocks per 100 episodes at the end against 6.2 to 8.2. The final reward without penalty was -51.8, -55.7 and -55.9,
against -51.3 to -52.0 for the authors, so two of our three runs ended worse. Its optimum is 51, the constant in the "makespan bias" of
`Main.cs:76`. So the authors probably used more episodes for this net than the published `Main.cs` sets; the files do not say so.

## How to reproduce

```bash
git clone -b osrr-replication https://github.com/OpenSourceRoboticsRepos/PNOptimizer__PNQL.git
cd PNOptimizer__PNQL
docker build -t osrr/pnoptimizer__pnql:demo .
docker run --rm osrr/pnoptimizer__pnql:demo                                          # about 10 s
docker run --rm osrr/pnoptimizer__pnql:demo bench train ChenFig6_211 10              # any bundled net
docker run --rm osrr/pnoptimizer__pnql:demo bench optimum ChenFig6_211
docker run --rm osrr/pnoptimizer__pnql:demo bench random ChenFig6_211 10000
docker run --rm osrr/pnoptimizer__pnql:demo bench train ChenFig5_33 3 30000 0.3      # episodes, discount
```

The authors' older result files: `git show "0755fc8:ql/bin/Debug/net6.0/makespan result.csv"` in a full clone.

## Limitations / notes

- Not compared with the paper: its nets, settings, repetitions and makespans are unknown to us. If it used other episodes, discount or
  epsilon schedules per net, the deadlocks above do not contradict it. They describe the published settings.
- FIFO and SRPT are not in the repository and were not reimplemented; random dispatching is our own, weaker baseline.
- `Chen2011Big_11122` (named in `Main.cs`) was stopped at the 60-minute limit for one training, at about 2.4 GB of RAM.
  The other uncovered nets were not tried for lack of time (22 not covered in total): Chen2011Big_11112, Chen2011Big_11122, Chen2011Big_11222, Chen2011Big_22222, ChenFig5_55, ChenFig5_66, ChenFig5_77, ChenFig5_88, ChenFig5revised_44, ChenFig6Extended2_222, ChenFig6Extended_222, ChenFig6_122, ChenFig6_222, ChenFig6_333, ChenFig6_444, ChenFig6_555, new4x3_1222, new4x3_2211, new4x3_2221, new4x3_2222, xiong98_1212, xiong98_2222.
- New states are looked up by linear search in a copied list (`PNQL.cs:361-366`), so training time grows quickly with the net.
- The random generators are not seeded; larger nets have only 1 to 3 runs.
- Rerun during review, same image, not counted in the table: demo PASS (10/10 at 21); `ChenFig6Extended_111` deadlock x3; `ChenFig5_22`
  35 x2; `ChenFig6Extended_121` optimum 29; `ChenFig5_33` 59, 54 and one deadlock. With the table that is 4 valid runs of 13 for
  `ChenFig5_33`, so its success rate and its gap are only roughly known.
- `GetNextStateWithMaxQValue` skips entries with Q exactly 0 (`PNQL.cs:904`), so an unexplored or zero-cost move is ignored when any other
  has a value. Whether this affects the results was not tested.
- The "makespan bias" printed by `Main.cs` is only meaningful for a net with reference makespan 51, not for the default net.
- Net names are case sensitive on Linux: the file is `xiong98_1111`, a comment in `Main.cs` says `Xiong98_1111`.
- .NET 6 is out of support; the Microsoft images were still available on 2026-12-22.
