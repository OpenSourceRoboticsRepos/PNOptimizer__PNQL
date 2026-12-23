# CLAUDE.md

Guidance for Claude Code when working in this repository.

## What this is

PNQL (IROS 2024): scheduling of robotic cellular manufacturing systems with place-timed Petri nets and **tabular
Q-learning**. One .NET 6 C# console project, no NuGet packages, no neural network, CPU only, single thread.

## Build and run

```bash
dotnet run --project PNQL/PNQL.csproj -c Release   # must be started from a folder that holds the net files
```

`Main.cs` takes no arguments: net name, episodes, learning rate, discount and deadlock reward are constants in the source.
It reads `./<net>_init.txt` and `./<net>_matrix.txt` from the current directory (bundled in `PNQL/bin/Debug/net6.0/`)
and writes `makespan result.csv` and `training process<N>.csv` there.

## Architecture

- `PNQL/Main.cs`: settings (net `ChenFig5_11`, 10000 episodes, learning rate 0.9, discount 0.3, deadlock reward -10000),
  `Train`, then `FindPath_PNQL`. The printed "makespan bias" always divides by 51, the optimum of `ChenFig5_33`.
- `PNQL/PNQL.cs`
  - `PNQLNode`: state = marking `M` + remaining token times `R`; `GetSuccessors` fires each enabled transition as early as
    possible and looks the new state up by linear search in the list of known states (this dominates the run time).
  - `PNQL.QTable`: sparse table state -> next state -> Q. `EpsilonGreedyStrategy`: three schedules, two commented out.
  - `Train`: reward = minus the waiting time; an episode ends at the goal or at a deadlock.
  - `FindPath_PNQL`: greedy schedule from the table; a makespan of 999 means that it ended in a deadlock.
- Net files: `_init.txt` has the initial marking, the operation times and the goal marking; `_matrix.txt` is transitions x places.

## Docker (replication files)

```bash
docker build -t osrr/pnoptimizer__pnql:demo .
docker run --rm osrr/pnoptimizer__pnql:demo                                  # demo, about 10 s, ends with [demo] RESULT
docker run --rm osrr/pnoptimizer__pnql:demo bench train ChenFig6_111 10      # other nets, authors' settings
docker run --rm osrr/pnoptimizer__pnql:demo bench train ChenFig5_33 1 30000 0.3   # episodes, discount
docker run --rm osrr/pnoptimizer__pnql:demo bench optimum ChenFig6_111       # exact optimum
docker run --rm osrr/pnoptimizer__pnql:demo bench random ChenFig6_111 10000  # random dispatching
```

- `Dockerfile`: builds the unmodified upstream project and `docker/PnqlBench.csproj`; runs as a non-root user.
- `docker/Bench.cs`: driver around the unmodified `PNQL.cs`, with an independent net model used for the exact search, the
  random dispatcher and the replay that checks every schedule.
- `docker/run_demo.sh`: demo and pass criterion; `docker/bench.sh`: wrapper for the driver.

Net names are case sensitive on Linux (`xiong98_1111`, not `Xiong98_1111` as in a comment of `Main.cs`).
Training is not seeded. Run time grows quickly with the number of states: seconds for `ChenFig5_11`, minutes for 10^4 states.
