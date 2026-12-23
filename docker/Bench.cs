// Driver for the upstream PNQL class, plus two references that do not use upstream code:
// an exact search for the optimal makespan and a random dispatcher.
//
//   PnqlBench train   <net> <runs> [episodes] [discount]
//                                         authors' Train + FindPath_PNQL; without the optional
//                                         arguments, the settings of upstream Main.cs
//   PnqlBench optimum <net> [max states]  uniform-cost search on the timed reachability graph
//   PnqlBench random  <net> <runs>        random enabled transition at every step
//
// Nets are read from the current directory: <net>_init.txt and <net>_matrix.txt.
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Huangbo.RLPetri;

namespace PnqlBench
{
    /// <summary>Place-timed Petri net with integer times, written independently of PNQL.cs.</summary>
    internal sealed class Net
    {
        public readonly int[] Start, Goal, Time;
        public readonly int[][] Arcs; // Arcs[t][p]: net token change of place p when t fires
        private readonly int[] _slot; // first index of the remaining times of place p, -1 if untimed
        private readonly int[] _cap;
        private readonly int _size;

        public Net(string name)
        {
            int[][] init = ReadRows(name + "_init.txt");
            Start = init[0];
            Time = init[1];
            Goal = init[2];
            Arcs = ReadRows(name + "_matrix.txt");
            int places = Start.Length;
            _slot = new int[places];
            _cap = new int[places];
            int tokens = Start.Max();
            _size = places;
            for (int p = 0; p < places; p++)
            {
                _slot[p] = Time[p] > 0 ? _size : -1;
                _cap[p] = Time[p] > 0 ? tokens : 0;
                _size += _cap[p];
            }
        }

        private static int[][] ReadRows(string file)
        {
            return File.ReadLines(file)
                .Where(line => line.Trim().Length > 0)
                .Select(line => line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                    .Select(word => int.Parse(word, CultureInfo.InvariantCulture)).ToArray())
                .ToArray();
        }

        // State: marking, then the remaining times of the tokens of each timed place, longest first.
        public byte[] StartState()
        {
            var state = new byte[_size];
            for (int p = 0; p < Start.Length; p++)
            {
                state[p] = (byte)Start[p];
            }
            return state;
        }

        public bool IsGoal(byte[] state)
        {
            for (int i = 0; i < _size; i++)
            {
                if (state[i] != (i < Goal.Length ? Goal[i] : 0))
                {
                    return false;
                }
            }
            return true;
        }

        public bool Enabled(byte[] state, int t)
        {
            int[] arcs = Arcs[t];
            for (int p = 0; p < arcs.Length; p++)
            {
                if (state[p] + arcs[p] < 0)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Fires t as early as possible; returns the new state and the waiting time.</summary>
        public (byte[] State, int Wait) Fire(byte[] state, int t)
        {
            int[] arcs = Arcs[t];
            int wait = 0;
            for (int p = 0; p < arcs.Length; p++)
            {
                if (arcs[p] < 0 && _slot[p] >= 0)
                {
                    // The oldest tokens are taken; the last one needed decides.
                    wait = Math.Max(wait, state[_slot[p] + state[p] + arcs[p]]);
                }
            }
            var next = new byte[_size];
            for (int p = 0; p < arcs.Length; p++)
            {
                next[p] = (byte)(state[p] + arcs[p]);
                int s = _slot[p];
                if (s < 0)
                {
                    continue;
                }
                int added = Math.Max(arcs[p], 0);
                int kept = state[p] + Math.Min(arcs[p], 0);
                for (int k = 0; k < added; k++)
                {
                    next[s + k] = (byte)Time[p];
                }
                for (int k = 0; k < kept; k++)
                {
                    next[s + added + k] = (byte)Math.Max(0, state[s + k] - wait);
                }
            }
            return (next, wait);
        }
    }

    internal sealed class StateComparer : IEqualityComparer<byte[]>
    {
        public bool Equals(byte[]? a, byte[]? b)
        {
            return a.AsSpan().SequenceEqual(b);
        }

        public int GetHashCode(byte[] state)
        {
            var hash = new HashCode();
            hash.AddBytes(state);
            return hash.ToHashCode();
        }
    }

    internal static class Program
    {
        // Settings of upstream Main.cs.
        private const int Episodes = 10000;
        private const decimal LearningRate = 0.9M;
        private const decimal Discount = 0.3M;
        private const decimal DeadlockReward = -10000;

        private static int Main(string[] args)
        {
            if (args.Length < 2)
            {
                Console.Error.WriteLine("usage: PnqlBench train|optimum|random <net> [runs | max states] [episodes] [discount]");
                return 2;
            }
            int number = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 0;
            switch (args[0])
            {
                case "train":
                    return Train(args[1], Math.Max(number, 1),
                        args.Length > 3 ? int.Parse(args[3], CultureInfo.InvariantCulture) : Episodes,
                        args.Length > 4 ? decimal.Parse(args[4], CultureInfo.InvariantCulture) : Discount);
                case "optimum":
                    return Optimum(args[1], number > 0 ? number : 20_000_000);
                case "random":
                    return RandomDispatch(args[1], number > 0 ? number : 10_000);
                default:
                    Console.Error.WriteLine("unknown command " + args[0]);
                    return 2;
            }
        }

        private static int Train(string name, int runs, int episodes, decimal discount)
        {
            TextWriter console = Console.Out;
            var net = new Net(name);
            for (int run = 1; run <= runs; run++)
            {
                Console.SetOut(TextWriter.Null); // upstream prints one line per episode
                var agent = new PNQL(name + "_init.txt", name + "_matrix.txt");
                var goal = new PNQLNode(null, null, PNQL.GoalM, PNQL.GoalR, 0, -1, 0, 0);
                var start = new PNQLNode(null, goal, PNQL.StartM, PNQL.StartR, 0, 0, 0, 0);
                var clock = Stopwatch.StartNew();
                agent.Train(start, goal, name, episodes, LearningRate, discount, DeadlockReward, run);
                double trainSeconds = clock.Elapsed.TotalSeconds;
                int states = PNQL._Index + 2;

                var output = new StringWriter();
                Console.SetOut(output);
                clock.Restart();
                agent.FindPath_PNQL(start, goal, name);
                double searchMs = clock.Elapsed.TotalMilliseconds;
                Console.SetOut(console);

                // training process<run>.csv: block, mean reward, deadlocks per 100 episodes
                double[][] curve = File.ReadLines($"training process{run}.csv")
                    .Select(line => line.Split(',').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray())
                    .ToArray();
                double tail = curve.TakeLast(20).Average(row => row[1] - (row[2] / 100 * (double)DeadlockReward));
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "[train] net={0} run={1} makespan={2} replay={3} train_s={4:F1} search_ms={5:F1} states={6} deadlocks={7} tail_reward={8:F2}",
                    name, run, PNQL.makespan, Replay(net, output.ToString()), trainSeconds, searchMs, states,
                    curve.Sum(row => row[2]), tail));
            }
            return 0;
        }

        /// <summary>Fires the printed schedule on the independent net model.</summary>
        private static string Replay(Net net, string text)
        {
            string solution = text.Substring(text.IndexOf("PNQL Solution:", StringComparison.Ordinal));
            byte[] state = net.StartState();
            int makespan = 0;
            foreach (Match match in Regex.Matches(solution, @"tFireFrom:(\d+) Depth:(\d+)"))
            {
                if (match.Groups[2].Value == "0")
                {
                    continue; // start node
                }
                int t = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) - 1;
                if (!net.Enabled(state, t))
                {
                    return "invalid";
                }
                (state, int wait) = net.Fire(state, t);
                makespan += wait;
            }
            return net.IsGoal(state) ? makespan.ToString(CultureInfo.InvariantCulture) : "no_goal";
        }

        private static int Optimum(string name, int maxStates)
        {
            var net = new Net(name);
            var clock = Stopwatch.StartNew();
            var cost = new Dictionary<byte[], int>(new StateComparer());
            var queue = new PriorityQueue<byte[], int>();
            byte[] start = net.StartState();
            cost[start] = 0;
            queue.Enqueue(start, 0);
            int expanded = 0;
            while (queue.TryDequeue(out byte[]? state, out int g))
            {
                if (g > cost[state])
                {
                    continue;
                }
                if (net.IsGoal(state))
                {
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "[optimum] net={0} makespan={1} expanded={2} seen={3} seconds={4:F1}",
                        name, g, expanded, cost.Count, clock.Elapsed.TotalSeconds));
                    return 0;
                }
                expanded++;
                for (int t = 0; t < net.Arcs.Length; t++)
                {
                    if (!net.Enabled(state, t))
                    {
                        continue;
                    }
                    (byte[] next, int wait) = net.Fire(state, t);
                    if (!cost.TryGetValue(next, out int old) || g + wait < old)
                    {
                        cost[next] = g + wait;
                        queue.Enqueue(next, g + wait);
                    }
                }
                if (cost.Count > maxStates)
                {
                    Console.WriteLine($"[optimum] net={name} makespan=unknown (over {maxStates} states, lower bound {g})");
                    return 0;
                }
            }
            Console.WriteLine($"[optimum] net={name} makespan=none (goal not reachable, {cost.Count} states)");
            return 1;
        }

        private static int RandomDispatch(string name, int runs)
        {
            var net = new Net(name);
            var random = new Random(1);
            var makespans = new List<int>();
            for (int run = 0; run < runs; run++)
            {
                byte[] state = net.StartState();
                int makespan = 0;
                while (!net.IsGoal(state))
                {
                    int[] enabled = Enumerable.Range(0, net.Arcs.Length).Where(t => net.Enabled(state, t)).ToArray();
                    if (enabled.Length == 0)
                    {
                        makespan = -1;
                        break;
                    }
                    (state, int wait) = net.Fire(state, enabled[random.Next(enabled.Length)]);
                    makespan += wait;
                }
                if (makespan >= 0)
                {
                    makespans.Add(makespan);
                }
            }
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "[random] net={0} runs={1} deadlocks={2} mean={3:F2} min={4} max={5}",
                name, runs, runs - makespans.Count, makespans.DefaultIfEmpty(-1).Average(),
                makespans.DefaultIfEmpty(-1).Min(), makespans.DefaultIfEmpty(-1).Max()));
            return 0;
        }
    }
}
