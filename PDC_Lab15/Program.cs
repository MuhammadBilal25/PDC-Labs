using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int size = args.Length > 0 ? int.Parse(args[0]) : 1024;
string mode = args.Length > 1 ? args[1] : "both";
int runs = args.Length > 2 ? int.Parse(args[2]) : 5;
if (size < 1 || runs < 1 || mode is not ("base" or "opt" or "both"))
{
    Console.Error.WriteLine("Usage: Lab15 [positive size] [base|opt|both] [positive run count]");
    return 2;
}

Console.WriteLine($"machine={Environment.MachineName},logical_processors={Environment.ProcessorCount},runtime={RuntimeInformation.FrameworkDescription},size={size}");
Console.WriteLine("mode,run,allocate_ms,init_a_ms,init_b_ms,multiply_ms,checksum_ms,total_ms,gen0,gen1,gen2,allocated_bytes,checksum,sha256");
if (mode != "opt")
    Run("base", Task1Baseline.Multiply);
if (mode != "base")
    Run("opt", Task2Optimized.Multiply);

if (mode == "both")
{
    var baseline = Measure(size, Task1Baseline.Multiply);
    var optimized = Measure(size, Task2Optimized.Multiply);
    double maxDifference = 0;
    for (int i = 0; i < baseline.Values.Length; i++)
        maxDifference = Math.Max(maxDifference, Math.Abs((double)baseline.Values[i] - optimized.Values[i]));

    Console.WriteLine($"verify,max_abs_diff={maxDifference:G17},tolerance=0.01,correct={maxDifference < 0.01}");
    return maxDifference < 0.01 ? 0 : 1;
}

return 0;

void Run(string label, Action<float[], float[], float[], int> multiply)
{
    Measure(64, multiply);
    for (int run = 1; run <= runs; run++)
    {
        var result = Measure(size, multiply);
        string fingerprint = Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(result.Values.AsSpan())));
        Console.WriteLine($"{label},{run},{result.Allocate:F4},{result.InitA:F4},{result.InitB:F4},{result.Multiply:F4},{result.ChecksumTime:F4},{result.Total:F4},{result.Gen0},{result.Gen1},{result.Gen2},{result.AllocatedBytes},{result.Checksum:F6},{fingerprint}");
    }
}

static (float[] Values, double Allocate, double InitA, double InitB, double Multiply,
        double ChecksumTime, double Total, int Gen0, int Gen1, int Gen2, long AllocatedBytes,
        double Checksum) Measure(int size, Action<float[], float[], float[], int> multiply)
{
    int gen0 = GC.CollectionCount(0);
    int gen1 = GC.CollectionCount(1);
    int gen2 = GC.CollectionCount(2);
    long allocated = GC.GetAllocatedBytesForCurrentThread();
    int count = checked(size * size);

    long start = Stopwatch.GetTimestamp();
    var a = new float[count];
    var b = new float[count];
    var c = new float[count];
    long afterAllocation = Stopwatch.GetTimestamp();
    InitMatrix(a, 37);
    long afterA = Stopwatch.GetTimestamp();
    InitMatrix(b, 53);
    long afterB = Stopwatch.GetTimestamp();
    multiply(a, b, c, size);
    long afterMultiply = Stopwatch.GetTimestamp();
    double checksum = Checksum(c);
    long end = Stopwatch.GetTimestamp();

    return (c, Milliseconds(start, afterAllocation), Milliseconds(afterAllocation, afterA),
        Milliseconds(afterA, afterB), Milliseconds(afterB, afterMultiply),
        Milliseconds(afterMultiply, end), Milliseconds(start, end),
        GC.CollectionCount(0) - gen0, GC.CollectionCount(1) - gen1, GC.CollectionCount(2) - gen2,
        GC.GetAllocatedBytesForCurrentThread() - allocated, checksum);
}

static double Milliseconds(long start, long end) => Stopwatch.GetElapsedTime(start, end).TotalMilliseconds;

static void InitMatrix(float[] matrix, long seed)
{
    for (int i = 0; i < matrix.Length; i++)
        matrix[i] = (float)((i * seed) % 101) / 101f;
}

static double Checksum(float[] matrix)
{
    double sum = 0;
    foreach (float value in matrix)
        sum += value;

    return sum;
}
