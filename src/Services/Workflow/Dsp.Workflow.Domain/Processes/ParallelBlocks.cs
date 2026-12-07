namespace Dsp.Workflow.Domain.Processes;

/// <summary>One branch of a parallel block: the steps between the parallel step and its join.</summary>
public sealed record BranchRegion(string ParallelId, string BranchId, string? FirstStep, IReadOnlySet<string> Steps)
{
    /// <summary>Key stored with officer decisions so the join can count them per branch.</summary>
    public string Key => $"{ParallelId}/{BranchId}";
}

/// <summary>A <see cref="ParallelStep"/> with its <see cref="JoinStep"/> and branch regions.</summary>
public sealed record ParallelBlock(ParallelStep Parallel, JoinStep Join, IReadOnlyList<BranchRegion> Branches)
{
    public IEnumerable<string> AllSteps => Branches.SelectMany(b => b.Steps);
}

/// <summary>Problems found while working out parallel blocks (reported by <see cref="ProcessValidator"/>).</summary>
public sealed record BlockProblem(string Code, string Message, string StepId, string? Field = null);

/// <summary>
/// Works out the parallel blocks of a process. A branch region is every step reachable from the branch's first step
/// without passing the join. Every path through a branch must reach the join; branches of one block must not share steps.
/// </summary>
public static class ParallelBlocks
{
    public static (IReadOnlyList<ParallelBlock> Blocks, IReadOnlyList<BlockProblem> Problems) Analyze(ProcessDefinition process)
    {
        var byId = new Dictionary<string, ProcessStep>(StringComparer.Ordinal);
        foreach (var step in process.Steps ?? [])
        {
            byId.TryAdd(step.Id, step);
        }

        var blocks = new List<ParallelBlock>();
        var problems = new List<BlockProblem>();
        var joinOwners = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var parallel in byId.Values.OfType<ParallelStep>())
        {
            if (!byId.TryGetValue(parallel.Join ?? string.Empty, out var joinStep) || joinStep is not JoinStep join)
            {
                problems.Add(new("parallel-join-missing", $"Join step '{parallel.Join}' does not exist or is not a join.", parallel.Id, "join"));
                continue;
            }

            if (!joinOwners.TryAdd(join.Id, parallel.Id))
            {
                problems.Add(new("join-shared", $"Join '{join.Id}' already closes parallel '{joinOwners[join.Id]}'; each parallel needs its own join.", parallel.Id, "join"));
                continue;
            }

            var regions = new List<BranchRegion>();
            foreach (var branch in parallel.Branches ?? [])
            {
                var steps = new HashSet<string>(StringComparer.Ordinal);
                if (branch.Next is null)
                {
                    problems.Add(new("branch-must-join", $"Branch '{branch.Id}' must lead to a step (or straight to the join).", parallel.Id, $"branches[{branch.Id}].next"));
                }
                else if (branch.Next != join.Id)
                {
                    var queue = new Queue<string>([branch.Next]);
                    while (queue.Count > 0)
                    {
                        var id = queue.Dequeue();
                        if (id == parallel.Id)
                        {
                            problems.Add(new("branch-loops-to-parallel", $"Branch '{branch.Id}' leads back to the parallel step; loops must stay inside the branch.", parallel.Id, $"branches[{branch.Id}]"));
                            continue;
                        }

                        if (!byId.TryGetValue(id, out var step) || !steps.Add(id))
                        {
                            continue;
                        }

                        foreach (var t in step.Transitions)
                        {
                            if (t.Target is null)
                            {
                                problems.Add(new("branch-must-join", $"Inside branch '{branch.Id}' of '{parallel.Id}', every path must reach join '{join.Id}'; this exit ends the process instead.", id, null));
                            }
                            else if (t.Target != join.Id)
                            {
                                queue.Enqueue(t.Target);
                            }
                        }
                    }
                }

                regions.Add(new BranchRegion(parallel.Id, branch.Id, branch.Next == join.Id ? null : branch.Next, steps));
            }

            // Branches of one block are separate lanes: no shared steps.
            for (var i = 0; i < regions.Count; i++)
            {
                for (var j = i + 1; j < regions.Count; j++)
                {
                    foreach (var shared in regions[i].Steps.Intersect(regions[j].Steps))
                    {
                        problems.Add(new("branch-overlap", $"Step '{shared}' belongs to branches '{regions[i].BranchId}' and '{regions[j].BranchId}'; branches must not share steps.", shared, null));
                    }
                }
            }

            blocks.Add(new ParallelBlock(parallel, join, regions));
        }

        foreach (var join in byId.Values.OfType<JoinStep>().Where(j => !joinOwners.ContainsKey(j.Id)))
        {
            problems.Add(new("join-orphan", "No parallel step closes at this join.", join.Id, null));
        }

        // Steps inside a branch may only be entered from the same branch (or by the parallel step itself),
        // and a join only from its own branches.
        var predecessors = byId.Values
            .SelectMany(s => s.Transitions.Where(t => t.Target is not null).Select(t => (From: s.Id, To: t.Target!)))
            .GroupBy(e => e.To)
            .ToDictionary(g => g.Key, g => g.Select(e => e.From).ToList(), StringComparer.Ordinal);

        foreach (var block in blocks)
        {
            foreach (var region in block.Branches)
            {
                foreach (var id in region.Steps)
                {
                    foreach (var from in predecessors.GetValueOrDefault(id) ?? [])
                    {
                        if (from != block.Parallel.Id && !region.Steps.Contains(from))
                        {
                            problems.Add(new("branch-entered-from-outside", $"'{from}' jumps into branch '{region.BranchId}' of '{block.Parallel.Id}'; a branch can only be entered from its parallel step.", from, null));
                        }
                    }
                }
            }

            var inside = block.AllSteps.ToHashSet(StringComparer.Ordinal);
            foreach (var from in predecessors.GetValueOrDefault(block.Join.Id) ?? [])
            {
                if (from != block.Parallel.Id && !inside.Contains(from))
                {
                    problems.Add(new("join-entered-from-outside", $"'{from}' leads into join '{block.Join.Id}' from outside its parallel block.", from, null));
                }
            }
        }

        return (blocks, problems.DistinctBy(p => (p.Code, p.StepId, p.Field)).ToList());
    }

    /// <summary>The innermost branch each step belongs to (steps outside every parallel block are absent).</summary>
    public static IReadOnlyDictionary<string, BranchRegion> InnermostBranch(IEnumerable<ParallelBlock> blocks)
    {
        var result = new Dictionary<string, BranchRegion>(StringComparer.Ordinal);
        foreach (var region in blocks.SelectMany(b => b.Branches).OrderByDescending(r => r.Steps.Count))
        {
            foreach (var id in region.Steps)
            {
                result[id] = region; // smaller (inner) regions overwrite larger (outer) ones
            }
        }

        return result;
    }
}
