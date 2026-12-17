using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

const double datasetGb = 2000;
const double nodeGbPerSecond = 3;
const double fileSystemGbPerSecond = 40;
const int rankCount = 3;
int[] nodeCounts = [1, 4, 16];
int[] partitionsMb = [900, 700, 650, 400, 300, 250, 150, 100];

Console.WriteLine("Task 4 - Parallel I/O design calculations");
Console.WriteLine("Table A - Ideal read time for a 2,000 GB dataset");
Console.WriteLine($"{"Nodes",5} {"Client GB/s",13} {"Aggregate GB/s",17} {"Seconds",11}  Bottleneck");
foreach (int nodes in nodeCounts)
{
    double clientBandwidth = nodes * nodeGbPerSecond;
    double aggregateBandwidth = Math.Min(clientBandwidth, fileSystemGbPerSecond);
    string bottleneck = clientBandwidth > fileSystemGbPerSecond ? "File system" : "Clients";
    Console.WriteLine($"{nodes,5} {clientBandwidth,13:F0} {aggregateBandwidth,17:F0} " +
        $"{datasetGb / aggregateBandwidth,11:F2}  {bottleneck}");
}

var roundRobin = CreateRanks(rankCount);
for (int i = 0; i < partitionsMb.Length; i++)
    roundRobin[i % rankCount].Add(partitionsMb[i]);

var largestFirst = CreateRanks(rankCount);
var loads = new int[rankCount];
foreach (int partition in partitionsMb.OrderDescending())
{
    // Stable tie-breaking assigns the partition to the lowest-numbered rank.
    int lightestRank = 0;
    for (int rank = 1; rank < rankCount; rank++)
    {
        if (loads[rank] < loads[lightestRank])
            lightestRank = rank;
    }
    largestFirst[lightestRank].Add(partition);
    loads[lightestRank] += partition;
}

int totalMb = partitionsMb.Sum();
double idealMb = (double)totalMb / rankCount;
Console.WriteLine();
Console.WriteLine("Table B - Partition assignment across three ranks");
Console.WriteLine($"Total: {totalMb:N0} MB. Ideal load: {idealMb:N0} MB per rank.");
PrintAssignment("Round-robin", roundRobin, idealMb);
PrintAssignment("Largest first", largestFirst, idealMb);

Console.WriteLine();
Console.WriteLine("Recommended design: ranks read their own files using size-aware placement.");
Console.WriteLine("Use a cached manifest, bound concurrent reads, and verify checksums.");
Console.WriteLine("Overlap input preparation with reads and start the solver after all ranks are ready.");
Console.WriteLine("The read times are bandwidth estimates and exclude metadata and decoding.");

static List<int>[] CreateRanks(int count) =>
    Enumerable.Range(0, count).Select(_ => new List<int>()).ToArray();

static void PrintAssignment(string label, List<int>[] ranks, double idealMb)
{
    Console.WriteLine(label);
    int maxMb = 0;
    for (int rank = 0; rank < ranks.Length; rank++)
    {
        int loadMb = ranks[rank].Sum();
        maxMb = Math.Max(maxMb, loadMb);
        Console.WriteLine($"  Rank {rank + 1}: [{string.Join(", ", ranks[rank])}] MB = {loadMb:N0} MB");
    }
    Console.WriteLine($"  Max load: {maxMb:N0} MB. Max / ideal: {maxMb / idealMb:F3}");
}
