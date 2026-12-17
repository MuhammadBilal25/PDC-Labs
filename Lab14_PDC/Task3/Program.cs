using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

const int nodes = 64;
const int stateGiBPerNode = 8;
const int nodeMtbfDays = 30;
const double localGbPerSecond = 2;
const double sharedGbPerSecond = 20;
const double bytesPerGiB = 1L << 30;
const double bytesPerGb = 1e9;

double stateGbPerNode = stateGiBPerNode * bytesPerGiB / bytesPerGb;
double totalStateGb = nodes * stateGbPerNode;
double localCheckpointSeconds = stateGbPerNode / localGbPerSecond;
double sharedCheckpointSeconds = totalStateGb / sharedGbPerSecond;
double systemMtbfSeconds = TimeSpan.FromDays(nodeMtbfDays).TotalSeconds / nodes;

Console.WriteLine("Task 3 - Checkpointing design calculations");
Console.WriteLine($"System MTBF: {systemMtbfSeconds:N0} s ({systemMtbfSeconds / 3600:F2} h)");
Console.WriteLine();
Console.WriteLine("Table A - Ideal checkpoint write cost");
Console.WriteLine($"Shared file system: {totalStateGb:F2} GB at {sharedGbPerSecond:F0} GB/s = {sharedCheckpointSeconds:F3} s");
Console.WriteLine($"Local SSD per node: {stateGbPerNode:F2} GB at {localGbPerSecond:F0} GB/s = {localCheckpointSeconds:F3} s");

double localYoungSeconds = YoungInterval(localCheckpointSeconds, systemMtbfSeconds);
var intervals = new (string Label, double Seconds)[]
{
    ("10 minutes", 600),
    ("30 minutes", 1800),
    ("Young (minimum)", localYoungSeconds),
    ("4 hours", 14400)
};

Console.WriteLine();
Console.WriteLine("Table B - Modeled waste using the local SSD write cost");
Console.WriteLine($"{"Interval",-19} {"Seconds",10} {"Writing %",11} {"Lost work %",13} {"Total %",10}");
foreach (var (label, seconds) in intervals)
{
    var (writing, lostWork) = Waste(localCheckpointSeconds, seconds, systemMtbfSeconds);
    Console.WriteLine($"{label,-19} {seconds,10:F2} {writing,11:F3} {lostWork,13:F3} {writing + lostWork,10:F3}");
}

double sharedYoungSeconds = YoungInterval(sharedCheckpointSeconds, systemMtbfSeconds);
var (sharedWriting, sharedLostWork) = Waste(sharedCheckpointSeconds, sharedYoungSeconds, systemMtbfSeconds);
Console.WriteLine();
Console.WriteLine("Recommended design: coordinated checkpoints on the shared file system.");
Console.WriteLine($"Interval: {sharedYoungSeconds:F2} s ({sharedYoungSeconds / 60:F2} min)");
Console.WriteLine($"Modeled waste: {sharedWriting + sharedLostWork:F2}%");
Console.WriteLine("Commit a manifest after every rank has flushed its shard.");
Console.WriteLine("After a node failure, validate and restore the newest committed generation.");
Console.WriteLine("These estimates exclude restart, reload, and replication costs.");

static double YoungInterval(double checkpointSeconds, double mtbfSeconds) =>
    Math.Sqrt(2 * checkpointSeconds * mtbfSeconds);

static (double Writing, double LostWork) Waste(double checkpointSeconds, double intervalSeconds,
    double mtbfSeconds) =>
    (100 * checkpointSeconds / intervalSeconds, 100 * intervalSeconds / (2 * mtbfSeconds));
